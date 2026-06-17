using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/remotesessions")]
[Authorize]
[EnableRateLimiting("general")]
public class RemoteSessionsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly GuacamoleService _guacamole;
    private readonly ILogger<RemoteSessionsController> _logger;

    public RemoteSessionsController(ApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService, GuacamoleService guacamole, ILogger<RemoteSessionsController> logger)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
        _guacamole = guacamole;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var query = _context.RemoteSessions
            .AsNoTracking()
            .Include(r => r.Workstation)
            .Include(r => r.Admin)
            .AsQueryable();

        if (_currentUser.IsInRole("RegionalAdmin") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(r => r.Workstation != null && r.Workstation.RegionId == _currentUser.RegionId);
        }
        else if (_currentUser.IsInRole("OVDAdmin") && _currentUser.OvdId.HasValue)
        {
            query = query.Where(r => r.Workstation != null && r.Workstation.OvdId == _currentUser.OvdId);
        }
        else if (_currentUser.IsInRole("Auditor") && _currentUser.RegionId.HasValue)
        {
            query = query.Where(r => r.Workstation != null && r.Workstation.RegionId == _currentUser.RegionId);
        }

        var sessions = await query.OrderByDescending(r => r.StartedAt).ToListAsync(ct);
        return Ok(sessions);
    }

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public async Task<IActionResult> Create([FromBody] CreateRemoteSessionRequest request, CancellationToken ct)
    {
        _logger.LogInformation("Remote session requested for workstation {WorkstationId} by user {UserId}", request.WorkstationId, _currentUser.UserId);

        var workstation = await _context.Workstations
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WorkstationId, ct);

        if (workstation == null)
        {
            _logger.LogWarning("Workstation {WorkstationId} not found", request.WorkstationId);
            return NotFound(new { message = "Workstation not found" });
        }

        if (!_currentUser.HasAccessToRegion(workstation.RegionId) &&
            !_currentUser.HasAccessToOvd(workstation.OvdId))
        {
            _logger.LogWarning("User {UserId} forbidden from accessing workstation {WorkstationId}", _currentUser.UserId, request.WorkstationId);
            return Forbid();
        }

        GuacamoleConnection guacConnection;
        try
        {
            guacConnection = await _guacamole.GetOrCreateConnectionAsync(workstation);
            _logger.LogInformation("Guacamole connection ready: id={ConnId}, url={Url}", guacConnection.Id, guacConnection.Url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create Guacamole connection for workstation {WorkstationId}", workstation.Id);
            return StatusCode(500, new { message = "Failed to create remote connection", detail = ex.Message });
        }

        var session = new RemoteSession
        {
            Id = Guid.NewGuid(),
            AdminId = _currentUser.UserId ?? Guid.Empty,
            WorkstationId = request.WorkstationId,
            StartedAt = DateTime.UtcNow,
            Status = "active",
        };

        _context.RemoteSessions.Add(session);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Remote session {SessionId} created and saved", session.Id);

        await _auditService.LogAsync(
            _currentUser.UserId,
            "remote_access_start",
            "Workstation",
            request.WorkstationId,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");

        return Ok(new
        {
            session.Id,
            session.AdminId,
            session.WorkstationId,
            session.StartedAt,
            session.Status,
            guacamoleUrl = guacConnection.Url,
        });
    }

    [HttpPatch("{id:guid}/end")]
    public async Task<IActionResult> End(Guid id, CancellationToken ct)
    {
        var session = await _context.RemoteSessions
            .Include(r => r.Workstation)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (session == null)
            return NotFound(new { message = "Session not found" });

        if (session.AdminId != _currentUser.UserId && !_currentUser.IsInRole("SuperAdmin"))
            return Forbid();

        session.EndedAt = DateTime.UtcNow;
        session.Status = "ended";
        await _context.SaveChangesAsync(ct);

        return Ok(new { message = "Session ended", session });
    }

    public record CreateRemoteSessionRequest(Guid WorkstationId);
}
