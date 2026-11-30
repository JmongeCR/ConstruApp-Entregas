using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/cronograma")]
[Authorize]
public sealed class CronogramaController : ControllerBase
{
    private readonly IUnitOfWork _uow;

    public CronogramaController(IUnitOfWork uow) => _uow = uow;

    // ── Fases del proyecto ────────────────────────────────────────────────────
    [HttpGet("proyecto/{pid:int}")]
    public async Task<IActionResult> GetByProyecto(int pid)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var fases  = (await _uow.FasesProyecto.FindAsync(f => f.ProyectoId == pid))
            .OrderBy(f => f.Orden).ThenBy(f => f.Id);
        var tareas = (await _uow.TareasFase.FindAsync(t => fases.Select(f => f.Id).Contains(t.FaseId)))
            .ToLookup(t => t.FaseId);
        return Ok(fases.Select(f => MapFase(f, tareas[f.Id])));
    }

    // ── Dashboard: todas las fases activas del constructor ───────────────────
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var uid    = GetUserId();
        var admin  = User.IsInRole("Admin");
        int[] pids;

        if (admin)
        {
            var proyectos = await _uow.Proyectos.FindAsync(p => p.Estado == EstadoProyecto.EnCurso);
            pids = proyectos.Select(p => p.Id).ToArray();
        }
        else if (User.IsInRole("Constructor"))
        {
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
            if (perfil is null) return Ok(Array.Empty<object>());
            var props = await _uow.Propuestas.FindAsync(p =>
                p.ConstructorId == perfil.Id && p.Estado == EstadoPropuesta.Aceptada);
            pids = props.Select(p => p.ProyectoId).ToArray();
        }
        else
        {
            var proyectos = await _uow.Proyectos.FindAsync(p =>
                p.ClienteId == uid && p.Estado == EstadoProyecto.EnCurso);
            pids = proyectos.Select(p => p.Id).ToArray();
        }

        var fases  = (await _uow.FasesProyecto.FindAsync(f => pids.Contains(f.ProyectoId)))
            .OrderBy(f => f.FechaInicio);
        var tareas = (await _uow.TareasFase.FindAsync(t => fases.Select(f => f.Id).Contains(t.FaseId)))
            .ToLookup(t => t.FaseId);
        return Ok(fases.Select(f => MapFase(f, tareas[f.Id])));
    }

    // ── CRUD Fases ────────────────────────────────────────────────────────────
    [HttpPost("fases")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> CreateFase([FromBody] FaseRequest req)
    {
        if (!await PuedeEditarProyecto(req.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la fase es obligatorio." });
        if (req.FechaFin < req.FechaInicio)
            return BadRequest(new { message = "La fecha fin no puede ser anterior a la fecha inicio." });

        var fase = new FaseProyecto
        {
            ProyectoId           = req.ProyectoId,
            Nombre               = req.Nombre.Trim(),
            Descripcion          = req.Descripcion?.Trim(),
            FechaInicio          = req.FechaInicio,
            FechaFin             = req.FechaFin,
            Estado               = Enum.TryParse<EstadoFase>(req.Estado, out var e) ? e : EstadoFase.Pendiente,
            PorcentajeCompletado = Math.Clamp(req.PorcentajeCompletado, 0, 100),
            ResponsableId        = req.ResponsableId,
            Orden                = req.Orden,
            Color                = string.IsNullOrWhiteSpace(req.Color) ? "#1976d2" : req.Color.Trim(),
            FechaCreacion        = DateTime.UtcNow,
            FechaActualizacion   = DateTime.UtcNow
        };
        await _uow.FasesProyecto.AddAsync(fase);
        await _uow.SaveChangesAsync();
        return Created($"/api/cronograma/proyecto/{fase.ProyectoId}", MapFase(fase, []));
    }

    [HttpPut("fases/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> UpdateFase(int id, [FromBody] FaseRequest req)
    {
        var fase = await _uow.FasesProyecto.GetByIdAsync(id);
        if (fase is null) return NotFound();
        if (!await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la fase es obligatorio." });
        if (req.FechaFin < req.FechaInicio)
            return BadRequest(new { message = "La fecha fin no puede ser anterior a la fecha inicio." });

        fase.Nombre               = req.Nombre.Trim();
        fase.Descripcion          = req.Descripcion?.Trim();
        fase.FechaInicio          = req.FechaInicio;
        fase.FechaFin             = req.FechaFin;
        fase.Estado               = Enum.TryParse<EstadoFase>(req.Estado, out var e) ? e : fase.Estado;
        fase.PorcentajeCompletado = Math.Clamp(req.PorcentajeCompletado, 0, 100);
        fase.ResponsableId        = req.ResponsableId;
        fase.Orden                = req.Orden;
        fase.Color                = string.IsNullOrWhiteSpace(req.Color) ? fase.Color : req.Color.Trim();
        fase.FechaActualizacion   = DateTime.UtcNow;
        await _uow.FasesProyecto.UpdateAsync(fase);
        await _uow.SaveChangesAsync();
        return Ok(MapFase(fase, []));
    }

    [HttpDelete("fases/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> DeleteFase(int id)
    {
        var fase = await _uow.FasesProyecto.GetByIdAsync(id);
        if (fase is null) return NotFound();
        if (!await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        // eliminar tareas hijas primero
        var tareas = await _uow.TareasFase.FindAsync(t => t.FaseId == id);
        foreach (var t in tareas) await _uow.TareasFase.DeleteAsync(t);
        await _uow.FasesProyecto.DeleteAsync(fase);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("fases/{id:int}/orden")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> ReordenarFase(int id, [FromBody] ReordenarRequest req)
    {
        var fase = await _uow.FasesProyecto.GetByIdAsync(id);
        if (fase is null) return NotFound();
        if (!await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        fase.Orden              = req.NuevoOrden;
        fase.FechaActualizacion = DateTime.UtcNow;
        await _uow.FasesProyecto.UpdateAsync(fase);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── CRUD Tareas ───────────────────────────────────────────────────────────
    [HttpPost("fases/{faseId:int}/tareas")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> CreateTarea(int faseId, [FromBody] TareaRequest req)
    {
        var fase = await _uow.FasesProyecto.GetByIdAsync(faseId);
        if (fase is null) return NotFound(new { message = "Fase no encontrada." });
        if (!await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la tarea es obligatorio." });

        var tarea = new TareaFase
        {
            FaseId        = faseId,
            Nombre        = req.Nombre.Trim(),
            Descripcion   = req.Descripcion?.Trim(),
            FechaInicio   = req.FechaInicio,
            FechaFin      = req.FechaFin,
            Estado        = Enum.TryParse<EstadoFase>(req.Estado, out var e) ? e : EstadoFase.Pendiente,
            ResponsableId = req.ResponsableId,
            Orden         = req.Orden,
            Completada    = req.Completada
        };
        await _uow.TareasFase.AddAsync(tarea);
        await _uow.SaveChangesAsync();
        return Created($"/api/cronograma/proyecto/{fase.ProyectoId}", MapTarea(tarea));
    }

    [HttpPut("tareas/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> UpdateTarea(int id, [FromBody] TareaRequest req)
    {
        var tarea = await _uow.TareasFase.GetByIdAsync(id);
        if (tarea is null) return NotFound();
        var fase = await _uow.FasesProyecto.GetByIdAsync(tarea.FaseId);
        if (fase is null || !await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { message = "El nombre de la tarea es obligatorio." });

        tarea.Nombre        = req.Nombre.Trim();
        tarea.Descripcion   = req.Descripcion?.Trim();
        tarea.FechaInicio   = req.FechaInicio;
        tarea.FechaFin      = req.FechaFin;
        tarea.Estado        = Enum.TryParse<EstadoFase>(req.Estado, out var e) ? e : tarea.Estado;
        tarea.ResponsableId = req.ResponsableId;
        tarea.Orden         = req.Orden;
        tarea.Completada    = req.Completada;
        await _uow.TareasFase.UpdateAsync(tarea);
        await _uow.SaveChangesAsync();
        return Ok(MapTarea(tarea));
    }

    [HttpDelete("tareas/{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> DeleteTarea(int id)
    {
        var tarea = await _uow.TareasFase.GetByIdAsync(id);
        if (tarea is null) return NotFound();
        var fase = await _uow.FasesProyecto.GetByIdAsync(tarea.FaseId);
        if (fase is null || !await PuedeEditarProyecto(fase.ProyectoId)) return Forbid();
        await _uow.TareasFase.DeleteAsync(tarea);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Vincular avance a fase ────────────────────────────────────────────────
    [HttpPut("avances/{avId:int}/fase")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> VincularAvance(int avId, [FromBody] VincularFaseRequest req)
    {
        var avance = await _uow.AvancesObra.GetByIdAsync(avId);
        if (avance is null) return NotFound(new { message = "Avance no encontrado." });
        if (!await PuedeEditarProyecto(avance.ProyectoId)) return Forbid();
        if (req.FaseId.HasValue)
        {
            var fase = await _uow.FasesProyecto.GetByIdAsync(req.FaseId.Value);
            if (fase is null || fase.ProyectoId != avance.ProyectoId)
                return BadRequest(new { message = "La fase no pertenece al mismo proyecto." });
        }
        avance.FaseId = req.FaseId;
        await _uow.AvancesObra.UpdateAsync(avance);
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
                (p.Estado == EstadoPropuesta.Aceptada || p.Estado == EstadoPropuesta.Finalizada));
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
            p.ProyectoId == pid && p.ConstructorId == perfil.Id && p.Estado == EstadoPropuesta.Aceptada);
    }

    private static object MapFase(FaseProyecto f, IEnumerable<TareaFase> tareas) => new
    {
        f.Id, f.ProyectoId, f.Nombre, f.Descripcion,
        f.FechaInicio, f.FechaFin, estado = f.Estado.ToString(),
        f.PorcentajeCompletado, f.ResponsableId, f.Orden, f.Color,
        f.FechaCreacion, f.FechaActualizacion,
        tareas = tareas.OrderBy(t => t.Orden).ThenBy(t => t.Id).Select(MapTarea)
    };

    private static object MapTarea(TareaFase t) => new
    {
        t.Id, t.FaseId, t.Nombre, t.Descripcion,
        t.FechaInicio, t.FechaFin, estado = t.Estado.ToString(),
        t.ResponsableId, t.Orden, t.Completada
    };
}

public sealed class FaseRequest
{
    public int      ProyectoId           { get; set; }
    public string   Nombre               { get; set; } = string.Empty;
    public string?  Descripcion          { get; set; }
    public DateTime FechaInicio          { get; set; }
    public DateTime FechaFin             { get; set; }
    public string?  Estado               { get; set; }
    public int      PorcentajeCompletado { get; set; }
    public int?     ResponsableId        { get; set; }
    public int      Orden                { get; set; }
    public string?  Color                { get; set; }
}

public sealed class TareaRequest
{
    public string    Nombre        { get; set; } = string.Empty;
    public string?   Descripcion   { get; set; }
    public DateTime? FechaInicio   { get; set; }
    public DateTime? FechaFin      { get; set; }
    public string?   Estado        { get; set; }
    public int?      ResponsableId { get; set; }
    public int       Orden         { get; set; }
    public bool      Completada    { get; set; }
}

public sealed class ReordenarRequest
{
    public int NuevoOrden { get; set; }
}

public sealed class VincularFaseRequest
{
    public int? FaseId { get; set; }
}
