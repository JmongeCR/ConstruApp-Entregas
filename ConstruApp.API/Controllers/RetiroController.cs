using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/retiros")]
[Authorize]
public sealed class RetiroController : ControllerBase
{
    private static readonly HashSet<string> EstadosValidos =
        new(StringComparer.OrdinalIgnoreCase) { "Pendiente", "Procesada", "Rechazada" };

    private readonly IUnitOfWork _uow;

    public RetiroController(IUnitOfWork uow) => _uow = uow;

    // GET /api/retiros/balance — balance disponible del constructor autenticado
    [HttpGet("balance")]
    [Authorize(Roles = "Constructor")]
    public async Task<IActionResult> GetBalance()
    {
        var uid    = GetUserId();
        var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
        if (perfil is null) return NotFound(new { message = "Perfil de constructor no encontrado." });

        // Facturas pagadas pertenecientes a este constructor
        var facturas    = await _uow.Facturas.FindAsync(f => f.ConstructorId == perfil.Id &&
            (f.Estado == EstadoFactura.Pagada || f.Estado == EstadoFactura.PagoParcial));
        var totalCobrado = facturas.Sum(f => f.MontoPagado);

        // Total ya retirado (solicitudes procesadas)
        var retiros = await _uow.SolicitudesRetiro.FindAsync(r => r.ProveedorId == uid);
        var totalRetirado = retiros.Where(r => r.Estado == "Procesada").Sum(r => r.Monto);
        var pendienteRetiro = retiros.Where(r => r.Estado == "Pendiente").Sum(r => r.Monto);

        var saldo = totalCobrado - totalRetirado - pendienteRetiro;

        return Ok(new
        {
            saldo            = Math.Max(saldo, 0),
            totalCobrado,
            totalRetirado,
            pendienteRetiro,
        });
    }

    // GET /api/retiros — historial del constructor
    [HttpGet]
    [Authorize(Roles = "Constructor")]
    public async Task<IActionResult> GetHistorial()
    {
        var uid    = GetUserId();
        var retiros = (await _uow.SolicitudesRetiro.FindAsync(r => r.ProveedorId == uid))
            .OrderByDescending(r => r.FechaSolicitud);
        return Ok(retiros.Select(MapRetiro));
    }

    // POST /api/retiros — solicitar retiro
    [HttpPost]
    [Authorize(Roles = "Constructor")]
    public async Task<IActionResult> Solicitar([FromBody] RetiroRequest req)
    {
        if (req.Monto <= 0)
            return BadRequest(new { message = "El monto debe ser mayor a cero." });
        if (string.IsNullOrWhiteSpace(req.CuentaBancaria))
            return BadRequest(new { message = "Debe indicar la cuenta bancaria destino." });

        var uid = GetUserId();

        // Verificar saldo disponible
        var balanceResult = await GetBalance() as OkObjectResult;
        if (balanceResult?.Value is not { } balObj) return StatusCode(500);
        var saldo = (decimal)balObj.GetType().GetProperty("saldo")!.GetValue(balObj)!;

        if (req.Monto > saldo)
            return BadRequest(new { message = $"Saldo insuficiente. Disponible: ₡{saldo:N2}" });

        var retiro = new SolicitudRetiro
        {
            ProveedorId    = uid,
            Monto          = req.Monto,
            CuentaBancaria = req.CuentaBancaria.Trim(),
            NombreBanco    = req.NombreBanco?.Trim(),
            Notas          = req.Notas?.Trim(),
            Estado         = "Pendiente",
            FechaSolicitud = DateTime.UtcNow,
        };
        await _uow.SolicitudesRetiro.AddAsync(retiro);
        await _uow.SaveChangesAsync();
        return Created($"/api/retiros/{retiro.Id}", MapRetiro(retiro));
    }

    // PUT /api/retiros/{id}/estado — Admin cambia estado
    [HttpPut("{id:int}/estado")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] RetiroEstadoRequest req)
    {
        if (!EstadosValidos.Contains(req.Estado))
            return BadRequest(new { message = "Estado inválido." });

        var retiro = await _uow.SolicitudesRetiro.GetByIdAsync(id);
        if (retiro is null) return NotFound();
        if (retiro.Estado != "Pendiente")
            return BadRequest(new { message = "Solo se pueden actualizar retiros en estado Pendiente." });

        retiro.Estado = req.Estado;
        retiro.Notas  = string.IsNullOrWhiteSpace(req.Notas) ? retiro.Notas : req.Notas.Trim();
        if (req.Estado == "Procesada")
        {
            retiro.Comprobante   = req.Comprobante?.Trim();
            retiro.FechaEjecutada = DateTime.UtcNow;
        }
        await _uow.SolicitudesRetiro.UpdateAsync(retiro);
        await _uow.SaveChangesAsync();
        return Ok(MapRetiro(retiro));
    }

    // GET /api/retiros/admin — Admin ve todos los retiros pendientes
    [HttpGet("admin")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAdmin([FromQuery] string? estado = null)
    {
        IEnumerable<SolicitudRetiro> retiros;
        if (!string.IsNullOrWhiteSpace(estado))
            retiros = await _uow.SolicitudesRetiro.FindAsync(r => r.Estado == estado);
        else
            retiros = await _uow.SolicitudesRetiro.FindAsync(_ => true);
        return Ok(retiros.OrderByDescending(r => r.FechaSolicitud).Select(MapRetiro));
    }

    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static object MapRetiro(SolicitudRetiro r) => new
    {
        r.Id, r.ProveedorId, r.Monto, r.Estado,
        r.CuentaBancaria, r.NombreBanco, r.Notas, r.Comprobante,
        r.FechaSolicitud, r.FechaEjecutada,
    };
}

public sealed class RetiroRequest
{
    public decimal Monto          { get; set; }
    public string  CuentaBancaria { get; set; } = string.Empty;
    public string? NombreBanco    { get; set; }
    public string? Notas          { get; set; }
}

public sealed class RetiroEstadoRequest
{
    public string  Estado      { get; set; } = string.Empty;
    public string? Notas       { get; set; }
    public string? Comprobante { get; set; }
}
