using System.Text;
using System.Text.Json;
using ConstruApp.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/onvo/webhooks")]
public sealed class OnvoWebhookController(
    OnvoCheckoutReconciler reconciler,
    IOptions<OnvoMarketplaceOptions> options,
    TimeProvider clock,
    ILogger<OnvoWebhookController> logger) : ControllerBase
{
    private const int MaxWebhookBytes = 1_048_576;

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Recibir(CancellationToken ct)
    {
        var secret = options.Value.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret))
            return StatusCode(503, new { message = "El receptor de webhooks ONVO no está configurado." });

        string rawBody;
        try
        {
            rawBody = await LeerCuerpoLimitado(ct);
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(408, new { message = "El cuerpo del webhook no llegó completo." });
        }
        var signature = Request.Headers["X-Onvo-Signature"].ToString();
        if (!OnvoWebhookVerifier.Verificar(rawBody, signature, secret, clock.GetUtcNow()))
            return BadRequest(new { message = "Firma ONVO inválida." });

        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;
            var eventId = root.TryGetProperty("id", out var id) ? id.GetString() : null;
            var tipo = root.TryGetProperty("type", out var type) ? type.GetString() : null;

            if (tipo == "webhook_endpoint.test") return Ok(new { recibido = true });
            if (tipo != "checkout_session.succeeded") return Ok(new { recibido = true, ignorado = true });
            if (!root.TryGetProperty("data", out var data) ||
                !data.TryGetProperty("object", out var objeto) ||
                !objeto.TryGetProperty("id", out var checkoutId) ||
                string.IsNullOrWhiteSpace(checkoutId.GetString()))
                return BadRequest(new { message = "Evento ONVO incompleto." });

            var resultado = await reconciler.Reconciliar(checkoutId.GetString()!, null, eventId, ct);
            return Ok(new { recibido = true, facturaId = resultado.FacturaId, yaRegistrado = resultado.YaRegistrado });
        }
        catch (JsonException)
        {
            return BadRequest(new { message = "Evento ONVO inválido." });
        }
        catch (OnvoCheckoutException ex)
        {
            logger.LogWarning("ONVO webhook no pudo conciliarse: {Message}", ex.Message);
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (OnvoMarketplaceException ex)
        {
            logger.LogWarning("ONVO no permitió verificar el Checkout del webhook: {Message}", ex.Message);
            return StatusCode(ex.Status == System.Net.HttpStatusCode.ServiceUnavailable ? 503 : 502,
                new { message = "No fue posible verificar el Checkout con ONVO." });
        }
    }

    private async Task<string> LeerCuerpoLimitado(CancellationToken requestAborted)
    {
        if (Request.ContentLength is > MaxWebhookBytes)
            throw new InvalidDataException("El evento ONVO supera el tamaño permitido.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        await using var buffer = new MemoryStream(
            Request.ContentLength is > 0 ? checked((int)Request.ContentLength.Value) : 0);

        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await Request.Body.ReadAsync(chunk.AsMemory(), timeout.Token);
            if (read == 0) break;
            if (buffer.Length + read > MaxWebhookBytes)
                throw new InvalidDataException("El evento ONVO supera el tamaño permitido.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), timeout.Token);
            if (Request.ContentLength is not null && buffer.Length >= Request.ContentLength.Value) break;
        }

        if (Request.ContentLength is not null && buffer.Length != Request.ContentLength.Value)
            throw new InvalidDataException("El cuerpo del webhook llegó incompleto.");
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
    }
}
