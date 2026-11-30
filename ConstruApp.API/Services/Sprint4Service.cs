using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ConstruApp.API.Services;

public sealed class ReglaNegocioException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed partial class Sprint4Service(AppDbContext db, TimeProvider clock)
{
    public DateTime Ahora => clock.GetUtcNow().UtcDateTime;
    public static int Id(ClaimsPrincipal u) => int.TryParse(u.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0
        ? id : throw new ReglaNegocioException(403, "Sesión inválida.");
    public static void Exigir(bool condicion, string mensaje, int status = 400)
    { if (!condicion) throw new ReglaNegocioException(status, mensaje); }
    public static string Texto(string? valor, int max, string nombre)
    {
        Exigir(!string.IsNullOrWhiteSpace(valor) && valor.Trim().Length <= max, $"{nombre}: ingresá entre 1 y {max} caracteres.");
        return valor!.Trim();
    }
    public static void Version(IVersionada entidad, Guid version) =>
        Exigir(entidad.Version == version, "Los datos cambiaron. Actualizá y revisá antes de guardar.", 409);
    public static void Admin(ClaimsPrincipal u) => Exigir(u.IsInRole("Admin"), "Esta acción requiere administración.", 403);
    public static readonly string[] CategoriasNotificacion =
        ["proyectos", "propuestas", "chat", "facturacion", "avances", "ordenesCambio", "cronograma", "documentos", "sistema"];

    public async Task<T> Mutar<T>(Func<Task<T>> operacion)
    {
        // Reads and writes share a serializable transaction on SQL Server.
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null;
        var resultado = await operacion();
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
        return resultado;
    }
    private void Auditar(ClaimsPrincipal u, string accion, string modulo, string entidad, string? detalle = null) =>
        db.AuditoriaLogs.Add(new AuditoriaLog { UsuarioId = Id(u), UsuarioNombre = u.FindFirstValue("nombre") ?? "",
            Accion = accion, Modulo = modulo, EntidadId = entidad, Detalle = detalle, Fecha = Ahora });
    private void Avisar(int usuarioId, int? proyectoId, string tipo, string titulo, string mensaje, string? url = null) =>
        db.Notificaciones.Add(new Notificacion { UsuarioId = usuarioId, ProyectoId = proyectoId, Tipo = tipo,
            Titulo = titulo, Mensaje = mensaje, UrlDestino = url ?? "/operaciones", FechaCreacion = Ahora });
    private async Task<Proyecto> Proyecto(int id) => await db.Proyectos.FindAsync(id)
        ?? throw new ReglaNegocioException(404, "Proyecto no encontrado.");
    private async Task<Propuesta> Contrato(int pid) => await db.Propuestas.SingleOrDefaultAsync(p =>
        p.ProyectoId == pid && (p.Estado == EstadoPropuesta.Aceptada || p.Estado == EstadoPropuesta.Finalizada))
        ?? throw new ReglaNegocioException(409, "El proyecto no tiene una propuesta contratada.");
    private async Task<int> ConstructorUsuario(int pid) =>
        (await db.PerfilesConstructor.FindAsync((await Contrato(pid)).ConstructorId))?.UsuarioId
        ?? throw new ReglaNegocioException(409, "Constructor no disponible.");
    private async Task<bool> Participa(Proyecto p, ClaimsPrincipal u) =>
        u.IsInRole("Admin") || p.ClienteId == Id(u) ||
        (u.IsInRole("Constructor") && await db.Propuestas.AnyAsync(a => a.ProyectoId == p.Id &&
            (a.Estado == EstadoPropuesta.Aceptada || a.Estado == EstadoPropuesta.Finalizada) &&
            db.PerfilesConstructor.Any(c => c.Id == a.ConstructorId && c.UsuarioId == Id(u))));

    public async Task<object> MisProyectos(ClaimsPrincipal u)
    {
        var uid = Id(u);
        return await db.Proyectos.Where(p => u.IsInRole("Admin") || p.ClienteId == uid ||
            db.Propuestas.Any(a => a.ProyectoId == p.Id &&
            (a.Estado == EstadoPropuesta.Aceptada || a.Estado == EstadoPropuesta.Finalizada) &&
            db.PerfilesConstructor.Any(c => c.Id == a.ConstructorId && c.UsuarioId == uid)))
            .OrderByDescending(p => p.Id).Select(p => new { p.Id, p.Titulo, p.ClienteId, p.Estado,
                p.EntregadoUtc, p.AprobadoUtc, p.Version, p.CategoriaObraId }).ToListAsync();
    }

    public async Task<object> Preferencias(ClaimsPrincipal u)
    {
        var p = await db.PreferenciasUsuarios.FindAsync(Id(u));
        return new { ocultarDatosPersonales = p?.OcultarDatosPersonales ?? false, version = p?.Version ?? Guid.Empty,
            notificaciones = CompletarPreferencias(p?.NotificacionesJson) };
    }
    private static Dictionary<string,bool> CompletarPreferencias(string? json)
    {
        var valores = JsonSerializer.Deserialize<Dictionary<string,bool>>(json ?? "{}") ?? [];
        return CategoriasNotificacion.ToDictionary(k => k, k => valores.GetValueOrDefault(k, true));
    }
    public Task<object> GuardarPreferencias(ClaimsPrincipal u, PreferenciasRequest r) => Mutar<object>(async () =>
    {
        Exigir(r.Notificaciones is not null && r.Notificaciones.Count == CategoriasNotificacion.Length &&
            r.Notificaciones.Keys.All(CategoriasNotificacion.Contains), "Enviá todas las preferencias válidas.");
        var p = await db.PreferenciasUsuarios.FindAsync(Id(u));
        if (p is null) { Exigir(r.Version == Guid.Empty, "Actualizá las preferencias.", 409);
            p = new PreferenciasUsuario { Id = Id(u) }; db.Add(p); }
        else Version(p, r.Version);
        p.OcultarDatosPersonales = r.OcultarDatosPersonales;
        p.NotificacionesJson = JsonSerializer.Serialize(r.Notificaciones);
        Auditar(u, "GuardarPreferencias", "Privacidad", Id(u).ToString());
        return new { message = "Preferencias guardadas." };
    });

    public Task<object> Entregar(ClaimsPrincipal u, int pid, VersionRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(pid); Version(p, r.Version);
        Exigir(u.IsInRole("Constructor") && await ConstructorUsuario(pid) == Id(u),
            "Solo el constructor contratado puede entregar esta obra.", 403);
        Exigir(p.Estado == EstadoProyecto.EnCurso, "La obra debe estar en curso.", 409);
        var fases = await db.FasesProyecto.Where(f => f.ProyectoId == pid).ToListAsync();
        var faseIds = fases.Select(f => f.Id).ToArray();
        Exigir(!await db.TareasFase.AnyAsync(t => faseIds.Contains(t.FaseId) && !t.Completada) &&
            fases.All(f => f.Estado is EstadoFase.Completada or EstadoFase.Cancelada),
            "Hay fases o tareas pendientes.");
        Exigir(fases.Any(f => f.Estado == EstadoFase.Completada) ||
            await db.AvancesObra.AnyAsync(a => a.ProyectoId == pid && a.PorcentajeAvance == 100),
            "Registrá un avance del 100 % o las fases completas antes de entregar.");
        p.Estado = EstadoProyecto.Entregado; p.EntregadoUtc = Ahora;
        db.Add(new RevisionEntrega { ProyectoId = pid, UsuarioId = Id(u), Accion = "Entregado", FechaUtc = Ahora });
        Avisar(p.ClienteId, pid, "proyecto_finalizado", "Obra lista para revisión",
            $"El constructor entregó «{p.Titulo}». Revisá el trabajo para aprobarlo o solicitar correcciones.");
        Auditar(u, "EntregarObra", "Proyectos", pid.ToString());
        return new { message = "Obra entregada para revisión del cliente." };
    });

    public Task<object> Rechazar(ClaimsPrincipal u, int pid, RevisionRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(pid); Exigir(p.ClienteId == Id(u), "Solo el cliente puede rechazar el trabajo.", 403);
        Version(p, r.Version); Exigir(p.Estado == EstadoProyecto.Entregado, "La obra debe estar entregada.", 409);
        var motivo = Texto(r.Comentario, 3000, "Motivo del rechazo");
        p.Estado = EstadoProyecto.EnCurso; p.EntregadoUtc = null;
        db.Add(new RevisionEntrega { ProyectoId = pid, UsuarioId = Id(u), Accion = "Rechazado",
            Comentario = motivo, FechaUtc = Ahora });
        Avisar(await ConstructorUsuario(pid), pid, "trabajo_rechazado", "Correcciones solicitadas", motivo);
        Auditar(u, "RechazarTrabajo", "Proyectos", pid.ToString(), motivo);
        return new { message = "Observaciones registradas. La obra vuelve a estar en curso." };
    });

    // Shared integration contract for HU-032: approval must precede letters and payment release.
    public Task<object> Aprobar(ClaimsPrincipal u, int pid, RevisionRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(pid); Exigir(p.ClienteId == Id(u), "Solo el cliente puede aprobar.", 403);
        Version(p, r.Version); Exigir(p.Estado == EstadoProyecto.Entregado && r.Revisado,
            "Revisá la obra entregada y confirmá la aceptación.");
        p.Estado = EstadoProyecto.Completado; p.AprobadoUtc = Ahora; p.FechaFin = Ahora;
        var contrato = await Contrato(pid); contrato.Estado = EstadoPropuesta.Finalizada;
        db.Add(new RevisionEntrega { ProyectoId = pid, UsuarioId = Id(u), Accion = "Aprobado",
            Comentario = r.Comentario?.Trim() ?? "", FechaUtc = Ahora });
        Avisar(await ConstructorUsuario(pid), pid, "trabajo_aprobado", "Trabajo aprobado",
            $"El cliente aprobó «{p.Titulo}».");
        Auditar(u, "AprobarTrabajo", "Proyectos", pid.ToString());
        return new { message = "Trabajo aprobado. Ya se puede generar la carta y solicitar la liberación del pago." };
    });
    public async Task<object> HistorialEntrega(ClaimsPrincipal u, int pid)
    {
        Exigir(await Participa(await Proyecto(pid), u), "No tenés acceso a esta obra.", 403);
        return await db.RevisionesEntrega.Where(x => x.ProyectoId == pid).OrderBy(x => x.FechaUtc).ToListAsync();
    }
    public Task<CartaAceptacion> GenerarCarta(ClaimsPrincipal u, int pid) => Mutar(async () =>
    {
        var p = await Proyecto(pid); Exigir(await Participa(p, u), "No tenés acceso.", 403);
        Exigir(p.Estado == EstadoProyecto.Completado && p.AprobadoUtc.HasValue,
            "El cliente debe aprobar el trabajo antes de generar la carta.", 409);
        var anterior = await db.CartasAceptacion.SingleOrDefaultAsync(c => c.ProyectoId == pid);
        if (anterior is not null) return anterior;
        var contrato = await Contrato(pid);
        var carta = new CartaAceptacion { ProyectoId = pid, PropuestaId = contrato.Id, Aceptado = true,
            FechaEmision = Ahora, FechaAceptacion = p.AprobadoUtc,
            DocumentoTexto = $"CARTA DE ACEPTACIÓN DEL PROYECTO\nProyecto #{pid}: {p.Titulo}\n" +
                $"Propuesta contratada: #{contrato.Id}\nCliente: #{p.ClienteId}\nConstructor: #{contrato.ConstructorId}\n" +
                $"Aprobación registrada (UTC): {p.AprobadoUtc:yyyy-MM-dd HH:mm:ss}\n" +
                $"Emisión (UTC): {Ahora:yyyy-MM-dd HH:mm:ss}\nEl cliente confirmó la aceptación del trabajo entregado.\n" +
                "Este documento acredita la aceptación registrada en ConstruApp; no contiene una firma digital certificada." };
        db.Add(carta); Auditar(u, "GenerarCarta", "Proyectos", pid.ToString()); return carta;
    });
    public async Task<CartaAceptacion> LeerCarta(ClaimsPrincipal u, int pid)
    {
        Exigir(await Participa(await Proyecto(pid), u), "No tenés acceso.", 403);
        return await db.CartasAceptacion.SingleOrDefaultAsync(c => c.ProyectoId == pid)
            ?? throw new ReglaNegocioException(404, "Todavía no se generó la carta.");
    }

    private static string Historia(string json, object cambio)
    {
        var items = JsonSerializer.Deserialize<List<JsonElement>>(string.IsNullOrWhiteSpace(json) ? "[]" : json) ?? [];
        items.Add(JsonSerializer.SerializeToElement(cambio)); return JsonSerializer.Serialize(items);
    }
    public async Task<object> Categorias(bool todas = false) =>
        await db.CategoriasObra.Where(c => todas || c.Activa).OrderBy(c => c.Nombre)
            .Select(c => new { c.Id, c.Nombre, c.Descripcion, c.Activa, c.TipoAnterior, c.Version }).ToListAsync();
    public Task<object> GuardarCategoria(ClaimsPrincipal u, int? id, CategoriaRequest r) => Mutar<object>(async () =>
    {
        Admin(u); var nombre = Texto(r.Nombre, 100, "Nombre");
        var normalizado = nombre.ToUpperInvariant(); var descripcion = Texto(r.Descripcion, 1000, "Descripción");
        Exigir(!await db.CategoriasObra.AnyAsync(c => c.NombreNormalizado == normalizado && c.Id != id),
            "Ya existe una categoría con ese nombre.", 409);
        var c = id.HasValue ? await db.CategoriasObra.FindAsync(id.Value) : null;
        if (id.HasValue) { Exigir(c is not null, "Categoría no encontrada.", 404); Version(c!, r.Version); }
        else { c = new CategoriaObra(); db.Add(c); }
        c!.Nombre = nombre; c.NombreNormalizado = normalizado; c.Descripcion = descripcion; c.Activa = r.Activa;
        Auditar(u, id.HasValue ? "EditarCategoria" : "CrearCategoria", "Categorias", id?.ToString() ?? nombre);
        return new { message = "Categoría guardada." };
    });
    public Task<object> ClasificarProyecto(ClaimsPrincipal u, int pid, ClasificacionRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(pid); Version(p, r.Version);
        Exigir(p.ClienteId == Id(u) && p.Estado == EstadoProyecto.Borrador, "Solo podés clasificar tus borradores.", 403);
        var c = await db.CategoriasObra.FindAsync(r.CategoriaId);
        Exigir(c?.Activa == true, "La categoría no está disponible.");
        p.CategoriaObraId = c!.Id;
        if (Enum.TryParse<TipoProyecto>(c.TipoAnterior, out var tipo)) p.TipoProyecto = tipo;
        else p.TipoProyecto = TipoProyecto.Otro;
        Auditar(u, "ClasificarProyecto", "Categorias", pid.ToString()); return new { message = "Categoría asignada." };
    });
    public async Task<object> Especialidades(ClaimsPrincipal u)
    {
        var uid = Id(u); var perfil = await db.PerfilesConstructor.SingleOrDefaultAsync(p => p.UsuarioId == uid);
        Exigir(perfil is not null, "Perfil no encontrado.", 404);
        return await db.EspecialidadesCategoria.Where(e => e.PerfilConstructorId == perfil!.Id)
            .Select(e => e.CategoriaObraId).ToListAsync();
    }
    public Task<object> GuardarEspecialidades(ClaimsPrincipal u, int[] categorias) => Mutar<object>(async () =>
    {
        var uid = Id(u); var perfil = await db.PerfilesConstructor.SingleOrDefaultAsync(p => p.UsuarioId == uid);
        Exigir(perfil is not null && u.IsInRole("Constructor"), "Se requiere perfil de constructor.", 403);
        Exigir(categorias.Length <= 50 && categorias.Distinct().Count() == categorias.Length, "Categorías inválidas.");
        var existentes = await db.EspecialidadesCategoria.Where(e => e.PerfilConstructorId == perfil!.Id).ToListAsync();
        var previas = existentes.Select(e => e.CategoriaObraId).ToArray();
        Exigir(!await db.CategoriasObra.AnyAsync(c => categorias.Contains(c.Id) && !c.Activa && !previas.Contains(c.Id)) &&
            await db.CategoriasObra.CountAsync(c => categorias.Contains(c.Id)) == categorias.Length, "Categoría no disponible.");
        db.RemoveRange(existentes.Where(e => !categorias.Contains(e.CategoriaObraId)));
        db.AddRange(categorias.Except(previas).Select(id => new EspecialidadCategoria { PerfilConstructorId = perfil!.Id, CategoriaObraId = id }));
        Auditar(u, "GuardarEspecialidades", "Categorias", perfil!.Id.ToString()); return new { message = "Especialidades guardadas." };
    });
}

public sealed record VersionRequest(Guid Version);
public sealed record RevisionRequest(Guid Version, string? Comentario, bool Revisado = false);
public sealed record PreferenciasRequest(Guid Version, bool OcultarDatosPersonales, Dictionary<string,bool> Notificaciones);
public sealed record CategoriaRequest(Guid Version, string Nombre, string Descripcion, bool Activa = true);
public sealed record ClasificacionRequest(Guid Version, int CategoriaId);
