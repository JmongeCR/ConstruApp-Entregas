using System.Security.Claims;
using ConstruApp.API.Controllers;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ConstruApp.Tests;

public sealed class OnvoMarketplaceControllerTests
{
    [Fact]
    public void MigracionOnvoEstaRegistradaYLaCuentaEsUnica()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=ConstruAppMigrationMetadata;Trusted_Connection=True;")
            .Options);
        Assert.Contains("20261124060000_OnvoMarketplaceConnectedAccounts", db.Database.GetMigrations());
        var entidad = db.Model.FindEntityType(typeof(PerfilConstructor))!;
        Assert.Contains(entidad.GetIndexes(), i => i.IsUnique &&
            i.Properties.Single().Name == nameof(PerfilConstructor.OnvoConnectedAccountId));
    }

    [Fact]
    public async Task OnboardingCreaCuentaConectadaYPersisteSoloSuReferencia()
    {
        await using var db = CrearDb();
        db.Users.Add(new Usuario { Id = 7, Nombre = "Constructor", Rol = Rol.Constructor });
        db.PerfilesConstructor.Add(new PerfilConstructor { Id = 3, UsuarioId = 7, NombreEmpresa = "Constructora Uno" });
        db.Configuraciones.Add(new ConfiguracionGlobal { Clave = "negocio.comision_porcentaje", Valor = "5" });
        await db.SaveChangesAsync();

        var onvo = new Mock<IOnvoMarketplaceClient>();
        onvo.SetupGet(x => x.Configurado).Returns(true);
        onvo.Setup(x => x.CrearCuenta("Constructora Uno", 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OnvoCuentaConectada("acct_1", "test", "pending_onboarding", "Constructora Uno", 5,
                "https://onvopay.com/setup/test"));
        var auditoria = new Mock<IAuditoriaService>();
        var controller = new OnvoMarketplaceController(db, onvo.Object, auditoria.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = Contexto(7) }
        };

        var ok = Assert.IsType<OkObjectResult>(await controller.Onboarding(default));
        var perfil = await db.PerfilesConstructor.SingleAsync();

        Assert.Equal("acct_1", perfil.OnvoConnectedAccountId);
        Assert.Equal("pending_onboarding", perfil.OnvoConnectedAccountStatus);
        Assert.Null(perfil.OnvoSecretKeyEncriptado);
        Assert.Contains("onboardingUrl", ok.Value!.ToString());
        auditoria.Verify(x => x.RegistrarAsync(7, "Constructor", "OnboardingOnvoMarketplace",
            "PerfilesConstructor", "3", "pending_onboarding", null), Times.Once);
    }

    [Fact]
    public async Task OnboardingNoOperaSinComisionConfigurada()
    {
        await using var db = CrearDb();
        db.Users.Add(new Usuario { Id = 7, Nombre = "Constructor", Rol = Rol.Constructor });
        db.PerfilesConstructor.Add(new PerfilConstructor { Id = 3, UsuarioId = 7, NombreEmpresa = "Constructora Uno" });
        await db.SaveChangesAsync();
        var onvo = new Mock<IOnvoMarketplaceClient>();
        onvo.SetupGet(x => x.Configurado).Returns(true);
        var controller = new OnvoMarketplaceController(db, onvo.Object, Mock.Of<IAuditoriaService>())
        {
            ControllerContext = new ControllerContext { HttpContext = Contexto(7) }
        };

        Assert.Equal(503, Assert.IsType<ObjectResult>(await controller.Onboarding(default)).StatusCode);
        onvo.Verify(x => x.CrearCuenta(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static AppDbContext CrearDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static DefaultHttpContext Contexto(int userId)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, "Constructor"),
            new Claim("nombre", "Constructor")
        ], "Test");
        return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }
}
