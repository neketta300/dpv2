using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public class ProcessCleanupService : BackgroundService
{
    private readonly ILogger<ProcessCleanupService> _logger;
    private readonly IServiceProvider _serviceProvider;

    public ProcessCleanupService(ILogger<ProcessCleanupService> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Служба очистки процессов запущена");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var cutoff = DateTime.UtcNow.AddDays(-3);
                var oldProcesses = db.Processes.Where(p => p.StartedAt < cutoff);
                var count = await oldProcesses.ExecuteDeleteAsync(stoppingToken);

                if (count > 0)
                {
                    _logger.LogInformation("Удалено {Count} процессов старше 3 дней", count);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка очистки процессов");
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
