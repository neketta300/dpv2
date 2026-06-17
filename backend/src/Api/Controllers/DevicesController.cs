using Application.DTOs.Device;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Api.Hubs;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/devices")]
[EnableRateLimiting("general")]
public class DevicesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly IHubContext<AgentHub> _agentHub;

    public DevicesController(ApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService, IHubContext<AgentHub> agentHub)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
        _agentHub = agentHub;
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? status, CancellationToken ct)
    {
        var query = _context.Devices
            .AsNoTracking()
            .Include(d => d.Workstation)
            .AsQueryable();

        if (!string.IsNullOrEmpty(status) && status != "all")
        {
            query = query.Where(d => d.Status == status);
        }

        if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(d => d.Workstation != null && d.Workstation.RegionId == _currentUser.RegionId);
        }
        else if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            query = query.Where(d => d.Workstation != null && d.Workstation.OvdId == _currentUser.OvdId);
        }

        var devices = await query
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
                d.Notes,
                d.CreatedAt,
                d.UpdatedAt,
                WorkstationId = d.WorkstationId,
                WorkstationName = d.Workstation != null ? d.Workstation.Hostname : "—",
                RegionId = d.Workstation != null ? d.Workstation.RegionId : null,
                OvdId = d.Workstation != null ? d.Workstation.OvdId : null,
            })
            .ToListAsync(ct);

        return Ok(devices);
    }

    [AllowAnonymous]
    [HttpPost("detected")]
    public async Task<IActionResult> Detected([FromBody] DeviceDetectedRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        // Check if device already exists by serial + VID + PID + workstation
        // VID+PID are required to avoid collisions when different adapters share the same serial number
        var existing = await _context.Devices
            .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id
                && d.SerialNumber == request.SerialNumber
                && d.VendorId == request.VendorId
                && d.ProductId == request.ProductId, ct);

        if (existing == null && string.IsNullOrEmpty(request.SerialNumber))
        {
            existing = await _context.Devices
                .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id && d.VendorId == request.VendorId && d.ProductId == request.ProductId && d.Name == request.Name, ct);
        }

        if (existing == null && request.Type == "usb")
        {
            // Composite USB devices share VID+PID across multiple interfaces with different serials
            existing = await _context.Devices
                .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id && d.VendorId == request.VendorId && d.ProductId == request.ProductId, ct);

            // Race-condition guard: initial scan + WMI event for the same device can arrive within seconds
            if (existing == null)
            {
                var recentThreshold = DateTime.UtcNow.AddSeconds(-5);
                existing = await _context.Devices
                    .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id
                        && d.VendorId == request.VendorId
                        && d.ProductId == request.ProductId
                        && (d.UpdatedAt ?? d.CreatedAt) >= recentThreshold, ct);
            }
        }

        if (existing != null)
        {
            existing.Name = request.Name;
            existing.VendorId = request.VendorId;
            existing.ProductId = request.ProductId;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.IsConnected = true;
            await _context.SaveChangesAsync(ct);
            return Ok(new { deviceId = existing.Id, status = existing.Status, message = "Устройство обновлено" });
        }

        var device = new Device
        {
            Id = Guid.NewGuid(),
            WorkstationId = workstation.Id,
            Type = request.Type,
            Name = request.Name,
            SerialNumber = request.SerialNumber,
            VendorId = request.VendorId,
            ProductId = request.ProductId,
            Status = "pending",
            IsConnected = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _context.Devices.Add(device);

        var incident = new Incident
        {
            Id = Guid.NewGuid(),
            WorkstationId = workstation.Id,
            DeviceId = device.Id,
            Severity = "medium",
            Type = "usb_insertion",
            Description = $"Обнаружено USB-устройство: {request.Name} (VID:{request.VendorId} PID:{request.ProductId})",
            CreatedAt = DateTime.UtcNow,
        };

        _context.Incidents.Add(incident);
        await _context.SaveChangesAsync(ct);

        return Ok(new { deviceId = device.Id, status = device.Status, message = "Устройство обнаружено" });
    }

    [AllowAnonymous]
    [HttpPost("removed")]
    public async Task<IActionResult> Removed([FromBody] DeviceRemovedRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        // Match using the same fallback logic as Detected (include VID+PID to avoid cross-device collisions)
        var existing = await _context.Devices
            .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id
                && d.SerialNumber == request.SerialNumber
                && d.VendorId == request.VendorId
                && d.ProductId == request.ProductId, ct);

        if (existing == null && string.IsNullOrEmpty(request.SerialNumber))
        {
            existing = await _context.Devices
                .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id && d.VendorId == request.VendorId && d.ProductId == request.ProductId && d.Name == request.Name, ct);
        }

        if (existing == null)
        {
            existing = await _context.Devices
                .FirstOrDefaultAsync(d => d.WorkstationId == workstation.Id && d.VendorId == request.VendorId && d.ProductId == request.ProductId, ct);
        }

        if (existing != null)
        {
            existing.IsConnected = false;
            existing.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
            return Ok(new { deviceId = existing.Id, status = existing.Status, message = "Устройство отключено" });
        }

        return Ok(new { message = "Устройство не зарегистрировано" });
    }

    [AllowAnonymous]
    [HttpPost("clear-connected")]
    public async Task<IActionResult> ClearConnected([FromBody] ClearConnectedRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        // Remove duplicate pending devices, keeping the most recent per VID+PID
        var allDevices = await _context.Devices
            .Where(d => d.WorkstationId == workstation.Id)
            .ToListAsync(ct);

        foreach (var group in allDevices.GroupBy(d => new { d.VendorId, d.ProductId }).Where(g => g.Count() > 1))
        {
            var toKeep = group
                .OrderByDescending(d => d.Status == "approved" || d.Status == "blocked" ? 2 : d.Status == "pending" ? 1 : 0)
                .ThenByDescending(d => d.UpdatedAt ?? d.CreatedAt)
                .First();

            var toDeleteIds = group
                .Where(d => d.Id != toKeep.Id && d.Status == "pending")
                .Select(d => d.Id)
                .ToList();

            if (toDeleteIds.Count > 0)
            {
                await _context.Devices
                    .Where(d => toDeleteIds.Contains(d.Id))
                    .ExecuteDeleteAsync(ct);
            }
        }

        await _context.Devices
            .Where(d => d.WorkstationId == workstation.Id && d.IsConnected)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.IsConnected, false), ct);

        return Ok(new { message = "Список подключённых устройств очищен" });
    }

    [AllowAnonymous]
    [HttpGet("policies/{machineId}")]
    public async Task<IActionResult> GetPolicies(string machineId, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == machineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Рабочая станция не найдена" });

        var devices = await _context.Devices
            .AsNoTracking()
            .Where(d => d.WorkstationId == workstation.Id && (d.IsConnected || d.Status == "blocked"))
            .Select(d => new
            {
                d.Id,
                d.VendorId,
                d.ProductId,
                d.SerialNumber,
                d.Status,
            })
            .ToListAsync(ct);

        return Ok(devices);
    }

    [Authorize(Roles = "SuperAdmin,OVDAdmin")]
    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var device = await _context.Devices
            .Include(d => d.Workstation)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null) return NotFound();

        device.Status = "approved";
        device.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);
        await _auditService.LogAsync(_currentUser.UserId, "device_approve", "Device", id, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        // Notify agent to unblock the device immediately
        if (device.Workstation != null && !string.IsNullOrEmpty(device.Workstation.MachineId)
            && !string.IsNullOrEmpty(device.VendorId) && !string.IsNullOrEmpty(device.ProductId))
        {
            await _agentHub.Clients.Group(device.Workstation.MachineId)
                .SendAsync("UnblockDevice", new
                {
                    deviceId = device.Id,
                    vendorId = device.VendorId,
                    productId = device.ProductId,
                    name = device.Name,
                }, ct);
        }

        return Ok(new { message = "Устройство одобрено" });
    }

    [Authorize(Roles = "SuperAdmin,OVDAdmin")]
    [HttpPost("{id:guid}/block")]
    public async Task<IActionResult> Block(Guid id, CancellationToken ct)
    {
        var device = await _context.Devices
            .Include(d => d.Workstation)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null) return NotFound();

        device.Status = "blocked";
        device.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);
        await _auditService.LogAsync(_currentUser.UserId, "device_block", "Device", id, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        // Notify agent to block the device immediately
        if (device.Workstation != null && !string.IsNullOrEmpty(device.Workstation.MachineId)
            && !string.IsNullOrEmpty(device.VendorId) && !string.IsNullOrEmpty(device.ProductId))
        {
            await _agentHub.Clients.Group(device.Workstation.MachineId)
                .SendAsync("BlockDevice", new
                {
                    deviceId = device.Id,
                    vendorId = device.VendorId,
                    productId = device.ProductId,
                    name = device.Name,
                }, ct);
        }

        return Ok(new { message = "Устройство заблокировано" });
    }

    [Authorize(Roles = "SuperAdmin,OVDAdmin")]
    [HttpPatch("{id:guid}/notes")]
    public async Task<IActionResult> UpdateNotes(Guid id, [FromBody] UpdateDeviceNotesRequest request, CancellationToken ct)
    {
        var device = await _context.Devices
            .Include(d => d.Workstation)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null) return NotFound();

        if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            if (device.Workstation == null || device.Workstation.OvdId != _currentUser.OvdId)
                return Forbid();
        }
        else if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            if (device.Workstation == null || device.Workstation.RegionId != _currentUser.RegionId)
                return Forbid();
        }

        device.Notes = request.Notes ?? "";
        device.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);
        await _auditService.LogAsync(_currentUser.UserId, "device_notes_update", "Device", id, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Заметка обновлена", notes = device.Notes });
    }

    [Authorize(Roles = "SuperAdmin,OVDAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var device = await _context.Devices
            .Include(d => d.Workstation)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null) return NotFound();

        // Role-based access check
        if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            if (device.Workstation == null || device.Workstation.OvdId != _currentUser.OvdId)
                return Forbid();
        }
        else if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            if (device.Workstation == null || device.Workstation.RegionId != _currentUser.RegionId)
                return Forbid();
        }

        // Clear DeviceId references in related incidents to avoid FK violation on delete
        var relatedIncidents = await _context.Incidents
            .Where(i => i.DeviceId == device.Id)
            .ToListAsync(ct);

        foreach (var incident in relatedIncidents)
        {
            incident.DeviceId = null;
        }

        _context.Devices.Remove(device);
        await _context.SaveChangesAsync(ct);
        await _auditService.LogAsync(_currentUser.UserId, "device_delete", "Device", id, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new { message = "Устройство удалено" });
    }

    public record UpdateDeviceNotesRequest(string? Notes);
}
