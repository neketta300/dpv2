using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;

namespace Api.Services;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _context;

    public AuditService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogAsync(Guid? userId, string action, string entityType, Guid? entityId, string ipAddress)
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = ipAddress,
            Timestamp = DateTime.UtcNow,
        };
        _context.AuditLogs.Add(log);
        await _context.SaveChangesAsync();
    }
}
