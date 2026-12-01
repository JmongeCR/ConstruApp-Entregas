using System.Data;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Services;

public sealed record OnvoCheckoutResultado(int FacturaId, string EstadoFactura, bool YaRegistrado);

public sealed class OnvoCheckoutException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class OnvoCheckoutReconciler(
    AppDbContext db,
    IOnvoMarketplaceClient onvo,
    TimeProvider clock)
{
    public async Task<OnvoCheckoutResultado> Reconciliar(
        string checkoutId, int? facturaEsperadaId, string? eventId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(checkoutId) || checkoutId.Length > 200)
            throw new OnvoCheckoutException(400, "Se requiere una sesión de Checkout válida.");

        var checkout = await onvo.ObtenerCheckout(checkoutId, ct);
        if (checkout.Id != checkoutId || checkout.Estado != "complete" || checkout.EstadoPago != "paid" ||
            checkout.Moneda != "CRC" || string.IsNullOrWhiteSpace(checkout.PaymentIntentId))
            throw new OnvoCheckoutException(409, "ONVO todavía no confirma el pago completo.");
        if (!checkout.Metadata.TryGetValue("facturaId", out var facturaTexto) ||
            !int.TryParse(facturaTexto, out var facturaId) || facturaId <= 0)
            throw new OnvoCheckoutException(409, "El Checkout no está vinculado a una factura válida.");
        if (facturaEsperadaId is not null && facturaId != facturaEsperadaId)
            throw new OnvoCheckoutException(409, "La sesión no pertenece a esta factura.");

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;

        var factura = await db.Facturas
            .Include(x => x.Proyecto)
            .Include(x => x.Constructor)
            .SingleOrDefaultAsync(x => x.Id == facturaId, ct)
            ?? throw new OnvoCheckoutException(404, "Factura no encontrada.");

        var existente = await db.PagosFactura
            .SingleOrDefaultAsync(x => x.Referencia == checkout.PaymentIntentId, ct);
        if (existente is not null)
        {
            if (existente.FacturaId != facturaId)
                throw new OnvoCheckoutException(409, "La referencia ONVO ya está vinculada a otra factura.");
            if (tx is not null) await tx.CommitAsync(ct);
            return new OnvoCheckoutResultado(facturaId, factura.Estado.ToString(), true);
        }

        if (factura.Estado is EstadoFactura.Cancelada or EstadoFactura.Pagada || factura.Saldo <= 0)
            throw new OnvoCheckoutException(409, "La factura ya no admite este pago.");
        if (string.IsNullOrWhiteSpace(factura.Constructor.OnvoConnectedAccountId) ||
            factura.Constructor.OnvoConnectedAccountStatus != "active" ||
            checkout.CuentaConectadaId != factura.Constructor.OnvoConnectedAccountId)
            throw new OnvoCheckoutException(409, "El pago no pertenece a la cuenta conectada del constructor.");

        var monto = checkout.MontoTotal / 100m;
        if (checkout.MontoTotal <= 0 || monto != factura.Saldo)
            throw new OnvoCheckoutException(409, "El monto confirmado por ONVO no coincide con el saldo de la factura.");

        db.PagosFactura.Add(new PagoFactura
        {
            FacturaId = facturaId,
            Monto = monto,
            MetodoPago = MetodoPago.Tarjeta,
            Referencia = checkout.PaymentIntentId,
            Notas = "Pago marketplace confirmado por ONVO.",
            Fecha = clock.GetUtcNow().UtcDateTime
        });
        factura.MontoPagado += monto;
        factura.Estado = EstadoFactura.Pagada;
        db.AuditoriaLogs.Add(new AuditoriaLog
        {
            UsuarioNombre = "ONVO Webhook",
            Accion = "PagoMarketplaceConfirmado",
            Modulo = "Facturas",
            EntidadId = facturaId.ToString(),
            Detalle = $"checkout={checkout.Id};paymentIntent={checkout.PaymentIntentId};event={eventId ?? "consulta"}",
            Fecha = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new OnvoCheckoutResultado(facturaId, factura.Estado.ToString(), false);
    }
}
