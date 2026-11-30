namespace ConstruApp.API.Services;

// Implement this port only after the provider confirms contractual custody and its API.
// A card authorization (requires_capture) is deliberately not a retained payment.
public sealed record RetencionVerificada(string Referencia, int ProyectoId, int ClienteId,
    int ConstructorUsuarioId, decimal Monto, string Moneda, DateTime RecibidoUtc, bool DineroRetenido);
public sealed record LiberacionVerificada(string Referencia, string TransaccionId, bool TransferenciaConfirmada);

public interface IProveedorCustodia
{
    bool Disponible { get; }
    string Motivo { get; }
    Task<RetencionVerificada> VerificarRetencion(string referencia, CancellationToken ct);
    Task<LiberacionVerificada> Liberar(string referencia, string claveIdempotencia, CancellationToken ct);
}

public sealed class CustodiaPendienteOnvo : IProveedorCustodia
{
    public bool Disponible => false;
    public string Motivo => "ONVO debe confirmar la custodia, sus plazos, las cuentas y el contrato de liberación. " +
        "Los enlaces de pago y las autorizaciones de tarjeta no acreditan dinero en custodia.";
    public Task<RetencionVerificada> VerificarRetencion(string referencia, CancellationToken ct) =>
        throw new ReglaNegocioException(503, Motivo);
    public Task<LiberacionVerificada> Liberar(string referencia, string claveIdempotencia, CancellationToken ct) =>
        throw new ReglaNegocioException(503, Motivo);
}
