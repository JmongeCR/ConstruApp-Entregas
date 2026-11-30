using System.Security.Claims;
using System.Text.Json;
using ConstruApp.API.Controllers;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.Tests;

public sealed class MensajesControllerTests
{
    [Fact]
    public async Task EnvioValidaContenidoPersisteYNotificaALaContraparte()
    {
        using var f = new Datos();
        var cliente = f.Controller(7, "Cliente");

        Assert.IsType<BadRequestObjectResult>(await cliente.SendCanal(1, "General", new("   "), default));
        Assert.Empty(await f.Db.Mensajes.ToListAsync());

        var creado = Assert.IsType<CreatedResult>(await cliente.SendCanal(1, "General", new("Avance confirmado"), default));
        Assert.NotNull(creado.Value);
        var mensaje = await f.Db.Mensajes.SingleAsync();
        Assert.Equal(7, mensaje.RemitenteId);
        Assert.Equal(21, mensaje.DestinatarioId);
        Assert.Equal(1, mensaje.PropuestaId);
        Assert.Equal("Avance confirmado", mensaje.Contenido);
        Assert.Contains(await f.Db.Notificaciones.ToListAsync(), n =>
            n.UsuarioId == 21 && n.Tipo == "nuevo_mensaje" && n.ProyectoId == 1);
        Assert.Contains(await f.Db.AuditoriaLogs.ToListAsync(), a => a.Accion == "EnviarMensaje");
    }

    [Fact]
    public async Task LecturaAislaProyectosYMarcaSoloMensajesDelDestinatario()
    {
        using var f = new Datos();
        await f.Controller(7, "Cliente").SendCanal(1, "General", new("Mensaje uno"), default);
        f.Db.Mensajes.Add(new Mensaje
        {
            ProyectoId = 1, PropuestaId = 1, RemitenteId = 21, DestinatarioId = 7,
            Canal = "General", Contenido = "Mensaje dos", Leido = false
        });
        await f.Db.SaveChangesAsync();

        var constructor = f.Controller(21, "Constructor");
        var lista = Assert.IsType<OkObjectResult>(await constructor.GetCanal(1, "General", default));
        Assert.Equal(2, Json(lista.Value!).GetArrayLength());
        Assert.True((await f.Db.Mensajes.SingleAsync(m => m.DestinatarioId == 21)).Leido);
        Assert.False((await f.Db.Mensajes.SingleAsync(m => m.DestinatarioId == 7)).Leido);

        var ajeno = f.Controller(8, "Cliente");
        Assert.IsType<ForbidResult>(await ajeno.GetCanal(1, "General", default));
    }

    [Fact]
    public async Task BandejaCuentaNoLeidosYProtegeCanalesInternos()
    {
        using var f = new Datos();
        await f.Controller(21, "Constructor").SendCanal(1, "General", new("Pendiente del cliente"), default);

        var cliente = f.Controller(7, "Cliente");
        var bandeja = Json(Assert.IsType<OkObjectResult>(await cliente.Conversaciones(default)).Value!);
        Assert.Equal(1, bandeja.GetArrayLength());
        Assert.Equal(1, bandeja[0].GetProperty("totalNoLeidos").GetInt32());
        Assert.Equal(2, bandeja[0].GetProperty("canales").GetArrayLength());

        var interno = Assert.IsType<ObjectResult>(await cliente.GetCanal(1, "Equipo", default));
        Assert.Equal(StatusCodes.Status403Forbidden, interno.StatusCode);
        var contador = Json(Assert.IsType<OkObjectResult>(await cliente.NoLeidos(default)).Value!);
        Assert.Equal(1, contador.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task AdjuntoRechazaContenidoQueNoSeaPdfReal()
    {
        using var f = new Datos();
        var cliente = f.Controller(7, "Cliente");
        var resultado = await cliente.SendChatProyecto(1,
            new("Adjunto", "data:application/pdf;base64," + Convert.ToBase64String("texto"u8.ToArray()), "archivo.pdf"), default);
        Assert.IsType<BadRequestObjectResult>(resultado);
        Assert.Empty(await f.Db.Mensajes.ToListAsync());
    }

    [Fact]
    public async Task BandejaPriorizaYArchivaSoloConversacionesDeProyectosCerrados()
    {
        using var f = new Datos();
        var cliente = f.Controller(7, "Cliente");
        Assert.IsType<ConflictObjectResult>(await cliente.EstadoConversacion(1,
            new(Archivada: true), default));

        var proyecto = await f.Db.Proyectos.SingleAsync();
        proyecto.Estado = EstadoProyecto.Completado;
        await f.Db.SaveChangesAsync();
        Assert.IsType<OkObjectResult>(await cliente.EstadoConversacion(1,
            new(Archivada: true, Prioritaria: true), default));

        Assert.Empty(Json(Assert.IsType<OkObjectResult>(await cliente.Conversaciones(false, null, default)).Value!).EnumerateArray());
        var archivadas = Json(Assert.IsType<OkObjectResult>(await cliente.Conversaciones(true, null, default)).Value!);
        Assert.Single(archivadas.EnumerateArray());
        Assert.True(archivadas[0].GetProperty("archivada").GetBoolean());
        Assert.True(archivadas[0].GetProperty("prioritaria").GetBoolean());
    }

    private static JsonElement Json(object value) =>
        JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private sealed class Datos : IDisposable
    {
        public AppDbContext Db { get; } = new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        public Datos()
        {
            Db.Users.AddRange(
                new Usuario { Id = 7, Nombre = "Cliente", Rol = Rol.Cliente },
                new Usuario { Id = 8, Nombre = "Ajeno", Rol = Rol.Cliente },
                new Usuario { Id = 21, Nombre = "Constructor", Rol = Rol.Constructor },
                new Usuario { Id = 99, Nombre = "Admin", Rol = Rol.Admin });
            Db.PerfilesConstructor.Add(new PerfilConstructor { Id = 4, UsuarioId = 21, NombreEmpresa = "Empresa" });
            Db.Proyectos.Add(new Proyecto { Id = 1, ClienteId = 7, Titulo = "Obra", Estado = EstadoProyecto.EnCurso });
            Db.Propuestas.Add(new Propuesta { Id = 1, ProyectoId = 1, ConstructorId = 4, Estado = EstadoPropuesta.Aceptada });
            Db.SaveChanges();
        }

        public MensajesController Controller(int id, string rol)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new(ClaimTypes.NameIdentifier, id.ToString()), new(ClaimTypes.Role, rol), new("nombre", rol)], "Test"));
            return new MensajesController(Db, new AuditoriaService(Db))
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
            };
        }

        public void Dispose() => Db.Dispose();
    }
}
