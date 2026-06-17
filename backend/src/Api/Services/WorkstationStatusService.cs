using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public class WorkstationStatusService : BackgroundService
{
    private readonly ILogger<WorkstationStatusService> _logger;
    private readonly IServiceProvider _serviceProvider;

    public WorkstationStatusService(ILogger<WorkstationStatusService> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Служба статуса рабочих станций запущена");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var cutoff = DateTime.UtcNow.AddMinutes(-2);
                var staleWorkstations = await db.Workstations
                    .Where(w => w.Status == "online" && w.LastSeen < cutoff)
                    .ToListAsync(stoppingToken);

                if (staleWorkstations.Count > 0)
                {
                    foreach (var ws in staleWorkstations)
                    {
                        ws.Status = "offline";
                    }

                    await db.SaveChangesAsync(stoppingToken);

                    // Mark all devices of offline workstations as disconnected
                    var workstationIds = staleWorkstations.Select(w => w.Id).ToList();
                    var disconnectedDevices = await db.Devices
                        .Where(d => workstationIds.Contains(d.WorkstationId) && d.IsConnected)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.IsConnected, false), stoppingToken);

                    _logger.LogInformation("{Count} рабочих станций переведено в офлайн, {Devices} USB-устройств отключено", staleWorkstations.Count, disconnectedDevices);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка обновления статуса рабочих станций");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
