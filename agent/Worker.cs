using System.Net.Http.Json;
using Agent.Services;
using Microsoft.AspNetCore.SignalR.Client;

namespace Agent;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MachineInfoService _machineInfo;
    private readonly UsbMonitorService _usbMonitor;
    private readonly UsbBlockerService _usbBlocker;
    private readonly NotificationService _notifications;
    private readonly ProcessMonitorService _processMonitor;
    private readonly NetworkMonitorService _networkMonitor;
    private readonly TrayIconService _trayIcon;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly IConfiguration _configuration;
    private bool _isRegistered;
    private HubConnection? _hubConnection;
    private Guid? _regionId;
    private Guid? _ovdId;
    private string? _rdpUsername;
    private string? _rdpPassword;

    private string _baseUrl = "http://localhost:5050";
    private readonly ManualResetEventSlim _startEvent = new(false);
    private CancellationTokenSource? _runCts;
    private volatile bool _isAgentRunning;

    public bool IsRunning => _isAgentRunning;

    public event EventHandler? AgentStopped;

    public Worker(
        ILogger<Worker> logger,
        IHttpClientFactory httpClientFactory,
        MachineInfoService machineInfo,
        UsbMonitorService usbMonitor,
        UsbBlockerService usbBlocker,
        NotificationService notifications,
        ProcessMonitorService processMonitor,
        NetworkMonitorService networkMonitor,
        TrayIconService trayIcon,
        IHostApplicationLifetime lifetime,
        IConfiguration configuration)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _machineInfo = machineInfo;
        _usbMonitor = usbMonitor;
        _usbBlocker = usbBlocker;
        _notifications = notifications;
        _processMonitor = processMonitor;
        _networkMonitor = networkMonitor;
        _trayIcon = trayIcon;
        _lifetime = lifetime;
        _configuration = configuration;

        _usbMonitor.DeviceInserted += OnUsbDeviceInserted;
        _usbMonitor.DeviceRemoved += OnUsbDeviceRemoved;
        _trayIcon.ExitRequested += OnTrayExitRequested;
        _trayIcon.SettingsSaved += OnTraySettingsSaved;

        _regionId = ParseGuid(_configuration["Agent:RegionId"]);
        _ovdId = ParseGuid(_configuration["Agent:OvdId"]);
        _rdpUsername = _configuration["Agent:RdpUsername"];
        _rdpPassword = _configuration["Agent:RdpPassword"];
    }

    public void ForceReregister(Guid? regionId = null, Guid? ovdId = null, string? rdpUsername = null, string? rdpPassword = null)
    {
        if (regionId.HasValue) _regionId = regionId;
        if (ovdId.HasValue) _ovdId = ovdId;
        if (rdpUsername != null) _rdpUsername = rdpUsername;
        if (rdpPassword != null) _rdpPassword = rdpPassword;
        _isRegistered = false;
        _logger.LogInformation("Принудительная перерегистрация из GUI. RegionId={RegionId}, OvdId={OvdId}", _regionId, _ovdId);
    }

    public void Configure(string? baseUrl = null, Guid? regionId = null, Guid? ovdId = null, string? rdpUsername = null, string? rdpPassword = null)
    {
        if (!string.IsNullOrWhiteSpace(baseUrl)) _baseUrl = baseUrl;
        if (regionId.HasValue) _regionId = regionId;
        if (ovdId.HasValue) _ovdId = ovdId;
        if (rdpUsername != null) _rdpUsername = rdpUsername;
        if (rdpPassword != null) _rdpPassword = rdpPassword;
        _logger.LogInformation("Конфигурация обновлена. BaseUrl={BaseUrl}, RegionId={RegionId}, OvdId={OvdId}", _baseUrl, _regionId, _ovdId);
    }

    public void StartAgent()
    {
        if (_isAgentRunning) return;
        _startEvent.Set();
    }

    public void StopAgent()
    {
        if (!_isAgentRunning) return;
        _startEvent.Reset();
        _runCts?.Cancel();
    }

    private static Guid? ParseGuid(string? value)
    {
        if (Guid.TryParse(value, out var id) && id != Guid.Empty)
            return id;
        return null;
    }

    private void OnTrayExitRequested(object? sender, EventArgs e)
    {
        _logger.LogInformation("Получен запрос на завершение из трея. Graceful shutdown...");
        _lifetime.StopApplication();
    }

    private void OnTraySettingsSaved(object? sender, SettingsSavedEventArgs e)
    {
        _logger.LogInformation("Настройки изменены через трей. RegionId={RegionId}, OvdId={OvdId}. Требуется перерегистрация.", e.RegionId, e.OvdId);
        _regionId = e.RegionId;
        _ovdId = e.OvdId;
        _rdpUsername = e.RdpUsername;
        _rdpPassword = e.RdpPassword;
        _isRegistered = false;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Агент OVD Мониторинг инициализирован. MachineId: {MachineId}", _machineInfo.MachineId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation("Ожидание запуска агента пользователем...");
                await Task.Run(() => _startEvent.Wait(stoppingToken), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            _startEvent.Reset();
            _isAgentRunning = true;

            _logger.LogInformation("Агент запущен. BaseUrl={BaseUrl}", _baseUrl);

            var heartbeatInterval = TimeSpan.FromSeconds(
                _configuration.GetValue<int>("Agent:HeartbeatIntervalSeconds", 30));

            _usbMonitor.Start();
            await ConnectSignalRAsync(_baseUrl, stoppingToken);

            _runCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var token = _runCts.Token;
            var initialUsbScanDone = false;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        using var client = _httpClientFactory.CreateClient();
                        client.BaseAddress = new Uri(_baseUrl);
                        client.Timeout = TimeSpan.FromSeconds(10);

                        if (!_isRegistered)
                        {
                            _isRegistered = await TryRegisterAsync(client, token);
                        }

                        if (_isRegistered)
                        {
                            if (!initialUsbScanDone)
                            {
                                initialUsbScanDone = true;
                                await ScanConnectedUsbDevicesAsync();
                            }

                            await TryHeartbeatAsync(client, token);
                            await SendSignalRHeartbeatAsync(token);
                            await SyncPoliciesAsync(client, token);
                            await SendProcessSnapshotAsync(client, token);
                            await SendNetworkSnapshotAsync(client, token);
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogInformation("Агент остановлен пользователем");
                        break;
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Ошибка связи агента");
                    }

                    try
                    {
                        await Task.Delay(heartbeatInterval, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                _isAgentRunning = false;
                _trayIcon.SetOffline();
                AgentStopped?.Invoke(this, EventArgs.Empty);

                _usbMonitor.Stop();

                if (_hubConnection is not null)
                {
                    try { await _hubConnection.DisposeAsync(); } catch { }
                    _hubConnection = null;
                }

                if (_isRegistered)
                {
                    try
                    {
                        using var client = _httpClientFactory.CreateClient();
                        client.BaseAddress = new Uri(_baseUrl);
                        client.Timeout = TimeSpan.FromSeconds(10);
                        await client.PostAsJsonAsync("/api/v1/workstations/shutdown", new { machineId = _machineInfo.MachineId, ipAddress = _machineInfo.IpAddress });
                        _logger.LogInformation("Статус агента переведён в офлайн");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Не удалось отправить офлайн-статус");
                    }
                }
            }

            if (stoppingToken.IsCancellationRequested)
                break;
        }

        _trayIcon.Dispose();
        _usbMonitor.Dispose();
    }

    private async Task ScanConnectedUsbDevicesAsync()
    {
        try
        {
            var devices = _usbMonitor.GetConnectedDevices();

            // Clear previously connected devices on backend before reporting current ones
            try
            {
                using var client = _httpClientFactory.CreateClient();
                client.BaseAddress = new Uri(_baseUrl);
                client.Timeout = TimeSpan.FromSeconds(10);
                var clearRequest = new { machineId = _machineInfo.MachineId };
                await client.PostAsJsonAsync("/api/v1/devices/clear-connected", clearRequest);
                _logger.LogInformation("Список подключённых USB-устройств очищен на сервере перед сканированием");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось очистить список USB на сервере");
            }

            foreach (var device in devices)
            {
                _logger.LogInformation("Обнаружено уже подключённое USB-устройство: {Name}", device.Name);
                await ReportUsbDetectedAsync(device);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сканирования USB при старте");
        }
    }

    private async void OnUsbDeviceInserted(object? sender, UsbDeviceInfo info)
    {
        await ReportUsbDetectedAsync(info);
    }

    private async Task ReportUsbDetectedAsync(UsbDeviceInfo info)
    {
        try
        {
            _logger.LogInformation("Отчёт о подключении USB: {Name}", info.Name);

            using var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(_baseUrl);
            client.Timeout = TimeSpan.FromSeconds(10);

            var request = new
            {
                machineId = _machineInfo.MachineId,
                type = "usb",
                name = info.Name,
                serialNumber = info.SerialNumber,
                vendorId = info.VendorId,
                productId = info.ProductId,
                status = "pending",
            };

            var response = await client.PostAsJsonAsync("/api/v1/devices/detected", request);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<DeviceDetectResponse>();
                _logger.LogInformation("USB-устройство отправлено. Статус: {Status}", result?.status ?? "неизвестно");

                _notifications.ShowUsbDetected(info.Name, info.VendorId, info.ProductId);

                if (result?.status == "blocked")
                {
                    _usbBlocker.AddBlockedDevice(info.VendorId, info.ProductId);
                    _notifications.ShowUsbBlocked(info.Name);
                    _logger.LogWarning("USB-устройство ЗАБЛОКИРОВАНО политикой: {Name}", info.Name);
                }
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Ошибка отправки USB: {Status} - {Error}", response.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось отправить отчёт о подключении USB");
        }
    }

    private async void OnUsbDeviceRemoved(object? sender, UsbDeviceInfo info)
    {
        _logger.LogInformation("USB-устройство отключено: {Name}", info.Name);
        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(_baseUrl);
            client.Timeout = TimeSpan.FromSeconds(10);

            var request = new
            {
                machineId = _machineInfo.MachineId,
                serialNumber = info.SerialNumber,
                name = info.Name,
                vendorId = info.VendorId,
                productId = info.ProductId,
            };

            var response = await client.PostAsJsonAsync("/api/v1/devices/removed", request);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Отчёт об отключении USB отправлен: {Name}", info.Name);
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Ошибка отправки отключения USB: {Status} - {Error}", response.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось отправить отчёт об отключении USB");
        }
    }

    private async Task SyncPoliciesAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            var response = await client.GetAsync($"/api/v1/devices/policies/{_machineInfo.MachineId}", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Ошибка синхронизации политик: {Status}", response.StatusCode);
                return;
            }

            var policies = await response.Content.ReadFromJsonAsync<List<DevicePolicy>>(ct);
            if (policies != null)
            {
                _usbBlocker.ApplyPolicies(policies);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка синхронизации политик");
        }
    }

    private async Task ConnectSignalRAsync(string baseUrl, CancellationToken ct)
    {
        try
        {
            _hubConnection = new HubConnectionBuilder()
                .WithUrl($"{baseUrl}/hubs/agents")
                .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
                .Build();

            _hubConnection.Reconnecting += (error) =>
            {
                _logger.LogWarning("SignalR переподключается...");
                return Task.CompletedTask;
            };

            _hubConnection.Reconnected += (connectionId) =>
            {
                _logger.LogInformation("SignalR переподключён. ConnectionId: {ConnectionId}", connectionId);
                return Task.CompletedTask;
            };

            _hubConnection.Closed += (error) =>
            {
                _logger.LogWarning("SignalR соединение закрыто");
                _trayIcon.SetOffline();
                return Task.CompletedTask;
            };

            _hubConnection.Reconnecting += (error) =>
            {
                _trayIcon.SetOffline();
                _logger.LogWarning("SignalR переподключается...");
                return Task.CompletedTask;
            };

            _hubConnection.Reconnected += async (connectionId) =>
            {
                _trayIcon.SetOnline();
                _logger.LogInformation("SignalR переподключён. ConnectionId: {ConnectionId}", connectionId);
                await _hubConnection.InvokeAsync("JoinGroup", _machineInfo.MachineId);
            };

            _hubConnection.On("Shutdown", () =>
            {
                _logger.LogWarning("Получена команда отключения от сервера. Остановка агента...");
                StopAgent();
            });

            _hubConnection.On<BlockDeviceCommand>("BlockDevice", cmd =>
            {
                _logger.LogWarning("Получена команда блокировки устройства от сервера: {Name} (VID:{VendorId} PID:{ProductId})", cmd.Name, cmd.VendorId, cmd.ProductId);
                _usbBlocker.AddBlockedDevice(cmd.VendorId, cmd.ProductId);
                _notifications.ShowUsbBlocked(cmd.Name);
            });

            _hubConnection.On<UnblockDeviceCommand>("UnblockDevice", cmd =>
            {
                _logger.LogInformation("Получена команда разблокировки устройства от сервера: {Name} (VID:{VendorId} PID:{ProductId})", cmd.Name, cmd.VendorId, cmd.ProductId);
                _usbBlocker.RemoveBlockedDevice(cmd.VendorId, cmd.ProductId);
                _usbBlocker.EnablePnpDevice(cmd.VendorId, cmd.ProductId);
                _notifications.ShowUsbDetected(cmd.Name, cmd.VendorId, cmd.ProductId);
            });

            await _hubConnection.StartAsync(ct);
            await _hubConnection.InvokeAsync("JoinGroup", _machineInfo.MachineId, ct);
            _trayIcon.SetOnline();
            _logger.LogInformation("SignalR подключён");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка подключения SignalR");
        }
    }

    private async Task SendSignalRHeartbeatAsync(CancellationToken ct)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            try
            {
                await _hubConnection.InvokeAsync("AgentHeartbeat", _machineInfo.MachineId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка heartbeat SignalR");
            }
        }
    }

    private async Task<bool> TryRegisterAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            var request = new
            {
                machineId = _machineInfo.MachineId,
                hostname = _machineInfo.Hostname,
                ipAddress = _machineInfo.IpAddress,
                macAddress = _machineInfo.MacAddress,
                agentVersion = "1.0.0",
                regionId = _regionId,
                ovdId = _ovdId,
                rdpUsername = _rdpUsername,
                rdpPassword = _rdpPassword,
            };

            var response = await client.PostAsJsonAsync("/api/v1/workstations/register", request, ct);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Рабочая станция зарегистрирована");
                return true;
            }

            var error = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Ошибка регистрации: {Status} - {Error}", response.StatusCode, error);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка запроса регистрации");
            return false;
        }
    }

    private async Task TryHeartbeatAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            var request = new
            {
                machineId = _machineInfo.MachineId,
                ipAddress = _machineInfo.IpAddress,
            };

            var response = await client.PostAsJsonAsync("/api/v1/workstations/heartbeat", request, ct);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Heartbeat отправлен");
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Ошибка heartbeat: {Status} - {Error}", response.StatusCode, error);
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    _isRegistered = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка запроса heartbeat");
        }
    }

    private async Task SendProcessSnapshotAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            var snapshot = _processMonitor.CaptureSnapshot();

            // Send full snapshot so backend can accurately mark ended processes
            var request = new
            {
                machineId = _machineInfo.MachineId,
                processes = snapshot.Select(p => new
                {
                    pid = p.Pid,
                    parentPid = p.ParentPid,
                    name = p.Name,
                    path = p.Path,
                    user = p.User,
                    startedAt = p.StartedAt,
                }).ToList(),
            };

            var response = await client.PostAsJsonAsync("/api/v1/processes/snapshot", request, ct);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Снимок процессов отправлен. Процессов: {Count}", snapshot.Count);
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Ошибка снимка процессов: {Status} - {Error}", response.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка снимка процессов");
        }
    }

    private async Task SendNetworkSnapshotAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            var interfaces = _networkMonitor.GetInterfaces();
            if (interfaces.Count == 0)
                return;

            var request = new
            {
                machineId = _machineInfo.MachineId,
                interfaces = interfaces.Select(i => new
                {
                    name = i.Name,
                    type = i.Type,
                    macAddress = i.MacAddress,
                    ipAddress = i.IpAddress,
                    status = i.Status,
                }).ToList(),
            };

            var response = await client.PostAsJsonAsync("/api/v1/network/snapshot", request, ct);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Снимок сети отправлен. Интерфейсов: {Count}", interfaces.Count);
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Ошибка снимка сети: {Status} - {Error}", response.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка снимка сети");
        }
    }

    private class DeviceDetectResponse
    {
        public Guid deviceId { get; set; }
        public string status { get; set; } = string.Empty;
        public string message { get; set; } = string.Empty;
    }

    private class BlockDeviceCommand
    {
        [System.Text.Json.Serialization.JsonPropertyName("deviceId")]
        public Guid DeviceId { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("vendorId")]
        public string VendorId { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonPropertyName("productId")]
        public string ProductId { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }

    private class UnblockDeviceCommand
    {
        [System.Text.Json.Serialization.JsonPropertyName("deviceId")]
        public Guid DeviceId { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("vendorId")]
        public string VendorId { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonPropertyName("productId")]
        public string ProductId { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }
}
