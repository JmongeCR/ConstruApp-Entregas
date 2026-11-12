using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/facturas/{facturaId:int}/onvo")]
[Authorize]
public sealed class OnvoPagosController(
    IUnitOfWork uow,
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<OnvoPagosController> logger) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // POST api/facturas/{facturaId}/onvo/iniciar
    [HttpPost("iniciar")]
    public async Task<IActionResult> Iniciar(int facturaId, CancellationToken ct)
    {
        var factura = await uow.Facturas.GetByIdAsync(facturaId);
        if (factura is null) return NotFound(new { message = "Factura no encontrada." });

        if (factura.Estado == EstadoFactura.Pagada || factura.Estado == EstadoFactura.Cancelada)
            return BadRequest(new { message = "Esta factura no admite pagos." });

        var proyecto = await uow.Proyectos.GetByIdAsync(factura.ProyectoId);
        if (proyecto?.ClienteId != UserId) return Forbid();
        if (!await TarjetaHabilitada()) return BadRequest(new { message = "El pago con tarjeta está deshabilitado." });
        var saldo = factura.Saldo;
        var maximo = (await uow.Configuraciones.FindAsync(c => c.Clave == "negocio.max_pago_crc")).FirstOrDefault()?.Valor;
        if (decimal.TryParse(maximo, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var limite) && saldo > limite)
            return BadRequest(new { message = "La factura supera el límite por pago configurado." });
        if (saldo <= 0) return BadRequest(new { message = "La factura ya está saldada." });

        // Obtener claves ONVO del constructor que emitió la factura
        var perfil = await uow.PerfilesConstructor.GetByIdAsync(factura.ConstructorId);
        if (perfil is null) return StatusCode(503, new { message = "Perfil del constructor no encontrado." });

        var secretKey = Descifrar(perfil.OnvoSecretKeyEncriptado);
        var publicKey = perfil.OnvoPublicKey;

        if (string.IsNullOrWhiteSpace(secretKey) || string.IsNullOrWhiteSpace(publicKey))
            return StatusCode(503, new { message = "El constructor no ha configurado su pasarela de pagos. Contactá al constructor para coordinar el pago." });

        // Crear Payment Link en ONVO
        using var http = httpFactory.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(20);
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.onvopay.com/v1/payment-links");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
        req.Content = JsonContent.Create(new
        {
            metadata = new { facturaId = facturaId.ToString() },
            lineItems = new[]
            {
                new {
                    priceData = new {
                        type       = "one_time",
                        currency   = "CRC",
                        unitAmount = (long)Math.Round(saldo * 100),
                        productData = new {
                            name        = $"Factura {factura.Numero}",
                            description = factura.Concepto ?? factura.Numero,
                        },
                    },
                    quantity = 1,
                }
            },
        });

        try
        {
            using var res = await http.SendAsync(req, ct);
            var rawBody = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
            {
                logger.LogWarning("ONVO devolvió {Status} al crear el enlace.", (int)res.StatusCode);
                return StatusCode(502, new { message = "Error al conectar con la pasarela de pagos. Intentá de nuevo." });
            }


            var link = System.Text.Json.JsonSerializer.Deserialize<OnvoLinkResponse>(rawBody, System.Text.Json.JsonSerializerOptions.Web);
            if (link?.Url is null) return StatusCode(502, new { message = "Respuesta inválida de la pasarela." });

            return Ok(new { url = link.Url, linkId = link.Id });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error al llamar ONVO para factura {Id}.", facturaId);
            return StatusCode(503, new { message = "Pasarela de pagos no disponible. Intentá más tarde." });
        }
    }

    // POST api/facturas/{facturaId}/onvo/confirmar
    [HttpPost("confirmar")]
    public async Task<IActionResult> Confirmar(int facturaId, ConfirmarPagoRequest body,
        [FromServices] AppDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.PaymentLinkId) || body.PaymentLinkId.Length > 200 || string.IsNullOrWhiteSpace(body.PaymentIntentId) || body.PaymentIntentId.Length > 200)
            return BadRequest(new { message = "Se requiere la referencia del pago para verificarlo con ONVO." });
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var factura = await uow.Facturas.GetByIdAsync(facturaId);
        if (factura is null) return NotFound();
        var proyecto = await uow.Proyectos.GetByIdAsync(factura.ProyectoId);
        if (proyecto?.ClienteId != UserId) return Forbid();
        if (await uow.PagosFactura.ExistsAsync(p => p.Referencia == body.PaymentIntentId && p.FacturaId == facturaId))
            return Ok(new { message = "Pago ya verificado." });
        if (factura.Estado is EstadoFactura.Cancelada or EstadoFactura.Pagada || factura.Saldo <= 0)
            return BadRequest(new { message = "La factura no admite este pago." });
        if (!await TarjetaHabilitada()) return BadRequest(new { message = "El pago con tarjeta está deshabilitado." });
        var perfil = await uow.PerfilesConstructor.GetByIdAsync(factura.ConstructorId);
        var secret = Descifrar(perfil?.OnvoSecretKeyEncriptado);
        if (string.IsNullOrWhiteSpace(secret)) return StatusCode(503, new { message = "La pasarela no está configurada." });
        using var http = httpFactory.CreateClient(); http.Timeout = TimeSpan.FromSeconds(20);
        using var consulta = new HttpRequestMessage(HttpMethod.Get,
            "https://api.onvopay.com/v1/payment-intents/" + Uri.EscapeDataString(body.PaymentIntentId));
        consulta.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        System.Text.Json.JsonElement confirmado;
        try
        {
            using var respuesta = await http.SendAsync(consulta, ct);
            if (!respuesta.IsSuccessStatusCode) return StatusCode(502, new { message = "ONVO no pudo verificar este pago." });
            confirmado = await respuesta.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        { return StatusCode(503, new { message = "No se pudo consultar ONVO. No se registró el pago." }); }
        bool Igual(string key, string valor) => confirmado.TryGetProperty(key, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String && v.GetString() == valor;
        if (!Igual("id", body.PaymentIntentId) || !Igual("status", "succeeded") || !Igual("currency", "CRC") ||
            !confirmado.TryGetProperty("amount", out var monto) ||
            !monto.TryGetDecimal(out var centimos) || centimos != factura.Saldo * 100 ||
            !confirmado.TryGetProperty("receivedAmount", out var recibido) || !recibido.TryGetDecimal(out var neto) || neto != centimos)
            return Conflict(new { message = "ONVO no confirmó un pago completo con las referencias, monto y moneda esperados." });
        // A matching invoice binding must have been attached by the server that created the payment.
        if (!confirmado.TryGetProperty("metadata", out var metadata) || !metadata.TryGetProperty("facturaId", out var vinculada) ||
            vinculada.ToString() != facturaId.ToString())
            return Conflict(new { message = "El pago no tiene una vinculación verificable con esta factura." });
        var pago = new PagoFactura { FacturaId = facturaId, Monto = factura.Saldo, MetodoPago = MetodoPago.Tarjeta,
            Referencia = body.PaymentIntentId, Notas = "Pago confirmado por consulta del servidor a ONVO; no acredita custodia.", Fecha = DateTime.UtcNow };
        factura.MontoPagado += pago.Monto; factura.Estado = EstadoFactura.Pagada;
        await uow.PagosFactura.AddAsync(pago);
        await uow.AuditoriaLogs.AddAsync(new AuditoriaLog { UsuarioId = UserId, Accion = "VerificarPagoOnvo",
            Modulo = "Facturas", EntidadId = facturaId.ToString(), Detalle = body.PaymentIntentId });
        await uow.SaveChangesAsync(); if (tx is not null) await tx.CommitAsync(ct);
        return Ok(new { message = "Pago verificado con ONVO. Este cobro no representa una custodia.", estado = factura.Estado.ToString() });
    }

    private async Task<bool> TarjetaHabilitada() =>
        !(await uow.Configuraciones.FindAsync(c => c.Clave == "pagos.Tarjeta.habilitado")).Any(c => c.Valor == "false");

    // ── Cifrado simétrico simple con clave de config ───────────────────────────
    private string Cifrar(string plain)
    {
        var key = ObtenerClaveAes();
        using var aes = System.Security.Cryptography.Aes.Create();
        aes.Key = key;
        aes.GenerateIV();
        using var enc = aes.CreateEncryptor();
        var bytes = Encoding.UTF8.GetBytes(plain);
        var cipher = enc.TransformFinalBlock(bytes, 0, bytes.Length);
        var result = new byte[aes.IV.Length + cipher.Length];
        aes.IV.CopyTo(result, 0);
        cipher.CopyTo(result, aes.IV.Length);
        return Convert.ToBase64String(result);
    }

    private string? Descifrar(string? cipherB64)
    {
        if (string.IsNullOrWhiteSpace(cipherB64)) return null;
        try
        {
            var key = ObtenerClaveAes();
            var data = Convert.FromBase64String(cipherB64);
            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = key;
            var iv = data[..16];
            var cipher = data[16..];
            aes.IV = iv;
            using var dec = aes.CreateDecryptor();
            var plain = dec.TransformFinalBlock(cipher, 0, cipher.Length);
            return Encoding.UTF8.GetString(plain);
        }
        catch { return null; }
    }

    private byte[] ObtenerClaveAes()
    {
        var raw = config["Encryption:Key"] ?? "ConstruApp2026!!ConstruApp2026!!";
        return Encoding.UTF8.GetBytes(raw.PadRight(32)[..32]);
    }

    private sealed record OnvoLinkResponse(string? Id, string? Url);
    public sealed record ConfirmarPagoRequest(string PaymentLinkId, string? PaymentIntentId = null);
    public sealed record LlavesOnvoRequest(string? SecretKey, string? PublicKey);
}
