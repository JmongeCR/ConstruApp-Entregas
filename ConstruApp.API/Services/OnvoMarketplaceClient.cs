using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ConstruApp.API.Services;

public sealed class OnvoMarketplaceOptions
{
    public string BaseUrl { get; set; } = "https://api.onvopay.com/v1/";
    public string? SecretKey { get; set; }
    public string? WebhookSecret { get; set; }
    public bool PermitirModoLive { get; set; }
}

public sealed record OnvoCuentaConectada(
    string Id,
    string Modo,
    string Estado,
    string? NombreEmpresa,
    decimal ComisionPorcentaje,
    string? OnboardingUrl = null);

public sealed record OnvoCheckoutCreado(string Id, string Url, string Modo);

public sealed record OnvoCheckoutVerificado(
    string Id,
    string Modo,
    string Estado,
    string EstadoPago,
    long MontoTotal,
    string Moneda,
    string? PaymentIntentId,
    string? CuentaConectadaId,
    IReadOnlyDictionary<string, string> Metadata);

public interface IOnvoMarketplaceClient
{
    bool Configurado { get; }
    string MotivoNoDisponible { get; }
    Task<OnvoCuentaConectada> CrearCuenta(string nombreEmpresa, decimal comisionPorcentaje, CancellationToken ct);
    Task<OnvoCuentaConectada> ObtenerCuenta(string cuentaId, CancellationToken ct);
    Task<string> CrearEnlaceOnboarding(string cuentaId, CancellationToken ct);
    Task<OnvoCheckoutCreado> CrearCheckout(
        string cuentaId, int facturaId, string numeroFactura, string descripcion,
        decimal montoCrc, string successUrl, string cancelUrl, CancellationToken ct);
    Task<OnvoCheckoutVerificado> ObtenerCheckout(string checkoutId, CancellationToken ct);
}

public sealed class OnvoMarketplaceClient(
    HttpClient http,
    IOptions<OnvoMarketplaceOptions> options,
    ILogger<OnvoMarketplaceClient> logger) : IOnvoMarketplaceClient
{
    private readonly OnvoMarketplaceOptions _options = options.Value;

    public bool Configurado => ValidarConfiguracion() is null;
    public string MotivoNoDisponible => ValidarConfiguracion() ?? string.Empty;

    public async Task<OnvoCuentaConectada> CrearCuenta(
        string nombreEmpresa,
        decimal comisionPorcentaje,
        CancellationToken ct)
    {
        ExigirConfiguracion();
        using var request = CrearRequest(HttpMethod.Post, "connected-accounts");
        request.Content = JsonContent.Create(new
        {
            businessName = nombreEmpresa,
            marketplaceAppFee = comisionPorcentaje
        });
        using var response = await Enviar(request, ct);
        return await LeerCuenta(response, ct);
    }

    public async Task<OnvoCuentaConectada> ObtenerCuenta(string cuentaId, CancellationToken ct)
    {
        ExigirConfiguracion();
        using var request = CrearRequest(HttpMethod.Get, "connected-accounts/" + Uri.EscapeDataString(cuentaId));
        using var response = await Enviar(request, ct);
        return await LeerCuenta(response, ct);
    }

    public async Task<string> CrearEnlaceOnboarding(string cuentaId, CancellationToken ct)
    {
        ExigirConfiguracion();
        using var request = CrearRequest(HttpMethod.Post,
            "connected-accounts/" + Uri.EscapeDataString(cuentaId) + "/onboarding-link");
        using var response = await Enviar(request, ct);
        var json = await LeerJson(response, ct);
        if (!json.TryGetProperty("onboardingUrl", out var url) || string.IsNullOrWhiteSpace(url.GetString()))
            throw new OnvoMarketplaceException(HttpStatusCode.BadGateway, null,
                "ONVO no devolvió el enlace de onboarding esperado.");
        return url.GetString()!;
    }

    public async Task<OnvoCheckoutCreado> CrearCheckout(
        string cuentaId, int facturaId, string numeroFactura, string descripcion,
        decimal montoCrc, string successUrl, string cancelUrl, CancellationToken ct)
    {
        ExigirConfiguracion();
        if (string.IsNullOrWhiteSpace(cuentaId)) throw new ArgumentException("La cuenta conectada es requerida.", nameof(cuentaId));
        if (montoCrc <= 0) throw new ArgumentOutOfRangeException(nameof(montoCrc));
        if (!Uri.TryCreate(successUrl, UriKind.Absolute, out var success) || success.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("La URL de retorno debe usar HTTPS.", nameof(successUrl));
        if (!Uri.TryCreate(cancelUrl, UriKind.Absolute, out var cancel) || cancel.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("La URL de cancelación debe usar HTTPS.", nameof(cancelUrl));

        var centimos = checked((long)Math.Round(montoCrc * 100m, MidpointRounding.AwayFromZero));
        using var request = CrearRequest(HttpMethod.Post, "checkout/sessions/one-time-link");
        request.Content = JsonContent.Create(new
        {
            onBehalfOf = cuentaId,
            lineItems = new[]
            {
                new { quantity = 1, unitAmount = centimos, currency = "CRC", description = descripcion }
            },
            redirectUrl = successUrl,
            cancelUrl,
            metadata = new Dictionary<string, string>
            {
                ["facturaId"] = facturaId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["numeroFactura"] = numeroFactura
            }
        });
        using var response = await Enviar(request, ct);
        var json = await LeerJson(response, ct);
        string Requerido(string nombre) => json.TryGetProperty(nombre, out var value) &&
            value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!
                : throw new OnvoMarketplaceException(HttpStatusCode.BadGateway, null,
                    $"ONVO omitió el campo {nombre}.");
        return new OnvoCheckoutCreado(Requerido("id"), Requerido("url"),
            json.TryGetProperty("mode", out var mode) ? mode.GetString() ?? "test" : "test");
    }

    public async Task<OnvoCheckoutVerificado> ObtenerCheckout(string checkoutId, CancellationToken ct)
    {
        ExigirConfiguracion();
        using var request = CrearRequest(HttpMethod.Get,
            "checkout/sessions/" + Uri.EscapeDataString(checkoutId));
        using var response = await Enviar(request, ct);
        var json = await LeerJson(response, ct);
        string Texto(string nombre) => json.TryGetProperty(nombre, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty : string.Empty;
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        if (json.TryGetProperty("metadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
            foreach (var item in meta.EnumerateObject())
                if (item.Value.ValueKind == JsonValueKind.String && item.Value.GetString() is { } value)
                    metadata[item.Name] = value;

        return new OnvoCheckoutVerificado(
            Texto("id"), Texto("mode"), Texto("status"), Texto("paymentStatus"),
            json.TryGetProperty("amountTotal", out var amount) && amount.TryGetInt64(out var total) ? total : 0,
            Texto("currency"), Texto("paymentIntentId"), Texto("onBehalfOfId"), metadata);
    }

    private HttpRequestMessage CrearRequest(HttpMethod method, string relativeUrl)
    {
        var request = new HttpRequestMessage(method, relativeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SecretKey);
        return request;
    }

    private async Task<HttpResponseMessage> Enviar(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(request, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new OnvoMarketplaceException(HttpStatusCode.ServiceUnavailable, null,
                "ONVO no respondió dentro del tiempo permitido.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "No fue posible conectar con ONVO Marketplace.");
            throw new OnvoMarketplaceException(HttpStatusCode.ServiceUnavailable, null,
                "ONVO Marketplace no está disponible temporalmente.");
        }
    }

    private async Task<OnvoCuentaConectada> LeerCuenta(HttpResponseMessage response, CancellationToken ct)
    {
        var json = await LeerJson(response, ct);
        string Requerido(string nombre) => json.TryGetProperty(nombre, out var value) &&
            value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!
                : throw new OnvoMarketplaceException(HttpStatusCode.BadGateway, null,
                    $"ONVO omitió el campo {nombre}.");

        return new OnvoCuentaConectada(
            Requerido("id"),
            Requerido("mode"),
            Requerido("status"),
            json.TryGetProperty("businessName", out var nombre) ? nombre.GetString() : null,
            json.TryGetProperty("marketplaceAppFee", out var fee) && fee.TryGetDecimal(out var valor) ? valor : 0,
            json.TryGetProperty("onboardingUrl", out var onboarding) ? onboarding.GetString() : null);
    }

    private async Task<JsonElement> LeerJson(HttpResponseMessage response, CancellationToken ct)
    {
        JsonElement json;
        try
        {
            json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "ONVO devolvió una respuesta JSON inválida con estado {Status}.", (int)response.StatusCode);
            throw new OnvoMarketplaceException(HttpStatusCode.BadGateway, null, "Respuesta inválida de ONVO.");
        }

        if (response.IsSuccessStatusCode) return json;
        var codigo = json.TryGetProperty("code", out var code) ? code.GetString() : null;
        logger.LogWarning("ONVO Marketplace respondió {Status} ({Code}).", (int)response.StatusCode, codigo ?? "sin-codigo");
        throw new OnvoMarketplaceException(response.StatusCode, codigo, "ONVO rechazó la operación de Marketplace.");
    }

    private void ExigirConfiguracion()
    {
        var motivo = ValidarConfiguracion();
        if (motivo is not null) throw new OnvoMarketplaceException(HttpStatusCode.ServiceUnavailable, null, motivo);
    }

    private string? ValidarConfiguracion()
    {
        if (string.IsNullOrWhiteSpace(_options.SecretKey))
            return "Configurá Onvo:Marketplace:SecretKey en el servidor.";
        if (!_options.SecretKey.StartsWith("onvo_test_secret_key_", StringComparison.Ordinal) &&
            !_options.SecretKey.StartsWith("onvo_live_secret_key_", StringComparison.Ordinal))
            return "La llave configurada no tiene un prefijo secreto válido de ONVO.";
        if (_options.SecretKey.StartsWith("onvo_live_", StringComparison.Ordinal) && !_options.PermitirModoLive)
            return "El modo live de ONVO está bloqueado hasta completar la aprobación operativa.";
        if (!Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return "Onvo:Marketplace:BaseUrl debe ser una URL HTTPS absoluta.";
        return null;
    }
}

public sealed class OnvoMarketplaceException(HttpStatusCode status, string? codigo, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string? Codigo { get; } = codigo;
}
