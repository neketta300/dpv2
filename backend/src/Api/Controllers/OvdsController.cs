using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/ovds")]
[Authorize]
[EnableRateLimiting("general")]
public class OvdsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public OvdsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var ovds = await _context.Ovds
            .AsNoTracking()
            .OrderBy(o => o.Name)
            .Select(o => new { o.Id, o.Name, o.RegionId })
            .ToListAsync(ct);
        return Ok(ovds);
    }
}
