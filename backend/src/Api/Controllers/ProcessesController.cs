using Application.DTOs.Process;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/processes")]
[EnableRateLimiting("general")]
public class ProcessesController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ProcessesController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var processes = await _context.Processes
            .AsNoTracking()
            .OrderByDescending(p => p.StartedAt)
            .Take(1000)
            .ToListAsync(ct);
        return Ok(processes);
    }

    [AllowAnonymous]
    [HttpPost("snapshot")]
    public async Task<IActionResult> Snapshot([FromBody] ProcessSnapshotRequest request, CancellationToken ct)
    {
        var workstation = await _context.Workstations
            .FirstOrDefaultAsync(w => w.MachineId == request.MachineId, ct);

        if (workstation == null)
            return NotFound(new { message = "Workstation not found" });

        foreach (var proc in request.Processes)
        {
            var existing = await _context.Processes
                .FirstOrDefaultAsync(p => p.WorkstationId == workstation.Id && p.Pid == proc.Pid && p.EndedAt == null, ct);

            if (existing == null)
            {
                _context.Processes.Add(new Domain.Entities.Process
                {
                    Id = Guid.NewGuid(),
                    WorkstationId = workstation.Id,
                    Pid = proc.Pid,
                    ParentPid = proc.ParentPid,
                    Name = proc.Name,
                    Path = proc.Path,
                    User = proc.User,
                    StartedAt = proc.StartedAt,
                });
            }
            else
            {
                existing.Name = proc.Name;
                existing.Path = proc.Path;
                existing.User = proc.User;
            }
        }

        // Mark ended processes
        var activePids = request.Processes.Select(p => p.Pid).ToHashSet();
        var endedProcesses = await _context.Processes
            .Where(p => p.WorkstationId == workstation.Id && p.EndedAt == null && !activePids.Contains(p.Pid))
            .ToListAsync(ct);

        foreach (var ended in endedProcesses)
        {
            ended.EndedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(ct);
        return Ok(new { started = request.Processes.Count, ended = endedProcesses.Count });
    }
}
