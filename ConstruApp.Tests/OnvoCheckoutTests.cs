using System.Security.Cryptography;
using System.Text;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ConstruApp.Tests;

public sealed class OnvoCheckoutTests
{
    [Fact]
    public void FirmaWebhookValidaCuerpoCrudoTiempoYHmac()
    {
        const string body = "{\"id\":\"evt_1\"}";
        const string secret = "whsec_prueba";
        var now = DateTimeOffset.FromUnixTimeSeconds(1_785_758_400);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var firma = Convert.ToHexString(hmac.ComputeHash(
            Encoding.UTF8.GetBytes($"{now.ToUnixTimeSeconds()}.{body}"))).ToLowerInvariant();
        var header = $"t={now.ToUnixTimeSeconds()},v1={firma}";

        Assert.True(OnvoWebhookVerifier.Verificar(body, header, secret, now));
        Assert.False(OnvoWebhookVerifier.Verificar(body + " ", header, secret, now));
        Assert.False(OnvoWebhookVerifier.Verificar(body, header, secret, now.AddMinutes(6)));
    }

    [Fact]
    public async Task ReconciliarRegistraPagoMarketplaceUnaSolaVez()
    {
        await using var db = CrearDb();
        var onvo = new Mock<IOnvoMarketplaceClient>();
        onvo.Setup(x => x.ObtenerCheckout("checkout_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OnvoCheckoutVerificado(
                "checkout_1", "test", "complete", "paid", 100000, "CRC", "pi_1", "acct_1",
                new Dictionary<string, string> { ["facturaId"] = "3" }));
        var reconciler = new OnvoCheckoutReconciler(db, onvo.Object, TimeProvider.System);

        var primero = await reconciler.Reconciliar("checkout_1", 3, "evt_1", default);
        var segundo = await reconciler.Reconciliar("checkout_1", 3, "evt_1", default);

        Assert.False(primero.YaRegistrado);
        Assert.True(segundo.YaRegistrado);
        Assert.Single(await db.PagosFactura.ToListAsync());
        var factura = await db.Facturas.FindAsync(3);
        Assert.Equal(1000m, factura!.MontoPagado);
        Assert.Equal(EstadoFactura.Pagada, factura.Estado);
    }

    [Fact]
    public async Task ReconciliarRechazaCuentaConectadaDistinta()
    {
        await using var db = CrearDb();
        var onvo = new Mock<IOnvoMarketplaceClient>();
        onvo.Setup(x => x.ObtenerCheckout("checkout_2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OnvoCheckoutVerificado(
                "checkout_2", "test", "complete", "paid", 100000, "CRC", "pi_2", "otra_cuenta",
                new Dictionary<string, string> { ["facturaId"] = "3" }));
        var reconciler = new OnvoCheckoutReconciler(db, onvo.Object, TimeProvider.System);

        var ex = await Assert.ThrowsAsync<OnvoCheckoutException>(() =>
            reconciler.Reconciliar("checkout_2", 3, "evt_2", default));

        Assert.Equal(409, ex.StatusCode);
        Assert.Empty(await db.PagosFactura.ToListAsync());
    }

    private static AppDbContext CrearDb()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.AddRange(
            new Usuario { Id = 7, Nombre = "Cliente", Rol = Rol.Cliente },
            new Usuario { Id = 21, Nombre = "Constructor", Rol = Rol.Constructor });
        db.PerfilesConstructor.Add(new PerfilConstructor
        {
            Id = 4, UsuarioId = 21, NombreEmpresa = "Empresa", OnvoConnectedAccountId = "acct_1",
            OnvoConnectedAccountStatus = "active"
        });
        db.Proyectos.Add(new Proyecto { Id = 2, ClienteId = 7, Titulo = "Obra", Estado = EstadoProyecto.EnCurso });
        db.Facturas.Add(new Factura
        {
            Id = 3, ProyectoId = 2, ConstructorId = 4, Numero = "FAC-3", MontoTotal = 1000m,
            Estado = EstadoFactura.Enviada
        });
        db.SaveChanges();
        return db;
    }
}
