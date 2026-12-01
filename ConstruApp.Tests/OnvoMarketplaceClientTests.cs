using System.Net;
using System.Text;
using ConstruApp.API.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ConstruApp.Tests;

public sealed class OnvoMarketplaceClientTests
{
    [Fact]
    public async Task CrearCuentaUsaLlavePrimariaYContratoOficial()
    {
        HttpRequestMessage? capturada = null;
        string? cuerpo = null;
        var handler = new Handler(async request =>
        {
            capturada = request;
            cuerpo = await request.Content!.ReadAsStringAsync();
            return Json(HttpStatusCode.Created,
                """{"id":"acct_1","mode":"test","status":"pending_onboarding","businessName":"Constructora Uno","marketplaceAppFee":5,"onboardingUrl":"https://onvopay.com/setup/test"}""");
        });
        var client = Crear(handler);

        var cuenta = await client.CrearCuenta("Constructora Uno", 5, default);

        Assert.Equal("acct_1", cuenta.Id);
        Assert.Equal("pending_onboarding", cuenta.Estado);
        Assert.Equal("Bearer", capturada!.Headers.Authorization!.Scheme);
        Assert.Equal("onvo_test_secret_key_prueba", capturada.Headers.Authorization.Parameter);
        Assert.Contains("\"businessName\":\"Constructora Uno\"", cuerpo);
        Assert.Contains("\"marketplaceAppFee\":5", cuerpo);
    }

    [Fact]
    public void BloqueaLlavesLiveSinHabilitacionExplicita()
    {
        var client = Crear(new Handler(_ => Task.FromResult(Json(HttpStatusCode.OK, "{}"))),
            "onvo_live_secret_key_prueba");
        Assert.False(client.Configurado);
        Assert.Contains("live", client.MotivoNoDisponible, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CrearCheckoutEnrutaACuentaConectadaYVinculaFactura()
    {
        string? cuerpo = null;
        var client = Crear(new Handler(async request =>
        {
            Assert.Equal("/v1/checkout/sessions/one-time-link", request.RequestUri!.AbsolutePath);
            cuerpo = await request.Content!.ReadAsStringAsync();
            return Json(HttpStatusCode.Created,
                """{"id":"checkout_1","url":"https://checkout.onvopay.com/pay/checkout_1","mode":"test"}""");
        }));

        var checkout = await client.CrearCheckout("acct_1", 42, "FAC-42", "Avance de obra", 1000m,
            "https://construapp.test/facturacion/42?onvo=success",
            "https://construapp.test/facturacion/42?onvo=cancel", default);

        Assert.Equal("checkout_1", checkout.Id);
        Assert.Contains("\"onBehalfOf\":\"acct_1\"", cuerpo);
        Assert.Contains("\"unitAmount\":100000", cuerpo);
        Assert.Contains("\"facturaId\":\"42\"", cuerpo);
    }

    private static OnvoMarketplaceClient Crear(HttpMessageHandler handler,
        string secret = "onvo_test_secret_key_prueba")
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.onvopay.com/v1/") };
        return new OnvoMarketplaceClient(http, Options.Create(new OnvoMarketplaceOptions
        {
            SecretKey = secret,
            BaseUrl = http.BaseAddress.ToString()
        }), NullLogger<OnvoMarketplaceClient>.Instance);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => responder(request);
    }
}
