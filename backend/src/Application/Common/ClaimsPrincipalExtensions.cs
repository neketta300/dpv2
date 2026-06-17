using System.Security.Claims;

namespace Application.Common;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value;
        return claim != null && Guid.TryParse(claim, out var id) ? id : null;
    }

    public static string? GetUserRole(this ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.Role)?.Value;
    }

    public static Guid? GetRegionId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirst("regionId")?.Value;
        return !string.IsNullOrEmpty(claim) && Guid.TryParse(claim, out var id) ? id : null;
    }

    public static Guid? GetOvdId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirst("ovdId")?.Value;
        return !string.IsNullOrEmpty(claim) && Guid.TryParse(claim, out var id) ? id : null;
    }
}
