using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/ordenes")]
[Authorize]
public sealed class OrdenesCambioController : ControllerBase
{
    private static readonly HashSet<string> EstadosValidos = new(StringComparer.OrdinalIgnoreCase)
        { "Pendiente", "Aprobada", "Rechazada" };

    private readonly IUnitOfWork _uow;

    public OrdenesCambioController(IUnitOfWork uow) => _uow = uow;

    [HttpGet("proyecto/{pid:int}")]
    public async Task<IActionResult> GetByProyecto(int pid)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var ordenes = (await _uow.OrdenesCambio.FindAsync(o => o.ProyectoId == pid))
            .OrderByDescending(o => o.FechaSolicitud).ThenByDescending(o => o.Id);
        return Ok(ordenes.Select(MapOrden));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var orden = await _uow.OrdenesCambio.GetByIdAsync(id);
        if (orden is null) return NotFound();
        if (!await PuedeVerProyecto(orden.ProyectoId)) return Forbid();
        return Ok(MapOrden(orden));
    }

    [HttpPost]
    [Authorize(Roles = "Constructor,Admin,Cliente")]
    public async Task<IActionResult> Create([FromBody] OrdenRequest req)
    {
        if (!await PuedeVerProyecto(req.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Titulo))
            return BadRequest(new { message = "El título de la orden es obligatorio." });
        if (string.IsNullOrWhiteSpace(req.Descripcion))
            return BadRequest(new { message = "La descripción es obligatoria." });

        var orden = new OrdenCambio
        {
            ProyectoId             = req.ProyectoId,
            SolicitadoPorId        = GetUserId(),
            Titulo                 = req.Titulo.Trim(),
            Descripcion            = req.Descripcion.Trim(),
            ImpactoEconomico       = req.ImpactoEconomico,
            ImpactoCronogramaDias  = req.ImpactoCronogramaDias,
            Estado                 = "Pendiente",
            Notas                  = req.Notas?.Trim(),
            ArchivoEvidenciaUrl    = req.ArchivoEvidenciaUrl?.Trim(),
            FechaSolicitud         = DateTime.UtcNow
        };
        await _uow.OrdenesCambio.AddAsync(orden);
        await _uow.SaveChangesAsync();
        return Created($"/api/ordenes/{orden.Id}", MapOrden(orden));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Constructor,Admin,Cliente")]
    public async Task<IActionResult> Update(int id, [FromBody] OrdenRequest req)
    {
        var orden = await _uow.OrdenesCambio.GetByIdAsync(id);
        if (orden is null) return NotFound();
        if (!await PuedeVerProyecto(orden.ProyectoId)) return Forbid();
        if (orden.Estado != "Pendiente")
            return BadRequest(new { message = "Solo se pueden editar órdenes en estado Pendiente." });
        if (string.IsNullOrWhiteSpace(req.Titulo))
            return BadRequest(new { message = "El título de la orden es obligatorio." });
        if (string.IsNullOrWhiteSpace(req.Descripcion))
            return BadRequest(new { message = "La descripción es obligatoria." });

        orden.Titulo                = req.Titulo.Trim();
        orden.Descripcion           = req.Descripcion.Trim();
        orden.ImpactoEconomico      = req.ImpactoEconomico;
        orden.ImpactoCronogramaDias = req.ImpactoCronogramaDias;
        orden.Notas                 = req.Notas?.Trim();
        orden.ArchivoEvidenciaUrl   = req.ArchivoEvidenciaUrl?.Trim();
        await _uow.OrdenesCambio.UpdateAsync(orden);
        await _uow.SaveChangesAsync();
        return Ok(MapOrden(orden));
    }

    [HttpPut("{id:int}/estado")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] OrdenEstadoRequest req)
    {
        var orden = await _uow.OrdenesCambio.GetByIdAsync(id);
        if (orden is null) return NotFound();
        if (!await PuedeEditarProyecto(orden.ProyectoId)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Estado) || !EstadosValidos.Contains(req.Estado))
            return BadRequest(new { message = "Estado inválido. Use: Pendiente, Aprobada o Rechazada." });
        if (orden.Estado != "Pendiente")
            return BadRequest(new { message = "Solo se pueden resolver órdenes en estado Pendiente." });

        orden.Estado          = req.Estado;
        orden.AprobadoPorId   = GetUserId();
        orden.FechaResolucion = DateTime.UtcNow;
        orden.Notas           = string.IsNullOrWhiteSpace(req.Notas) ? orden.Notas : req.Notas.Trim();
        await _uow.OrdenesCambio.UpdateAsync(orden);
        await _uow.SaveChangesAsync();
        return Ok(MapOrden(orden));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var orden = await _uow.OrdenesCambio.GetByIdAsync(id);
        if (orden is null) return NotFound();
        if (!await PuedeEditarProyecto(orden.ProyectoId)) return Forbid();
        if (orden.Estado != "Pendiente")
            return BadRequest(new { message = "Solo se pueden eliminar órdenes en estado Pendiente." });
        await _uow.OrdenesCambio.DeleteAsync(orden);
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

    private static object MapOrden(OrdenCambio o) => new
    {
        o.Id, o.ProyectoId, o.SolicitadoPorId, o.AprobadoPorId,
        o.Titulo, o.Descripcion, o.ImpactoEconomico, o.ImpactoCronogramaDias,
        o.Estado, o.Notas, o.ArchivoEvidenciaUrl, o.FechaSolicitud, o.FechaResolucion
    };
}

public sealed class OrdenRequest
{
    public int      ProyectoId            { get; set; }
    public string   Titulo                { get; set; } = string.Empty;
    public string   Descripcion           { get; set; } = string.Empty;
    public decimal  ImpactoEconomico      { get; set; }
    public int      ImpactoCronogramaDias { get; set; }
    public string?  Notas                 { get; set; }
    public string?  ArchivoEvidenciaUrl   { get; set; }
}

public sealed class OrdenEstadoRequest
{
    public string  Estado { get; set; } = string.Empty;
    public string? Notas  { get; set; }
}
