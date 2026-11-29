using System.Security.Claims;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Enums;
using ConstruApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly UserManager<Usuario> _userManager;
    private readonly IAuditoriaService   _auditoria;
    private readonly IUnitOfWork         _uow;

    public AdminController(UserManager<Usuario> userManager, IAuditoriaService auditoria, IUnitOfWork uow)
    {
        _userManager = userManager;
        _auditoria   = auditoria;
        _uow         = uow;
    }

    // GET api/admin/stats
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        var ahora  = DateTime.UtcNow;
        var hace30 = ahora.AddDays(-30);
        var users  = _userManager.Users;

        var total         = await users.CountAsync();
        var activos       = await users.CountAsync(u => u.Activo && u.EstadoCuenta != "Pendiente" && u.EstadoCuenta != "Rechazado");
        var bloqueados    = await users.CountAsync(u => !u.Activo && u.EstadoCuenta != "Pendiente");
        var pendientes    = await users.CountAsync(u => u.EstadoCuenta == "Pendiente");
        var nuevosEste30d = await users.CountAsync(u => u.CreatedAt >= hace30);

        return Ok(new
        {
            usuarios = new { total, activos, bloqueados, pendientes, nuevosEste30d }
        });
    }

    // GET api/admin/solicitudes
    [HttpGet("solicitudes")]
    public async Task<IActionResult> GetSolicitudes()
    {
        var pending = await _userManager.Users
            .Where(u => u.EstadoCuenta == "Pendiente")
            .OrderBy(u => u.CreatedAt)
            .Select(u => new
            {
                u.Id,
                u.Nombre,
                u.Email,
                rol            = u.Rol.ToString(),
                u.MotivoRegistro,
                u.Telefono,
                u.CreatedAt,
                u.EmailConfirmed,
            })
            .ToListAsync();

        return Ok(pending);
    }

    // POST api/admin/solicitudes/{id}/aprobar
    [HttpPost("solicitudes/{id:int}/aprobar")]
    public async Task<IActionResult> AprobarSolicitud(int id, [FromBody] AprobarRequest req)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound(new { message = "Usuario no encontrado." });
        if (user.EstadoCuenta != "Pendiente")
            return BadRequest(new { message = "Esta solicitud ya fue procesada." });

        if (Enum.TryParse<Rol>(req.Rol, true, out var rol))
            user.Rol = rol;

        user.Activo       = true;
        user.EstadoCuenta = "Activo";
        await _userManager.UpdateAsync(user);

        var adminId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var adminName = User.FindFirstValue("nombre") ?? "Admin";
        await _auditoria.RegistrarAsync(adminId, adminName, "AprobarSolicitud", "Admin",
            user.Id.ToString(), $"Cuenta aprobada con rol {user.Rol}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return Ok(new { message = "Cuenta aprobada correctamente." });
    }

    // POST api/admin/solicitudes/{id}/rechazar
    [HttpPost("solicitudes/{id:int}/rechazar")]
    public async Task<IActionResult> RechazarSolicitud(int id, [FromBody] RechazarRequest req)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound(new { message = "Usuario no encontrado." });
        if (user.EstadoCuenta != "Pendiente")
            return BadRequest(new { message = "Esta solicitud ya fue procesada." });

        user.EstadoCuenta = "Rechazado";
        user.Activo       = false;
        await _userManager.UpdateAsync(user);

        var adminId   = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var adminName = User.FindFirstValue("nombre") ?? "Admin";
        await _auditoria.RegistrarAsync(adminId, adminName, "RechazarSolicitud", "Admin",
            user.Id.ToString(), $"Motivo: {req.Motivo}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return Ok(new { message = "Solicitud rechazada." });
    }

    // GET api/admin/usuarios?estado=&q=&page=1&pageSize=20
    [HttpGet("usuarios")]
    public async Task<IActionResult> GetUsuarios(
        [FromQuery] string? estado,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var query = _userManager.Users.AsQueryable();

        if (!string.IsNullOrEmpty(estado))
            query = estado.ToLower() switch
            {
                "pendiente" => query.Where(u => u.EstadoCuenta == "Pendiente"),
                "activo"    => query.Where(u => u.Activo && u.EstadoCuenta != "Pendiente" && u.EstadoCuenta != "Rechazado"),
                "bloqueado" => query.Where(u => !u.Activo && u.EstadoCuenta != "Pendiente"),
                "rechazado" => query.Where(u => u.EstadoCuenta == "Rechazado"),
                _           => query,
            };

        if (!string.IsNullOrEmpty(q))
            query = query.Where(u => u.Nombre.Contains(q) || u.Email!.Contains(q));

        var total      = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(total / (double)pageSize);

        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Nombre,
                u.Email,
                rol           = u.Rol.ToString(),
                u.EstadoCuenta,
                u.Activo,
                u.EmailConfirmed,
                u.CreatedAt,
                u.UltimoAcceso,
                u.Telefono,
                u.MotivoRegistro,
            })
            .ToListAsync();

        return Ok(new { items, total, page, pageSize, totalPages });
    }

    // PUT api/admin/usuarios/{id}/activar
    [HttpPut("usuarios/{id:int}/activar")]
    public async Task<IActionResult> ActivarUsuario(int id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        user.Activo       = true;
        user.EstadoCuenta = "Activo";
        await _userManager.UpdateAsync(user);
        return Ok(new { message = "Usuario activado." });
    }

    // PUT api/admin/usuarios/{id}/bloquear
    [HttpPut("usuarios/{id:int}/bloquear")]
    public async Task<IActionResult> BloquearUsuario(int id, [FromBody] BloquearRequest req)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        user.Activo = false;
        await _userManager.UpdateAsync(user);
        return Ok(new { message = "Usuario bloqueado." });
    }

    // PUT api/admin/usuarios/{id}/rol
    [HttpPut("usuarios/{id:int}/rol")]
    public async Task<IActionResult> CambiarRol(int id, [FromBody] CambiarRolRequest req)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        if (!Enum.TryParse<Rol>(req.Rol, true, out var rol))
            return BadRequest(new { message = "Rol inválido." });

        // Protección último administrador
        if (user.Rol == Rol.Admin && rol != Rol.Admin)
        {
            var otrosAdmins = _userManager.Users.Count(u => u.Rol == Rol.Admin && u.Id != id);
            if (otrosAdmins == 0)
                return BadRequest(new { message = "No se puede cambiar el rol: es el único administrador del sistema." });
        }

        user.Rol = rol;
        await _userManager.UpdateAsync(user);
        return Ok(new { message = "Rol actualizado." });
    }

    // ── Reportes ──────────────────────────────────────────────────────────────

    // GET api/admin/reportes/proyectos?periodo=30
    [HttpGet("reportes/proyectos")]
    public async Task<IActionResult> ReporteProyectos([FromQuery] int periodo = 30)
    {
        var desde = DateTime.UtcNow.AddDays(-periodo);
        var todos = await _uow.Proyectos.FindAsync(_ => true);

        var activos   = todos.Count(p => p.Estado == EstadoProyecto.EnCurso);
        var cerrados  = todos.Count(p => p.Estado == EstadoProyecto.Completado || p.Estado == EstadoProyecto.Cancelado);
        var publicados = todos.Count(p => p.Estado == EstadoProyecto.Publicado || p.Estado == EstadoProyecto.EnPropuestas);
        var total     = todos.Count();

        var porEstado = new[]
        {
            new { estado = "En Curso",    cantidad = activos },
            new { estado = "Completados", cantidad = todos.Count(p => p.Estado == EstadoProyecto.Completado) },
            new { estado = "Cancelados",  cantidad = todos.Count(p => p.Estado == EstadoProyecto.Cancelado) },
            new { estado = "Publicados",  cantidad = publicados },
            new { estado = "Borradores",  cantidad = todos.Count(p => p.Estado == EstadoProyecto.Borrador) },
        };

        var recientes = todos
            .Where(p => p.FechaPublicacion >= desde)
            .OrderByDescending(p => p.FechaPublicacion)
            .Take(20)
            .Select(p => new { p.Id, p.Titulo, estado = p.Estado.ToString(), fechaCreacion = p.FechaPublicacion })
            .ToList();

        return Ok(new { periodo, total, activos, cerrados, porEstado, recientes });
    }

    // GET api/admin/reportes/facturacion?periodo=30
    [HttpGet("reportes/facturacion")]
    public async Task<IActionResult> ReporteFacturacion([FromQuery] int periodo = 30)
    {
        var desde    = DateTime.UtcNow.AddDays(-periodo);
        var facturas = await _uow.Facturas.FindAsync(f => f.FechaEmision >= desde);
        var proyectos = await _uow.Proyectos.FindAsync(_ => true);
        var pMap     = proyectos.ToDictionary(p => p.Id, p => p.Titulo);

        var totalFacturado = facturas.Sum(f => f.MontoTotal);
        var totalCobrado   = facturas.Sum(f => f.MontoPagado);
        var totalPendiente = totalFacturado - totalCobrado;

        var desglose = facturas
            .GroupBy(f => f.ProyectoId)
            .Select(g => new
            {
                proyectoId     = g.Key,
                tituloProyecto = pMap.GetValueOrDefault(g.Key, $"Proyecto #{g.Key}"),
                facturado      = g.Sum(f => f.MontoTotal),
                cobrado        = g.Sum(f => f.MontoPagado),
                pendiente      = g.Sum(f => f.MontoTotal - f.MontoPagado),
                cantidad       = g.Count(),
            })
            .OrderByDescending(x => x.facturado)
            .ToList();

        return Ok(new
        {
            periodo, totalFacturado, totalCobrado, totalPendiente,
            facturas = facturas.Count(), desglose
        });
    }
}

public record AprobarRequest(string Rol);
public record RechazarRequest(string Motivo);
public record BloquearRequest(string? Motivo);
public record CambiarRolRequest(string Rol);
