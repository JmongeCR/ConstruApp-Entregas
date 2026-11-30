using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/proyectos")]
[Authorize]
public class ProyectosController : ControllerBase
{
    private readonly IUnitOfWork       _uow;
    private readonly IAuditoriaService _auditoria;
    private readonly CotizacionRequisitosOptions _requisitos;

    // Transiciones válidas: (estadoActual, rol) → [estadosPermitidos]
    private static readonly Dictionary<(EstadoProyecto, Rol), EstadoProyecto[]> Transiciones = new()
    {
        { (EstadoProyecto.Publicado,    Rol.Cliente),      [EstadoProyecto.Cancelado] },
        { (EstadoProyecto.EnPropuestas, Rol.Cliente),      [EstadoProyecto.Cancelado] },
        { (EstadoProyecto.EnCurso,      Rol.Cliente),      [EstadoProyecto.Completado] },
        { (EstadoProyecto.EnCurso,      Rol.Admin),        [EstadoProyecto.Completado, EstadoProyecto.Cancelado] },
        { (EstadoProyecto.Publicado,    Rol.Admin),        [EstadoProyecto.Cancelado] },
    };

    public ProyectosController(IUnitOfWork uow, IAuditoriaService auditoria,
        IOptions<CotizacionRequisitosOptions> requisitos)
    {
        _uow       = uow;
        _auditoria = auditoria;
        _requisitos = requisitos.Value;
    }

    // Los borradores parciales se guardan por una vía explícita; Create conserva HU-014.
    [HttpPost("borradores")]
    public async Task<IActionResult> CrearBorrador([FromBody] ProyectoBorradorRequest req)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var (errores, tipo, propiedad) = await ValidarBorrador(req, userId);
        if (errores.Count > 0) return BadRequest(new { message = "Corregí los datos del borrador.", errors = errores });

        var proyecto = new Proyecto { ClienteId = userId, Estado = EstadoProyecto.Borrador };
        AplicarBorrador(proyecto, req, tipo, propiedad);
        await _uow.Proyectos.AddAsync(proyecto);
        await _uow.SaveChangesAsync();
        await AuditarBorrador(proyecto, "CrearBorrador");
        return CreatedAtAction(nameof(GetById), new { id = proyecto.Id }, MapDto(proyecto));
    }

    [HttpPut("{id:int}/borrador")]
    public async Task<IActionResult> GuardarBorrador(int id, [FromBody] ProyectoBorradorRequest req)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound();
        if (proyecto.ClienteId != userId) return Forbid();
        if (proyecto.Estado != EstadoProyecto.Borrador)
            return BadRequest(new { message = "Solo se pueden guardar como borrador proyectos que aún no fueron enviados." });

        var (errores, tipo, propiedad) = await ValidarBorrador(req, userId);
        if (errores.Count > 0) return BadRequest(new { message = "Corregí los datos del borrador.", errors = errores });
        AplicarBorrador(proyecto, req, tipo, propiedad);
        await _uow.Proyectos.UpdateAsync(proyecto);
        await _uow.SaveChangesAsync();
        await AuditarBorrador(proyecto, "GuardarBorrador");
        return Ok(MapDto(proyecto));
    }

    // GET api/proyectos  — proyectos del cliente autenticado
    [HttpGet]
    public async Task<IActionResult> GetMios()
    {
        var userId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyectos = await _uow.Proyectos.FindAsync(p => p.ClienteId == userId);
        return Ok(proyectos.OrderByDescending(p => p.FechaPublicacion).Select(MapDto));
    }

    // GET api/proyectos/publicados
    [HttpGet("publicados")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublicados([FromQuery] string? tipo, [FromQuery] string? provincia)
    {
        var proyectos = await _uow.Proyectos.FindAsync(p =>
            p.Estado == EstadoProyecto.Publicado || p.Estado == EstadoProyecto.EnPropuestas);

        if (!string.IsNullOrEmpty(tipo) && Enum.TryParse<TipoProyecto>(tipo, out var t))
            proyectos = proyectos.Where(p => p.TipoProyecto == t);

        if (!string.IsNullOrEmpty(provincia))
            proyectos = proyectos.Where(p => (p.Provincia ?? "").Contains(provincia));

        return Ok(proyectos.OrderByDescending(p => p.FechaPublicacion).Select(MapDto));
    }

    // GET api/proyectos/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var userId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound();
        if (proyecto.ClienteId != userId &&
            !User.IsInRole("Admin") &&
            proyecto.Estado != EstadoProyecto.Publicado &&
            proyecto.Estado != EstadoProyecto.EnPropuestas)
        {
            if (!User.IsInRole("Constructor")) return Forbid();
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == userId)).FirstOrDefault();
            if (perfil is null || !await _uow.Propuestas.ExistsAsync(p => p.ProyectoId == id && p.ConstructorId == perfil.Id &&
                (p.Estado == EstadoPropuesta.Aceptada || p.Estado == EstadoPropuesta.Finalizada))) return Forbid();
        }
        return Ok(MapDto(proyecto));
    }

    // POST api/proyectos
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ProyectoRequest req)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (!await CategoriaValida(req.CategoriaObraId, req.TipoProyecto))
            return BadRequest(new { message = "La categoría seleccionada no está disponible." });
        var validacion = ValidarInformacionGeneral(req, out var tipo);
        if (validacion is not null) return validacion;

        var propiedad = await GetPropiedadDelCliente(req.PropiedadId, userId);
        if (propiedad is null)
            return BadRequest(new { message = "La propiedad seleccionada no existe o no pertenece al cliente." });

        var proyecto = new Proyecto
        {
            ClienteId        = userId,
            CategoriaObraId = req.CategoriaObraId,
            PropiedadId      = propiedad?.Id,
            Titulo           = req.Titulo.Trim(),
            Descripcion      = req.Descripcion.Trim(),
            TipoProyecto     = tipo,
            Estado           = EstadoProyecto.Borrador,
            Canton           = propiedad?.Canton ?? req.Canton,
            Provincia        = propiedad?.Provincia ?? req.Provincia,
            Distrito         = propiedad?.Distrito ?? req.Distrito,
            PresupuestoMax   = req.PresupuestoMax,
            AreaM2           = req.AreaM2,
            FechaPublicacion = DateTime.UtcNow,
            FechaInicio      = req.FechaInicio,
            FechaFin         = req.FechaFin,
        };

        await _uow.Proyectos.AddAsync(proyecto);
        await _uow.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = proyecto.Id }, MapDto(proyecto));
    }

    // PUT api/proyectos/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProyectoRequest req)
    {
        var userId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null)  return NotFound();
        if (proyecto.ClienteId != userId) return Forbid();

        if (!await CategoriaValida(req.CategoriaObraId, req.TipoProyecto))
            return BadRequest(new { message = "La categoría seleccionada no está disponible." });
        var validacion = ValidarInformacionGeneral(req, out var tipo);
        if (validacion is not null) return validacion;

        var propiedad = await GetPropiedadDelCliente(req.PropiedadId, userId);
        if (propiedad is null)
            return BadRequest(new { message = "La propiedad seleccionada no existe o no pertenece al cliente." });

        if (proyecto.Estado != EstadoProyecto.Borrador && proyecto.TipoProyecto != tipo)
        {
            var errores = new Dictionary<string, string>();
            await ValidarDocumentos(id, tipo, errores);
            if (errores.Count > 0)
                return BadRequest(new { message = "Completá los documentos del nuevo tipo de proyecto.", errors = errores });
        }

        proyecto.Titulo        = req.Titulo.Trim();
        proyecto.Descripcion   = req.Descripcion.Trim();
        proyecto.TipoProyecto  = tipo;
        if (req.CategoriaObraId.HasValue) proyecto.CategoriaObraId = req.CategoriaObraId;
        proyecto.PropiedadId   = propiedad?.Id;
        proyecto.Canton        = propiedad?.Canton ?? req.Canton;
        proyecto.Provincia     = propiedad?.Provincia ?? req.Provincia;
        proyecto.Distrito      = propiedad?.Distrito ?? req.Distrito;
        proyecto.PresupuestoMax = req.PresupuestoMax;
        proyecto.AreaM2        = req.AreaM2;
        proyecto.FechaInicio   = req.FechaInicio;
        proyecto.FechaFin      = req.FechaFin;

        await _uow.Proyectos.UpdateAsync(proyecto);
        await _uow.SaveChangesAsync();
        return Ok(MapDto(proyecto));
    }

    // PUT api/proyectos/{id}/publicar
    [HttpPut("{id:int}/publicar")]
    public async Task<IActionResult> Publicar(int id)
    {
        // Compatibilidad con clientes antiguos: publicar ahora significa enviar a cotización.
        return await EnviarACotizacion(id);
    }

    // PUT api/proyectos/{id}/estado
    [HttpPut("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambiarEstadoRequest req)
    {
        var userId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var rolStr   = User.FindFirstValue(ClaimTypes.Role) ?? "";
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound();

        if (!Enum.TryParse<EstadoProyecto>(req.Estado, out var nuevoEstado))
            return BadRequest(new { message = "Estado inválido." });

        if (!Enum.TryParse<Rol>(rolStr, out var rol))
            return Forbid();

        // Solo el dueño del proyecto o un Admin puede operar
        var esAdmin = rol == Rol.Admin;
        if (!esAdmin && proyecto.ClienteId != userId)
            return Forbid();

        // Validar transición permitida
        var clave = (proyecto.Estado, rol);
        if (!Transiciones.TryGetValue(clave, out var permitidos) || !permitidos.Contains(nuevoEstado))
            return BadRequest(new
            {
                message = $"Transición no permitida: {proyecto.Estado} → {nuevoEstado} para rol {rol}."
            });

        if (nuevoEstado == EstadoProyecto.Completado)
            return BadRequest(new { message = "La aprobación del cliente debe realizarse desde la revisión de la entrega." });
        var estadoAnterior = proyecto.Estado.ToString();
        if (nuevoEstado == EstadoProyecto.Completado)
        {
            var aceptadas = await _uow.Propuestas.FindAsync(p =>
                p.ProyectoId == id && p.Estado == EstadoPropuesta.Aceptada);
            foreach (var aceptada in aceptadas)
            {
                var propuesta = await _uow.Propuestas.GetByIdAsync(aceptada.Id);
                if (propuesta?.Estado == EstadoPropuesta.Aceptada)
                    propuesta.Estado = EstadoPropuesta.Finalizada;
            }
        }

        proyecto.Estado = nuevoEstado;
        await _uow.Proyectos.UpdateAsync(proyecto);
        try
        {
            await _uow.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "El estado cambió. Actualizá la página antes de volver a intentar." });
        }

        await _auditoria.RegistrarAsync(userId, User.FindFirstValue("nombre") ?? rolStr,
            "CambiarEstadoProyecto", "Proyectos",
            proyecto.Id.ToString(),
            $"{estadoAnterior} → {nuevoEstado}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return Ok(MapDto(proyecto));
    }

    // DELETE api/proyectos/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null)  return NotFound();
        if (proyecto.ClienteId != userId) return Forbid();

        await _uow.Proyectos.DeleteAsync(proyecto);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────
    private static object MapDto(Proyecto p) => new
    {
        p.Id,
        p.ClienteId,
        p.PropiedadId,
        p.CategoriaObraId,
        p.Version,
        p.EntregadoUtc,
        p.AprobadoUtc,
        p.Titulo,
        p.Descripcion,
        TipoProyecto   = p.TipoProyecto?.ToString(),
        Estado         = p.Estado.ToString(),
        p.Canton,
        p.Provincia,
        p.Distrito,
        p.PresupuestoMax,
        p.AreaM2,
        validacionIaVigente = p.ValidacionIaHash == ValidacionProyectoEstado.Huella(p),
        p.FechaPublicacion,
        p.FechaEnvioCotizacion,
        p.FechaInicio,
        p.FechaFin,
    };

    // PUT api/proyectos/{id}/enviar-cotizacion
    [HttpPut("{id:int}/enviar-cotizacion")]
    public async Task<IActionResult> EnviarACotizacion(int id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound();
        if (proyecto.ClienteId != userId) return Forbid();
        if (proyecto.Estado != EstadoProyecto.Borrador)
            return BadRequest(new { message = "Solo se pueden enviar a cotización proyectos en borrador." });

        var errores = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(proyecto.Titulo))
            errores["titulo"] = "El nombre del proyecto es obligatorio.";
        if (string.IsNullOrWhiteSpace(proyecto.Descripcion) || proyecto.Descripcion.Trim().Length < 20)
            errores["descripcion"] = "La descripción debe tener al menos 20 caracteres.";
        if (!proyecto.TipoProyecto.HasValue || !Enum.IsDefined(proyecto.TipoProyecto.Value))
            errores["tipoProyecto"] = "Seleccioná un tipo de trabajo válido.";
        if (!proyecto.PropiedadId.HasValue)
            errores["propiedadId"] = "Seleccioná la propiedad donde se realizará el proyecto.";
        else
        {
            var propiedad = await _uow.Propiedades.GetByIdAsync(proyecto.PropiedadId.Value);
            if (propiedad is null || propiedad.ClienteId != userId)
                errores["propiedadId"] = "La propiedad del proyecto ya no está disponible.";
        }
        if (proyecto.AreaM2 is null or <= 0 or > 99999999.99m)
            errores["areaM2"] = "Indicá un área mayor que cero y menor que 100000000 m² para enviar a cotización.";
        if (proyecto.PresupuestoMax.HasValue && proyecto.PresupuestoMax.Value <= 0)
            errores["presupuestoMax"] = "El presupuesto debe ser mayor que cero.";
        if (proyecto.FechaInicio.HasValue && proyecto.FechaFin.HasValue && proyecto.FechaFin < proyecto.FechaInicio)
            errores["fechaFin"] = "La fecha de finalización no puede ser anterior a la fecha de inicio.";

        await ValidarDocumentos(id, proyecto.TipoProyecto, errores);

        if (errores.Count > 0)
            return BadRequest(new { message = "Completá o corregí la información antes de enviar el proyecto.", errors = errores });

        proyecto.Estado = EstadoProyecto.EnPropuestas;
        proyecto.FechaEnvioCotizacion = DateTime.UtcNow;
        proyecto.FechaPublicacion = proyecto.FechaEnvioCotizacion.Value;
        await _uow.Proyectos.UpdateAsync(proyecto);
        await _uow.SaveChangesAsync();
        await _auditoria.RegistrarAsync(userId, User.FindFirstValue("nombre") ?? "",
            "Enviar a cotización", "Proyectos", id.ToString(),
            "Proyecto enviado de borrador a proceso de cotización.");
        return Ok(MapDto(proyecto));
    }

    private async Task<(Dictionary<string, string> Errores, TipoProyecto? Tipo, Propiedad? Propiedad)>
        ValidarBorrador(ProyectoBorradorRequest req, int userId)
    {
        var errores = new Dictionary<string, string>();
        TipoProyecto? tipo = null;
        if (!string.IsNullOrWhiteSpace(req.TipoProyecto))
        {
            if (Enum.TryParse<TipoProyecto>(req.TipoProyecto, true, out var valor) && Enum.IsDefined(valor))
                tipo = valor;
            else errores["tipoProyecto"] = "Seleccioná un tipo de trabajo válido.";
        }
        var propiedad = await GetPropiedadDelCliente(req.PropiedadId, userId);
        if (req.PropiedadId.HasValue && propiedad is null)
            errores["propiedadId"] = "La propiedad seleccionada no existe o no pertenece al cliente.";
        if (req.Titulo?.Trim().Length > 200) errores["titulo"] = "El nombre admite hasta 200 caracteres.";
        if (req.Descripcion?.Trim().Length > 3000) errores["descripcion"] = "La descripción admite hasta 3000 caracteres.";
        if (req.AreaM2 is <= 0 or > 99999999.99m) errores["areaM2"] = "El área debe ser positiva y menor que 100000000 m².";
        if (req.PresupuestoMax is <= 0 or > 9999999999999999.99m) errores["presupuestoMax"] = "El presupuesto está fuera del rango permitido.";
        if (req.FechaInicio.HasValue && req.FechaFin.HasValue && req.FechaFin < req.FechaInicio)
            errores["fechaFin"] = "La fecha de finalización no puede ser anterior a la fecha de inicio.";
        if (!await CategoriaValida(req.CategoriaObraId, req.TipoProyecto))
            errores["categoriaObraId"] = "La categoría seleccionada no está disponible.";
        return (errores, tipo, propiedad);
    }

    // GET api/proyectos/{id}/fotos
    [HttpGet("{id:int}/fotos")]
    public async Task<IActionResult> GetFotos(int id)
    {
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound(new { message = "Proyecto no encontrado." });

        var avances = await _uow.AvancesObra.FindAsync(a => a.ProyectoId == id);
        var avanceIds = avances.Select(a => a.Id).ToArray();
        var fotos = (await _uow.FotosAvance.FindAsync(f => avanceIds.Contains(f.AvanceObraId)))
            .OrderByDescending(f => f.FechaSubida)
            .Select(f => new { f.Id, f.Url, nombreArchivo = f.NombreArchivo, f.Tipo, f.TamanioBytes, f.FechaSubida });
        return Ok(fotos);
    }

    // POST api/proyectos/{id}/fotos
    [HttpPost("{id:int}/fotos")]
    [Authorize(Roles = "Constructor,Admin")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> SubirFoto(int id, [FromBody] SubirFotoRequest req)
    {
        var proyecto = await _uow.Proyectos.GetByIdAsync(id);
        if (proyecto is null) return NotFound(new { message = "Proyecto no encontrado." });

        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Obtener el perfil del constructor
        PerfilConstructor? perfil;
        if (User.IsInRole("Admin"))
        {
            var asignacion = (await _uow.Propuestas.FindAsync(p => p.ProyectoId == id && p.Estado == EstadoPropuesta.Aceptada)).FirstOrDefault();
            perfil = asignacion is null ? null : await _uow.PerfilesConstructor.GetByIdAsync(asignacion.ConstructorId);
            if (perfil is null) return BadRequest(new { message = "No hay constructor asignado." });
        }
        else
        {
            perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == userId)).FirstOrDefault();
            if (perfil is null) return Forbid();
        }

        // Decodificar base64
        if (string.IsNullOrWhiteSpace(req.Base64))
            return BadRequest(new { message = "Imagen requerida." });

        byte[] bytes;
        string mimeType;
        try
        {
            var data = req.Base64;
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = data.IndexOf(',');
                if (comma < 0) return BadRequest(new { message = "Formato de imagen inválido." });
                var meta = data[..comma];
                var sep = meta.IndexOf(';');
                mimeType = sep > 5 ? meta[5..sep].ToLowerInvariant() : req.MimeType ?? "image/jpeg";
                data = data[(comma + 1)..];
            }
            else mimeType = req.MimeType ?? "image/jpeg";
            bytes = Convert.FromBase64String(data);
        }
        catch { return BadRequest(new { message = "Formato de imagen inválido." }); }

        var extension = mimeType switch { "image/jpeg" => ".jpg", "image/png" => ".png", "image/webp" => ".webp", _ => ".jpg" };
        var nombre = $"{Guid.NewGuid():N}{extension}";
        var webRoot = Request.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var carpeta = Path.Combine(webRoot ?? "", "uploads", "avances");
        Directory.CreateDirectory(carpeta);
        var rutaFisica = Path.Combine(carpeta, nombre);
        await System.IO.File.WriteAllBytesAsync(rutaFisica, bytes);

        // Buscar o crear el avance "galería" para este proyecto
        const string tituloGaleria = "__galeria__";
        var avanceGaleria = (await _uow.AvancesObra.FindAsync(a => a.ProyectoId == id && a.Titulo == tituloGaleria && a.ConstructorId == perfil.Id)).FirstOrDefault();
        if (avanceGaleria is null)
        {
            avanceGaleria = new AvanceObra { ProyectoId = id, ConstructorId = perfil.Id, Titulo = tituloGaleria, Descripcion = "", PorcentajeAvance = 0, Fecha = DateTime.UtcNow };
            await _uow.AvancesObra.AddAsync(avanceGaleria);
            await _uow.SaveChangesAsync();
        }

        var foto = new FotoAvance
        {
            AvanceObraId = avanceGaleria.Id,
            Url = $"/uploads/avances/{nombre}",
            NombreArchivo = req.NombreOriginal ?? nombre,
            Tipo = "foto",
            TamanioBytes = bytes.Length,
            FechaSubida = DateTime.UtcNow,
        };
        await _uow.FotosAvance.AddAsync(foto);
        await _uow.SaveChangesAsync();

        return Ok(new { foto.Id, foto.Url, nombreArchivo = foto.NombreArchivo, foto.Tipo, foto.TamanioBytes, foto.FechaSubida });
    }

    private static void AplicarBorrador(Proyecto proyecto, ProyectoBorradorRequest req,
        TipoProyecto? tipo, Propiedad? propiedad)
    {
        proyecto.Titulo = req.Titulo?.Trim() ?? "";
        proyecto.Descripcion = req.Descripcion?.Trim() ?? "";
        proyecto.TipoProyecto = tipo;
        if (req.CategoriaObraId.HasValue) proyecto.CategoriaObraId = req.CategoriaObraId;
        if (req.CategoriaObraId.HasValue) proyecto.CategoriaObraId = req.CategoriaObraId;
        proyecto.PropiedadId = propiedad?.Id;
        proyecto.Provincia = propiedad?.Provincia;
        proyecto.Canton = propiedad?.Canton;
        proyecto.Distrito = propiedad?.Distrito;
        proyecto.AreaM2 = req.AreaM2;
        proyecto.PresupuestoMax = req.PresupuestoMax;
        proyecto.FechaInicio = req.FechaInicio;
        proyecto.FechaFin = req.FechaFin;
    }

    private Task AuditarBorrador(Proyecto proyecto, string accion) => _auditoria.RegistrarAsync(
        proyecto.ClienteId, User.FindFirstValue("nombre") ?? "", accion, "Proyectos", proyecto.Id.ToString());

    private async Task<bool> CategoriaValida(int? categoriaId, string? tipo)
    {
        if (categoriaId.HasValue)
        {
            var categoria = await _uow.CategoriasObra.GetByIdAsync(categoriaId.Value);
            return categoria?.Activa == true && (categoria.TipoAnterior ?? "Otro") == tipo;
        }
        if (string.IsNullOrWhiteSpace(tipo)) return true;
        var catalogadas = await _uow.CategoriasObra.FindAsync(c => c.TipoAnterior == tipo);
        return !catalogadas.Any() || catalogadas.Any(c => c.Activa);
    }

    private async Task<Propiedad?> GetPropiedadDelCliente(int? propiedadId, int clienteId)
    {
        if (!propiedadId.HasValue) return null;
        var propiedad = await _uow.Propiedades.GetByIdAsync(propiedadId.Value);
        return propiedad?.ClienteId == clienteId ? propiedad : null;
    }

    private async Task ValidarDocumentos(int id, TipoProyecto? tipo, Dictionary<string, string> errores)
    {
        var requeridos = _requisitos.Requeridos(tipo);
        if (requeridos.Length == 0) return;
        var archivos = await _uow.Archivos.FindAsync(a => a.ProyectoId == id);
        var presentes = archivos.Where(a => !string.IsNullOrWhiteSpace(a.Url))
            .Select(CotizacionRequisitosOptions.CategoriaDe).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var requerido in requeridos.Where(r => !presentes.Contains(r)))
            errores[$"documentos.{requerido}"] = $"Adjuntá el documento obligatorio: {requerido}.";
    }

    private BadRequestObjectResult? ValidarInformacionGeneral(
        ProyectoRequest req,
        out TipoProyecto tipo)
    {
        tipo = default;
        var errores = new Dictionary<string, string>();

        if (string.IsNullOrWhiteSpace(req.Titulo))
            errores["titulo"] = "El nombre del proyecto es obligatorio.";

        if (string.IsNullOrWhiteSpace(req.TipoProyecto) ||
            !Enum.TryParse(req.TipoProyecto, ignoreCase: true, out tipo) ||
            !Enum.IsDefined(tipo))
            errores["tipoProyecto"] = "Seleccioná un tipo de trabajo válido.";

        if (string.IsNullOrWhiteSpace(req.Descripcion) || req.Descripcion.Trim().Length < 20)
            errores["descripcion"] = "La descripción debe tener al menos 20 caracteres.";
        else if (req.Descripcion.Trim().Length > 3000)
            errores["descripcion"] = "La descripción admite hasta 3000 caracteres.";

        if (!req.PropiedadId.HasValue)
            errores["propiedadId"] = "Seleccioná la propiedad donde se realizará el proyecto.";

        if (req.AreaM2.HasValue && req.AreaM2.Value <= 0)
            errores["areaM2"] = "El área debe ser mayor que cero.";

        if (req.PresupuestoMax.HasValue && req.PresupuestoMax.Value <= 0)
            errores["presupuestoMax"] = "El presupuesto debe ser mayor que cero.";

        return errores.Count == 0
            ? null
            : BadRequest(new { message = "Completá la información obligatoria.", errors = errores });
    }
}

public record ProyectoRequest(
    string    Titulo,
    string    Descripcion,
    string    TipoProyecto,
    string?   Canton,
    string?   Provincia,
    string?   Distrito,
    decimal?  PresupuestoMax,
    decimal?  AreaM2,
    DateTime? FechaInicio,
    DateTime? FechaFin,
    int?      PropiedadId,
    int? CategoriaObraId = null
);

public record CambiarEstadoRequest(string Estado);
public record SubirFotoRequest(string Base64, string? MimeType, string? NombreOriginal);

public record ProyectoBorradorRequest(
    string? Titulo = null, string? Descripcion = null, string? TipoProyecto = null,
    int? PropiedadId = null, decimal? AreaM2 = null, decimal? PresupuestoMax = null,
    DateTime? FechaInicio = null, DateTime? FechaFin = null, int? CategoriaObraId = null);
