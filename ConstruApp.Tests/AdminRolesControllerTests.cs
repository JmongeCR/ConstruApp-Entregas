using System.Security.Claims;
using ConstruApp.API.Controllers;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using ConstruApp.Infrastructure.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace ConstruApp.Tests;

public sealed class AdminRolesControllerTests
{
    [Fact]
    public async Task ImpideRemoverElUltimoAdministradorActivo()
    {
        await using var f = new Datos();
        var resultado = await f.Controller.CambiarRol(1, new("Cliente"));
        var conflicto = Assert.IsType<ConflictObjectResult>(resultado);
        Assert.Contains("administrador activo", conflicto.Value!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Rol.Admin, (await f.Db.Users.FindAsync(1))!.Rol);
        Assert.Empty(await f.Db.Notificaciones.ToListAsync());
    }

    [Fact]
    public async Task CambiaRolCuandoHayOtroAdminYNotificaYAudita()
    {
        await using var f = new Datos(incluirSegundoAdmin: true);
        Assert.IsType<OkObjectResult>(await f.Controller.CambiarRol(1, new("Cliente")));
        Assert.Equal(Rol.Cliente, (await f.Db.Users.FindAsync(1))!.Rol);
        Assert.Contains(await f.Db.Notificaciones.ToListAsync(), n => n.UsuarioId == 1 && n.Tipo == "rol_actualizado");
        f.Auditoria.Verify(a => a.RegistrarAsync(99, "Admin ejecutor", "CambiarRol", "Usuarios", "1",
            "Admin -> Cliente", It.IsAny<string?>()), Times.Once);
    }

    private sealed class Datos : IAsyncDisposable
    {
        public AppDbContext Db { get; } = new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public Mock<IAuditoriaService> Auditoria { get; } = new();
        public AdminController Controller { get; }

        public Datos(bool incluirSegundoAdmin = false)
        {
            Db.Users.Add(new Usuario { Id = 1, Nombre = "Admin objetivo", Rol = Rol.Admin, Activo = true, EstadoCuenta = "Activo" });
            if (incluirSegundoAdmin)
                Db.Users.Add(new Usuario { Id = 2, Nombre = "Respaldo", Rol = Rol.Admin, Activo = true, EstadoCuenta = "Activo" });
            Db.SaveChanges();

            var store = new Mock<IUserStore<Usuario>>();
            var users = new Mock<UserManager<Usuario>>(store.Object, Options.Create(new IdentityOptions()),
                new PasswordHasher<Usuario>(), Array.Empty<IUserValidator<Usuario>>(),
                Array.Empty<IPasswordValidator<Usuario>>(), new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(), null!, new Mock<ILogger<UserManager<Usuario>>>().Object);
            users.SetupGet(x => x.Users).Returns(Db.Users);
            users.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((string id) => Db.Users.Find(int.Parse(id)));
            users.Setup(x => x.UpdateAsync(It.IsAny<Usuario>())).ReturnsAsync(IdentityResult.Success);

            var principal = new ClaimsPrincipal(new ClaimsIdentity([
                new(ClaimTypes.NameIdentifier, "99"), new(ClaimTypes.Role, "Admin"), new("nombre", "Admin ejecutor")
            ], "Test"));
            Controller = new AdminController(users.Object, Auditoria.Object, Db, new UnitOfWork(Db))
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
            };
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
}
