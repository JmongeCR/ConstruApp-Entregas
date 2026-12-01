using System.Security.Cryptography;
using System.Text;

namespace ConstruApp.API.Services;

public static class OnvoWebhookVerifier
{
    public static bool Verificar(string rawBody, string signatureHeader, string secret,
        DateTimeOffset ahora, TimeSpan? tolerancia = null)
    {
        if (string.IsNullOrWhiteSpace(rawBody) || string.IsNullOrWhiteSpace(signatureHeader) ||
            string.IsNullOrWhiteSpace(secret)) return false;

        long? timestamp = null;
        var firmas = new List<string>();
        foreach (var parte in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var par = parte.Split('=', 2, StringSplitOptions.TrimEntries);
            if (par.Length != 2) continue;
            if (par[0] == "t" && long.TryParse(par[1], out var valor)) timestamp = valor;
            if (par[0] == "v1") firmas.Add(par[1]);
        }

        if (timestamp is null || Math.Abs(ahora.ToUnixTimeSeconds() - timestamp.Value) >
            (long)(tolerancia ?? TimeSpan.FromMinutes(5)).TotalSeconds) return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var esperada = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{rawBody}"));
        foreach (var candidata in firmas)
        {
            if (candidata.Length != 64) continue;
            byte[] recibida;
            try { recibida = Convert.FromHexString(candidata); }
            catch (FormatException) { continue; }
            if (CryptographicOperations.FixedTimeEquals(esperada, recibida)) return true;
        }
        return false;
    }
}
