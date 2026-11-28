using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/calificaciones")]
[Authorize]
public sealed class CalificacionesController : ControllerBase
{
    private readonly IUnitOfWork         _uow;
    private readonly UserManager<Usuario> _userManager;

    public CalificacionesController(IUnitOfWork uow, UserManager<Usuario> userManager)
    {
        _uow         = uow;
        _userManager = userManager;
    }

    // GET /api/calificaciones  — admin ve todas, constructor/cliente ven las suyas
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var uid    = GetUserId();
        var admin  = User.IsInRole("Admin");

        IEnumerable<Calificacion> califs;
        if (admin)
            califs = await _uow.Calificaciones.FindAsync(_ => true);
        else
            califs = await _uow.Calificaciones.FindAsync(c => c.EvaluadoId == uid || c.EvaluadorId == uid);

        return Ok(await MapMany(califs));
    }

    // GET /api/calificaciones/usuario/{uid}
    [HttpGet("usuario/{uid:int}")]
    public async Task<IActionResult> GetByUsuario(int uid)
    {
        var califs = await _uow.Calificaciones.FindAsync(c => c.EvaluadoId == uid || c.EvaluadorId == uid);
        return Ok(await MapMany(califs));
    }

    // GET /api/calificaciones/proyecto/{pid}
    [HttpGet("proyecto/{pid:int}")]
    public async Task<IActionResult> GetByProyecto(int pid)
    {
        var califs = await _uow.Calificaciones.FindAsync(c => c.ProyectoId == pid);
        return Ok(await MapMany(califs));
    }

    // GET /api/calificaciones/mi-panel — panel de reputación del constructor autenticado
    [HttpGet("mi-panel")]
    [Authorize(Roles = "Constructor")]
    public async Task<IActionResult> GetMiPanel()
    {
        var uid    = GetUserId();
        var califs = (await _uow.Calificaciones.FindAsync(c => c.EvaluadoId == uid))
            .OrderByDescending(c => c.Fecha).ToList();

        if (califs.Count == 0)
            return Ok(new { sinDatos = true, totalEvaluaciones = 0 });

        var promedio = califs.Average(c => c.Puntuacion);

        var tendenciaMensual = califs
            .GroupBy(c => new { c.Fecha.Year, c.Fecha.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new
            {
                mes      = $"{g.Key.Year}-{g.Key.Month:D2}",
                promedio = Math.Round(g.Average(c => c.Puntuacion), 2),
                cantidad = g.Count(),
            })
            .ToList();

        // proyectos únicos calificados
        var proyectosCalificados = califs.Select(c => c.ProyectoId).Distinct().Count();
        var proyectosCompletados = (await _uow.Proyectos.FindAsync(p =>
            califs.Select(c => c.ProyectoId).Contains(p.Id) && p.Estado == EstadoProyecto.Completado))
            .Count();

        // distribución de puntuaciones
        var distribucion = Enumerable.Range(1, 5)
            .Select(i => new { puntuacion = i, cantidad = califs.Count(c => c.Puntuacion == i) })
            .ToList();

        // últimas reseñas
        var uids    = califs.Select(c => c.EvaluadorId).Distinct().ToList();
        var userMap = await _userManager.Users
            .Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        var proyectos = await _uow.Proyectos.FindAsync(p => califs.Select(c => c.ProyectoId).Contains(p.Id));
        var pMap = proyectos.ToDictionary(p => p.Id, p => p.Titulo);

        var resenas = califs.Take(20).Select(c => new
        {
            c.Id, c.ProyectoId,
            tituloProyecto   = pMap.GetValueOrDefault(c.ProyectoId, $"Proyecto #{c.ProyectoId}"),
            nombreEvaluador  = userMap.GetValueOrDefault(c.EvaluadorId, "Cliente"),
            c.Puntuacion, c.Comentario, c.Fecha,
        }).ToList();

        return Ok(new
        {
            sinDatos              = false,
            promedio              = Math.Round(promedio, 2),
            totalEvaluaciones     = califs.Count,
            proyectosCalificados,
            proyectosCompletados,
            distribucion,
            tendenciaMensual,
            resenas,
        });
    }

    // POST /api/calificaciones
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CalificacionRequest req)
    {
        if (req.Puntuacion < 1 || req.Puntuacion > 5)
            return BadRequest(new { message = "La puntuación debe estar entre 1 y 5." });
        if (!await _uow.Proyectos.ExistsAsync(p => p.Id == req.ProyectoId))
            return NotFound(new { message = "Proyecto no encontrado." });

        var uid   = GetUserId();
        var calif = new Calificacion
        {
            ProyectoId   = req.ProyectoId,
            PropuestaId  = req.PropuestaId,
            EvaluadorId  = uid,
            EvaluadoId   = req.EvaluadoId,
            Puntuacion   = req.Puntuacion,
            Comentario   = req.Comentario?.Trim(),
            Fecha        = DateTime.UtcNow,
        };
        await _uow.Calificaciones.AddAsync(calif);
        await _uow.SaveChangesAsync();
        return Created($"/api/calificaciones/{calif.Id}", new { calif.Id });
    }

    // DELETE /api/calificaciones/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var calif = await _uow.Calificaciones.GetByIdAsync(id);
        if (calif is null) return NotFound();
        var uid = GetUserId();
        if (!User.IsInRole("Admin") && calif.EvaluadorId != uid) return Forbid();
        await _uow.Calificaciones.DeleteAsync(calif);
        await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<IEnumerable<object>> MapMany(IEnumerable<Calificacion> califs)
    {
        var list    = califs.OrderByDescending(c => c.Fecha).ToList();
        var uids    = list.SelectMany(c => new[] { c.EvaluadorId, c.EvaluadoId }).Distinct().ToList();
        var userMap = await _userManager.Users
            .Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        var pids     = list.Select(c => c.ProyectoId).Distinct().ToList();
        var proyectos = pids.Count == 0
            ? new List<Proyecto>()
            : (await _uow.Proyectos.FindAsync(p => pids.Contains(p.Id))).ToList();
        var pMap = proyectos.ToDictionary(p => p.Id, p => p.Titulo);

        return list.Select(c => new
        {
            c.Id, c.ProyectoId, c.PropuestaId,
            tituloProyecto  = pMap.GetValueOrDefault(c.ProyectoId, $"Proyecto #{c.ProyectoId}"),
            c.EvaluadorId,  nombreEvaluador = userMap.GetValueOrDefault(c.EvaluadorId, "Usuario"),
            c.EvaluadoId,   nombreEvaluado  = userMap.GetValueOrDefault(c.EvaluadoId,  "Usuario"),
            c.Puntuacion, c.Comentario, c.RespuestaComentario, c.Fecha,
        });
    }
}

public sealed class CalificacionRequest
{
    public int     ProyectoId   { get; set; }
    public int?    PropuestaId  { get; set; }
    public int     EvaluadoId   { get; set; }
    public int     Puntuacion   { get; set; }
    public string? Comentario   { get; set; }
}
