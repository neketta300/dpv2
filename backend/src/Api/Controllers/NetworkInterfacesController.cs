using Application.DTOs.NetworkInterface;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/network")]
[EnableRateLimiting("general")]
public class NetworkInterfacesController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public NetworkInterfacesController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var interfaces = await _context.NetworkInterfaces
            .AsNoTracking()
            .ToListAsync(ct);
        return Ok(interfaces);
    }

    [AllowAnonymous]
    [HttpPost("snapshot")]
    public async Task<IActionResult> Snapshot([FromBody] NetworkSnapshotRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Workstation not found" });

        var incomingNames = request.Interfaces.Select(i => i.Name).ToHashSet();

        // Remove interfaces that are no longer present on this workstation
        var staleInterfaces = await _context.NetworkInterfaces
            .Where(n => n.WorkstationId == workstation.Id && !incomingNames.Contains(n.Name))
            .ToListAsync(ct);
        _context.NetworkInterfaces.RemoveRange(staleInterfaces);

        foreach (var net in request.Interfaces)
        {
            var existing = await _context.NetworkInterfaces
                .FirstOrDefaultAsync(n => n.WorkstationId == workstation.Id && n.Name == net.Name, ct);

            if (existing != null)
            {
                existing.Type = net.Type;
                existing.MacAddress = net.MacAddress;
                existing.IpAddress = net.IpAddress;
                existing.Status = net.Status;
                existing.LastSeen = DateTime.UtcNow;
            }
            else
            {
                _context.NetworkInterfaces.Add(new Domain.Entities.NetworkInterface
                {
                    Id = Guid.NewGuid(),
                    WorkstationId = workstation.Id,
                    Name = net.Name,
                    Type = net.Type,
                    MacAddress = net.MacAddress,
                    IpAddress = net.IpAddress,
                    Status = net.Status,
                    LastSeen = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                });
            }
        }

        await _context.SaveChangesAsync(ct);
        return Ok(new { count = request.Interfaces.Count });
    }
}
