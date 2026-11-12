using System.Text.Json;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.Infrastructure.Data;

public partial class AppDbContext
{
    public DbSet<PreferenciasUsuario> PreferenciasUsuarios => Set<PreferenciasUsuario>();
    public DbSet<CategoriaObra> CategoriasObra => Set<CategoriaObra>();
    public DbSet<ContenidoInformativo> ContenidosInformativos => Set<ContenidoInformativo>();
    public DbSet<Reclamo> Reclamos => Set<Reclamo>();
    public DbSet<RevisionEntrega> RevisionesEntrega => Set<RevisionEntrega>();
    public DbSet<CustodiaPago> CustodiasPago => Set<CustodiaPago>();
    public DbSet<MovimientoCustodia> MovimientosCustodia => Set<MovimientoCustodia>();
    public DbSet<EspecialidadCategoria> EspecialidadesCategoria => Set<EspecialidadCategoria>();

    private static void ConfigurarSprint4(ModelBuilder b)
    {
        b.Entity<PreferenciasUsuario>().Property(p => p.Id).ValueGeneratedNever();
        b.Entity<PreferenciasUsuario>().HasOne<Usuario>().WithMany().HasForeignKey(p => p.Id).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CategoriaObra>().Property(x => x.Nombre).HasMaxLength(100);
        b.Entity<CategoriaObra>().Property(x => x.NombreNormalizado).HasMaxLength(100);
        b.Entity<CategoriaObra>().HasIndex(x => x.NombreNormalizado).IsUnique();
        b.Entity<CategoriaObra>().HasIndex(x => x.TipoAnterior).IsUnique().HasFilter("[TipoAnterior] IS NOT NULL");
        b.Entity<Proyecto>().HasOne<CategoriaObra>().WithMany().HasForeignKey(x => x.CategoriaObraId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ContenidoInformativo>().Property(x => x.Slug).HasMaxLength(100);
        b.Entity<ContenidoInformativo>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<Reclamo>().HasIndex(x => new { x.Estado, x.VenceUtc });
        b.Entity<Reclamo>().HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Reclamo>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Reclamo>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.ContraparteId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RevisionEntrega>().HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RevisionEntrega>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CustodiaPago>().Property(x => x.Referencia).HasMaxLength(200);
        b.Entity<CustodiaPago>().Property(x => x.Monto).HasPrecision(18,2);
        b.Entity<CustodiaPago>().Property(x => x.ComisionPorcentaje).HasPrecision(5,2);
        b.Entity<CustodiaPago>().HasIndex(x => x.Referencia).IsUnique();
        b.Entity<CustodiaPago>().HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MovimientoCustodia>().Property(x => x.Monto).HasPrecision(18,2);
        b.Entity<MovimientoCustodia>().HasOne<CustodiaPago>().WithMany().HasForeignKey(x => x.CustodiaId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MovimientoCustodia>().HasIndex(x => new { x.CustodiaId, x.Accion }).IsUnique();
        b.Entity<EspecialidadCategoria>().HasKey(x => new { x.PerfilConstructorId, x.CategoriaObraId });
        b.Entity<EspecialidadCategoria>().HasOne<PerfilConstructor>().WithMany().HasForeignKey(x => x.PerfilConstructorId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<EspecialidadCategoria>().HasOne<CategoriaObra>().WithMany().HasForeignKey(x => x.CategoriaObraId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Calificacion>().HasIndex(x => new { x.ProyectoId, x.EvaluadorId, x.EvaluadoId }).IsUnique();
        b.Entity<Calificacion>().Property(x => x.RespuestaComentario).IsConcurrencyToken();
        foreach (var t in new[] { typeof(Proyecto), typeof(Calificacion), typeof(PortafolioItem),
                     typeof(ConfiguracionGlobal), typeof(PreferenciasUsuario), typeof(CategoriaObra),
                     typeof(ContenidoInformativo), typeof(Reclamo), typeof(CustodiaPago) })
            b.Entity(t).Property(nameof(IVersionada.Version)).IsConcurrencyToken();
    }

    // All producers, including existing proposal selection, honor account preferences.
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var nuevas = ChangeTracker.Entries<Notificacion>().Where(e => e.State == EntityState.Added).ToList();
        foreach (var entry in nuevas)
        {
            var prefs = await PreferenciasUsuarios.FindAsync([entry.Entity.UsuarioId], cancellationToken);
            var opciones = prefs is null ? null : JsonSerializer.Deserialize<Dictionary<string,bool>>(prefs.NotificacionesJson);
            if (opciones?.GetValueOrDefault(CategoriaNotificacion(entry.Entity.Tipo), true) == false)
                entry.State = EntityState.Detached;
        }
        foreach (var e in ChangeTracker.Entries().Where(e => e.State == EntityState.Modified && e.Entity is IVersionada))
            ((IVersionada)e.Entity).Version = Guid.NewGuid();
        return await base.SaveChangesAsync(cancellationToken);
    }

    public static string CategoriaNotificacion(string tipo) => tipo switch
    {
        var t when t.Contains("propuesta") => "propuestas",
        var t when t.StartsWith("proyecto") || t.StartsWith("trabajo") => "proyectos",
        var t when t.StartsWith("fase") => "cronograma",
        var t when t.Contains("avance") || t.Contains("foto") => "avances",
        var t when t.StartsWith("orden") => "ordenesCambio",
        var t when t.StartsWith("documento") => "documentos",
        var t when t.Contains("mensaje") || t.Contains("mencion") => "chat",
        var t when t.Contains("pago") || t.Contains("factura") || t.Contains("custodia") => "facturacion",
        _ => "sistema"
    };
}
