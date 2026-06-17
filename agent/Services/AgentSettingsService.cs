using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Agent.Services;

public class AgentSettingsService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<AgentSettingsService> _logger;
    private readonly string _configPath;

    public AgentSettingsService(IConfiguration configuration, ILogger<AgentSettingsService> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    }

    public Guid? GetRegionId()
    {
        if (Guid.TryParse(ReadAgentConfigValue("RegionId"), out var id) && id != Guid.Empty)
            return id;
        return null;
    }

    public Guid? GetOvdId()
    {
        if (Guid.TryParse(ReadAgentConfigValue("OvdId"), out var id) && id != Guid.Empty)
            return id;
        return null;
    }

    public string? GetRdpUsername()
    {
        var value = ReadAgentConfigValue("RdpUsername");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public string? GetRdpPassword()
    {
        var value = ReadAgentConfigValue("RdpPassword");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public string? GetBackendUrl()
    {
        try
        {
            if (!File.Exists(_configPath)) return null;
            var json = JsonNode.Parse(File.ReadAllText(_configPath));
            return json?["Backend"]?.GetValue<string>() ?? json?["Backend"]?["Url"]?.GetValue<string>();
        }
        catch
        {
            return null;
        }
    }

    private string? ReadAgentConfigValue(string key)
    {
        try
        {
            if (!File.Exists(_configPath)) return null;
            var json = JsonNode.Parse(File.ReadAllText(_configPath));
            return json?["Agent"]?[key]?.GetValue<string>();
        }
        catch
        {
            return null;
        }
    }

    public void SaveSettings(Guid? regionId, Guid? ovdId, string? rdpUsername = null, string? rdpPassword = null)
    {
        try
        {
            var json = File.Exists(_configPath)
                ? JsonNode.Parse(File.ReadAllText(_configPath))!
                : new JsonObject();

            if (json["Agent"] is not JsonObject agentNode)
            {
                agentNode = new JsonObject();
                json["Agent"] = agentNode;
            }

            agentNode["RegionId"] = regionId?.ToString() ?? "";
            agentNode["OvdId"] = ovdId?.ToString() ?? "";
            agentNode["RdpUsername"] = rdpUsername ?? "";
            agentNode["RdpPassword"] = rdpPassword ?? "";

            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_configPath, json.ToJsonString(options));

            _logger.LogInformation("Настройки сохранены: RegionId={RegionId}, OvdId={OvdId}, RdpUsername={RdpUser}, RdpPasswordSet={RdpPassSet}",
                regionId, ovdId,
                string.IsNullOrEmpty(rdpUsername) ? "(empty)" : "(set)",
                string.IsNullOrEmpty(rdpPassword) ? "(empty)" : "(set)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сохранения настроек");
            throw;
        }
    }

    public void SaveBackendUrl(string? url)
    {
        try
        {
            var json = File.Exists(_configPath)
                ? JsonNode.Parse(File.ReadAllText(_configPath))!
                : new JsonObject();

            if (json["Backend"] is not JsonObject backendNode)
            {
                backendNode = new JsonObject();
                json["Backend"] = backendNode;
            }

            backendNode["Url"] = url ?? "";

            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_configPath, json.ToJsonString(options));

            _logger.LogInformation("Backend URL сохранён: {Url}", url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сохранения Backend URL");
            throw;
        }
    }

    public async Task<(List<RegionItem> Regions, List<OvdItem> Ovds)> LoadRegionsAndOvdsAsync(string baseUrl)
    {
        var regions = new List<RegionItem>();
        var ovds = new List<OvdItem>();
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.BaseAddress = new Uri(baseUrl);

            var regionsResponse = await client.GetAsync("/api/v1/regions");
            if (regionsResponse.IsSuccessStatusCode)
            {
                var json = await regionsResponse.Content.ReadAsStringAsync();
                regions = JsonSerializer.Deserialize<List<RegionItem>>(json, options) ?? regions;
            }
            else
            {
                var error = await regionsResponse.Content.ReadAsStringAsync();
                _logger.LogWarning("Ошибка загрузки регионов: {Status} - {Error}", regionsResponse.StatusCode, error);
            }

            var ovdsResponse = await client.GetAsync("/api/v1/ovds");
            if (ovdsResponse.IsSuccessStatusCode)
            {
                var json = await ovdsResponse.Content.ReadAsStringAsync();
                ovds = JsonSerializer.Deserialize<List<OvdItem>>(json, options) ?? ovds;
            }
            else
            {
                var error = await ovdsResponse.Content.ReadAsStringAsync();
                _logger.LogWarning("Ошибка загрузки ОВД: {Status} - {Error}", ovdsResponse.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки регионов и ОВД");
            throw;
        }

        return (regions, ovds);
    }
}

public class RegionItem
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public class OvdItem
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("regionId")]
    public Guid RegionId { get; set; }
}
