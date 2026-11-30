using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Middleware;

/// <summary>
/// Revalida en cada solicitud el estado, rol y permisos del usuario autenticado.
/// De esta forma un cambio administrativo no espera a que expire el JWT emitido.
/// </summary>
public sealed class EstadoAutorizacionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        AppDbContext db,
        IPermisosService permisosService)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        if (!int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var usuario = await db.Users.AsNoTracking()
            .Where(u => u.Id == usuarioId)
            .Select(u => new { u.Rol, u.Activo, u.EstadoCuenta, u.EmailConfirmed })
            .SingleOrDefaultAsync(context.RequestAborted);

        if (usuario is null || !usuario.Activo || !usuario.EmailConfirmed ||
            usuario.EstadoCuenta is "Pendiente" or "Rechazado")
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var identity = context.User.Identities.First(i => i.IsAuthenticated);
        foreach (var claim in identity.FindAll(ClaimTypes.Role).Concat(identity.FindAll("perms")).ToList())
            identity.RemoveClaim(claim);

        var permisos = await permisosService.GetPermisosAsync(usuarioId, usuario.Rol);
        identity.AddClaim(new Claim(ClaimTypes.Role, usuario.Rol.ToString()));
        identity.AddClaim(new Claim("perms", string.Join(',', permisos)));

        await next(context);
    }
}
