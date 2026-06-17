using Api.Hubs;
using Application.DTOs.Workstation;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Api.Services;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/workstations")]
[Authorize]
[EnableRateLimiting("general")]
public class WorkstationsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IHubContext<AgentHub> _agentHub;
    private readonly IAuditService _auditService;
    private readonly WakeOnLanService _wakeOnLan;
    private readonly ILogger<WorkstationsController> _logger;

    public WorkstationsController(ApplicationDbContext context, ICurrentUserService currentUser, IHubContext<AgentHub> agentHub, IAuditService auditService, WakeOnLanService wakeOnLan, ILogger<WorkstationsController> logger)
    {
        _context = context;
        _currentUser = currentUser;
        _agentHub = agentHub;
        _auditService = auditService;
        _wakeOnLan = wakeOnLan;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var query = _context.Workstations.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(w => w.RegionId == _currentUser.RegionId);
        }
        else if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            query = query.Where(w => w.OvdId == _currentUser.OvdId);
        }
        else if (_currentUser.IsInRole("Auditor") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(w => w.RegionId == _currentUser.RegionId);
        }

        var workstations = await query
            .Select(w => new
            {
                w.Id,
                w.Hostname,
                w.IpAddress,
                w.MachineId,
                w.MacAddress,
                w.RegionId,
                Region = w.Region == null ? null : new { w.Region.Name },
                w.OvdId,
                Ovd = w.Ovd == null ? null : new { w.Ovd.Name },
                w.Status,
                w.LastSeen,
                w.AgentVersion,
                w.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(workstations);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWorkstationRequest request, CancellationToken ct)
    {
        var ws = await _context.Workstations.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        if (request.Hostname != null) ws.Hostname = request.Hostname;
        if (request.IpAddress != null) ws.IpAddress = request.IpAddress;
        if (request.MacAddress != null) ws.MacAddress = request.MacAddress;
        if (request.RegionId.HasValue) ws.RegionId = request.RegionId;
        if (request.OvdId.HasValue) ws.OvdId = request.OvdId;

        await _context.SaveChangesAsync(ct);

        await _auditService.LogAsync(
            _currentUser.UserId,
            "workstation_update",
            "Workstation",
            ws.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Рабочая станция обновлена" });
    }

    [HttpPatch("{id:guid}/rdp-credentials")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> UpdateRdpCredentials(Guid id, [FromBody] UpdateRdpCredentialsRequest request, CancellationToken ct)
    {
        var ws = await _context.Workstations.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        if (request.RdpUsername != null) ws.RdpUsername = request.RdpUsername;
        if (request.RdpPassword != null) ws.RdpPassword = request.RdpPassword;

        await _context.SaveChangesAsync(ct);

        await _auditService.LogAsync(
            _currentUser.UserId,
            "workstation_rdp_credentials_update",
            "Workstation",
            ws.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "RDP-учётные данные обновлены" });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var ws = await _context.Workstations.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound();

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        return Ok(ws);
    }

    [HttpGet("{id:guid}/details")]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken ct)
    {
        var ws = await _context.Workstations
            .AsNoTracking()
            .Include(w => w.Region)
            .Include(w => w.Ovd)
            .FirstOrDefaultAsync(w => w.Id == id, ct);

        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        var devices = await _context.Devices
            .AsNoTracking()
            .Where(d => d.WorkstationId == id)
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .Select(d => new
            {
                d.Id,
                d.Name,
                d.Type,
                d.SerialNumber,
                d.VendorId,
                d.ProductId,
                d.Status,
                d.IsConnected,
                d.CreatedAt,
                d.UpdatedAt,
            })
            .ToListAsync(ct);

        var incidents = await _context.Incidents
            .AsNoTracking()
            .Where(i => i.WorkstationId == id)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                i.Type,
                i.Severity,
                i.Description,
                i.CreatedAt,
                i.ResolvedAt,
            })
            .ToListAsync(ct);

        var processes = await _context.Processes
            .AsNoTracking()
            .Where(p => p.WorkstationId == id && p.EndedAt == null)
            .OrderByDescending(p => p.StartedAt)
            .Take(50)
            .Select(p => new
            {
                p.Id,
                p.Pid,
                p.Name,
                p.Path,
                p.User,
                p.StartedAt,
            })
            .ToListAsync(ct);

        var interfaces = await _context.NetworkInterfaces
            .AsNoTracking()
            .Where(n => n.WorkstationId == id)
            .OrderByDescending(n => n.LastSeen)
            .Select(n => new
            {
                n.Name,
                n.Type,
                n.MacAddress,
                n.IpAddress,
                n.Status,
                n.LastSeen,
            })
            .ToListAsync(ct);

        return Ok(new
        {
            workstation = new
            {
                ws.Id,
                ws.Hostname,
                ws.IpAddress,
                ws.MachineId,
                ws.MacAddress,
                ws.Status,
                ws.LastSeen,
                ws.AgentVersion,
                ws.CreatedAt,
                Region = ws.Region?.Name,
                Ovd = ws.Ovd?.Name,
            },
            devices,
            incidents,
            processes,
            networkInterfaces = interfaces,
        });
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterWorkstationRequest request, CancellationToken ct)
    {
        var existing = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (existing != null)
        {
            existing.Hostname = request.Hostname;
            existing.IpAddress = request.IpAddress;
            existing.MacAddress = request.MacAddress;
            existing.AgentVersion = request.AgentVersion;
            existing.LastSeen = DateTime.UtcNow;
            existing.Status = "online";
            existing.RegionId = request.RegionId ?? existing.RegionId;
            existing.OvdId = request.OvdId ?? existing.OvdId;
            if (!string.IsNullOrEmpty(request.RdpUsername)) existing.RdpUsername = request.RdpUsername;
            if (!string.IsNullOrEmpty(request.RdpPassword)) existing.RdpPassword = request.RdpPassword;
            await _context.SaveChangesAsync(ct);
            return Ok(new { id = existing.Id, message = "Рабочая станция обновлена" });
        }

        var workstation = new Workstation
        {
            Id = Guid.NewGuid(),
            MachineId = request.MachineId,
            Hostname = request.Hostname,
            IpAddress = request.IpAddress,
            MacAddress = request.MacAddress,
            AgentVersion = request.AgentVersion,
            RegionId = request.RegionId,
            OvdId = request.OvdId,
            RdpUsername = request.RdpUsername ?? string.Empty,
            RdpPassword = request.RdpPassword ?? string.Empty,
            Status = "online",
            LastSeen = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
        };

        _context.Workstations.Add(workstation);
        await _context.SaveChangesAsync(ct);
        return Ok(new { id = workstation.Id, message = "Рабочая станция зарегистрирована" });
    }

    [AllowAnonymous]
    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat([FromBody] HeartbeatRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        workstation.LastSeen = DateTime.UtcNow;
        workstation.Status = "online";
        workstation.IpAddress = request.IpAddress;
        await _context.SaveChangesAsync(ct);

        return Ok(new { message = "Heartbeat получен" });
    }

    [AllowAnonymous]
    [HttpPost("shutdown")]
    public async Task<IActionResult> AgentShutdown([FromBody] HeartbeatRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        workstation.Status = "offline";
        workstation.LastSeen = DateTime.UtcNow.AddMinutes(-10);
        await _context.SaveChangesAsync(ct);

        // Mark all devices as disconnected since agent is shutting down
        await _context.Devices
            .Where(d => d.WorkstationId == workstation.Id && d.IsConnected)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.IsConnected, false), ct);

        return Ok(new { message = "Статус переведён в офлайн, USB-устройства отключены" });
    }

    [HttpPost("{id:guid}/shutdown-agent")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> ShutdownAgent(Guid id, CancellationToken ct)
    {
        var ws = await _context.Workstations.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        await _agentHub.Clients.Group(ws.MachineId).SendAsync("Shutdown", cancellationToken: ct);

        ws.Status = "offline";
        ws.LastSeen = DateTime.UtcNow.AddMinutes(-10);
        await _context.SaveChangesAsync(ct);

        await _auditService.LogAsync(
            _currentUser.UserId,
            "agent_shutdown",
            "Workstation",
            ws.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Команда отключения агента отправлена" });
    }

    [HttpPost("{id:guid}/start-agent")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> StartAgent(Guid id, CancellationToken ct)
    {
        var ws = await _context.Workstations.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(ws.MacAddress))
            return BadRequest(new { message = "MAC-адрес не указан для рабочей станции" });

        var success = await _wakeOnLan.SendMagicPacketAsync(ws.MacAddress, ct);

        if (!success)
            return StatusCode(500, new { message = "Не удалось отправить Wake-on-LAN пакет" });

        await _auditService.LogAsync(
            _currentUser.UserId,
            "agent_start",
            "Workstation",
            ws.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Команда включения агента отправлена (Wake-on-LAN)" });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var ws = await _context.Workstations.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws == null) return NotFound(new { message = "Рабочая станция не найдена" });

        if (!_currentUser.HasAccessToRegion(ws.RegionId) && !_currentUser.HasAccessToOvd(ws.OvdId))
            return Forbid();

        // Send shutdown command to the agent before deleting
        try
        {
            await _agentHub.Clients.Group(ws.MachineId).SendAsync("Shutdown", cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Не удалось отправить команду отключения агенту {MachineId}", ws.MachineId);
        }

        _context.Workstations.Remove(ws);
        await _context.SaveChangesAsync(ct);

        await _auditService.LogAsync(
            _currentUser.UserId,
            "workstation_delete",
            "Workstation",
            ws.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Рабочая станция удалена" });
    }

    public record UpdateRdpCredentialsRequest(string? RdpUsername, string? RdpPassword);
}
