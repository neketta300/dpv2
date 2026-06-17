using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
[EnableRateLimiting("general")]
public class DashboardController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public DashboardController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-2);

        var totalWorkstations = await _context.Workstations.CountAsync(ct);
        var onlineWorkstations = await _context.Workstations
            .CountAsync(w => w.LastSeen >= cutoff, ct);
        var offlineWorkstations = totalWorkstations - onlineWorkstations;

        var totalIncidents = await _context.Incidents.CountAsync(ct);
        var totalDevices = await _context.Devices.CountAsync(d => d.IsConnected, ct);
        var pendingDevices = await _context.Devices.CountAsync(d => d.Status == "pending" && d.IsConnected, ct);
        var approvedDevices = await _context.Devices.CountAsync(d => d.Status == "approved" && d.IsConnected, ct);
        var blockedDevices = await _context.Devices.CountAsync(d => d.Status == "blocked" && d.IsConnected, ct);

        var stats = new
        {
            totalWorkstations,
            onlineWorkstations,
            offlineWorkstations,
            totalIncidents,
            totalDevices,
            pendingDevices,
            approvedDevices,
            blockedDevices,
        };

        return Ok(stats);
    }

    [HttpGet("regions")]
    public async Task<IActionResult> GetRegionStats(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-2);
        var regions = await _context.Regions.AsNoTracking().ToListAsync(ct);

        var result = new List<object>();
        foreach (var region in regions)
        {
            var workstations = await _context.Workstations
                .AsNoTracking()
                .Where(w => w.RegionId == region.Id)
                .ToListAsync(ct);

            var incidents = await _context.Incidents
                .AsNoTracking()
                .CountAsync(i => i.Workstation != null && i.Workstation.RegionId == region.Id, ct);

            result.Add(new
            {
                regionId = region.Id,
                regionName = region.Name,
                totalWorkstations = workstations.Count,
                onlineWorkstations = workstations.Count(w => w.LastSeen >= cutoff),
                offlineWorkstations = workstations.Count(w => w.LastSeen < cutoff),
                totalIncidents = incidents,
            });
        }

        return Ok(result);
    }
}
