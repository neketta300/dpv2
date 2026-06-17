using Application.DTOs.Incident;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/incidents")]
[Authorize]
[EnableRateLimiting("general")]
public class IncidentsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public IncidentsController(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var query = _context.Incidents
            .AsNoTracking()
            .Include(i => i.Workstation)
            .Include(i => i.Device)
            .AsQueryable();

        if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(i => _context.Workstations.Any(w => w.Id == i.WorkstationId && w.RegionId == _currentUser.RegionId));
        }
        else if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            query = query.Where(i => _context.Workstations.Any(w => w.Id == i.WorkstationId && w.OvdId == _currentUser.OvdId));
        }
        else if (_currentUser.IsInRole("Auditor") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(i => _context.Workstations.Any(w => w.Id == i.WorkstationId && w.RegionId == _currentUser.RegionId));
        }

        var incidents = await query
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new IncidentListItem
            {
                Id = i.Id,
                WorkstationId = i.WorkstationId,
                WorkstationName = i.Workstation.Hostname,
                DeviceId = i.DeviceId,
                DeviceName = i.Device != null ? i.Device.Name : null,
                Severity = i.Severity,
                Type = i.Type,
                Description = i.Description,
                CreatedAt = i.CreatedAt,
                ResolvedAt = i.ResolvedAt,
                ResolutionComment = i.ResolutionComment,
            })
            .ToListAsync(ct);
        return Ok(incidents);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateIncidentRequest request, CancellationToken ct)
    {
        var incident = new Incident
        {
            Id = Guid.NewGuid(),
            WorkstationId = request.WorkstationId,
            DeviceId = request.DeviceId,
            Severity = request.Severity,
            Type = request.Type,
            Description = request.Description,
            CreatedAt = DateTime.UtcNow,
        };

        _context.Incidents.Add(incident);
        await _context.SaveChangesAsync(ct);
        return Ok(incident);
    }

    [HttpPatch("{id:guid}/resolve")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ResolveIncidentRequest request, CancellationToken ct)
    {
        var incident = await _context.Incidents
            .Include(i => i.Workstation)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (incident == null)
            return NotFound(new { message = "Инцидент не найден" });

        if (!_currentUser.HasAccessToRegion(incident.Workstation?.RegionId) &&
            !_currentUser.HasAccessToOvd(incident.Workstation?.OvdId))
        {
            return Forbid();
        }

        incident.ResolvedAt = DateTime.UtcNow;
        incident.ResolutionComment = request.Comment;
        await _context.SaveChangesAsync(ct);

        return Ok(new
        {
            message = "Инцидент решён",
            incident = new IncidentListItem
            {
                Id = incident.Id,
                WorkstationId = incident.WorkstationId,
                WorkstationName = incident.Workstation?.Hostname ?? "",
                DeviceId = incident.DeviceId,
                DeviceName = incident.Device?.Name,
                Severity = incident.Severity,
                Type = incident.Type,
                Description = incident.Description,
                CreatedAt = incident.CreatedAt,
                ResolvedAt = incident.ResolvedAt,
                ResolutionComment = incident.ResolutionComment,
            }
        });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var incident = await _context.Incidents
            .Include(i => i.Workstation)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (incident == null)
            return NotFound(new { message = "Инцидент не найден" });

        if (!_currentUser.HasAccessToRegion(incident.Workstation?.RegionId) &&
            !_currentUser.HasAccessToOvd(incident.Workstation?.OvdId))
        {
            return Forbid();
        }

        _context.Incidents.Remove(incident);
        await _context.SaveChangesAsync(ct);

        return Ok(new { message = "Инцидент удалён" });
    }
}
