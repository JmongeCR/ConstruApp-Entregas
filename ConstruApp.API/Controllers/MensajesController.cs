using System.Security.Claims;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/mensajes")]
[Authorize]
public sealed class MensajesController : ControllerBase
{
    private static readonly HashSet<string> CanalesValidos = new(StringComparer.OrdinalIgnoreCase)
        { "General", "Cliente", "Tecnico", "Equipo" };

    private readonly IUnitOfWork _uow;
    private readonly UserManager<Usuario> _userManager;

    public MensajesController(IUnitOfWork uow, UserManager<Usuario> userManager)
    {
        _uow = uow;
        _userManager = userManager;
    }

    // ── Conversaciones del usuario (lista de proyectos con canales) ───────────
    [HttpGet("conversaciones")]
    public async Task<IActionResult> GetConversaciones()
    {
        var uid = GetUserId();
        var pids = await GetProyectosVisibles(uid);

        if (pids.Length == 0) return Ok(Array.Empty<object>());

        var proyectos = await _uow.Proyectos.FindAsync(p => pids.Contains(p.Id));
        var mensajes  = await _uow.Mensajes.FindAsync(m => pids.Contains(m.ProyectoId));
        var remIds    = mensajes.Select(m => m.RemitenteId).Distinct().ToList();
        var userMap   = await _userManager.Users
            .Where(u => remIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        var result = proyectos
            .OrderBy(p => p.Titulo)
            .Select(p =>
            {
                var msgs = mensajes.Where(m => m.ProyectoId == p.Id).ToList();
                var canales = CanalesValidos
                    .Select(canal =>
                    {
                        var cMsgs      = msgs.Where(m => m.Canal == canal).OrderByDescending(m => m.FechaEnvio).ToList();
                        var ultimo     = cMsgs.FirstOrDefault();
                        var noLeidos   = cMsgs.Count(m => !m.Leido && m.RemitenteId != uid);
                        return new
                        {
                            canal,
                            noLeidos,
                            ultimoMensaje = ultimo?.Contenido?.Length > 60
                                ? ultimo.Contenido[..57] + "…"
                                : ultimo?.Contenido,
                            ultimaFecha = ultimo?.FechaEnvio
                        };
                    })
                    .Where(c => c.ultimoMensaje != null || true) // mostrar todos los canales
                    .ToList();

                return new
                {
                    proyectoId   = p.Id,
                    titulo       = p.Titulo,
                    totalNoLeidos = canales.Sum(c => c.noLeidos),
                    canales
                };
            });

        return Ok(result);
    }

    // ── Contador de no leídos (badge en topbar) ───────────────────────────────
    [HttpGet("no-leidos")]
    public async Task<IActionResult> GetNoLeidos()
    {
        var uid  = GetUserId();
        var pids = await GetProyectosVisibles(uid);
        var count = pids.Length == 0 ? 0 :
            (await _uow.Mensajes.FindAsync(m => pids.Contains(m.ProyectoId) && !m.Leido && m.RemitenteId != uid))
            .Count();
        return Ok(new { total = count });
    }

    // ── Mensajes de un canal ──────────────────────────────────────────────────
    [HttpGet("proyecto/{pid:int}/canal/{canal}")]
    public async Task<IActionResult> GetCanalMensajes(int pid, string canal)
    {
        if (!CanalesValidos.Contains(canal))
            return BadRequest(new { message = "Canal inválido." });
        if (!await PuedeVerProyecto(pid)) return Forbid();

        var mensajes = (await _uow.Mensajes.FindAsync(m => m.ProyectoId == pid && m.Canal == canal))
            .OrderBy(m => m.FechaEnvio).ToList();
        var uids    = mensajes.Select(m => m.RemitenteId).Distinct().ToList();
        var userMap = await _userManager.Users
            .Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        // Marcar como leídos los mensajes que no son míos
        var uid      = GetUserId();
        var noLeidos = mensajes.Where(m => !m.Leido && m.RemitenteId != uid).ToList();
        foreach (var m in noLeidos) { m.Leido = true; await _uow.Mensajes.UpdateAsync(m); }
        if (noLeidos.Count > 0) await _uow.SaveChangesAsync();

        return Ok(mensajes.Select(m => new
        {
            m.Id, m.ProyectoId, m.Canal,
            remitenteId     = m.RemitenteId,
            remitenteNombre = userMap.GetValueOrDefault(m.RemitenteId, "Usuario"),
            m.Contenido, m.AdjuntoUrl, m.AdjuntoNombre, m.Leido, m.FechaEnvio
        }));
    }

    // ── Enviar mensaje a canal ────────────────────────────────────────────────
    [HttpPost("proyecto/{pid:int}/canal/{canal}")]
    public async Task<IActionResult> SendCanal(int pid, string canal, [FromBody] EnviarMensajeRequest req)
    {
        if (!CanalesValidos.Contains(canal))
            return BadRequest(new { message = "Canal inválido." });
        if (!await PuedeVerProyecto(pid)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Contenido))
            return BadRequest(new { message = "El mensaje no puede estar vacío." });
        if (req.Contenido.Length > 2000)
            return BadRequest(new { message = "El mensaje no puede superar 2000 caracteres." });

        var uid = GetUserId();
        var mensaje = new Mensaje
        {
            ProyectoId    = pid,
            RemitenteId   = uid,
            Canal         = canal,
            Contenido     = req.Contenido.Trim(),
            AdjuntoUrl    = req.AdjuntoUrl?.Trim(),
            AdjuntoNombre = req.AdjuntoNombre?.Trim(),
            Leido         = false,
            FechaEnvio    = DateTime.UtcNow
        };
        await _uow.Mensajes.AddAsync(mensaje);
        await _uow.SaveChangesAsync();

        var nombre = (await _userManager.FindByIdAsync(uid.ToString()))?.Nombre ?? "Usuario";
        return Created("", new
        {
            mensaje.Id, mensaje.ProyectoId, mensaje.Canal,
            remitenteId     = mensaje.RemitenteId,
            remitenteNombre = nombre,
            mensaje.Contenido, mensaje.AdjuntoUrl, mensaje.AdjuntoNombre, mensaje.Leido, mensaje.FechaEnvio
        });
    }

    // ── Marcar canal como leído ───────────────────────────────────────────────
    [HttpPut("proyecto/{pid:int}/canal/{canal}/leidos")]
    public async Task<IActionResult> MarcarLeidos(int pid, string canal)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var uid = GetUserId();
        var pendientes = await _uow.Mensajes.FindAsync(m =>
            m.ProyectoId == pid && m.Canal == canal && !m.Leido && m.RemitenteId != uid);
        foreach (var m in pendientes) { m.Leido = true; await _uow.Mensajes.UpdateAsync(m); }
        if (pendientes.Any()) await _uow.SaveChangesAsync();
        return NoContent();
    }

    // ── Chat legacy por proyecto (tab Chat en ObraDetalle) ────────────────────
    [HttpGet("proyecto/{pid:int}/chat")]
    public async Task<IActionResult> GetChatProyecto(int pid)
    {
        if (!await PuedeVerProyecto(pid)) return Forbid();
        var mensajes = (await _uow.Mensajes.FindAsync(m => m.ProyectoId == pid && m.Canal == "General"))
            .OrderBy(m => m.FechaEnvio).ToList();
        var uids    = mensajes.Select(m => m.RemitenteId).Distinct().ToList();
        var userMap = await _userManager.Users
            .Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
        return Ok(mensajes.Select(m => new
        {
            m.Id, m.ProyectoId,
            remitenteId     = m.RemitenteId,
            remitenteNombre = userMap.GetValueOrDefault(m.RemitenteId, "Usuario"),
            m.Contenido, m.AdjuntoUrl, m.AdjuntoNombre, m.FechaEnvio
        }));
    }

    [HttpPost("proyecto/{pid:int}/chat")]
    public async Task<IActionResult> SendChatProyecto(int pid, [FromBody] EnviarMensajeRequest req)
        => await SendCanal(pid, "General", req);

    // ── Mensajes por propuesta ────────────────────────────────────────────────
    [HttpGet("propuesta/{propuestaId:int}")]
    public async Task<IActionResult> GetByPropuesta(int propuestaId)
    {
        var propuesta = await _uow.Propuestas.GetByIdAsync(propuestaId);
        if (propuesta is null) return NotFound();
        if (!await PuedeVerProyecto(propuesta.ProyectoId)) return Forbid();
        var mensajes = (await _uow.Mensajes.FindAsync(m => m.PropuestaId == propuestaId))
            .OrderBy(m => m.FechaEnvio).ToList();
        var uids    = mensajes.Select(m => m.RemitenteId).Distinct().ToList();
        var userMap = await _userManager.Users
            .Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
        return Ok(mensajes.Select(m => new
        {
            m.Id, m.ProyectoId, m.PropuestaId,
            remitenteId     = m.RemitenteId,
            remitenteNombre = userMap.GetValueOrDefault(m.RemitenteId, "Usuario"),
            m.Contenido, m.AdjuntoUrl, m.AdjuntoNombre, m.FechaEnvio
        }));
    }

    // ── Send genérico ─────────────────────────────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Send([FromBody] EnviarMensajeRequest req)
    {
        if (req.ProyectoId <= 0) return BadRequest(new { message = "ProyectoId es obligatorio." });
        return await SendCanal(req.ProyectoId, req.Canal ?? "General", req);
    }

    // ── Preferencias de conversación (archivar / prioritaria) ─────────────────
    // GET /api/mensajes/preferencias
    [HttpGet("preferencias")]
    public async Task<IActionResult> GetPreferencias()
    {
        var uid   = GetUserId();
        var prefs = await _uow.ConversacionPreferencias.FindAsync(p => p.UsuarioId == uid);
        return Ok(prefs.Select(p => new { p.ProyectoId, p.Archivada, p.Prioritaria }));
    }

    // PUT /api/mensajes/preferencias/{proyectoId}
    [HttpPut("preferencias/{proyectoId:int}")]
    public async Task<IActionResult> SetPreferencias(int proyectoId, [FromBody] ConversacionPrefRequest req)
    {
        var uid  = GetUserId();
        var pref = (await _uow.ConversacionPreferencias.FindAsync(
            p => p.UsuarioId == uid && p.ProyectoId == proyectoId)).FirstOrDefault();

        if (pref is null)
        {
            pref = new ConversacionPreferencia { UsuarioId = uid, ProyectoId = proyectoId };
            if (req.Archivada.HasValue)   pref.Archivada   = req.Archivada.Value;
            if (req.Prioritaria.HasValue) pref.Prioritaria = req.Prioritaria.Value;
            await _uow.ConversacionPreferencias.AddAsync(pref);
        }
        else
        {
            if (req.Archivada.HasValue)   pref.Archivada   = req.Archivada.Value;
            if (req.Prioritaria.HasValue) pref.Prioritaria = req.Prioritaria.Value;
            await _uow.ConversacionPreferencias.UpdateAsync(pref);
        }
        await _uow.SaveChangesAsync();
        return Ok(new { pref.ProyectoId, pref.Archivada, pref.Prioritaria });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<int[]> GetProyectosVisibles(int uid)
    {
        if (User.IsInRole("Admin"))
        {
            var todos = await _uow.Proyectos.FindAsync(_ => true);
            return todos.Select(p => p.Id).ToArray();
        }
        if (User.IsInRole("Cliente"))
        {
            var propios = await _uow.Proyectos.FindAsync(p => p.ClienteId == uid);
            return propios.Select(p => p.Id).ToArray();
        }
        if (User.IsInRole("Constructor"))
        {
            var perfil = (await _uow.PerfilesConstructor.FindAsync(p => p.UsuarioId == uid)).FirstOrDefault();
            if (perfil is null) return [];
            var props = await _uow.Propuestas.FindAsync(p =>
                p.ConstructorId == perfil.Id &&
                (p.Estado == EstadoPropuesta.Aceptada || p.Estado == EstadoPropuesta.Finalizada));
            return props.Select(p => p.ProyectoId).Distinct().ToArray();
        }
        return [];
    }

    private async Task<bool> PuedeVerProyecto(int pid)
    {
        var uid  = GetUserId();
        var pids = await GetProyectosVisibles(uid);
        return pids.Contains(pid);
    }
}

public sealed class ConversacionPrefRequest
{
    public bool? Archivada   { get; set; }
    public bool? Prioritaria { get; set; }
}

public sealed class EnviarMensajeRequest
{
    public int     ProyectoId     { get; set; }
    public string  Contenido      { get; set; } = string.Empty;
    public string? Canal          { get; set; }
    public string? AdjuntoUrl     { get; set; }
    public string? AdjuntoNombre  { get; set; }
}
