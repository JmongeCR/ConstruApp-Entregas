using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Authorize]
[Route("api/mensajes")]
public sealed class MensajesController(AppDbContext db, IAuditoriaService auditoria) : ControllerBase
{
    private const int MaxContenido = 4000;
    private const int MaxAdjuntoBytes = 5 * 1024 * 1024;
    private static readonly string[] Canales = ["General", "Cliente", "Tecnico", "Equipo"];

    [HttpGet("conversaciones")]
    public async Task<IActionResult> Conversaciones([FromQuery] bool archivadas = false,
        [FromQuery] int? proyectoId = null, CancellationToken ct = default)
    {
        var visibles = ProyectosVisibles();
        if (proyectoId.HasValue) visibles = visibles.Where(p => p.Id == proyectoId.Value);
        var proyectos = await visibles.OrderBy(p => p.Titulo).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.Titulo, p.Estado }).ToListAsync(ct);
        var ids = proyectos.Select(p => p.Id).ToArray();
        var mensajes = await db.Mensajes.AsNoTracking()
            .Where(m => ids.Contains(m.ProyectoId))
            .OrderByDescending(m => m.FechaEnvio).ThenByDescending(m => m.Id)
            .Select(m => new { m.ProyectoId, m.Canal, m.Contenido, m.FechaEnvio, m.Leido, m.DestinatarioId })
            .ToListAsync(ct);
        var canales = CanalesPermitidos();
        var uid = UsuarioId();
        var estados = await db.EstadosConversacionUsuario.AsNoTracking()
            .Where(x => x.UsuarioId == uid && ids.Contains(x.ProyectoId))
            .ToDictionaryAsync(x => x.ProyectoId, ct);

        var resultado = proyectos.Select(p =>
        {
            estados.TryGetValue(p.Id, out var estadoUsuario);
            var delProyecto = mensajes.Where(m => m.ProyectoId == p.Id).ToList();
            var items = canales.Select(c =>
            {
                var ultimo = delProyecto.FirstOrDefault(m => m.Canal == c);
                var noLeidos = delProyecto.Count(m => m.Canal == c && !m.Leido && m.DestinatarioId == uid);
                return new
                {
                    canal = c,
                    ultimoMensaje = ultimo?.Contenido,
                    ultimaFecha = ultimo?.FechaEnvio,
                    noLeidos
                };
            }).ToList();
            return new
            {
                proyectoId = p.Id,
                p.Titulo,
                estadoProyecto = p.Estado.ToString(),
                archivada = estadoUsuario?.Archivada ?? false,
                prioritaria = estadoUsuario?.Prioritaria ?? false,
                totalNoLeidos = items.Sum(x => x.noLeidos),
                ultimaFecha = delProyecto.FirstOrDefault()?.FechaEnvio,
                canales = items
            };
        }).Where(x => x.archivada == archivadas)
          .OrderByDescending(x => x.prioritaria)
          .ThenByDescending(x => x.ultimaFecha)
          .ThenBy(x => x.Titulo).ToList();

        return Ok(resultado);
    }

    [HttpGet("proyecto/{proyectoId:int}/canal/{canal}")]
    public async Task<IActionResult> GetCanal(int proyectoId, string canal, CancellationToken ct)
    {
        var validacion = ValidarCanal(canal);
        if (validacion is not null) return validacion;
        if (!await PuedeParticipar(proyectoId, ct)) return Forbid();

        var uid = UsuarioId();
        var recibidos = await db.Mensajes
            .Where(m => m.ProyectoId == proyectoId && m.Canal == canal &&
                m.DestinatarioId == uid && !m.Leido)
            .ToListAsync(ct);
        foreach (var mensaje in recibidos) mensaje.Leido = true;
        if (recibidos.Count > 0) await db.SaveChangesAsync(ct);

        var mensajes = await db.Mensajes.AsNoTracking()
            .Where(m => m.ProyectoId == proyectoId && m.Canal == canal)
            .OrderBy(m => m.FechaEnvio).ThenBy(m => m.Id)
            .Select(m => new
            {
                m.Id, m.ProyectoId, m.PropuestaId, m.RemitenteId, m.DestinatarioId,
                m.Contenido, m.AdjuntoUrl, m.AdjuntoNombre, m.Canal, m.Leido, m.FechaEnvio,
                remitenteNombre = m.Remitente.Nombre
            }).ToListAsync(ct);
        return Ok(mensajes);
    }

    [HttpPost("proyecto/{proyectoId:int}/canal/{canal}")]
    public Task<IActionResult> SendCanal(int proyectoId, string canal, [FromBody] EnviarMensajeRequest request,
        CancellationToken ct) => Enviar(proyectoId, canal, request, ct);

    [HttpPut("proyecto/{proyectoId:int}/canal/{canal}/leidos")]
    public async Task<IActionResult> MarcarLeidos(int proyectoId, string canal, CancellationToken ct)
    {
        var validacion = ValidarCanal(canal);
        if (validacion is not null) return validacion;
        if (!await PuedeParticipar(proyectoId, ct)) return Forbid();
        var uid = UsuarioId();
        var mensajes = await db.Mensajes.Where(m => m.ProyectoId == proyectoId && m.Canal == canal &&
            m.DestinatarioId == uid && !m.Leido).ToListAsync(ct);
        foreach (var mensaje in mensajes) mensaje.Leido = true;
        if (mensajes.Count > 0) await db.SaveChangesAsync(ct);
        return Ok(new { actualizados = mensajes.Count });
    }

    [HttpGet("no-leidos")]
    public async Task<IActionResult> NoLeidos(CancellationToken ct)
    {
        var uid = UsuarioId();
        var total = await db.Mensajes.CountAsync(m => m.DestinatarioId == uid && !m.Leido, ct);
        return Ok(new { total });
    }

    [HttpPut("conversaciones/{proyectoId:int}/estado")]
    public async Task<IActionResult> EstadoConversacion(int proyectoId,
        [FromBody] EstadoConversacionRequest request, CancellationToken ct)
    {
        if (!await PuedeParticipar(proyectoId, ct)) return Forbid();
        var proyecto = await db.Proyectos.AsNoTracking().SingleAsync(p => p.Id == proyectoId, ct);
        if (request.Archivada == true && proyecto.Estado != EstadoProyecto.Completado)
            return Conflict(new { message = "Solo se puede archivar la conversación de un proyecto cerrado." });

        var uid = UsuarioId();
        var estado = await db.EstadosConversacionUsuario
            .SingleOrDefaultAsync(x => x.UsuarioId == uid && x.ProyectoId == proyectoId, ct);
        if (estado is null)
        {
            estado = new EstadoConversacionUsuario { UsuarioId = uid, ProyectoId = proyectoId };
            db.EstadosConversacionUsuario.Add(estado);
        }
        if (request.Archivada.HasValue) estado.Archivada = request.Archivada.Value;
        if (request.Prioritaria.HasValue) estado.Prioritaria = request.Prioritaria.Value;
        estado.FechaActualizacion = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(uid, User.FindFirstValue("nombre") ?? "", "ActualizarBandejaMensajes",
            "Mensajes", proyectoId.ToString(), $"Archivada={estado.Archivada}; Prioritaria={estado.Prioritaria}");
        return Ok(new { estado.Archivada, estado.Prioritaria, estado.FechaActualizacion });
    }

    // Alias conservado para la bandeja incorporada en main.
    [HttpGet("preferencias")]
    public async Task<IActionResult> Preferencias(CancellationToken ct)
    {
        var uid = UsuarioId();
        return Ok(await db.EstadosConversacionUsuario.AsNoTracking()
            .Where(x => x.UsuarioId == uid)
            .Select(x => new { x.ProyectoId, x.Archivada, x.Prioritaria })
            .ToListAsync(ct));
    }

    [HttpPut("preferencias/{proyectoId:int}")]
    public Task<IActionResult> GuardarPreferencias(int proyectoId,
        [FromBody] EstadoConversacionRequest request, CancellationToken ct) =>
        EstadoConversacion(proyectoId, request, ct);

    // Contrato utilizado por la pestaña de chat dentro del detalle de obra.
    [HttpGet("proyecto/{proyectoId:int}/chat")]
    public Task<IActionResult> GetChatProyecto(int proyectoId, CancellationToken ct) =>
        GetCanal(proyectoId, "General", ct);

    [HttpPost("proyecto/{proyectoId:int}/chat")]
    public Task<IActionResult> SendChatProyecto(int proyectoId, [FromBody] EnviarMensajeRequest request,
        CancellationToken ct) => Enviar(proyectoId, "General", request, ct);

    [HttpGet("propuesta/{propuestaId:int}")]
    public async Task<IActionResult> GetByPropuesta(int propuestaId, CancellationToken ct)
    {
        var proyectoId = await db.Propuestas.AsNoTracking()
            .Where(x => x.Id == propuestaId).Select(x => (int?)x.ProyectoId).SingleOrDefaultAsync(ct);
        if (!proyectoId.HasValue) return NotFound();
        if (!await PuedeParticipar(proyectoId.Value, ct)) return Forbid();
        return Ok(await db.Mensajes.AsNoTracking()
            .Where(x => x.PropuestaId == propuestaId)
            .OrderBy(x => x.FechaEnvio).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id, x.ProyectoId, x.PropuestaId, x.RemitenteId, x.DestinatarioId,
                x.Contenido, x.AdjuntoUrl, x.AdjuntoNombre, x.Canal, x.Leido, x.FechaEnvio,
                remitenteNombre = x.Remitente.Nombre
            }).ToListAsync(ct));
    }

    [HttpPost]
    public Task<IActionResult> Send([FromBody] EnviarMensajeRequest request, CancellationToken ct)
    {
        if (request.ProyectoId is null or <= 0)
            return Task.FromResult<IActionResult>(BadRequest(new { message = "ProyectoId es obligatorio." }));
        return Enviar(request.ProyectoId.Value, request.Canal ?? "General", request, ct);
    }

    private async Task<IActionResult> Enviar(int proyectoId, string canal, EnviarMensajeRequest request,
        CancellationToken ct)
    {
        var validacion = ValidarCanal(canal);
        if (validacion is not null) return validacion;
        if (User.IsInRole("Admin"))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "La administración puede supervisar el chat, pero no sustituir a las partes del proyecto." });

        var contenido = request.Contenido?.Trim();
        if (string.IsNullOrWhiteSpace(contenido))
            return BadRequest(new { message = "El mensaje no puede estar vacío." });
        if (contenido.Length > MaxContenido)
            return BadRequest(new { message = $"El mensaje no puede superar {MaxContenido:N0} caracteres." });
        var errorAdjunto = ValidarAdjunto(request.AdjuntoUrl, request.AdjuntoNombre);
        if (errorAdjunto is not null) return BadRequest(new { message = errorAdjunto });

        var contraparte = await Contraparte(proyectoId, ct);
        if (contraparte is null) return Forbid();

        var mensaje = new Mensaje
        {
            ProyectoId = proyectoId,
            PropuestaId = contraparte.Value.PropuestaId,
            RemitenteId = UsuarioId(),
            DestinatarioId = contraparte.Value.UsuarioId,
            Contenido = contenido,
            AdjuntoUrl = request.AdjuntoUrl,
            AdjuntoNombre = request.AdjuntoNombre?.Trim(),
            Canal = canal,
            Leido = false,
            FechaEnvio = DateTime.UtcNow
        };
        db.Mensajes.Add(mensaje);
        db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = contraparte.Value.UsuarioId,
            ProyectoId = proyectoId,
            Tipo = "nuevo_mensaje",
            Titulo = "Nuevo mensaje",
            Mensaje = contenido.Length <= 160 ? contenido : contenido[..160] + "…",
            UrlDestino = $"/obra/{proyectoId}",
            FechaCreacion = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioId(), User.FindFirstValue("nombre") ?? "",
            "EnviarMensaje", "Mensajes", mensaje.Id.ToString(), $"Proyecto {proyectoId}, canal {canal}");

        return Created($"/api/mensajes/proyecto/{proyectoId}/canal/{canal}", new
        {
            mensaje.Id, mensaje.ProyectoId, mensaje.PropuestaId, mensaje.RemitenteId, mensaje.DestinatarioId,
            mensaje.Contenido, mensaje.AdjuntoUrl, mensaje.AdjuntoNombre, mensaje.Canal, mensaje.Leido, mensaje.FechaEnvio
        });
    }

    private IQueryable<Proyecto> ProyectosVisibles()
    {
        var uid = UsuarioId();
        var estados = new[] { EstadoPropuesta.Aceptada, EstadoPropuesta.Finalizada };
        if (User.IsInRole("Admin"))
            return db.Proyectos.AsNoTracking().Where(p => p.Propuestas.Any(x => estados.Contains(x.Estado)));
        if (User.IsInRole("Cliente"))
            return db.Proyectos.AsNoTracking().Where(p => p.ClienteId == uid && p.Propuestas.Any(x => estados.Contains(x.Estado)));
        if (User.IsInRole("Constructor"))
            return db.Proyectos.AsNoTracking().Where(p => p.Propuestas.Any(x => estados.Contains(x.Estado) &&
                x.Constructor.UsuarioId == uid));
        return db.Proyectos.AsNoTracking().Where(_ => false);
    }

    private async Task<bool> PuedeParticipar(int proyectoId, CancellationToken ct) =>
        await ProyectosVisibles().AnyAsync(p => p.Id == proyectoId, ct);

    private async Task<(int UsuarioId, int PropuestaId)?> Contraparte(int proyectoId, CancellationToken ct)
    {
        var uid = UsuarioId();
        var propuesta = await db.Propuestas.AsNoTracking()
            .Where(p => p.ProyectoId == proyectoId &&
                (p.Estado == EstadoPropuesta.Aceptada || p.Estado == EstadoPropuesta.Finalizada))
            .Select(p => new { p.Id, ClienteId = p.Proyecto.ClienteId, ConstructorId = p.Constructor.UsuarioId })
            .FirstOrDefaultAsync(ct);
        if (propuesta is null) return null;
        if (User.IsInRole("Cliente") && propuesta.ClienteId == uid)
            return (propuesta.ConstructorId, propuesta.Id);
        if (User.IsInRole("Constructor") && propuesta.ConstructorId == uid)
            return (propuesta.ClienteId, propuesta.Id);
        return null;
    }

    private IActionResult? ValidarCanal(string canal)
    {
        if (!Canales.Contains(canal, StringComparer.Ordinal))
            return BadRequest(new { message = "El canal indicado no existe." });
        if ((canal is "Tecnico" or "Equipo") && !User.IsInRole("Constructor") && !User.IsInRole("Admin"))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "Este canal es interno del equipo constructor." });
        return null;
    }

    private string[] CanalesPermitidos() => User.IsInRole("Constructor") || User.IsInRole("Admin")
        ? Canales : ["General", "Cliente"];

    private static string? ValidarAdjunto(string? valor, string? nombre)
    {
        if (valor is null && nombre is null) return null;
        if (string.IsNullOrWhiteSpace(valor) || string.IsNullOrWhiteSpace(nombre))
            return "El archivo adjunto requiere contenido y nombre.";
        if (nombre.Trim().Length > 200) return "El nombre del archivo no puede superar 200 caracteres.";
        const string prefijo = "data:application/pdf;base64,";
        if (!valor.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
            return "Solo se permiten documentos PDF.";
        try
        {
            var bytes = Convert.FromBase64String(valor[prefijo.Length..]);
            if (bytes.Length == 0 || bytes.Length > MaxAdjuntoBytes)
                return "El PDF debe pesar entre 1 byte y 5 MB.";
            if (bytes.Length < 5 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-")
                return "El archivo adjunto no es un PDF válido.";
        }
        catch (FormatException) { return "El archivo adjunto no contiene Base64 válido."; }
        return null;
    }

    private int UsuarioId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

public sealed record EnviarMensajeRequest(string? Contenido, string? AdjuntoUrl = null,
    string? AdjuntoNombre = null, int? ProyectoId = null, string? Canal = null);
public sealed record EstadoConversacionRequest(bool? Archivada = null, bool? Prioritaria = null);
