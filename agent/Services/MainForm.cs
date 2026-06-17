using System.Diagnostics;

namespace Agent.Services;

public class MainForm : Form
{
    private readonly MachineInfoService _machineInfo;
    private readonly AgentSettingsService _settingsService;
    private readonly TrayIconService _trayIcon;
    private readonly Worker _worker;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MainForm> _logger;
    private readonly IHostApplicationLifetime _lifetime;

    private TextBox _txtMachineId = null!;
    private TextBox _txtHostname = null!;
    private TextBox _txtIp = null!;
    private TextBox _txtMac = null!;
    private TextBox _txtBackendUrl = null!;
    private ComboBox _cmbRegion = null!;
    private ComboBox _cmbOvd = null!;
    private TextBox _txtRdpUsername = null!;
    private TextBox _txtRdpPassword = null!;
    private Label _lblStatus = null!;
    private Panel _pnlStatus = null!;
    private Button _btnSave = null!;
    private Button _btnStart = null!;
    private Button _btnStop = null!;
    private Button _btnLogs = null!;
    private Button _btnMinimize = null!;
    private Button _btnExit = null!;

    private List<RegionItem> _regions = new();
    private List<OvdItem> _ovds = new();

    public MainForm(
        MachineInfoService machineInfo,
        AgentSettingsService settingsService,
        TrayIconService trayIcon,
        Worker worker,
        IConfiguration configuration,
        ILogger<MainForm> logger,
        IHostApplicationLifetime lifetime)
    {
        _machineInfo = machineInfo;
        _settingsService = settingsService;
        _trayIcon = trayIcon;
        _worker = worker;
        _configuration = configuration;
        _logger = logger;
        _lifetime = lifetime;

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "OVD Monitoring Agent";
        Size = new Size(700, 620);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9.5F);
        Icon = SystemIcons.Shield;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18),
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));

        // Title
        var title = new Label
        {
            Text = "OVD Monitoring Agent",
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 58, 138),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
        };
        mainLayout.Controls.Add(title, 0, 0);

        // Settings group
        var infoGroup = new GroupBox
        {
            Text = " Информация и настройки ",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = Color.FromArgb(60, 60, 60),
        };

        var infoPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 10,
            Padding = new Padding(12, 8, 12, 8),
        };
        infoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        infoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        void AddInfoRow(string label, Control valueControl)
        {
            var lbl = new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(Font, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 80, 80),
            };
            valueControl.Dock = DockStyle.Fill;
            valueControl.Font = new Font(Font, FontStyle.Regular);
            valueControl.Margin = new Padding(0, 2, 0, 2);
            infoPanel.Controls.Add(lbl, 0, row);
            infoPanel.Controls.Add(valueControl, 1, row);
            row++;
        }

        _txtMachineId = new TextBox { ReadOnly = true, BackColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle };
        _txtHostname = new TextBox { ReadOnly = true, BackColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle };
        _txtIp = new TextBox { ReadOnly = true, BackColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle };
        _txtMac = new TextBox { ReadOnly = true, BackColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle };
        _txtBackendUrl = new TextBox { BorderStyle = BorderStyle.FixedSingle };
        _cmbRegion = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        _cmbOvd = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        _txtRdpUsername = new TextBox { BorderStyle = BorderStyle.FixedSingle };
        _txtRdpPassword = new TextBox { BorderStyle = BorderStyle.FixedSingle, PasswordChar = '*' };

        AddInfoRow("Machine ID:", _txtMachineId);
        AddInfoRow("Hostname:", _txtHostname);
        AddInfoRow("IP Address:", _txtIp);
        AddInfoRow("MAC Address:", _txtMac);
        AddInfoRow("Backend URL:", _txtBackendUrl);
        AddInfoRow("Регион (область):", _cmbRegion);
        AddInfoRow("ОВД:", _cmbOvd);
        AddInfoRow("RDP Пользователь:", _txtRdpUsername);
        AddInfoRow("RDP Пароль:", _txtRdpPassword);

        // Status row
        var statusLbl = new Label
        {
            Text = "Статус подключения:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = Color.FromArgb(80, 80, 80),
        };
        var statusContainer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 6, 0, 0),
        };
        _pnlStatus = new Panel
        {
            Width = 14,
            Height = 14,
            BackColor = Color.Gray,
            Margin = new Padding(0, 2, 8, 0),
        };
        _lblStatus = new Label
        {
            Text = "Не запущен",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        statusContainer.Controls.Add(_pnlStatus);
        statusContainer.Controls.Add(_lblStatus);

        infoPanel.Controls.Add(statusLbl, 0, row);
        infoPanel.Controls.Add(statusContainer, 1, row);

        infoGroup.Controls.Add(infoPanel);
        mainLayout.Controls.Add(infoGroup, 0, 1);

        // Buttons
        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 10, 0, 0),
        };

        _btnSave = CreateStyledButton("Сохранить настройки", Color.FromArgb(59, 130, 246));
        _btnStart = CreateStyledButton("Запустить агента", Color.FromArgb(34, 197, 94));
        _btnStop = CreateStyledButton("Остановить агента", Color.FromArgb(239, 68, 68));
        _btnLogs = CreateStyledButton("Показать логи", Color.FromArgb(107, 114, 128));
        _btnMinimize = CreateStyledButton("Свернуть в трей", Color.FromArgb(100, 116, 139));
        _btnExit = CreateStyledButton("Выход", Color.FromArgb(148, 163, 184));

        _btnStop.Enabled = false;

        _btnSave.Click += OnSaveClick;
        _btnStart.Click += OnStartClick;
        _btnStop.Click += OnStopClick;
        _btnLogs.Click += OnLogsClick;
        _btnMinimize.Click += OnMinimizeClick;
        _btnExit.Click += OnExitClick;

        buttonPanel.Controls.Add(_btnSave);
        buttonPanel.Controls.Add(_btnStart);
        buttonPanel.Controls.Add(_btnStop);
        buttonPanel.Controls.Add(_btnLogs);
        buttonPanel.Controls.Add(_btnMinimize);
        buttonPanel.Controls.Add(_btnExit);

        mainLayout.Controls.Add(buttonPanel, 0, 2);

        // Footer
        var footer = new Label
        {
            Text = "© OVD Monitoring System  |  Агент мониторинга рабочих станций",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.Gray,
            Font = new Font(Font.FontFamily, 8.5F),
        };
        mainLayout.Controls.Add(footer, 0, 3);

        Controls.Add(mainLayout);

        Load += OnLoad;
        FormClosing += OnFormClosing;

        _lifetime.ApplicationStopping.Register(() =>
        {
            if (IsHandleCreated)
            {
                BeginInvoke(() => Close());
            }
        });
    }

    private static Button CreateStyledButton(string text, Color backColor)
    {
        return new Button
        {
            Text = text,
            Width = 130,
            Height = 36,
            Margin = new Padding(6),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
        };
    }

    private async void OnLoad(object? sender, EventArgs e)
    {
        _txtMachineId.Text = _machineInfo.MachineId;
        _txtHostname.Text = _machineInfo.Hostname;
        _txtIp.Text = _machineInfo.IpAddress;
        _txtMac.Text = _machineInfo.MacAddress;
        _txtBackendUrl.Text = _settingsService.GetBackendUrl() ?? _configuration["Backend:Url"] ?? "http://localhost:5050";
        _txtRdpUsername.Text = _settingsService.GetRdpUsername() ?? "";
        _txtRdpPassword.Text = _settingsService.GetRdpPassword() ?? "";

        _cmbRegion.SelectedIndexChanged += OnRegionChanged;

        _trayIcon.StatusChanged += OnStatusChanged;
        _trayIcon.ShowMainWindowRequested += OnTrayShowRequested;
        _worker.AgentStopped += OnAgentStopped;
        _trayIcon.Start();

        await LoadRegionsAndOvdsAsync();
    }

    private async Task LoadRegionsAndOvdsAsync()
    {
        try
        {
            var baseUrl = _txtBackendUrl.Text.Trim();
            var (regions, ovds) = await _settingsService.LoadRegionsAndOvdsAsync(baseUrl);
            _regions = regions;
            _ovds = ovds;

            _cmbRegion.Items.Clear();
            _cmbRegion.Items.Add(new RegionItem { Id = Guid.Empty, Name = "— Не выбрано —" });
            foreach (var r in _regions.OrderBy(x => x.Name))
                _cmbRegion.Items.Add(r);
            _cmbRegion.DisplayMember = "Name";
            _cmbRegion.ValueMember = "Id";

            var currentRegionId = _settingsService.GetRegionId();
            SelectComboItem(_cmbRegion, currentRegionId);
            RefreshOvdCombo(currentRegionId);

            var currentOvdId = _settingsService.GetOvdId();
            SelectComboItem(_cmbOvd, currentOvdId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки регионов и ОВД в MainForm");
            MessageBox.Show("Не удалось загрузить список регионов и ОВД. Убедитесь, что backend запущен и URL верный.\n\n" + ex.Message, "Ошибка загрузки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void SelectComboItem(ComboBox combo, Guid? id)
    {
        if (!id.HasValue)
        {
            combo.SelectedIndex = 0;
            return;
        }
        for (int i = 0; i < combo.Items.Count; i++)
        {
            var item = combo.Items[i];
            if (item is RegionItem r && r.Id == id.Value)
            {
                combo.SelectedIndex = i;
                return;
            }
            if (item is OvdItem o && o.Id == id.Value)
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        combo.SelectedIndex = 0;
    }

    private void OnRegionChanged(object? sender, EventArgs e)
    {
        var region = _cmbRegion.SelectedItem as RegionItem;
        RefreshOvdCombo(region?.Id);
    }

    private void RefreshOvdCombo(Guid? regionId)
    {
        var previousOvd = _cmbOvd.SelectedItem as OvdItem;
        _cmbOvd.Items.Clear();
        _cmbOvd.Items.Add(new OvdItem { Id = Guid.Empty, Name = "— Не выбрано —" });

        var filtered = regionId.HasValue && regionId.Value != Guid.Empty
            ? _ovds.Where(o => o.RegionId == regionId.Value)
            : _ovds;

        foreach (var o in filtered.OrderBy(x => x.Name))
            _cmbOvd.Items.Add(o);

        _cmbOvd.DisplayMember = "Name";
        _cmbOvd.ValueMember = "Id";

        SelectComboItem(_cmbOvd, previousOvd?.Id);
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        try
        {
            var baseUrl = _txtBackendUrl.Text.Trim();
            var region = _cmbRegion.SelectedItem as RegionItem;
            var ovd = _cmbOvd.SelectedItem as OvdItem;
            var regionId = region?.Id == Guid.Empty ? null : region?.Id;
            var ovdId = ovd?.Id == Guid.Empty ? null : ovd?.Id;
            var rdpUsername = string.IsNullOrWhiteSpace(_txtRdpUsername.Text) ? null : _txtRdpUsername.Text.Trim();
            var rdpPassword = string.IsNullOrWhiteSpace(_txtRdpPassword.Text) ? null : _txtRdpPassword.Text;

            _settingsService.SaveBackendUrl(baseUrl);
            _settingsService.SaveSettings(regionId, ovdId, rdpUsername, rdpPassword);
            _worker.Configure(baseUrl, regionId, ovdId, rdpUsername, rdpPassword);

            _logger.LogInformation("Настройки сохранены через главное окно");
            MessageBox.Show("Настройки сохранены.", "Сохранено", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сохранения настроек");
            MessageBox.Show("Ошибка сохранения: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnStartClick(object? sender, EventArgs e)
    {
        try
        {
            var baseUrl = _txtBackendUrl.Text.Trim();
            var region = _cmbRegion.SelectedItem as RegionItem;
            var ovd = _cmbOvd.SelectedItem as OvdItem;
            var regionId = region?.Id == Guid.Empty ? null : region?.Id;
            var ovdId = ovd?.Id == Guid.Empty ? null : ovd?.Id;
            var rdpUsername = string.IsNullOrWhiteSpace(_txtRdpUsername.Text) ? null : _txtRdpUsername.Text.Trim();
            var rdpPassword = string.IsNullOrWhiteSpace(_txtRdpPassword.Text) ? null : _txtRdpPassword.Text;

            _worker.Configure(baseUrl, regionId, ovdId, rdpUsername, rdpPassword);
            _worker.StartAgent();

            UpdateAgentStatusUI(true, false);
            _logger.LogInformation("Агент запущен пользователем через GUI");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка запуска агента");
            MessageBox.Show("Ошибка запуска: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnStopClick(object? sender, EventArgs e)
    {
        try
        {
            _worker.StopAgent();
            UpdateAgentStatusUI(false, false);
            _logger.LogInformation("Агент остановлен пользователем через GUI");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка остановки агента");
            MessageBox.Show("Ошибка остановки: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnStatusChanged(object? sender, bool isOnline)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnStatusChanged(sender, isOnline));
            return;
        }

        if (_worker.IsRunning)
        {
            _lblStatus.Text = isOnline ? "Online (SignalR подключён)" : "Offline (SignalR отключён)";
            _pnlStatus.BackColor = isOnline ? Color.FromArgb(34, 197, 94) : Color.FromArgb(239, 68, 68);
        }
    }

    private void OnAgentStopped(object? sender, EventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnAgentStopped(sender, e));
            return;
        }

        UpdateAgentStatusUI(false, false);
        _logger.LogInformation("Агент остановлен (команда с сервера или пользователь)");
    }

    private void UpdateAgentStatusUI(bool running, bool online)
    {
        _btnStart.Enabled = !running;
        _btnStop.Enabled = running;

        if (running)
        {
            _lblStatus.Text = online ? "Online (SignalR подключён)" : "Запущен — инициализация...";
            _pnlStatus.BackColor = online ? Color.FromArgb(34, 197, 94) : Color.FromArgb(250, 204, 21);
        }
        else
        {
            _lblStatus.Text = "Остановлен";
            _pnlStatus.BackColor = Color.Gray;
        }
    }

    private void OnTrayShowRequested(object? sender, EventArgs e)
    {
        if (InvokeRequired)
        {
            Invoke(() => RestoreFromTray());
            return;
        }
        RestoreFromTray();
    }

    private void OnLogsClick(object? sender, EventArgs e)
    {
        try
        {
            var logsPath = Path.Combine(AppContext.BaseDirectory, "logs");
            if (!Directory.Exists(logsPath))
            {
                Directory.CreateDirectory(logsPath);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{logsPath}\"",
                UseShellExecute = true,
            });

            _logger.LogInformation("Открыта папка с логами: {Path}", logsPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка открытия папки с логами");
            MessageBox.Show("Не удалось открыть папку с логами: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnMinimizeClick(object? sender, EventArgs e)
    {
        Hide();
        ShowInTaskbar = false;
        _trayIcon.ShowBalloonTip(
            "OVD Monitoring Agent",
            "Приложение свёрнуто в системный трей. Двойной клик по иконке для восстановления.",
            ToolTipIcon.Info);
    }

    private void OnExitClick(object? sender, EventArgs e)
    {
        Close();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _trayIcon.StatusChanged -= OnStatusChanged;
        _trayIcon.ShowMainWindowRequested -= OnTrayShowRequested;
        _worker.AgentStopped -= OnAgentStopped;
        _trayIcon.Stop();
        _trayIcon.Dispose();
    }

    public void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        ShowInTaskbar = true;
        Activate();
    }
}
