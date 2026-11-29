using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/auditoria")]
[Authorize(Roles = "Admin")]
public sealed class AuditoriaController : ControllerBase
{
    private readonly IUnitOfWork _uow;

    public AuditoriaController(IUnitOfWork uow) => _uow = uow;

    // GET /api/auditoria/logs?page=1&limit=50&modulo=&accion=&buscar=
    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int    page   = 1,
        [FromQuery] int    limit  = 50,
        [FromQuery] string? modulo = null,
        [FromQuery] string? accion = null,
        [FromQuery] string? buscar = null)
    {
        var todos = await _uow.AuditoriaLogs.FindAsync(_ => true);

        if (!string.IsNullOrWhiteSpace(modulo))
            todos = todos.Where(l => l.Modulo.Equals(modulo, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(accion))
            todos = todos.Where(l => l.Accion.Contains(accion, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(buscar))
            todos = todos.Where(l =>
                l.UsuarioNombre.Contains(buscar, StringComparison.OrdinalIgnoreCase) ||
                (l.Detalle != null && l.Detalle.Contains(buscar, StringComparison.OrdinalIgnoreCase))).ToList();

        var ordered = todos.OrderByDescending(l => l.Fecha).ToList();
        var total   = ordered.Count;
        var data    = ordered.Skip((page - 1) * limit).Take(limit).Select(l => new
        {
            l.Id, l.UsuarioNombre, l.Accion, l.Modulo,
            l.EntidadId, l.Detalle, l.IpAddress,
            fecha = l.Fecha
        });

        return Ok(new { total, data });
    }

    // GET /api/auditoria/modulos
    [HttpGet("modulos")]
    public async Task<IActionResult> GetModulos()
    {
        var logs    = await _uow.AuditoriaLogs.FindAsync(_ => true);
        var modulos = logs.Select(l => l.Modulo).Distinct().OrderBy(m => m).ToList();
        return Ok(modulos);
    }

    // GET /api/auditoria/acciones
    [HttpGet("acciones")]
    public async Task<IActionResult> GetAcciones()
    {
        var logs     = await _uow.AuditoriaLogs.FindAsync(_ => true);
        var acciones = logs.Select(l => l.Accion).Distinct().OrderBy(a => a).ToList();
        return Ok(acciones);
    }

    // GET /api/auditoria/resumen
    [HttpGet("resumen")]
    public async Task<IActionResult> GetResumen()
    {
        var logs  = (await _uow.AuditoriaLogs.FindAsync(_ => true)).ToList();
        int total = logs.Count;
        int hoy   = logs.Count(l => l.Fecha.Date == DateTime.UtcNow.Date);
        var porModulo = logs.GroupBy(l => l.Modulo)
            .Select(g => new { modulo = g.Key, cantidad = g.Count() })
            .OrderByDescending(x => x.cantidad).ToList();
        return Ok(new { total, hoy, porModulo });
    }

    // GET /api/auditoria/usuario/{id}
    [HttpGet("usuario/{id:int}")]
    public async Task<IActionResult> GetPorUsuario(int id,
        [FromQuery] int page = 1, [FromQuery] int limit = 50)
    {
        var logs    = await _uow.AuditoriaLogs.FindAsync(l => l.UsuarioId == id);
        var ordered = logs.OrderByDescending(l => l.Fecha).ToList();
        var total   = ordered.Count;
        var data    = ordered.Skip((page - 1) * limit).Take(limit).Select(l => new
        {
            l.Id, l.Accion, l.Modulo, l.EntidadId, l.Detalle, l.IpAddress, fecha = l.Fecha
        });
        return Ok(new { total, data });
    }
}
