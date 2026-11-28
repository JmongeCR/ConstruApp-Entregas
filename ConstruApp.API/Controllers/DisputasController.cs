using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/disputas")]
[Authorize]
public sealed class DisputasController : ControllerBase
{
    private static readonly HashSet<string> EstadosValidos =
        new(StringComparer.OrdinalIgnoreCase) { "Abierta", "EnRevision", "Resuelta", "Cerrada" };

    private static readonly HashSet<string> TiposResolucion =
        new(StringComparer.OrdinalIgnoreCase) { "Reembolso", "LiberacionParcial", "LiberacionTotal" };

    private readonly IUnitOfWork _uow;

    public DisputasController(IUnitOfWork uow) => _uow = uow;

    // GET /api/disputas — lista según rol
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var uid   = GetUserId();
        var admin = User.IsInRole("Admin");

        IEnumerable<Disputa> disputas;
        if (admin)
            disputas = await _uow.Disputas.FindAsync(_ => true);
        else
        {
            // Obtener facturas relacionadas con el usuario (como constructor o cliente)
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
            var misFacturas = await _uow.Facturas.FindAsync(f =>
                f.ConstructorId == (perfil != null ? perfil.Id : -1) ||
                // Para el cliente: necesitamos proyectos donde sea clienteId
                true);

            if (perfil != null)
            {
                var misFactIds = (await _uow.Facturas.FindAsync(f => f.ConstructorId == perfil.Id))
                    .Select(f => f.Id).ToHashSet();
                disputas = await _uow.Disputas.FindAsync(d =>
                    d.AperturaId == uid || misFactIds.Contains(d.FacturaId));
            }
            else
            {
                // Es cliente: buscar disputas abiertas por él
                disputas = await _uow.Disputas.FindAsync(d => d.AperturaId == uid);
            }
        }

        return Ok(disputas.OrderByDescending(d => d.FechaApertura).Select(MapDisputa));
    }

    // GET /api/disputas/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var disputa = await _uow.Disputas.GetByIdAsync(id);
        if (disputa is null) return NotFound();
        if (!await PuedeVerDisputa(disputa)) return Forbid();
        return Ok(MapDisputa(disputa));
    }

    // POST /api/disputas — cliente abre disputa
    [HttpPost]
    [Authorize(Roles = "Cliente,Admin")]
    public async Task<IActionResult> Abrir([FromBody] AbrirDisputaRequest req)
    {
        if (req.FacturaId <= 0)
            return BadRequest(new { message = "FacturaId es obligatorio." });
        if (string.IsNullOrWhiteSpace(req.Motivo))
            return BadRequest(new { message = "El motivo de la disputa es obligatorio." });

        var factura = await _uow.Facturas.GetByIdAsync(req.FacturaId);
        if (factura is null) return NotFound(new { message = "Factura no encontrada." });

        // Verificar que ya existe disputa activa
        if (await _uow.Disputas.ExistsAsync(d => d.FacturaId == req.FacturaId &&
            (d.Estado == "Abierta" || d.Estado == "EnRevision")))
            return BadRequest(new { message = "Ya existe una disputa activa para esta factura." });

        var uid = GetUserId();
        var disputa = new Disputa
        {
            FacturaId     = req.FacturaId,
            AperturaId    = uid,
            Motivo        = req.Motivo.Trim(),
            Estado        = "Abierta",
            EvidenciaUrl  = req.EvidenciaUrl?.Trim(),
            FechaApertura = DateTime.UtcNow,
        };
        await _uow.Disputas.AddAsync(disputa);
        await _uow.SaveChangesAsync();
        return Created($"/api/disputas/{disputa.Id}", MapDisputa(disputa));
    }

    // PUT /api/disputas/{id}/respuesta — constructor responde
    [HttpPut("{id:int}/respuesta")]
    [Authorize(Roles = "Constructor,Admin")]
    public async Task<IActionResult> Responder(int id, [FromBody] RespuestaDisputaRequest req)
    {
        var disputa = await _uow.Disputas.GetByIdAsync(id);
        if (disputa is null) return NotFound();
        if (disputa.Estado == "Resuelta" || disputa.Estado == "Cerrada")
            return BadRequest(new { message = "La disputa ya fue resuelta." });
        if (string.IsNullOrWhiteSpace(req.Respuesta))
            return BadRequest(new { message = "La respuesta no puede estar vacía." });

        disputa.RespuestaProveedor = req.Respuesta.Trim();
        disputa.EvidenciaUrl       = req.EvidenciaUrl?.Trim() ?? disputa.EvidenciaUrl;
        disputa.Estado             = "EnRevision";
        await _uow.Disputas.UpdateAsync(disputa);
        await _uow.SaveChangesAsync();
        return Ok(MapDisputa(disputa));
    }

    // PUT /api/disputas/{id}/resolver — admin resuelve
    [HttpPut("{id:int}/resolver")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Resolver(int id, [FromBody] ResolverDisputaRequest req)
    {
        var disputa = await _uow.Disputas.GetByIdAsync(id);
        if (disputa is null) return NotFound();
        if (disputa.Estado == "Resuelta" || disputa.Estado == "Cerrada")
            return BadRequest(new { message = "La disputa ya fue resuelta." });
        if (string.IsNullOrWhiteSpace(req.Resolucion))
            return BadRequest(new { message = "La resolución es obligatoria." });
        if (!TiposResolucion.Contains(req.TipoResolucion ?? ""))
            return BadRequest(new { message = "Tipo de resolución inválido. Use: Reembolso, LiberacionParcial, LiberacionTotal." });

        var uid = GetUserId();
        disputa.Resolucion      = req.Resolucion.Trim();
        disputa.TipoResolucion  = req.TipoResolucion;
        disputa.MontoResolucion = req.MontoResolucion;
        disputa.ResueltoPorId   = uid;
        disputa.Estado          = "Resuelta";
        disputa.FechaResolucion = DateTime.UtcNow;
        await _uow.Disputas.UpdateAsync(disputa);
        await _uow.SaveChangesAsync();
        return Ok(MapDisputa(disputa));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<bool> PuedeVerDisputa(Disputa d)
    {
        if (User.IsInRole("Admin")) return true;
        var uid = GetUserId();
        if (d.AperturaId == uid) return true;
        if (User.IsInRole("Constructor"))
        {
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
            if (perfil is null) return false;
            var factura = await _uow.Facturas.GetByIdAsync(d.FacturaId);
            return factura?.ConstructorId == perfil.Id;
        }
        return false;
    }

    private static object MapDisputa(Disputa d) => new
    {
        d.Id, d.FacturaId, d.AperturaId, d.Motivo, d.Estado,
        d.RespuestaProveedor, d.EvidenciaUrl, d.Resolucion, d.TipoResolucion, d.MontoResolucion,
        d.ResueltoPorId, d.FechaApertura, d.FechaResolucion,
    };
}

public sealed class AbrirDisputaRequest
{
    public int     FacturaId    { get; set; }
    public string  Motivo       { get; set; } = string.Empty;
    public string? EvidenciaUrl { get; set; }
}

public sealed class RespuestaDisputaRequest
{
    public string  Respuesta    { get; set; } = string.Empty;
    public string? EvidenciaUrl { get; set; }
}

public sealed class ResolverDisputaRequest
{
    public string   Resolucion      { get; set; } = string.Empty;
    public string?  TipoResolucion  { get; set; }
    public decimal? MontoResolucion { get; set; }
}
