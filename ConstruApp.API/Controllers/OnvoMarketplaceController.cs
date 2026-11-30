using System.Globalization;
using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Authorize(Roles = "Constructor")]
[Route("api/onvo/marketplace/mio")]
public sealed class OnvoMarketplaceController(
    AppDbContext db,
    IOnvoMarketplaceClient onvo,
    IAuditoriaService auditoria) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Estado(CancellationToken ct)
    {
        var perfil = await db.PerfilesConstructor.SingleOrDefaultAsync(x => x.UsuarioId == UserId, ct);
        if (perfil is null) return NotFound(new { message = "Perfil de constructor no encontrado." });
        if (string.IsNullOrWhiteSpace(perfil.OnvoConnectedAccountId))
            return Ok(new { configurado = onvo.Configurado, conectado = false, motivo = onvo.MotivoNoDisponible });
        if (!onvo.Configurado)
            return StatusCode(503, new { message = onvo.MotivoNoDisponible, conectado = true,
                cuentaId = perfil.OnvoConnectedAccountId, estado = perfil.OnvoConnectedAccountStatus });

        try
        {
            var cuenta = await onvo.ObtenerCuenta(perfil.OnvoConnectedAccountId, ct);
            perfil.OnvoConnectedAccountStatus = cuenta.Estado;
            perfil.OnvoAccountSyncUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Ok(Respuesta(cuenta, conectado: true));
        }
        catch (OnvoMarketplaceException ex) { return ErrorOnvo(ex); }
    }

    [HttpPost("onboarding")]
    public async Task<IActionResult> Onboarding(CancellationToken ct)
    {
        if (!onvo.Configurado) return StatusCode(503, new { message = onvo.MotivoNoDisponible });
        var perfil = await db.PerfilesConstructor.SingleOrDefaultAsync(x => x.UsuarioId == UserId, ct);
        if (perfil is null) return NotFound(new { message = "Perfil de constructor no encontrado." });
        if (!decimal.TryParse((await db.Configuraciones.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Clave == "negocio.comision_porcentaje", ct))?.Valor,
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var comision) ||
            comision is < 0 or > 100)
            return StatusCode(503, new { message = "Configurá una comisión válida antes de crear cuentas ONVO." });

        try
        {
            OnvoCuentaConectada cuenta;
            string? onboardingUrl = null;
            if (string.IsNullOrWhiteSpace(perfil.OnvoConnectedAccountId))
            {
                cuenta = await onvo.CrearCuenta(perfil.NombreEmpresa, comision, ct);
                perfil.OnvoConnectedAccountId = cuenta.Id;
                onboardingUrl = cuenta.OnboardingUrl;
            }
            else
            {
                cuenta = await onvo.ObtenerCuenta(perfil.OnvoConnectedAccountId, ct);
                if (cuenta.Estado == "pending_onboarding")
                    onboardingUrl = await onvo.CrearEnlaceOnboarding(cuenta.Id, ct);
            }

            perfil.OnvoConnectedAccountStatus = cuenta.Estado;
            perfil.OnvoAccountSyncUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await auditoria.RegistrarAsync(UserId, User.FindFirstValue("nombre") ?? perfil.NombreEmpresa,
                "OnboardingOnvoMarketplace", "PerfilesConstructor", perfil.Id.ToString(), cuenta.Estado);

            return Ok(new
            {
                conectado = true,
                cuentaId = cuenta.Id,
                estado = cuenta.Estado,
                modo = cuenta.Modo,
                onboardingUrl,
                requiereOnboarding = cuenta.Estado == "pending_onboarding",
                mensaje = cuenta.Estado == "active" ? "La cuenta ONVO está activa." :
                    cuenta.Estado == "awaiting_approval" ? "ONVO está revisando la cuenta." :
                    "Completá el onboarding alojado por ONVO."
            });
        }
        catch (OnvoMarketplaceException ex) { return ErrorOnvo(ex); }
    }

    private static object Respuesta(OnvoCuentaConectada cuenta, bool conectado) => new
    {
        configurado = true,
        conectado,
        cuentaId = cuenta.Id,
        estado = cuenta.Estado,
        modo = cuenta.Modo,
        comisionPorcentaje = cuenta.ComisionPorcentaje,
        requiereOnboarding = cuenta.Estado == "pending_onboarding"
    };

    private ObjectResult ErrorOnvo(OnvoMarketplaceException ex)
    {
        var status = ex.Status == System.Net.HttpStatusCode.ServiceUnavailable ? 503 : 502;
        return StatusCode(status, new { message = ex.Message, codigo = ex.Codigo });
    }
}
