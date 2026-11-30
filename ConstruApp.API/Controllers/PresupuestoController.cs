using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/presupuesto")]
[Authorize]
public sealed class PresupuestoController : ControllerBase
{
    private readonly IUnitOfWork _uow;

    public PresupuestoController(IUnitOfWork uow) => _uow = uow;

    // ── Resumen ───────────────────────────────────────────────────────────────
    [HttpGet("proyecto/{pid:int}/resumen")]
    public async Task<IActionResult> GetResumen(int pid)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var partidas = await _uow.PresupuestoPartidas.FindAsync(p => p.ProyectoId == pid);
        var gastos   = await _uow.GastosObra.FindAsync(g => g.ProyectoId == pid);
        var totalEstimado  = partidas.Sum(p => p.PresupuestoEstimado);
        var totalGastado   = gastos.Sum(g => g.Monto);
        var porCategoria   = gastos
            .GroupBy(g => g.Categoria)
            .Select(g => new { categoria = g.Key, monto = g.Sum(x => x.Monto) })
            .OrderByDescending(x => x.monto);
        return Ok(new
        {
            totalEstimado,
            totalGastado,
            diferencia = totalEstimado - totalGastado,
            porcentajeEjecutado = totalEstimado == 0 ? 0 : Math.Round(totalGastado / totalEstimado * 100, 1),
            porCategoria
        });
    }

    // ── Partidas ──────────────────────────────────────────────────────────────
    [HttpGet("proyecto/{pid:int}/partidas")]
    public async Task<IActionResult> GetPartidas(int pid)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var partidas = (await _uow.PresupuestoPartidas.FindAsync(p => p.ProyectoId == pid))
            .OrderBy(p => p.Categoria).ThenBy(p => p.Nombre);
        var gastos = (await _uow.GastosObra.FindAsync(g => g.ProyectoId == pid))
            .ToLookup(g => g.PartidaId);
        return Ok(partidas.Select(p => MapPartida(p, gastos[p.Id])));
    }

    [HttpPost("partidas")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> CreatePartida([FromBody] PartidaRequest req)
    {
        if (!await PuedeEditarProyecto(req.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la partida es obligatorio." });
        if (req.PresupuestoEstimado < 0)
            return BadRequest(new { message = "El presupuesto estimado no puede ser negativo." });

        var partida = new PresupuestoPartida
        {
            ProyectoId           = req.ProyectoId,
            Nombre               = req.Nombre.Trim(),
            Categoria            = req.Categoria?.Trim() ?? "Otros",
            PresupuestoEstimado  = req.PresupuestoEstimado,
            Descripcion          = req.Descripcion?.Trim()
        };
        await _uow.PresupuestoPartidas.AddAsync(partida);
        await _uow.SaveChangesAsync();
        return Created($"/api/presupuesto/proyecto/{partida.ProyectoId}/partidas", MapPartida(partida, []));
    }

    [HttpPut("partidas/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> UpdatePartida(int id, [FromBody] PartidaRequest req)
    {
        var partida = await _uow.PresupuestoPartidas.GetByIdAsync(id);
        if (partida is null) return NotFound();
        if (!await PuedeEditarProyecto(partida.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la partida es obligatorio." });
        if (req.PresupuestoEstimado < 0)
            return BadRequest(new { message = "El presupuesto estimado no puede ser negativo." });

        partida.Nombre              = req.Nombre.Trim();
        partida.Categoria           = req.Categoria?.Trim() ?? partida.Categoria;
        partida.PresupuestoEstimado = req.PresupuestoEstimado;
        partida.Descripcion         = req.Descripcion?.Trim();
        await _uow.PresupuestoPartidas.UpdateAsync(partida);
        await _uow.SaveChangesAsync();
        return Ok(MapPartida(partida, []));
    }

    [HttpDelete("partidas/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> DeletePartida(int id)
    {
        var partida = await _uow.PresupuestoPartidas.GetByIdAsync(id);
        if (partida is null) return NotFound();
        if (!await PuedeEditarProyecto(partida.ProyectoId)) return Forbid();
        await _uow.PresupuestoPartidas.DeleteAsync(partida);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Gastos ────────────────────────────────────────────────────────────────
    [HttpGet("proyecto/{pid:int}/gastos")]
    public async Task<IActionResult> GetGastos(int pid, [FromQuery] string? categoria, [FromQuery] int? partidaId)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var todos = await _uow.GastosObra.FindAsync(g => g.ProyectoId == pid);
        if (!string.IsNullOrWhiteSpace(categoria))
            todos = todos.Where(g => g.Categoria == categoria).ToList();
        if (partidaId.HasValue)
            todos = todos.Where(g => g.PartidaId == partidaId).ToList();
        return Ok(todos.OrderByDescending(g => g.Fecha).ThenByDescending(g => g.Id).Select(MapGasto));
    }

    [HttpPost("gastos")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> CreateGasto([FromBody] GastoRequest req)
    {
        if (!await PuedeEditarProyecto(req.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Descripcion))
            return BadRequest(new { message = "La descripción del gasto es obligatoria." });
        if (req.Monto <= 0)
            return BadRequest(new { message = "El monto debe ser mayor a cero." });

        var gasto = new GastoObra
        {
            ProyectoId      = req.ProyectoId,
            PartidaId       = req.PartidaId,
            RegistradoPorId = GetUserId(),
            Descripcion     = req.Descripcion.Trim(),
            Categoria       = req.Categoria?.Trim() ?? "Otros",
            Monto           = req.Monto,
            Fecha           = req.Fecha ?? DateTime.UtcNow,
            Referencia      = req.Referencia?.Trim()
        };
        await _uow.GastosObra.AddAsync(gasto);
        await _uow.SaveChangesAsync();
        return Created($"/api/presupuesto/proyecto/{gasto.ProyectoId}/gastos", MapGasto(gasto));
    }

    [HttpDelete("gastos/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> DeleteGasto(int id)
    {
        var gasto = await _uow.GastosObra.GetByIdAsync(id);
        if (gasto is null) return NotFound();
        if (!await PuedeEditarProyecto(gasto.ProyectoId)) return Forbid();
        await _uow.GastosObra.DeleteAsync(gasto);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<bool> PuedeVerProyecto(int pid)
    {
        if (User.IsInRole("Admin")) return true;
        var uid = GetUserId();
        if (User.IsInRole("Cliente"))
        {
            var p = await _uow.Proyectos.GetByIdAsync(pid);
            return p?.ClienteId == uid;
        }
        if (User.IsInRole("Constructor"))
        {
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
            return perfil is not null && await _uow.Propuestas.ExistsAsync(p =>
                p.ProyectoId == pid && p.ConstructorId == perfil.Id &&
                (p.Estado == Core.Enums.EstadoPropuesta.Aceptada || p.Estado == Core.Enums.EstadoPropuesta.Finalizada));
        }
        return false;
    }

    private async Task<bool> PuedeEditarProyecto(int pid)
    {
        if (User.IsInRole("Admin")) return true;
        if (!User.IsInRole("Constructor")) return false;
        var uid    = GetUserId();
        var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
        return perfil is not null && await _uow.Propuestas.ExistsAsync(p =>
            p.ProyectoId == pid && p.ConstructorId == perfil.Id && p.Estado == Core.Enums.EstadoPropuesta.Aceptada);
    }

    private static object MapPartida(PresupuestoPartida p, IEnumerable<GastoObra> gastos)
    {
        var gs = gastos.ToList();
        return new
        {
            p.Id, p.ProyectoId, p.Nombre, p.Categoria, p.PresupuestoEstimado, p.Descripcion,
            gastoReal  = gs.Sum(g => g.Monto),
            cantGastos = gs.Count
        };
    }

    private static object MapGasto(GastoObra g) => new
    {
        g.Id, g.ProyectoId, g.PartidaId, g.RegistradoPorId,
        g.Descripcion, g.Categoria, g.Monto, g.Fecha, g.Referencia
    };
}

public sealed class PartidaRequest
{
    public int      ProyectoId           { get; set; }
    public string   Nombre               { get; set; } = string.Empty;
    public string?  Categoria            { get; set; }
    public decimal  PresupuestoEstimado  { get; set; }
    public string?  Descripcion          { get; set; }
}

public sealed class GastoRequest
{
    public int       ProyectoId   { get; set; }
    public int?      PartidaId    { get; set; }
    public string    Descripcion  { get; set; } = string.Empty;
    public string?   Categoria    { get; set; }
    public decimal   Monto        { get; set; }
    public DateTime? Fecha        { get; set; }
    public string?   Referencia   { get; set; }
}
