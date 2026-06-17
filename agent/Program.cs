using Agent;
using Agent.Services;
using Serilog;

class Program
{
    [STAThread]
    static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .WriteTo.Console()
            .WriteTo.File("logs/agent-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        builder.Services.AddWindowsService(options =>
        {
            options.ServiceName = "OvdMonitoringAgent";
        });

        builder.Services.AddSingleton<MachineInfoService>();
        builder.Services.AddSingleton<UsbMonitorService>();
        builder.Services.AddSingleton<UsbBlockerService>();
        builder.Services.AddSingleton<NotificationService>();
        builder.Services.AddSingleton<ProcessMonitorService>();
        builder.Services.AddSingleton<NetworkMonitorService>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<AgentSettingsService>();
        builder.Services.AddSingleton<MainForm>();
        builder.Services.AddSingleton<Worker>();
        builder.Services.AddHttpClient();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Worker>());
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog();

        var host = builder.Build();
        await host.StartAsync();

        var mainForm = host.Services.GetRequiredService<MainForm>();
        mainForm.FormClosed += async (s, e) =>
        {
            await host.StopAsync();
        };

        Application.Run(mainForm);

        await host.WaitForShutdownAsync();
    }
}
