using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Services;

public sealed partial class Sprint4Service
{
    public async Task<object> Custodias(ClaimsPrincipal u)
    {
        var uid = Id(u);
        return await db.CustodiasPago.Where(c => u.IsInRole("Admin") || c.ClienteId == uid || c.ConstructorUsuarioId == uid)
            .OrderByDescending(c => c.RecibidoUtc).Select(c => new { c.Id, c.ProyectoId, c.Referencia, c.Monto, c.Moneda,
                c.Estado, c.ComisionPorcentaje, c.RecibidoUtc, c.LiberadoUtc, c.AvisadoUtc, c.Version }).ToListAsync();
    }

    public Task<object> ConfirmarCustodia(ClaimsPrincipal u, CustodiaRequest r, IProveedorCustodia proveedor, CancellationToken ct) =>
        Mutar<object>(async () =>
    {
        var p = await Proyecto(r.ProyectoId);
        Exigir(p.ClienteId == Id(u), "Solo el cliente puede verificar su pago.", 403);
        Exigir(p.Estado is EstadoProyecto.EnCurso or EstadoProyecto.Entregado, "El proyecto debe estar activo.", 409);
        Exigir(proveedor.Disponible, proveedor.Motivo, 503);
        var referencia = Texto(r.Referencia, 200, "Referencia");
        var anterior = await db.CustodiasPago.SingleOrDefaultAsync(c => c.Referencia == referencia);
        if (anterior is not null)
        {
            Exigir(anterior.ProyectoId == p.Id && anterior.ClienteId == Id(u), "Referencia no disponible.", 409);
            return new { message = "El pago ya fue verificado." };
        }
        var recibido = await proveedor.VerificarRetencion(referencia, ct);
        var constructor = await ConstructorUsuario(p.Id);
        Exigir(recibido.DineroRetenido && recibido.Referencia == referencia && recibido.ProyectoId == p.Id &&
            recibido.ClienteId == Id(u) && recibido.ConstructorUsuarioId == constructor &&
            recibido.Moneda == "CRC" && recibido.Monto > 0 && decimal.Round(recibido.Monto,2) == recibido.Monto &&
            recibido.RecibidoUtc <= Ahora, "La pasarela no confirmó una retención válida para este proyecto.", 409);
        Exigir(decimal.TryParse(await Parametro("negocio.max_pago_crc"),
            System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var limite) &&
            recibido.Monto <= limite, "Configurá un límite válido antes de recibir pagos.", 503);
        Exigir(decimal.TryParse(await Parametro("negocio.comision_porcentaje"),
            System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var comision) &&
            comision is >= 0 and <= 100, "Configurá la comisión antes de recibir pagos.", 503);
        var item = new CustodiaPago { ProyectoId = p.Id, ClienteId = p.ClienteId, ConstructorUsuarioId = constructor,
            Referencia = referencia, Monto = recibido.Monto, Moneda = recibido.Moneda,
            ComisionPorcentaje = comision, Simulado = false, RecibidoUtc = recibido.RecibidoUtc };
        db.Add(item);
        Avisar(constructor, p.Id, "custodia_recibida", "Pago retenido por la pasarela",
            $"Se verificó un pago de CRC {item.Monto:N2}, pendiente de aceptación del cliente.");
        Auditar(u, "VerificarCustodia", "Custodia", referencia);
        return new { message = "Retención confirmada por la pasarela." };
    });

    public Task<object> LiberarCustodia(ClaimsPrincipal u, int id, VersionRequest r, IProveedorCustodia proveedor, CancellationToken ct) =>
        Mutar<object>(async () =>
    {
        var c = await db.CustodiasPago.FindAsync(id) ?? throw new ReglaNegocioException(404, "Pago no encontrado.");
        Exigir(c.ClienteId == Id(u), "Solo el cliente puede solicitar la liberación.", 403);
        if (c.Estado == "Liberado") return new { message = "La liberación ya fue confirmada." };
        Version(c, r.Version);
        var p = await Proyecto(c.ProyectoId);
        Exigir(p.Estado == EstadoProyecto.Completado && p.AprobadoUtc.HasValue, "Primero debe aprobarse el trabajo.", 409);
        Exigir(!await db.Reclamos.AnyAsync(x => x.ProyectoId == p.Id && x.Estado != "Resuelto"),
            "Existe un reclamo pendiente; no se puede liberar el pago.", 409);
        Exigir(c.Estado == "Retenido" && proveedor.Disponible, proveedor.Motivo, 503);
        // The stable key must be honored by the provider even if a previous response was lost.
        var confirmacion = await proveedor.Liberar(c.Referencia, $"construapp-custodia-{c.Id}", ct);
        Exigir(confirmacion.Referencia == c.Referencia && confirmacion.TransferenciaConfirmada &&
            !string.IsNullOrWhiteSpace(confirmacion.TransaccionId), "La pasarela aún no confirmó la liberación.", 502);
        c.Estado = "Liberado"; c.LiberadoUtc = Ahora;
        db.Add(new MovimientoCustodia { CustodiaId = c.Id, Accion = "Liberado", Monto = c.Monto, FechaUtc = Ahora });
        Avisar(c.ConstructorUsuarioId, p.Id, "custodia_liberada", "Fondos liberados", $"La pasarela confirmó la liberación de CRC {c.Monto:N2}.");
        Auditar(u, "LiberarCustodia", "Custodia", c.Id.ToString(), confirmacion.TransaccionId);
        return new { message = "Liberación confirmada por la pasarela." };
    });

    public Task<int> AvisarCustodiasInactivas() => Mutar(async () =>
    {
        var limite = Ahora.AddDays(-15);
        var items = await db.CustodiasPago.Where(c => c.Estado == "Retenido" && c.AvisadoUtc == null &&
            c.RecibidoUtc < limite && !db.RevisionesEntrega.Any(r => r.ProyectoId == c.ProyectoId &&
                (r.Accion == "Aprobado" || r.Accion == "Rechazado") && r.FechaUtc >= c.RecibidoUtc)).ToListAsync();
        foreach (var c in items)
        {
            c.AvisadoUtc = Ahora;
            foreach (var uid in new[] { c.ClienteId, c.ConstructorUsuarioId }.Distinct())
                Avisar(uid, c.ProyectoId, "custodia_inactiva", "Acción requerida sobre el pago",
                    "Pasaron más de quince días sin aprobación ni rechazo. Revisá la entrega o contactá a soporte.");
        }
        return items.Count;
    });
}
public sealed record CustodiaRequest(int ProyectoId, string Referencia);
