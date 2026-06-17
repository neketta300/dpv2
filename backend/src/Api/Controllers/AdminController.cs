using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
[EnableRateLimiting("general")]
public class AdminController : ControllerBase
{
    [HttpGet("super")]
    [Authorize(Roles = "SuperAdmin")]
    public IActionResult SuperAdminOnly()
    {
        return Ok(new { message = "SuperAdmin access granted" });
    }

    [HttpGet("regional")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin")]
    public IActionResult RegionalAdminOnly()
    {
        return Ok(new { message = "RegionalAdmin access granted" });
    }

    [HttpGet("ovd")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public IActionResult OvdAdminOnly()
    {
        return Ok(new { message = "OVDAdmin access granted" });
    }

    [HttpGet("read")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin,Auditor")]
    public IActionResult ReadOnly()
    {
        return Ok(new { message = "Read access granted" });
    }

    [HttpPost("edit")]
    [Authorize(Roles = "SuperAdmin,RegionalAdmin,OVDAdmin")]
    public IActionResult EditAction()
    {
        return Ok(new { message = "Edit action performed" });
    }
}
