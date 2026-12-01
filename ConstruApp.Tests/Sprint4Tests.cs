using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ConstruApp.API.Controllers;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using ConstruApp.Infrastructure.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ConstruApp.Tests;

public sealed class Sprint4Tests
{
    private static readonly ClaimsPrincipal Cliente = Usuario(7, "Cliente"), Constructor = Usuario(21, "Constructor"),
        Admin = Usuario(99, "Admin"), Ajeno = Usuario(8, "Cliente");
    private static ClaimsPrincipal Usuario(int id, string rol) => new(new ClaimsIdentity(
        [new(ClaimTypes.NameIdentifier, id.ToString()), new(ClaimTypes.Role, rol)], "Test"));
    private static JsonElement Json(object v) => JsonSerializer.SerializeToElement(v, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private static async Task Falla(int status, Func<Task> action) =>
        Assert.Equal(status, (await Assert.ThrowsAsync<ReglaNegocioException>(action)).Status);

    [Fact]
    public async Task PreferenciasPersistenPorCuentaYSeAplicanAlGenerarAvisos()
    {
        using var f = new Datos();
        var prefs = Sprint4Service.CategoriasNotificacion.ToDictionary(k => k, _ => true); prefs["propuestas"] = false;
        await f.S.GuardarPreferencias(Cliente, new(Guid.Empty, true, prefs));
        f.Db.ChangeTracker.Clear();
        var leidas = Json(await f.S.Preferencias(Cliente));
        Assert.True(leidas.GetProperty("ocultarDatosPersonales").GetBoolean());
        Assert.False(leidas.GetProperty("notificaciones").GetProperty("propuestas").GetBoolean());
        Assert.True(Json(await f.S.Preferencias(Ajeno)).GetProperty("notificaciones").GetProperty("propuestas").GetBoolean());
        f.Db.Notificaciones.AddRange(new Notificacion { UsuarioId = 7, Tipo = "propuesta_aceptada" },
            new Notificacion { UsuarioId = 8, Tipo = "propuesta_aceptada" }, new Notificacion { UsuarioId = 7, Tipo = "avance_registrado" });
        await f.Db.SaveChangesAsync();
        Assert.Equal(2, await f.Db.Notificaciones.CountAsync());
        Assert.DoesNotContain(await f.Db.Notificaciones.ToListAsync(), n => n.UsuarioId == 7 && n.Tipo == "propuesta_aceptada");
        await Falla(409, () => f.S.GuardarPreferencias(Cliente, new(Guid.Empty, false, prefs)));
        await Falla(400, () => f.S.GuardarPreferencias(Ajeno, new(Guid.Empty, false, new() { ["inventada"] = true })));
    }

    [Fact]
    public async Task ContadorIncluyeTodasLasPaginasYRelecturaEsIdempotente()
    {
        using var f = new Datos();
        f.Db.Notificaciones.AddRange(Enumerable.Range(1, 125).Select(i => new Notificacion { UsuarioId = 7, Tipo = "sistema" }));
        f.Db.Notificaciones.Add(new Notificacion { UsuarioId = 8, Tipo = "sistema" });
        await f.Db.SaveChangesAsync();
        var c = new NotificacionesController(new UnitOfWork(f.Db)) { ControllerContext = Contexto(Cliente) };
        Assert.Equal(30, Json(Assert.IsType<OkObjectResult>(await c.Listar()).Value!).GetArrayLength());
        Assert.Equal(125, Json(Assert.IsType<OkObjectResult>(await c.Contador()).Value!).GetProperty("noLeidas").GetInt32());
        await c.MarcarLeida(1); await c.MarcarLeida(1);
        Assert.Equal(124, Json(Assert.IsType<OkObjectResult>(await c.Contador()).Value!).GetProperty("noLeidas").GetInt32());
        c.ControllerContext = Contexto(Ajeno); Assert.IsType<NotFoundResult>(await c.MarcarLeida(1));
        c.ControllerContext = Contexto(Cliente); await c.MarcarTodas();
        Assert.Equal(0, Json(Assert.IsType<OkObjectResult>(await c.Contador()).Value!).GetProperty("noLeidas").GetInt32());
        Assert.Single(await f.Db.Notificaciones.Where(n => n.UsuarioId == 8 && !n.Leida).ToListAsync());
    }

    [Fact]
    public async Task EntregaExigeConstructorFasesYTareasCompletasYNotifica()
    {
        using var f = new Datos();
        await Falla(403, () => f.S.Entregar(Ajeno, 1, new(f.P.Version)));
        await Falla(400, () => f.S.Entregar(Constructor, 1, new(f.P.Version)));
        f.Db.FasesProyecto.Add(new FaseProyecto { Id = 1, ProyectoId = 1, Estado = EstadoFase.Completada });
        f.Db.TareasFase.Add(new TareaFase { Id = 1, FaseId = 1, Completada = false });
        await f.Db.SaveChangesAsync();
        await Falla(400, () => f.S.Entregar(Constructor, 1, new(f.P.Version)));
        (await f.Db.TareasFase.FindAsync(1))!.Completada = true; await f.Db.SaveChangesAsync();
        await f.S.Entregar(Constructor, 1, new(f.P.Version));
        Assert.Equal(EstadoProyecto.Entregado, f.P.Estado);
        Assert.Equal(EstadoPropuesta.Aceptada, (await f.Db.Propuestas.FindAsync(1))!.Estado);
        Assert.Single(await f.Db.Notificaciones.Where(n => n.UsuarioId == 7 && n.Tipo == "proyecto_finalizado").ToListAsync());
        await Falla(409, () => f.S.Entregar(Constructor, 1, new(f.P.Version)));
    }

    [Fact]
    public async Task RechazoExigeMotivoConservaHistorialYPuedeReentregarse()
    {
        using var f = new Datos(); await f.Entregar();
        await Falla(403, () => f.S.Rechazar(Ajeno, 1, new(f.P.Version, "Corrección")));
        await Falla(400, () => f.S.Rechazar(Cliente, 1, new(f.P.Version, " ")));
        await f.S.Rechazar(Cliente, 1, new(f.P.Version, "Corregir acabado"));
        Assert.Equal(EstadoProyecto.EnCurso, f.P.Estado);
        Assert.Null(f.P.AprobadoUtc);
        await f.S.Entregar(Constructor, 1, new(f.P.Version));
        Assert.Equal(3, await f.Db.RevisionesEntrega.CountAsync());
        Assert.Contains(await f.Db.Notificaciones.ToListAsync(), n => n.UsuarioId == 21 && n.Mensaje == "Corregir acabado");
    }

    [Fact]
    public async Task AprobacionYCartaRequierenRevisionDelClienteYConservanDocumento()
    {
        using var f = new Datos();
        await Falla(409, () => f.S.GenerarCarta(Cliente, 1));
        await f.Entregar();
        await Falla(403, () => f.S.Aprobar(Constructor, 1, new(f.P.Version, "", true)));
        await Falla(400, () => f.S.Aprobar(Cliente, 1, new(f.P.Version, "", false)));
        await f.S.Aprobar(Cliente, 1, new(f.P.Version, "Conforme", true));
        Assert.Equal(EstadoProyecto.Completado, f.P.Estado);
        Assert.Equal(EstadoPropuesta.Finalizada, (await f.Db.Propuestas.FindAsync(1))!.Estado);
        var carta = await f.S.GenerarCarta(Constructor, 1);
        Assert.Equal(carta.Id, (await f.S.GenerarCarta(Cliente, 1)).Id);
        var bytes = PdfAceptacion.Crear(carta.DocumentoTexto!);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(bytes));
        Assert.Contains("startxref", Encoding.ASCII.GetString(bytes));
        await Falla(403, () => f.S.LeerCarta(Ajeno, 1));
        Assert.Single(await f.Db.CartasAceptacion.ToListAsync());
    }

    [Fact]
    public async Task EdicionSimultaneaNoSobrescribeUnaEntregaMasReciente()
    {
        using var f = new Datos();
        var antigua = f.P.Version;
        f.P.Titulo = "Actualización"; await f.Db.SaveChangesAsync();
        await Falla(409, () => f.S.Entregar(Constructor, 1, new(antigua)));
        Assert.Equal("Actualización", f.P.Titulo);
    }

    [Fact]
    public async Task PrivacidadOcultaContactosEnListadoYDetallePublicos()
    {
        using var f = new Datos();
        var prefs = Sprint4Service.CategoriasNotificacion.ToDictionary(k => k, _ => true);
        await f.S.GuardarPreferencias(Constructor, new(Guid.Empty, true, prefs));
        var c = new PerfilesConstructorController(new UnitOfWork(f.Db), new AuditoriaService(f.Db))
            { ControllerContext = Contexto(Ajeno) };
        var dto = Json(Assert.IsType<OkObjectResult>(await c.GetById(4)).Value!);
        Assert.Equal(JsonValueKind.Null, dto.GetProperty("telefono").ValueKind);
        Assert.Equal(JsonValueKind.Null, dto.GetProperty("emailContacto").ValueKind);
        c.ControllerContext = Contexto(Constructor);
        Assert.Equal("88888888", Json(Assert.IsType<OkObjectResult>(await c.GetMio()).Value!).GetProperty("telefono").GetString());
    }

    [Fact]
    public async Task CalificacionesClienteSonPrivadasYTienenPlazoDeSieteDias()
    {
        using var f = new Datos();
        await Falla(409, () => f.S.Calificar(Constructor, new(1, 5, "Buen cliente")));
        await f.Aprobar();
        await Falla(403, () => f.S.Calificar(Ajeno, new(1, 5, "Ajeno")));
        await Falla(400, () => f.S.Calificar(Constructor, new(1, 6, "Fuera de rango")));
        await f.S.Calificar(Constructor, new(1, 5, "Buen cliente"));
        await Falla(409, () => f.S.Calificar(Constructor, new(1, 4, "Duplicado")));
        Assert.Empty(Json(await f.S.Calificaciones(Cliente)).EnumerateArray());
        Assert.Single(Json(await f.S.Calificaciones(Constructor)).EnumerateArray());
        var c = await f.Db.Calificaciones.SingleAsync();
        await f.S.EditarCalificacion(Constructor, c.Id, new(c.Version, 4, "Actualizada"));
        f.Clock.Avanzar(TimeSpan.FromDays(8));
        await Falla(409, () => f.S.EditarCalificacion(Constructor, c.Id, new(c.Version, 3, "Tarde")));
    }

    [Fact]
    public async Task ResenaAdmiteUnaSolaRespuestaDelProveedorYSePublica()
    {
        using var f = new Datos(); await f.Aprobar(); await f.S.Calificar(Cliente, new(1, 5, "Buen trabajo"));
        var r = await f.Db.Calificaciones.SingleAsync();
        await Falla(403, () => f.S.ResponderResena(Ajeno, r.Id, new(r.Version, "Ajeno")));
        await Falla(400, () => f.S.ResponderResena(Constructor, r.Id, new(r.Version, " ")));
        await f.S.ResponderResena(Constructor, r.Id, new(r.Version, "Gracias"));
        await Falla(409, () => f.S.ResponderResena(Constructor, r.Id, new(r.Version, "Otra")));
        Assert.Equal("Gracias", Json(await f.S.ResenasPublicas(4))[0].GetProperty("respuestaComentario").GetString());
    }

    [Fact]
    public async Task PortafolioSoloSePublicaTrasAprobacionYReenvioReiniciaRevision()
    {
        using var f = new Datos();
        await f.S.EnviarPortafolio(Constructor, null, new(Guid.Empty, "Obra", "Descripción", "https://example.com/obra.jpg"));
        Assert.Empty(Json(await f.S.PortafolioPublico(4)).EnumerateArray());
        var p = await f.Db.PortafolioItems.SingleAsync();
        await Falla(403, () => f.S.RevisarPortafolio(Constructor, p.Id, new(p.Version, true, null)));
        await Falla(400, () => f.S.RevisarPortafolio(Admin, p.Id, new(p.Version, false, "")));
        await f.S.RevisarPortafolio(Admin, p.Id, new(p.Version, false, "Mejorar evidencia"));
        Assert.Equal("Rechazado", p.EstadoRevision);
        await f.S.EnviarPortafolio(Constructor, p.Id, new(p.Version, "Obra", "Corregida", "https://example.com/nueva.jpg"));
        await f.S.RevisarPortafolio(Admin, p.Id, new(p.Version, true, null));
        Assert.Single(Json(await f.S.PortafolioPublico(4)).EnumerateArray());
        Assert.Contains("Mejorar evidencia", p.HistorialJson);
    }

    [Fact]
    public async Task CategoriasDesactivadasConservanClasificacionYBloqueanNuevasSelecciones()
    {
        using var f = new Datos(); await f.S.Inicializar();
        await f.S.GuardarCategoria(Admin, null, new(Guid.Empty, "Categoría nueva", "Detalle", true));
        var c = await f.Db.CategoriasObra.SingleAsync(c => c.Nombre == "Categoría nueva");
        await Falla(403, () => f.S.GuardarCategoria(Cliente, null, new(Guid.Empty, "Ajena", "Detalle")));
        f.P.Estado = EstadoProyecto.Borrador; await f.Db.SaveChangesAsync();
        await f.S.ClasificarProyecto(Cliente, 1, new(f.P.Version, c.Id));
        await f.S.GuardarCategoria(Admin, c.Id, new(c.Version, c.Nombre, c.Descripcion, false));
        Assert.Equal(c.Id, f.P.CategoriaObraId);
        Assert.DoesNotContain(Json(await f.S.Categorias()).EnumerateArray(), r => r.GetProperty("id").GetInt32() == c.Id);
        await Falla(400, () => f.S.ClasificarProyecto(Cliente, 1, new(f.P.Version, c.Id)));
    }

    [Fact]
    public async Task ReclamosEscalanUnaSolaVezYResolucionExigeEvidencias()
    {
        using var f = new Datos(); await f.S.Inicializar();
        var p = await f.Db.Configuraciones.SingleAsync(c => c.Clave == "reclamos.plazo_dias");
        await f.S.GuardarParametro(Admin, p.Clave, new(p.Version, "2"));
        await f.S.CrearReclamo(Cliente, new(1, "Calidad", "Acabado", "Documento #5"));
        var r = await f.Db.Reclamos.SingleAsync();
        await Falla(403, () => f.S.ResolverReclamo(Cliente, r.Id, new(r.Version, "X", "Y", "Z")));
        f.Clock.Avanzar(TimeSpan.FromDays(3));
        Assert.Equal(1, await f.S.EscalarReclamos()); Assert.Equal(0, await f.S.EscalarReclamos());
        Assert.Equal("Escalado", r.Estado);
        await Falla(400, () => f.S.ResolverReclamo(Admin, r.Id, new(r.Version, " ", "Y", "Z")));
        f.Db.ChangeTracker.Clear(); r = await f.Db.Reclamos.SingleAsync();
        await f.S.ResolverReclamo(Admin, r.Id, new(r.Version, "Corregir acabado", "Se acordó reparación", "Revisado documento #5"));
        Assert.Equal("Resuelto", r.Estado);
        Assert.Equal(2, await f.Db.Notificaciones.CountAsync(n => n.Tipo == "reclamo_resuelto"));
    }

    [Fact]
    public async Task ContenidoPublicoSeActualizaYDesactivaConHistorial()
    {
        using var f = new Datos();
        await f.S.GuardarContenido(Admin, null, new(Guid.Empty, "ayuda", "Ayuda", "Versión uno", true));
        var c = await f.Db.ContenidosInformativos.SingleAsync();
        await f.S.GuardarContenido(Admin, c.Id, new(c.Version, "ayuda", "Ayuda", "Versión dos", true));
        Assert.Equal("Versión dos", Json(await f.S.Contenido("ayuda")).GetProperty("texto").GetString());
        Assert.Contains("Versi", c.HistorialJson);
        await f.S.GuardarContenido(Admin, c.Id, new(c.Version, "ayuda", "Ayuda", "Versión dos", false));
        Assert.Empty(Json(await f.S.Contenidos(false)).EnumerateArray());
        await Falla(404, () => f.S.Contenido("ayuda"));
        await Falla(403, () => f.S.GuardarContenido(Cliente, null, new(Guid.Empty, "ajeno", "X", "Y", true)));
    }

    [Fact]
    public async Task ParametrosValidanRangosAplicanMetodosYRestauranOriginales()
    {
        using var f = new Datos(); await f.S.Inicializar();
        var c = await f.Db.Configuraciones.SingleAsync(c => c.Clave == "negocio.comision_porcentaje");
        await Falla(400, () => f.S.GuardarParametro(Admin, c.Clave, new(c.Version, "101")));
        await f.S.GuardarParametro(Admin, c.Clave, new(c.Version, "3.5"));
        var metodo = await f.Db.Configuraciones.SingleAsync(c => c.Clave == "pagos.Tarjeta.habilitado");
        await f.S.GuardarParametro(Admin, metodo.Clave, new(metodo.Version, "false"));
        Assert.False(await f.S.MetodoHabilitado("Tarjeta"));
        await f.S.RestaurarParametros(Admin);
        Assert.True(await f.S.MetodoHabilitado("Tarjeta")); Assert.Equal("", c.Valor);
        Assert.Single(await f.Db.AuditoriaLogs.Where(a => a.Accion == "RestaurarParametros").ToListAsync());
    }

    [Fact]
    public async Task CustodiaNoSeInventaSinProveedorReal()
    {
        using var f = new Datos();
        await Falla(503, () => f.S.ConfirmarCustodia(Cliente, new(1, "referencia"), new CustodiaPendienteOnvo(), default));
        Assert.Empty(await f.Db.CustodiasPago.ToListAsync());
        Assert.Empty(await f.Db.MovimientosCustodia.ToListAsync());
    }

    [Fact]
    public async Task ContratoCustodiaValidaIdentidadAprobacionReclamosEIdempotencia()
    {
        using var f = new Datos(); await f.S.Inicializar();
        foreach (var (key, value) in new[] { ("negocio.max_pago_crc","1000000"), ("negocio.comision_porcentaje","3.5") })
        { var p = await f.Db.Configuraciones.SingleAsync(c => c.Clave == key); await f.S.GuardarParametro(Admin, key, new(p.Version, value)); }
        var proveedor = new Mock<IProveedorCustodia>(); proveedor.SetupGet(p => p.Disponible).Returns(true);
        proveedor.SetupGet(p => p.Motivo).Returns("Prueba de contrato; no mueve dinero");
        proveedor.Setup(p => p.VerificarRetencion("pago-1", default)).ReturnsAsync(new RetencionVerificada("pago-1",1,7,21,100000,"CRC",f.S.Ahora,true));
        await f.S.ConfirmarCustodia(Cliente, new(1,"pago-1"), proveedor.Object,default);
        await f.S.ConfirmarCustodia(Cliente, new(1,"pago-1"), proveedor.Object,default);
        var c = await f.Db.CustodiasPago.SingleAsync();
        await Falla(409, () => f.S.LiberarCustodia(Cliente,c.Id,new(c.Version),proveedor.Object,default));
        await f.Aprobar();
        proveedor.Setup(p => p.Liberar("pago-1",$"construapp-custodia-{c.Id}",default)).ReturnsAsync(new LiberacionVerificada("pago-1","transferencia-1",true));
        await f.S.LiberarCustodia(Cliente,c.Id,new(c.Version),proveedor.Object,default);
        await f.S.LiberarCustodia(Cliente,c.Id,new(c.Version),proveedor.Object,default);
        Assert.Equal("Liberado",c.Estado); Assert.Equal(3.5m,c.ComisionPorcentaje);
        Assert.Single(await f.Db.MovimientosCustodia.ToListAsync());
        proveedor.Verify(p => p.Liberar("pago-1",$"construapp-custodia-{c.Id}",default),Times.Once);
    }

    [Fact]
    public async Task CustodiaNotificaTrasQuinceDiasSinAprobacionNiRechazo()
    {
        using var f = new Datos();
        f.Db.CustodiasPago.Add(new CustodiaPago { ProyectoId=1,ClienteId=7,ConstructorUsuarioId=21,Referencia="test",Monto=10,RecibidoUtc=f.S.Ahora.AddDays(-16) });
        await f.Db.SaveChangesAsync();
        Assert.Equal(1,await f.S.AvisarCustodiasInactivas()); Assert.Equal(0,await f.S.AvisarCustodiasInactivas());
        Assert.Equal(2,await f.Db.Notificaciones.CountAsync(n=>n.Tipo=="custodia_inactiva"));
    }

    [Fact]
    public async Task InicializacionConservaAceptacionHistoricaSinAprobarTrabajosNuevos()
    {
        using var f = new Datos();
        f.P.Estado = EstadoProyecto.Completado;
        f.Db.CartasAceptacion.Add(new CartaAceptacion { ProyectoId=1,PropuestaId=1,Aceptado=true,
            FechaEmision=f.S.Ahora.AddDays(-2),FechaAceptacion=f.S.Ahora.AddDays(-2) });
        f.Db.Proyectos.Add(new Proyecto { Id=2,ClienteId=7,Titulo="Sin aprobación",Estado=EstadoProyecto.Completado });
        await f.Db.SaveChangesAsync();
        await f.S.Inicializar();
        Assert.Equal(f.S.Ahora.AddDays(-2),f.P.AprobadoUtc);
        Assert.Null((await f.Db.Proyectos.FindAsync(2))!.AprobadoUtc);
        Assert.Contains("aceptación histórica",(await f.S.LeerCarta(Cliente,1)).DocumentoTexto);
    }

    [Theory]
    [InlineData(false,1,7,21,100000,"CRC")]
    [InlineData(true,2,7,21,100000,"CRC")]
    [InlineData(true,1,8,21,100000,"CRC")]
    [InlineData(true,1,7,22,100000,"CRC")]
    [InlineData(true,1,7,21,-1,"CRC")]
    [InlineData(true,1,7,21,100000,"USD")]
    public async Task CustodiaRechazaReservasSinCobroYComprobantesAjenos(bool retenido,int pid,int cliente,int constructor,decimal monto,string moneda)
    {
        using var f=new Datos();
        var proveedor=new Mock<IProveedorCustodia>();proveedor.SetupGet(x=>x.Disponible).Returns(true);
        proveedor.Setup(x=>x.VerificarRetencion("ref",default)).ReturnsAsync(new RetencionVerificada("ref",pid,cliente,constructor,monto,moneda,f.S.Ahora,retenido));
        await Falla(409,()=>f.S.ConfirmarCustodia(Cliente,new(1,"ref"),proveedor.Object,default));
        Assert.Empty(await f.Db.CustodiasPago.ToListAsync());
    }

    [Theory]
    [InlineData("SinReferencia",400)]
    [InlineData("Ajeno",403)]
    [InlineData("Deshabilitado",400)]
    [InlineData("SinConfiguracion",503)]
    public async Task ConfirmacionOnvoNoRegistraPagosSinVerificacion(string caso,int status)
    {
        using var f=new Datos();
        f.Db.Facturas.Add(new Factura { Id=1,ProyectoId=1,ConstructorId=4,Numero="QA-1",MontoTotal=100000 });
        if(caso=="Deshabilitado") f.Db.Configuraciones.Add(new ConfiguracionGlobal { Clave="pagos.Tarjeta.habilitado",Valor="false" });
        await f.Db.SaveChangesAsync();
        var http=new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var marketplace = Mock.Of<IOnvoMarketplaceClient>();
        var c=new OnvoPagosController(new UnitOfWork(f.Db),http.Object,
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OnvoPagosController>.Instance,
            marketplace, new OnvoCheckoutReconciler(f.Db, marketplace, f.Clock))
            { ControllerContext=Contexto(caso=="Ajeno"?Ajeno:Cliente) };
        var resultado=await c.Confirmar(1,new("enlace",caso=="SinReferencia"?null:"intencion"),f.Db,default);
        var obtenido=resultado switch { ObjectResult o => o.StatusCode, StatusCodeResult r=>r.StatusCode,ForbidResult=>403,_=>null };
        Assert.Equal(status,obtenido); Assert.Empty(await f.Db.PagosFactura.ToListAsync());
        http.VerifyNoOtherCalls();
    }

    private static ControllerContext Contexto(ClaimsPrincipal usuario) => new() { HttpContext=new DefaultHttpContext { User=usuario } };
    private sealed class Reloj : TimeProvider
    {
        private DateTimeOffset ahora = new(2026,11,12,6,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => ahora;
        public void Avanzar(TimeSpan t) => ahora += t;
    }
    private sealed class Datos : IDisposable
    {
        public AppDbContext Db { get; } = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public Reloj Clock { get; } = new();
        public Sprint4Service S { get; }
        public Proyecto P { get; }
        public Datos()
        {
            S = new(Db,Clock);
            Db.Users.AddRange(new Usuario { Id=7,Nombre="Cliente",Rol=Rol.Cliente }, new Usuario { Id=8,Nombre="Ajeno",Rol=Rol.Cliente },
                new Usuario { Id=21,Nombre="Constructor",Rol=Rol.Constructor }, new Usuario { Id=99,Nombre="Admin",Rol=Rol.Admin });
            Db.PerfilesConstructor.Add(new PerfilConstructor { Id=4,UsuarioId=21,NombreEmpresa="Empresa",Telefono="88888888",EmailContacto="privado@example.com" });
            P=new Proyecto { Id=1,ClienteId=7,Titulo="Obra",Estado=EstadoProyecto.EnCurso };
            Db.Proyectos.Add(P); Db.Propuestas.Add(new Propuesta { Id=1,ProyectoId=1,ConstructorId=4,Estado=EstadoPropuesta.Aceptada });
            Db.SaveChanges();
        }
        public async Task Entregar()
        {
            Db.AvancesObra.Add(new AvanceObra { ProyectoId=1,ConstructorId=4,Titulo="Entrega",PorcentajeAvance=100 });
            await Db.SaveChangesAsync(); await S.Entregar(Constructor,1,new(P.Version));
        }
        public async Task Aprobar() { await Entregar(); await S.Aprobar(Cliente,1,new(P.Version,"Conforme",true)); }
        public void Dispose() => Db.Dispose();
    }
}
