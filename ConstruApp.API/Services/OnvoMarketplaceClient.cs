using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ConstruApp.API.Services;

public sealed class OnvoMarketplaceOptions
{
    public string BaseUrl { get; set; } = "https://api.onvopay.com/v1/";
    public string? SecretKey { get; set; }
    public bool PermitirModoLive { get; set; }
}

public sealed record OnvoCuentaConectada(
    string Id,
    string Modo,
    string Estado,
    string? NombreEmpresa,
    decimal ComisionPorcentaje,
    string? OnboardingUrl = null);

public interface IOnvoMarketplaceClient
{
    bool Configurado { get; }
    string MotivoNoDisponible { get; }
    Task<OnvoCuentaConectada> CrearCuenta(string nombreEmpresa, decimal comisionPorcentaje, CancellationToken ct);
    Task<OnvoCuentaConectada> ObtenerCuenta(string cuentaId, CancellationToken ct);
    Task<string> CrearEnlaceOnboarding(string cuentaId, CancellationToken ct);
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
