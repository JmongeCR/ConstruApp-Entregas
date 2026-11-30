using System.Security.Claims;
using ConstruApp.API.Middleware;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ConstruApp.Tests;

public sealed class EstadoAutorizacionMiddlewareTests
{
    [Fact]
    public async Task SustituyeRolYPermisosDelJwtPorLosValoresActuales()
    {
        await using var db = CrearDb();
        db.Users.Add(UsuarioActivo(Rol.Cliente));
        await db.SaveChangesAsync();

        var permisos = new Mock<IPermisosService>();
        permisos.Setup(x => x.GetPermisosAsync(1, Rol.Cliente)).ReturnsAsync(["proyectos.ver"]);
        var siguienteEjecutado = false;
        var middleware = new EstadoAutorizacionMiddleware(_ =>
        {
            siguienteEjecutado = true;
            return Task.CompletedTask;
        });
        var context = ContextoAutenticado("Admin", "usuarios.editar");

        await middleware.InvokeAsync(context, db, permisos.Object);

        Assert.True(siguienteEjecutado);
        Assert.True(context.User.IsInRole("Cliente"));
        Assert.False(context.User.IsInRole("Admin"));
        Assert.Equal("proyectos.ver", context.User.FindFirstValue("perms"));
    }

    [Fact]
    public async Task RechazaUnaSesionCuandoLaCuentaFueDesactivada()
    {
        await using var db = CrearDb();
        var usuario = UsuarioActivo(Rol.Admin);
        usuario.Activo = false;
        db.Users.Add(usuario);
        await db.SaveChangesAsync();

        var siguienteEjecutado = false;
        var middleware = new EstadoAutorizacionMiddleware(_ =>
        {
            siguienteEjecutado = true;
            return Task.CompletedTask;
        });
        var context = ContextoAutenticado("Admin", "usuarios.editar");

        await middleware.InvokeAsync(context, db, Mock.Of<IPermisosService>());

        Assert.False(siguienteEjecutado);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    private static AppDbContext CrearDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Usuario UsuarioActivo(Rol rol) => new()
    {
        Id = 1,
        Nombre = "Usuario",
        Email = "usuario@construapp.test",
        Rol = rol,
        Activo = true,
        EmailConfirmed = true,
        EstadoCuenta = "Activo"
    };

    private static DefaultHttpContext ContextoAutenticado(string rol, string permisos)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Role, rol),
            new Claim("perms", permisos)
        ], "Test");
        return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }
}
