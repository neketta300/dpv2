using System.Security.Claims;
using Application.Common;
using Application.Interfaces;

namespace Api.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? UserId => User?.GetUserId();
    public string? Role => User?.GetUserRole();
    public Guid? RegionId => User?.GetRegionId();
    public Guid? OvdId => User?.GetOvdId();

    public bool IsInRole(string role)
    {
        return User?.IsInRole(role) ?? false;
    }

    public bool HasAccessToRegion(Guid? regionId)
    {
        if (IsInRole("SuperAdmin")) return true;
        if (IsInRole("RegionalAdmin") && RegionId == regionId) return true;
        return false;
    }

    public bool HasAccessToOvd(Guid? ovdId)
    {
        if (IsInRole("SuperAdmin")) return true;
        if (IsInRole("RegionalAdmin") && RegionId == null) return true; // fallback
        if (IsInRole("OVDAdmin") && OvdId == ovdId) return true;
        return false;
    }
}
