using System.Drawing;

namespace Agent.Services;

public class TrayIconService : IDisposable
{
    private NotifyIcon? _notifyIcon;
    private Thread? _uiThread;
    private readonly ILogger<TrayIconService> _logger;
    private readonly AgentSettingsService _settingsService;
    private readonly IConfiguration _configuration;
    private Icon? _onlineIcon;
    private Icon? _offlineIcon;

    public event EventHandler? ExitRequested;
    public event EventHandler<SettingsSavedEventArgs>? SettingsSaved;
    public event EventHandler<bool>? StatusChanged;
    public event EventHandler? ShowMainWindowRequested;

    public TrayIconService(ILogger<TrayIconService> logger, AgentSettingsService settingsService, IConfiguration configuration)
    {
        _logger = logger;
        _settingsService = settingsService;
        _configuration = configuration;
        _onlineIcon = CreateCircleIcon(Color.Green);
        _offlineIcon = CreateCircleIcon(Color.Red);
    }

    public void Start()
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            RunTrayIcon();
        }
        else
        {
            _uiThread = new Thread(RunTrayIcon)
            {
                IsBackground = false,
                Name = "TrayIconThread"
            };
            _uiThread.SetApartmentState(ApartmentState.STA);
            _uiThread.Start();
        }
        _logger.LogInformation("Значок в трее запущен");
    }

    public void SetOnline()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Icon = _onlineIcon;
            _notifyIcon.Text = "OVD Мониторинг — Онлайн";
        }
        StatusChanged?.Invoke(this, true);
    }

    public void SetOffline()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Icon = _offlineIcon;
            _notifyIcon.Text = "OVD Мониторинг — Офлайн";
        }
        StatusChanged?.Invoke(this, false);
    }

    public void ShowBalloonTip(string title, string text, ToolTipIcon icon)
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = text;
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(3000);
        }
    }

    private void RunTrayIcon()
    {
        try
        {
            _notifyIcon = new NotifyIcon
            {
                Icon = _offlineIcon,
                Text = "OVD Мониторинг — Офлайн",
                Visible = true,
                ContextMenuStrip = new ContextMenuStrip()
            };

            var openItem = new ToolStripMenuItem("Открыть", null, (s, e) => ShowMainWindowRequested?.Invoke(this, EventArgs.Empty));
            _notifyIcon.ContextMenuStrip.Items.Add(openItem);
            _notifyIcon.ContextMenuStrip.Items.Add(new ToolStripSeparator());
            _notifyIcon.ContextMenuStrip.Items.Add("Настройки", null, OnSettings);
            _notifyIcon.ContextMenuStrip.Items.Add(new ToolStripSeparator());
            _notifyIcon.ContextMenuStrip.Items.Add("Выход", null, OnExit);

            _notifyIcon.DoubleClick += (s, e) => ShowMainWindowRequested?.Invoke(this, EventArgs.Empty);

            _logger.LogInformation("Значок в трее создан");
            Application.Run();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка значка в трее");
        }
    }

    private void OnSettings(object? sender, EventArgs e)
    {
        var baseUrl = _configuration["Backend:Url"] ?? "http://localhost:5050";

        Task.Run(async () =>
        {
            try
            {
                _logger.LogInformation("Загрузка списка регионов и ОВД...");
                var (regions, ovds) = await _settingsService.LoadRegionsAndOvdsAsync(baseUrl);

                var currentRegionId = _settingsService.GetRegionId();
                var currentOvdId = _settingsService.GetOvdId();
                var currentRdpUsername = _settingsService.GetRdpUsername();
                var currentRdpPassword = _settingsService.GetRdpPassword();

                _notifyIcon?.ContextMenuStrip?.Invoke(() =>
                {
                    using var form = new SettingsForm(regions, ovds, currentRegionId, currentOvdId, currentRdpUsername, currentRdpPassword);
                    if (form.ShowDialog() == DialogResult.OK && form.Saved)
                    {
                        try
                        {
                            _settingsService.SaveSettings(form.SelectedRegionId, form.SelectedOvdId, form.SelectedRdpUsername, form.SelectedRdpPassword);
                            SettingsSaved?.Invoke(this, new SettingsSavedEventArgs(form.SelectedRegionId, form.SelectedOvdId, form.SelectedRdpUsername, form.SelectedRdpPassword));
                            _logger.LogInformation("Настройки обновлены через трей");
                            MessageBox.Show("Настройки сохранены. Агент перерегистрируется при следующем обращении к серверу.", "Сохранено", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Ошибка сохранения настроек через трей");
                            MessageBox.Show("Ошибка сохранения: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка открытия настроек");
                _notifyIcon?.ContextMenuStrip?.Invoke(() =>
                {
                    MessageBox.Show("Ошибка загрузки настроек: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                });
            }
        });
    }

    private void OnExit(object? sender, EventArgs e)
    {
        _logger.LogInformation("Выход из приложения через трей");
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        if (_notifyIcon?.ContextMenuStrip != null && _notifyIcon.ContextMenuStrip.IsHandleCreated)
        {
            _notifyIcon.ContextMenuStrip.Invoke(new Action(Application.Exit));
        }
        else
        {
            Application.Exit();
        }
    }

    private static Icon CreateCircleIcon(Color color)
    {
        using var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 0, 0, 15, 15);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    public void Dispose()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
        _onlineIcon?.Dispose();
        _offlineIcon?.Dispose();
        _logger.LogInformation("Значок в трее освобождён");
    }
}

public class SettingsSavedEventArgs : EventArgs
{
    public Guid? RegionId { get; }
    public Guid? OvdId { get; }
    public string? RdpUsername { get; }
    public string? RdpPassword { get; }

    public SettingsSavedEventArgs(Guid? regionId, Guid? ovdId, string? rdpUsername = null, string? rdpPassword = null)
    {
        RegionId = regionId;
        OvdId = ovdId;
        RdpUsername = rdpUsername;
        RdpPassword = rdpPassword;
    }
}
