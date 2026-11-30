using System.Text;
using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

public sealed class Sprint4ExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext c)
    {
        if (c.Exception is ReglaNegocioException r)
            c.Result = new ObjectResult(new { message = r.Message }) { StatusCode = r.Status };
        else if (c.Exception is DbUpdateConcurrencyException)
            c.Result = new ConflictObjectResult(new { message = "Los datos cambiaron. Actualizá y revisá antes de reintentar." });
        else if (c.Exception is DbUpdateException)
            c.Result = new ConflictObjectResult(new { message = "No se pudo guardar: los datos ya existen o cambiaron. Actualizá y revisá." });
        else return;
        c.ExceptionHandled = true;
    }
}

[ApiController, Authorize, Route("api/sprint4"), ServiceFilter(typeof(Sprint4ExceptionFilter))]
public sealed class Sprint4Controller(Sprint4Service s) : ControllerBase
{
    [HttpGet("proyectos")] public Task<object> Proyectos() => s.MisProyectos(User);
    [HttpGet("preferencias")] public Task<object> Preferencias() => s.Preferencias(User);
    [HttpPut("preferencias")] public Task<object> Preferencias(PreferenciasRequest r) => s.GuardarPreferencias(User, r);
    [HttpPost("proyectos/{id:int}/entregar"), Authorize(Roles = "Constructor")]
    public Task<object> Entregar(int id, VersionRequest r) => s.Entregar(User, id, r);
    [HttpPost("proyectos/{id:int}/rechazar"), Authorize(Roles = "Cliente")]
    public Task<object> Rechazar(int id, RevisionRequest r) => s.Rechazar(User, id, r);
    [HttpPost("proyectos/{id:int}/aprobar"), Authorize(Roles = "Cliente")]
    public Task<object> Aprobar(int id, RevisionRequest r) => s.Aprobar(User, id, r);
    [HttpGet("proyectos/{id:int}/historial")] public Task<object> Historial(int id) => s.HistorialEntrega(User, id);
    [HttpPost("proyectos/{id:int}/carta")] public async Task<object> Carta(int id)
    { var c = await s.GenerarCarta(User, id); return new { c.Id, c.ProyectoId, c.FechaEmision, c.FechaAceptacion }; }
    [HttpGet("proyectos/{id:int}/carta")] public async Task<IActionResult> DescargarCarta(int id)
    {
        var c = await s.LeerCarta(User, id);
        return File(PdfAceptacion.Crear(c.DocumentoTexto ?? ""), "application/pdf", $"Carta-aceptacion-{id}.pdf");
    }
    [HttpGet("categorias"), AllowAnonymous] public Task<object> Categorias() => s.Categorias();
    [HttpGet("admin/categorias"), Authorize(Roles = "Admin")] public Task<object> TodasCategorias() => s.Categorias(true);
    [HttpPost("admin/categorias"), Authorize(Roles = "Admin")] public Task<object> Categoria(CategoriaRequest r) => s.GuardarCategoria(User, null, r);
    [HttpPut("admin/categorias/{id:int}"), Authorize(Roles = "Admin")] public Task<object> Categoria(int id, CategoriaRequest r) => s.GuardarCategoria(User, id, r);
    [HttpPut("proyectos/{id:int}/categoria")] public Task<object> Clasificar(int id, ClasificacionRequest r) => s.ClasificarProyecto(User, id, r);
    [HttpGet("especialidades"), Authorize(Roles = "Constructor")] public Task<object> Especialidades() => s.Especialidades(User);
    [HttpPut("especialidades"), Authorize(Roles = "Constructor")] public Task<object> Especialidades(int[] categorias) => s.GuardarEspecialidades(User, categorias);
    [HttpGet("contenido"), AllowAnonymous] public Task<object> Contenidos() => s.Contenidos(false);
    [HttpGet("contenido/{slug}"), AllowAnonymous] public Task<object> Contenido(string slug) => s.Contenido(slug);
    [HttpGet("admin/contenido"), Authorize(Roles = "Admin")] public Task<object> ContenidosAdmin() => s.Contenidos(true);
    [HttpPost("admin/contenido"), Authorize(Roles = "Admin")] public Task<object> CrearContenido(ContenidoRequest r) => s.GuardarContenido(User, null, r);
    [HttpPut("admin/contenido/{id:int}"), Authorize(Roles = "Admin")] public Task<object> Contenido(int id, ContenidoRequest r) => s.GuardarContenido(User, id, r);
    [HttpGet("reclamos")] public Task<object> Reclamos() => s.Reclamos(User);
    [HttpPost("reclamos")] public Task<object> Reclamo(ReclamoRequest r) => s.CrearReclamo(User, r);
    [HttpPost("admin/reclamos/{id:int}/resolver"), Authorize(Roles = "Admin")] public Task<object> Resolver(int id, ResolucionRequest r) => s.ResolverReclamo(User, id, r);
    [HttpGet("portafolios")] public Task<object> Portafolios() => s.Portafolios(User);
    [HttpGet("portafolios/{id:int}/publico"), AllowAnonymous] public Task<object> PortafolioPublico(int id) => s.PortafolioPublico(id);
    [HttpPost("portafolios"), Authorize(Roles = "Constructor")] public Task<object> Portafolio(PortafolioRequest r) => s.EnviarPortafolio(User, null, r);
    [HttpPut("portafolios/{id:int}"), Authorize(Roles = "Constructor")] public Task<object> Portafolio(int id, PortafolioRequest r) => s.EnviarPortafolio(User, id, r);
    [HttpPost("admin/portafolios/{id:int}/revisar"), Authorize(Roles = "Admin")] public Task<object> Revision(int id, DecisionPortafolioRequest r) => s.RevisarPortafolio(User, id, r);
    [HttpGet("admin/parametros"), Authorize(Roles = "Admin")] public Task<object> Parametros() => s.Parametros();
    [HttpPut("admin/parametros/{key}"), Authorize(Roles = "Admin")] public Task<object> Parametro(string key, ParametroRequest r) => s.GuardarParametro(User, key, r);
    [HttpPost("admin/parametros/restaurar"), Authorize(Roles = "Admin")] public Task<object> Restaurar() => s.RestaurarParametros(User);
    [HttpGet("custodias")] public Task<object> Custodias() => s.Custodias(User);
    [HttpGet("custodias/disponibilidad")]
    public object Disponibilidad([FromServices] IProveedorCustodia proveedor) => new { proveedor.Disponible, proveedor.Motivo };
    [HttpPost("custodias")]
    public Task<object> Custodia(CustodiaRequest r, [FromServices] IProveedorCustodia proveedor, CancellationToken ct) => s.ConfirmarCustodia(User, r, proveedor, ct);
    [HttpPost("custodias/{id:int}/liberar")]
    public Task<object> Liberar(int id, VersionRequest r, [FromServices] IProveedorCustodia proveedor, CancellationToken ct) => s.LiberarCustodia(User, id, r, proveedor, ct);
    [HttpGet("metodos-pago")] public async Task<object> Metodos()
    {
        var activos = new List<string>();
        foreach (var metodo in Enum.GetNames<ConstruApp.Core.Enums.MetodoPago>())
            if (await s.MetodoHabilitado(metodo)) activos.Add(metodo);
        return activos;
    }
}

[ApiController, Authorize, Route("api/calificaciones"), ServiceFilter(typeof(Sprint4ExceptionFilter))]
public sealed class CalificacionesController(Sprint4Service s, AppDbContext db) : ControllerBase
{
    [HttpGet] public Task<object> Listar() => s.Calificaciones(User);
    [HttpGet("usuario/{id:int}")] public Task<object> Usuario(int id) => s.Calificaciones(User, id);
    [HttpGet("proyecto/{id:int}")] public Task<object> Proyecto(int id) => s.Calificaciones(User, proyectoId:id);
    [HttpGet("constructor/{id:int}/publicas"), AllowAnonymous] public Task<object> Publicas(int id) => s.ResenasPublicas(id);
    [HttpPost] public Task<object> Crear(CalificacionRequest r) => s.Calificar(User, r);
    [HttpPut("{id:int}")] public Task<object> Editar(int id, EditarCalificacionRequest r) => s.EditarCalificacion(User, id, r);
    [HttpPost("{id:int}/respuesta")] public Task<object> Responder(int id, RespuestaResenaRequest r) => s.ResponderResena(User, id, r);

    [HttpGet("mi-panel"), Authorize(Roles = "Constructor")]
    public async Task<IActionResult> MiPanel(CancellationToken ct)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var calificaciones = await db.Calificaciones.AsNoTracking()
            .Where(c => c.EvaluadoId == uid && !c.EsEvaluacionCliente)
            .OrderByDescending(c => c.Fecha).ToListAsync(ct);
        if (calificaciones.Count == 0)
            return Ok(new { sinDatos = true, totalEvaluaciones = 0 });

        var idsProyecto = calificaciones.Select(c => c.ProyectoId).Distinct().ToArray();
        var proyectos = await db.Proyectos.AsNoTracking().Where(p => idsProyecto.Contains(p.Id))
            .Select(p => new { p.Id, p.Titulo, p.Estado }).ToDictionaryAsync(p => p.Id, ct);
        var idsEvaluador = calificaciones.Select(c => c.EvaluadorId).Distinct().ToArray();
        var evaluadores = await db.Users.AsNoTracking().Where(u => idsEvaluador.Contains(u.Id))
            .Select(u => new { u.Id, u.Nombre }).ToDictionaryAsync(u => u.Id, u => u.Nombre, ct);
        var distribucion = Enumerable.Range(1, 5)
            .Select(n => new { puntuacion = n, cantidad = calificaciones.Count(c => c.Puntuacion == n) });
        var tendenciaMensual = calificaciones.GroupBy(c => new { c.Fecha.Year, c.Fecha.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new { mes = $"{g.Key.Year}-{g.Key.Month:D2}", promedio = Math.Round(g.Average(c => c.Puntuacion), 2), cantidad = g.Count() });
        var resenas = calificaciones.Take(20).Select(c => new
        {
            c.Id, c.ProyectoId,
            tituloProyecto = proyectos.GetValueOrDefault(c.ProyectoId)?.Titulo ?? $"Proyecto #{c.ProyectoId}",
            nombreEvaluador = evaluadores.GetValueOrDefault(c.EvaluadorId, "Cliente"),
            c.Puntuacion, c.Comentario, c.Fecha
        });
        return Ok(new
        {
            sinDatos = false,
            promedio = Math.Round(calificaciones.Average(c => c.Puntuacion), 2),
            totalEvaluaciones = calificaciones.Count,
            proyectosCalificados = idsProyecto.Length,
            proyectosCompletados = proyectos.Values.Count(p => p.Estado == EstadoProyecto.Completado),
            distribucion,
            tendenciaMensual,
            resenas
        });
    }
}
