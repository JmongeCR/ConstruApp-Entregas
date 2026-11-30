using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Services;

public sealed partial class Sprint4Service
{
    public async Task<object> Contenidos(bool administrar)
    {
        return administrar
            ? await db.ContenidosInformativos.OrderBy(c => c.Titulo).ToListAsync()
            : (object)await db.ContenidosInformativos.Where(c => c.Activo).OrderBy(c => c.Titulo)
                .Select(c => new { c.Id, c.Slug, c.Titulo }).ToListAsync();
    }
    public async Task<object> Contenido(string slug) => await db.ContenidosInformativos.Where(c => c.Activo && c.Slug == slug)
        .Select(c => new { c.Slug, c.Titulo, c.Texto }).SingleOrDefaultAsync()
        ?? throw new ReglaNegocioException(404, "Contenido no disponible.");
    public Task<object> GuardarContenido(ClaimsPrincipal u, int? id, ContenidoRequest r) => Mutar<object>(async () =>
    {
        Admin(u); var slug = Texto(r.Slug, 100, "Dirección");
        Exigir(Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$"), "Usá una dirección con letras minúsculas, números y guiones.");
        Exigir(!await db.ContenidosInformativos.AnyAsync(c => c.Slug == slug && c.Id != id), "Esa dirección ya está en uso.", 409);
        var c = id.HasValue ? await db.ContenidosInformativos.FindAsync(id.Value) : null;
        if (id.HasValue) { Exigir(c is not null, "Contenido no encontrado.", 404); Version(c!, r.Version);
            c!.HistorialJson = Historia(c.HistorialJson, new { fecha = Ahora, usuarioId = Id(u), c.Titulo, c.Texto, c.Activo, c.Slug }); }
        else { c = new ContenidoInformativo(); db.Add(c); }
        c!.Titulo = Texto(r.Titulo, 200, "Título"); c.Texto = Texto(r.Texto, 30000, "Contenido"); c.Slug = slug; c.Activo = r.Activo;
        Auditar(u, "GuardarContenido", "Contenido", id?.ToString() ?? slug);
        return new { message = "Contenido guardado." };
    });

    public async Task<object> Reclamos(ClaimsPrincipal u)
    {
        var uid = Id(u);
        return await db.Reclamos.Where(r => u.IsInRole("Admin") || r.AutorId == uid || r.ContraparteId == uid)
            .OrderBy(r => r.CreadoUtc).ToListAsync();
    }
    public Task<object> CrearReclamo(ClaimsPrincipal u, ReclamoRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(r.ProyectoId);
        Exigir(await Participa(p, u) && !u.IsInRole("Admin"), "Solo las partes del proyecto pueden presentar este reclamo.", 403);
        var constructor = await ConstructorUsuario(p.Id);
        var dias = await ParametroEntero("reclamos.plazo_dias");
        Exigir(dias.HasValue, "Administración debe configurar el plazo de resolución.", 503);
        var reclamo = new Reclamo { ProyectoId = p.Id, AutorId = Id(u),
            ContraparteId = p.ClienteId == Id(u) ? constructor : p.ClienteId,
            Tipo = Texto(r.Tipo, 100, "Tipo"), Descripcion = Texto(r.Descripcion, 3000, "Descripción"),
            Evidencia = Texto(r.Evidencia, 5000, "Evidencia o referencia de los documentos"),
            CreadoUtc = Ahora, VenceUtc = Ahora.AddDays(dias!.Value) };
        reclamo.HistorialJson = Historia("[]", new { fecha = Ahora, accion = "Creado", usuarioId = Id(u) });
        db.Add(reclamo);
        Avisar(reclamo.ContraparteId, p.Id, "reclamo_creado", "Reclamo registrado", reclamo.Descripcion);
        foreach (var admin in await db.Users.Where(x => x.Rol == Rol.Admin && x.Activo).Select(x => x.Id).ToListAsync())
            Avisar(admin, p.Id, "reclamo_creado", "Nuevo reclamo", reclamo.Descripcion);
        Auditar(u, "CrearReclamo", "Reclamos", p.Id.ToString());
        return new { message = "Reclamo registrado." };
    });
    public Task<object> ResolverReclamo(ClaimsPrincipal u, int id, ResolucionRequest r) => Mutar<object>(async () =>
    {
        Admin(u); var reclamo = await db.Reclamos.FindAsync(id) ?? throw new ReglaNegocioException(404, "Reclamo no encontrado.");
        Version(reclamo, r.Version); Exigir(reclamo.Estado != "Resuelto", "El reclamo ya está resuelto.", 409);
        reclamo.Resolucion = Texto(r.Resolucion, 3000, "Resolución");
        reclamo.AccionTomada = Texto(r.AccionTomada, 3000, "Acción tomada");
        var revision = Texto(r.RevisionEvidencias, 3000, "Revisión de evidencias");
        reclamo.Estado = "Resuelto"; reclamo.ResueltoUtc = Ahora;
        reclamo.HistorialJson = Historia(reclamo.HistorialJson, new { fecha = Ahora, accion = "Resuelto",
            usuarioId = Id(u), reclamo.Resolucion, reclamo.AccionTomada, revision });
        foreach (var uid in new[] { reclamo.AutorId, reclamo.ContraparteId }.Distinct())
            Avisar(uid, reclamo.ProyectoId, "reclamo_resuelto", "Reclamo resuelto", reclamo.Resolucion);
        Auditar(u, "ResolverReclamo", "Reclamos", id.ToString(), reclamo.Resolucion);
        return new { message = "Resolución registrada y partes notificadas." };
    });
    public Task<int> EscalarReclamos() => Mutar(async () =>
    {
        var vencidos = await db.Reclamos.Where(r => r.Estado == "Pendiente" && r.VenceUtc < Ahora).ToListAsync();
        var admins = await db.Users.Where(x => x.Rol == Rol.Admin && x.Activo).Select(x => x.Id).ToListAsync();
        foreach (var r in vencidos)
        {
            r.Estado = "Escalado";
            r.HistorialJson = Historia(r.HistorialJson, new { fecha = Ahora, accion = "Escalado", prioridad = "Alta" });
            foreach (var admin in admins) Avisar(admin, r.ProyectoId, "reclamo_escalado", "Prioridad alta: reclamo vencido",
                $"El reclamo #{r.Id} requiere atención.");
        }
        return vencidos.Count;
    });

    public async Task<object> Portafolios(ClaimsPrincipal u)
    {
        var uid = Id(u);
        return await db.PortafolioItems.Where(p => u.IsInRole("Admin") ||
            db.PerfilesConstructor.Any(c => c.Id == p.ConstructorId && c.UsuarioId == uid))
            .OrderBy(p => p.Fecha).Select(p => new { p.Id, p.ConstructorId, p.Titulo, p.Descripcion, p.ImagenUrl,
                p.EstadoRevision, p.MotivoRevision, p.Fecha, p.RevisadoUtc, p.HistorialJson, p.Version }).ToListAsync();
    }
    public async Task<object> PortafolioPublico(int cid) => await db.PortafolioItems
        .Where(p => p.ConstructorId == cid && p.EstadoRevision == "Aprobado").OrderByDescending(p => p.Fecha)
        .Select(p => new { p.Id, p.Titulo, p.Descripcion, p.ImagenUrl, verificado = true }).ToListAsync();
    public Task<object> EnviarPortafolio(ClaimsPrincipal u, int? id, PortafolioRequest r) => Mutar<object>(async () =>
    {
        var uid = Id(u); Exigir(u.IsInRole("Constructor"), "Se requiere un constructor.", 403);
        var perfil = await db.PerfilesConstructor.SingleOrDefaultAsync(p => p.UsuarioId == uid)
            ?? throw new ReglaNegocioException(404, "Perfil no encontrado.");
        var imagen = Texto(r.ImagenUrl, 500, "URL de evidencia");
        Exigir(Uri.TryCreate(imagen, UriKind.Absolute, out var url) && url.Scheme == "https",
            "Usá una dirección HTTPS para la evidencia del trabajo.");
        var item = id.HasValue ? await db.PortafolioItems.FindAsync(id.Value) : null;
        if (id.HasValue)
        {
            Exigir(item is not null, "Evidencia no encontrada.", 404);
            Exigir(item!.ConstructorId == perfil.Id, "No podés modificar otro portafolio.", 403); Version(item, r.Version);
            item.HistorialJson = Historia(item.HistorialJson, new { fecha = Ahora, item.Titulo, item.Descripcion,
                item.ImagenUrl, item.EstadoRevision, item.MotivoRevision });
        }
        else { item = new PortafolioItem { ConstructorId = perfil.Id }; db.Add(item); }
        item!.Titulo = Texto(r.Titulo, 200, "Título"); item.Descripcion = Texto(r.Descripcion, 1000, "Descripción");
        item.ImagenUrl = imagen; item.EstadoRevision = "Pendiente"; item.MotivoRevision = null;
        item.RevisadoUtc = null; item.RevisorId = null; item.Fecha = Ahora;
        Auditar(u, "EnviarPortafolio", "Portafolios", id?.ToString() ?? perfil.Id.ToString());
        return new { message = "Evidencia enviada para revisión." };
    });
    public Task<object> RevisarPortafolio(ClaimsPrincipal u, int id, DecisionPortafolioRequest r) => Mutar<object>(async () =>
    {
        Admin(u); var item = await db.PortafolioItems.FindAsync(id)
            ?? throw new ReglaNegocioException(404, "Portafolio no encontrado.");
        Version(item, r.Version); Exigir(item.EstadoRevision == "Pendiente", "El portafolio ya fue revisado.", 409);
        var motivo = r.Aprobar ? r.Motivo?.Trim() : Texto(r.Motivo, 1000, "Motivo de rechazo");
        item.EstadoRevision = r.Aprobar ? "Aprobado" : "Rechazado"; item.MotivoRevision = motivo;
        item.RevisadoUtc = Ahora; item.RevisorId = Id(u);
        item.HistorialJson = Historia(item.HistorialJson, new { fecha = Ahora, usuarioId = Id(u), item.EstadoRevision, motivo });
        var perfil = await db.PerfilesConstructor.FindAsync(item.ConstructorId);
        if (perfil is not null) Avisar(perfil.UsuarioId, null, "portafolio_revisado", "Portafolio revisado",
            r.Aprobar ? "La evidencia fue verificada y publicada." : $"Corregí y reenviá la evidencia: {motivo}");
        Auditar(u, "RevisarPortafolio", "Portafolios", id.ToString(), motivo);
        return new { message = r.Aprobar ? "Evidencia verificada y publicada." : "Rechazo registrado." };
    });

    // Only operational keys supported by this implementation are editable here.
    public static readonly Dictionary<string, (string? Inicial, decimal Min, decimal Max, bool Entero)> Definiciones = new()
    {
        ["negocio.comision_porcentaje"] = (null, 0, 100, false),
        ["negocio.max_pago_crc"] = (null, 1, 1000000000, false),
        ["reclamos.plazo_dias"] = (null, 1, 365, true),
        ["proyectos.max_propuestas"] = ("10", 1, 1000, true),
    };
    public async Task<object> Parametros()
    {
        var keys = Definiciones.Keys.Concat(Enum.GetNames<MetodoPago>().Select(n => $"pagos.{n}.habilitado")).ToArray();
        return await db.Configuraciones.Where(c => keys.Contains(c.Clave)).OrderBy(c => c.Clave)
            .Select(c => new { c.Clave, c.Valor, c.Descripcion, c.ValorOriginal, c.Version }).ToListAsync();
    }
    private async Task<string?> Parametro(string key) =>
        await db.Configuraciones.Where(c => c.Clave == key).Select(c => c.Valor).SingleOrDefaultAsync();
    private async Task<int?> ParametroEntero(string key) => int.TryParse(await Parametro(key), out var n) ? n : null;
    public async Task<bool> MetodoHabilitado(string metodo) =>
        Enum.TryParse<MetodoPago>(metodo, out var _) && await Parametro($"pagos.{metodo}.habilitado") != "false";
    public Task<object> GuardarParametro(ClaimsPrincipal u, string key, ParametroRequest r) => Mutar<object>(async () =>
    {
        Admin(u); var c = await db.Configuraciones.SingleOrDefaultAsync(c => c.Clave == key)
            ?? throw new ReglaNegocioException(404, "Parámetro no encontrado.");
        Version(c, r.Version);
        if (Definiciones.TryGetValue(key, out var d))
        {
            Exigir(decimal.TryParse(r.Valor, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) &&
                n >= d.Min && n <= d.Max && (!d.Entero || n == decimal.Truncate(n)) && decimal.Round(n, 2) == n,
                "Valor fuera de rango o formato inválido.");
        }
        else Exigir(Enum.GetNames<MetodoPago>().Any(n => key == $"pagos.{n}.habilitado") &&
            (r.Valor is "true" or "false"), "Parámetro no editable.");
        c.ValorOriginal ??= c.Valor; c.Valor = r.Valor; c.ModificadoPorId = Id(u); c.FechaModificacion = Ahora;
        Auditar(u, "ConfigurarParametro", "Configuracion", key, r.Valor);
        return new { message = "Parámetro aplicado a operaciones futuras." };
    });
    public Task<object> RestaurarParametros(ClaimsPrincipal u) => Mutar<object>(async () =>
    {
        Admin(u); var keys = Definiciones.Keys.Concat(Enum.GetNames<MetodoPago>().Select(n => $"pagos.{n}.habilitado")).ToArray();
        var valores = await db.Configuraciones.Where(c => keys.Contains(c.Clave)).ToListAsync();
        foreach (var c in valores)
        {
            c.Valor = c.ValorOriginal ?? ""; c.ModificadoPorId = Id(u); c.FechaModificacion = Ahora;
        }
        Auditar(u, "RestaurarParametros", "Configuracion", "General");
        return new { message = "Valores originales restaurados. Los valores sin configurar requieren configuración." };
    });
}

public sealed record ContenidoRequest(Guid Version, string Slug, string Titulo, string Texto, bool Activo);
public sealed record ReclamoRequest(int ProyectoId, string Tipo, string Descripcion, string Evidencia);
public sealed record ResolucionRequest(Guid Version, string Resolucion, string AccionTomada, string RevisionEvidencias);
public sealed record PortafolioRequest(Guid Version, string Titulo, string Descripcion, string ImagenUrl);
public sealed record DecisionPortafolioRequest(Guid Version, bool Aprobar, string? Motivo);
public sealed record ParametroRequest(Guid Version, string Valor);
