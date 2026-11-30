using System.Text;
using ConstruApp.Core.Entities;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/auditoria")]
public sealed class AuditoriaController(AppDbContext db) : ControllerBase
{
    private const int LimiteExportacion = 50_000;

    [HttpGet("logs")]
    public async Task<IActionResult> Logs([FromQuery] AuditoriaFiltro filtro, CancellationToken ct)
    {
        var page = Math.Max(1, filtro.Page);
        var limit = Math.Clamp(filtro.Limit, 1, 100);
        var query = AplicarFiltros(db.AuditoriaLogs.AsNoTracking(), filtro);
        var total = await query.CountAsync(ct);
        var data = await query.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
            .Skip((page - 1) * limit).Take(limit)
            .Select(x => new
            {
                x.Id, x.UsuarioId, x.UsuarioNombre, x.Accion, x.Modulo,
                x.EntidadId, x.Detalle, x.IpAddress, x.Fecha
            }).ToListAsync(ct);

        return Ok(new { data, total, page, limit });
    }

    [HttpGet("modulos")]
    public async Task<IActionResult> Modulos(CancellationToken ct) => Ok(await db.AuditoriaLogs.AsNoTracking()
        .Select(x => x.Modulo).Distinct().OrderBy(x => x).ToListAsync(ct));

    [HttpGet("acciones")]
    public async Task<IActionResult> Acciones(CancellationToken ct) => Ok(await db.AuditoriaLogs.AsNoTracking()
        .Select(x => x.Accion).Distinct().OrderBy(x => x).ToListAsync(ct));

    [HttpGet("resumen")]
    public async Task<IActionResult> Resumen(CancellationToken ct)
    {
        var hoy = DateTime.UtcNow.Date;
        var query = db.AuditoriaLogs.AsNoTracking();
        var total = await query.CountAsync(ct);
        var registrosHoy = await query.CountAsync(x => x.Fecha >= hoy, ct);
        var porModulo = await query.GroupBy(x => x.Modulo)
            .Select(g => new { modulo = g.Key, cantidad = g.Count() })
            .OrderByDescending(x => x.cantidad).ToListAsync(ct);
        return Ok(new { total, hoy = registrosHoy, porModulo });
    }

    [HttpGet("usuario/{id:int}")]
    public Task<IActionResult> PorUsuario(int id, [FromQuery] AuditoriaFiltro filtro, CancellationToken ct) =>
        Logs(filtro with { UsuarioId = id }, ct);

    [HttpGet("exportar")]
    public async Task<IActionResult> Exportar([FromQuery] AuditoriaFiltro filtro, CancellationToken ct)
    {
        var registros = await AplicarFiltros(db.AuditoriaLogs.AsNoTracking(), filtro)
            .OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
            .Take(LimiteExportacion + 1).ToListAsync(ct);
        if (registros.Count > LimiteExportacion)
            return BadRequest(new { message = $"La exportación supera {LimiteExportacion:N0} registros. Aplique más filtros." });

        var csv = new StringBuilder("FechaUtc,UsuarioId,Usuario,Accion,Modulo,EntidadId,Detalle,IpAddress\r\n");
        foreach (var x in registros)
        {
            csv.Append(Celda(x.Fecha.ToString("O"))).Append(',')
                .Append(Celda(x.UsuarioId?.ToString())).Append(',')
                .Append(Celda(x.UsuarioNombre)).Append(',')
                .Append(Celda(x.Accion)).Append(',')
                .Append(Celda(x.Modulo)).Append(',')
                .Append(Celda(x.EntidadId)).Append(',')
                .Append(Celda(x.Detalle)).Append(',')
                .Append(Celda(x.IpAddress)).Append("\r\n");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"auditoria-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
    }

    private static IQueryable<AuditoriaLog> AplicarFiltros(IQueryable<AuditoriaLog> query, AuditoriaFiltro filtro)
    {
        if (!string.IsNullOrWhiteSpace(filtro.Modulo))
            query = query.Where(x => x.Modulo == filtro.Modulo.Trim());
        if (!string.IsNullOrWhiteSpace(filtro.Accion))
            query = query.Where(x => x.Accion == filtro.Accion.Trim());
        if (filtro.UsuarioId.HasValue)
            query = query.Where(x => x.UsuarioId == filtro.UsuarioId.Value);
        if (filtro.Desde.HasValue)
            query = query.Where(x => x.Fecha >= filtro.Desde.Value.ToUniversalTime());
        if (filtro.Hasta.HasValue)
            query = query.Where(x => x.Fecha <= filtro.Hasta.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(filtro.Buscar))
        {
            var buscar = filtro.Buscar.Trim();
            query = query.Where(x => x.UsuarioNombre.Contains(buscar) || x.Accion.Contains(buscar) ||
                (x.Detalle != null && x.Detalle.Contains(buscar)) ||
                (x.EntidadId != null && x.EntidadId.Contains(buscar)));
        }
        return query;
    }

    private static string Celda(string? valor)
    {
        var seguro = valor ?? string.Empty;
        if (seguro.Length > 0 && seguro[0] is '=' or '+' or '-' or '@') seguro = "'" + seguro;
        return '"' + seguro.Replace("\"", "\"\"") + '"';
    }
}

public sealed record AuditoriaFiltro(
    string? Modulo = null,
    string? Accion = null,
    string? Buscar = null,
    DateTime? Desde = null,
    DateTime? Hasta = null,
    int Page = 1,
    int Limit = 50,
    int? UsuarioId = null);
