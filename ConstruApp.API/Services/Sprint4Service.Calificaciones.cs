using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Services;

public sealed partial class Sprint4Service
{
    public async Task<object> Calificaciones(ClaimsPrincipal u, int? usuarioId = null, int? proyectoId = null)
    {
        var proveedor = u.IsInRole("Constructor") || u.IsInRole("Proveedor") || u.IsInRole("Admin");
        var query = db.Calificaciones.Where(c => !c.EsEvaluacionCliente || proveedor);
        if (usuarioId.HasValue) query = query.Where(c => c.EvaluadoId == usuarioId);
        if (proyectoId.HasValue) query = query.Where(c => c.ProyectoId == proyectoId);
        return await query.OrderByDescending(c => c.Fecha).Select(c => new { c.Id, c.ProyectoId,
            c.EvaluadorId, c.EvaluadoId, c.Puntuacion, c.Comentario, c.RespuestaComentario,
            c.Fecha, c.EditadaUtc, c.EsEvaluacionCliente, c.Version,
            puedeEditar = c.EvaluadorId == Id(u) && c.Fecha.AddDays(7) >= Ahora,
            puedeResponder = c.EvaluadoId == Id(u) && !c.EsEvaluacionCliente && c.RespuestaComentario == null })
            .ToListAsync();
    }
    public Task<object> Calificar(ClaimsPrincipal u, CalificacionRequest r) => Mutar<object>(async () =>
    {
        var p = await Proyecto(r.ProyectoId);
        Exigir(p.Estado == EstadoProyecto.Completado && p.AprobadoUtc.HasValue,
            "El proyecto debe estar cerrado y aprobado para calificar.", 409);
        var constructor = await ConstructorUsuario(p.Id);
        var uid = Id(u);
        var evaluaCliente = uid == constructor && u.IsInRole("Constructor");
        Exigir(evaluaCliente || (uid == p.ClienteId && u.IsInRole("Cliente")), "Solo las partes contratadas pueden calificar.", 403);
        var evaluado = evaluaCliente ? p.ClienteId : constructor;
        Exigir(!await db.Calificaciones.AnyAsync(c => c.ProyectoId == p.Id && c.EvaluadorId == uid && c.EvaluadoId == evaluado),
            "Ya registraste una calificación para este proyecto.", 409);
        Exigir(r.Puntuacion is >= 1 and <= 5, "Seleccioná entre 1 y 5 estrellas.");
        db.Add(new Calificacion { ProyectoId = p.Id, PropuestaId = (await Contrato(p.Id)).Id,
            EvaluadorId = uid, EvaluadoId = evaluado, Puntuacion = r.Puntuacion,
            Comentario = Texto(r.Comentario, 1000, "Comentario"), Fecha = Ahora, EsEvaluacionCliente = evaluaCliente });
        Auditar(u, "Calificar", "Calificaciones", p.Id.ToString());
        return new { message = "Calificación registrada." };
    });
    public Task<object> EditarCalificacion(ClaimsPrincipal u, int id, EditarCalificacionRequest r) => Mutar<object>(async () =>
    {
        var c = await db.Calificaciones.FindAsync(id) ?? throw new ReglaNegocioException(404, "Calificación no encontrada.");
        Exigir(c.EvaluadorId == Id(u), "No podés editar esta calificación.", 403); Version(c, r.Version);
        Exigir(c.Fecha.AddDays(7) >= Ahora, "El plazo de siete días ya venció.", 409);
        Exigir(r.Puntuacion is >= 1 and <= 5, "Seleccioná entre 1 y 5 estrellas.");
        c.Puntuacion = r.Puntuacion; c.Comentario = Texto(r.Comentario, 1000, "Comentario"); c.EditadaUtc = Ahora;
        Auditar(u, "EditarCalificacion", "Calificaciones", id.ToString());
        return new { message = "Calificación actualizada." };
    });
    public Task<object> ResponderResena(ClaimsPrincipal u, int id, RespuestaResenaRequest r) => Mutar<object>(async () =>
    {
        var c = await db.Calificaciones.FindAsync(id) ?? throw new ReglaNegocioException(404, "Reseña no encontrada.");
        Exigir((u.IsInRole("Constructor") || u.IsInRole("Proveedor")) && c.EvaluadoId == Id(u) && !c.EsEvaluacionCliente,
            "Solo el proveedor evaluado puede responder esta reseña.", 403);
        Version(c, r.Version); Exigir(c.RespuestaComentario == null, "Solo se permite una respuesta por reseña.", 409);
        c.RespuestaComentario = Texto(r.Respuesta, 1000, "Respuesta");
        Auditar(u, "ResponderResena", "Calificaciones", id.ToString());
        return new { message = "Respuesta publicada." };
    });
    public async Task<object> ResenasPublicas(int constructorId)
    {
        var uid = await db.PerfilesConstructor.Where(c => c.Id == constructorId).Select(c => (int?)c.UsuarioId).SingleOrDefaultAsync();
        Exigir(uid.HasValue, "Constructor no encontrado.", 404);
        return await db.Calificaciones.Where(c => c.EvaluadoId == uid && !c.EsEvaluacionCliente)
            .OrderByDescending(c => c.Fecha).Select(c => new { c.Id, c.Puntuacion, c.Comentario, c.RespuestaComentario, c.Fecha }).ToListAsync();
    }
    public async Task Inicializar()
    {
        foreach (var (key, d) in Definiciones)
        {
            var c = await db.Configuraciones.SingleOrDefaultAsync(c => c.Clave == key);
            if (c is null) db.Add(new ConfiguracionGlobal { Clave = key, Valor = d.Inicial ?? "",
                ValorOriginal = d.Inicial ?? "", Categoria = "Operacion", Descripcion = key });
            else c.ValorOriginal ??= c.Valor;
        }
        foreach (var metodo in Enum.GetNames<MetodoPago>())
        {
            var key = $"pagos.{metodo}.habilitado";
            if (!await db.Configuraciones.AnyAsync(c => c.Clave == key))
                db.Add(new ConfiguracionGlobal { Clave = key, Valor = "true", ValorOriginal = "true", Categoria = "Pagos" });
        }
        var nombres = new Dictionary<TipoProyecto,string> {
            [TipoProyecto.Remodelacion] = "Remodelación", [TipoProyecto.ObraGris] = "Obra gris",
            [TipoProyecto.ElectricoPlomeria] = "Eléctrico / Plomería", [TipoProyecto.Pintura] = "Pintura",
            [TipoProyecto.Pisos] = "Pisos", [TipoProyecto.Techos] = "Techos",
            [TipoProyecto.PiscinaJardin] = "Piscina / Jardín", [TipoProyecto.Otro] = "Otro" };
        foreach (var tipo in Enum.GetValues<TipoProyecto>())
        {
            var anterior = tipo.ToString();
            var categoria = await db.CategoriasObra.SingleOrDefaultAsync(c => c.TipoAnterior == anterior);
            if (categoria is null) db.Add(new CategoriaObra { Nombre = nombres[tipo], NombreNormalizado = nombres[tipo].ToUpperInvariant(),
                Descripcion = $"Trabajos de {nombres[tipo].ToLowerInvariant()}", TipoAnterior = anterior });
            else if (categoria.Nombre == anterior && categoria.Descripcion == $"Categoría existente: {anterior}")
            { categoria.Nombre = nombres[tipo]; categoria.NombreNormalizado = nombres[tipo].ToUpperInvariant(); categoria.Descripcion = $"Trabajos de {nombres[tipo].ToLowerInvariant()}"; }
        }
        var cartasAnteriores = await db.CartasAceptacion.Where(c => c.Aceptado && c.FechaAceptacion != null && c.DocumentoTexto == null).ToListAsync();
        foreach (var carta in cartasAnteriores)
        {
            var p = await db.Proyectos.FindAsync(carta.ProyectoId);
            var contrato = await db.Propuestas.FindAsync(carta.PropuestaId);
            if (p?.Estado != EstadoProyecto.Completado || contrato is null) continue;
            p.AprobadoUtc ??= carta.FechaAceptacion;
            carta.DocumentoTexto = $"CARTA DE ACEPTACIÓN DEL PROYECTO\nProyecto #{p.Id}: {p.Titulo}\n" +
                $"Propuesta contratada: #{contrato.Id}\nCliente: #{p.ClienteId}\nConstructor: #{contrato.ConstructorId}\n" +
                $"Aprobación registrada (UTC): {carta.FechaAceptacion:yyyy-MM-dd HH:mm:ss}\nEmisión (UTC): {carta.FechaEmision:yyyy-MM-dd HH:mm:ss}\n" +
                "Documento preparado desde la aceptación histórica registrada en ConstruApp; no contiene una firma digital certificada.";
        }
        if (cartasAnteriores.Count > 0) db.AuditoriaLogs.Add(new AuditoriaLog { Accion = "ConservarAceptacionesHistoricas",
            Modulo = "Migracion", Detalle = "Se prepararon documentos desde aceptaciones existentes, sin aprobar trabajos nuevos.", Fecha = Ahora });
        await db.SaveChangesAsync();
    }
}
public sealed record CalificacionRequest(int ProyectoId, int Puntuacion, string Comentario);
public sealed record EditarCalificacionRequest(Guid Version, int Puntuacion, string Comentario);
public sealed record RespuestaResenaRequest(Guid Version, string Respuesta);
