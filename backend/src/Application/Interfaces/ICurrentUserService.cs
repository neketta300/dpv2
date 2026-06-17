namespace Application.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Role { get; }
    Guid? RegionId { get; }
    Guid? OvdId { get; }
    bool IsInRole(string role);
    bool HasAccessToRegion(Guid? regionId);
    bool HasAccessToOvd(Guid? ovdId);
}
