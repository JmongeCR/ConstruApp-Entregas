using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/terminos")]
public sealed class TerminosController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    public TerminosController(IUnitOfWork uow) => _uow = uow;

    // GET /api/terminos/vigente  — público
    [HttpGet("vigente")]
    [AllowAnonymous]
    public async Task<IActionResult> GetVigente()
    {
        var todos   = await _uow.TerminosCondiciones.FindAsync(t => t.Activo);
        var vigente = todos.OrderByDescending(t => t.FechaVigencia).FirstOrDefault();
        if (vigente is null) return NotFound(new { message = "No hay términos publicados." });
        return Ok(vigente);
    }

    // GET /api/terminos  — admin: lista todas las versiones
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll()
    {
        var todos = (await _uow.TerminosCondiciones.FindAsync(_ => true))
            .OrderByDescending(t => t.FechaCreacion);
        return Ok(todos);
    }

    // POST /api/terminos  — admin: publica nueva versión (desactiva las anteriores)
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Crear([FromBody] TerminosRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Version) || string.IsNullOrWhiteSpace(req.Contenido))
            return BadRequest(new { message = "Versión y contenido son obligatorios." });

        // Desactivar versiones previas
        var anteriores = await _uow.TerminosCondiciones.FindAsync(t => t.Activo);
        foreach (var t in anteriores)
        {
            t.Activo = false;
            await _uow.TerminosCondiciones.UpdateAsync(t);
        }

        var uid    = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var nombre = User.FindFirstValue("nombre") ?? "Admin";

        var nuevo = new TerminosCondiciones
        {
            Version          = req.Version.Trim(),
            Contenido        = req.Contenido.Trim(),
            FechaVigencia    = req.FechaVigencia ?? DateTime.UtcNow,
            Activo           = true,
            FechaCreacion    = DateTime.UtcNow,
            CreadoPorId      = uid,
            CreadoPorNombre  = nombre,
        };
        await _uow.TerminosCondiciones.AddAsync(nuevo);
        await _uow.SaveChangesAsync();
        return Created("", nuevo);
    }

    // DELETE /api/terminos/{id}  — admin: elimina una versión
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var t = await _uow.TerminosCondiciones.GetByIdAsync(id);
        if (t is null) return NotFound();
        await _uow.TerminosCondiciones.DeleteAsync(t);
        await _uow.SaveChangesAsync();
        return NoContent();
    }
}

public sealed class TerminosRequest
{
    public string   Version       { get; set; } = string.Empty;
    public string   Contenido     { get; set; } = string.Empty;
    public DateTime? FechaVigencia { get; set; }
}
