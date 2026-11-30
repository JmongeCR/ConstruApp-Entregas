using ConstruApp.Core.Entities;
using ConstruApp.Core.Interfaces;
using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private static readonly SemaphoreSlim VersionesEnMemoria = new(1);

    public IRepository<Proyecto>          Proyectos           { get; }
    public IRepository<Propiedad>         Propiedades         { get; }
    public IRepository<FotoPropiedad>     FotosPropiedad      { get; }
    public IRepository<ArchivoProyecto>   Archivos            { get; }
    public ICotizacionIARepository        CotizacionesIA      { get; }
    public IRepository<LineaCotizacionIA> LineasCotizacion    { get; }
    public IRepository<Material>          Materiales          { get; }
    public IRepository<PrecioMaterial>    PreciosMaterial     { get; }
    public IRepository<Propuesta>         Propuestas          { get; }
    public IRepository<PerfilConstructor> PerfilesConstructor { get; }
    public IRepository<PerfilProveedor>   PerfilesProveedor   { get; }
    public IRepository<PortafolioItem>    PortafolioItems     { get; }
    public IRepository<Calificacion>        Calificaciones        { get; }
    public IRepository<Mensaje>             Mensajes              { get; }
    public IRepository<AvanceObra>          AvancesObra           { get; }
    public IRepository<FotoAvance>          FotosAvance           { get; }
    public IRepository<Empleado>            Empleados             { get; }
    public IRepository<AsignacionEmpleado>  AsignacionesEmpleado  { get; }
    public IRepository<CartaAceptacion>     CartasAceptacion      { get; }
    public IRepository<Factura>             Facturas              { get; }
    public IRepository<PagoFactura>         PagosFactura          { get; }
    public IRepository<PresupuestoPartida>      PresupuestoPartidas   { get; }
    public IRepository<GastoObra>               GastosObra            { get; }
    public IRepository<OrdenCambio>             OrdenesCambio         { get; }
    public IRepository<MiembroEquipoProyecto>   MiembrosEquipo        { get; }
    public IRepository<RolPermiso>              RolPermisos           { get; }
    public IRepository<UsuarioPermiso>          UsuarioPermisos       { get; }
    public IRepository<AuditoriaLog>            AuditoriaLogs         { get; }
    public IRepository<ConfiguracionGlobal>     Configuraciones       { get; }
    public IRepository<FaseProyecto>            FasesProyecto         { get; }
    public IRepository<TareaFase>               TareasFase            { get; }
    public IRepository<Notificacion>            Notificaciones        { get; }
    public IRepository<EmailLog>                EmailLogs             { get; }
    public IRepository<FavoritoProveedor>       FavoritosProveedor    { get; }
    public IRepository<SolicitudRetiro>         SolicitudesRetiro     { get; }
    public IRepository<Disputa>                 Disputas              { get; }
    public IRepository<ConversacionPreferencia> ConversacionPreferencias { get; }
    public IRepository<TerminosCondiciones>     TerminosCondiciones      { get; }

    public IRepository<PreferenciasUsuario> PreferenciasUsuarios { get; }
    public IRepository<CategoriaObra> CategoriasObra { get; }

    public UnitOfWork(AppDbContext context)
    {
        _context              = context;
        PreferenciasUsuarios = new Repository<PreferenciasUsuario>(context);
        CategoriasObra = new Repository<CategoriaObra>(context);
        Proyectos             = new Repository<Proyecto>(context);
        Propiedades           = new Repository<Propiedad>(context);
        FotosPropiedad        = new Repository<FotoPropiedad>(context);
        Archivos              = new Repository<ArchivoProyecto>(context);
        CotizacionesIA        = new CotizacionIARepository(context);
        LineasCotizacion      = new Repository<LineaCotizacionIA>(context);
        Materiales            = new Repository<Material>(context);
        PreciosMaterial       = new Repository<PrecioMaterial>(context);
        Propuestas            = new Repository<Propuesta>(context);
        PerfilesConstructor   = new Repository<PerfilConstructor>(context);
        PerfilesProveedor     = new Repository<PerfilProveedor>(context);
        PortafolioItems       = new Repository<PortafolioItem>(context);
        Calificaciones        = new Repository<Calificacion>(context);
        Mensajes              = new Repository<Mensaje>(context);
        AvancesObra           = new Repository<AvanceObra>(context);
        FotosAvance           = new Repository<FotoAvance>(context);
        Empleados             = new Repository<Empleado>(context);
        AsignacionesEmpleado  = new Repository<AsignacionEmpleado>(context);
        CartasAceptacion      = new Repository<CartaAceptacion>(context);
        Facturas              = new Repository<Factura>(context);
        PagosFactura          = new Repository<PagoFactura>(context);
        PresupuestoPartidas   = new Repository<PresupuestoPartida>(context);
        GastosObra            = new Repository<GastoObra>(context);
        OrdenesCambio         = new Repository<OrdenCambio>(context);
        MiembrosEquipo        = new Repository<MiembroEquipoProyecto>(context);
        RolPermisos           = new Repository<RolPermiso>(context);
        UsuarioPermisos       = new Repository<UsuarioPermiso>(context);
        AuditoriaLogs         = new Repository<AuditoriaLog>(context);
        Configuraciones       = new Repository<ConfiguracionGlobal>(context);
        FasesProyecto         = new Repository<FaseProyecto>(context);
        TareasFase            = new Repository<TareaFase>(context);
        Notificaciones        = new Repository<Notificacion>(context);
        EmailLogs             = new Repository<EmailLog>(context);
        FavoritosProveedor    = new Repository<FavoritoProveedor>(context);
        SolicitudesRetiro       = new Repository<SolicitudRetiro>(context);
        Disputas                = new Repository<Disputa>(context);
        ConversacionPreferencias = new Repository<ConversacionPreferencia>(context);
        TerminosCondiciones      = new Repository<TerminosCondiciones>(context);
    }

    public async Task GuardarCotizacionConVersionAsync(CotizacionIA cotizacion)
        => await GuardarCotizacionesConVersionAsync([cotizacion]);

    public async Task GuardarCotizacionesConVersionAsync(IReadOnlyList<CotizacionIA> cotizaciones)
    {
        if (cotizaciones.Count == 0) return;
        var proyectoId = cotizaciones[0].ProyectoId;
        if (cotizaciones.Any(c => c.ProyectoId != proyectoId))
            throw new ArgumentException("Las cotizaciones deben pertenecer al mismo proyecto.", nameof(cotizaciones));
        if (_context.Database.IsSqlServer())
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();
            var recurso = $"ConstruApp:CotizacionIA:{proyectoId}";
            await _context.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @resultado int;
                EXEC @resultado = sys.sp_getapplock @Resource = {recurso},
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @resultado < 0 THROW 50001, 'No fue posible reservar la versión de la estimación.', 1;
                """);
            await InsertarCotizacionesVersionadas(cotizaciones);
            await transaccion.CommitAsync();
            return;
        }

        await VersionesEnMemoria.WaitAsync();
        try { await InsertarCotizacionesVersionadas(cotizaciones); }
        finally { VersionesEnMemoria.Release(); }
    }

    private async Task InsertarCotizacionesVersionadas(IReadOnlyList<CotizacionIA> cotizaciones)
    {
        var ultimaVersion = await _context.CotizacionesIA
            .Where(c => c.ProyectoId == cotizaciones[0].ProyectoId)
            .MaxAsync(c => (int?)c.Version) ?? 0;
        foreach (var cotizacion in cotizaciones)
        {
            cotizacion.Version = checked(++ultimaVersion);
            await CotizacionesIA.AddAsync(cotizacion);
        }
        await SaveChangesAsync();
    }

    public async Task<int> SaveChangesAsync() => await _context.SaveChangesAsync();

    public void Dispose() => _context.Dispose();
}
