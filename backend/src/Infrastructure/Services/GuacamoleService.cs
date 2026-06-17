using Domain.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Infrastructure.Services;

public class GuacamoleConnection
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public class GuacamoleService
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GuacamoleService> _logger;
    private readonly string _guacamoleUrl;
    private readonly string _rdpUsername;
    private readonly string _rdpPassword;
    private readonly string? _hostOverride;

    public GuacamoleService(ApplicationDbContext context, IConfiguration configuration, ILogger<GuacamoleService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
        _guacamoleUrl = configuration["Guacamole:Url"] ?? "http://localhost:8080/guacamole";
        _rdpUsername = configuration["Guacamole:RdpUsername"] ?? "";
        _rdpPassword = configuration["Guacamole:RdpPassword"] ?? "";
        _hostOverride = configuration["Guacamole:HostOverride"];
    }

    public async Task<GuacamoleConnection> GetOrCreateConnectionAsync(Workstation workstation)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Database=security_monitoring;Username=postgres;Password=postgres";
        var hostname = !string.IsNullOrEmpty(_hostOverride) ? _hostOverride : workstation.IpAddress;
        _logger.LogInformation("Guacamole: creating connection for workstation {WorkstationId} ({Hostname}), using target host {TargetHost}", workstation.Id, workstation.Hostname, hostname);
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync();

        // Check if connection already exists for this workstation
        await using var checkCmd = db.CreateCommand();
        checkCmd.CommandText = "SELECT connection_id FROM guacamole_connection WHERE connection_name = @name";
        var pName = checkCmd.CreateParameter();
        pName.ParameterName = "@name";
        pName.Value = workstation.Id.ToString();
        checkCmd.Parameters.Add(pName);

        var existingId = await checkCmd.ExecuteScalarAsync();
        if (existingId != null)
        {
            var connId = Convert.ToInt32(existingId);
            return BuildConnection(connId, workstation.Hostname);
        }

        // Create new connection
        await using var insertConn = db.CreateCommand();
        insertConn.CommandText = @"
            INSERT INTO guacamole_connection (connection_name, protocol, max_connections, max_connections_per_user)
            VALUES (@name, 'rdp', 1, 1)
            RETURNING connection_id";

        var pInsertName = insertConn.CreateParameter();
        pInsertName.ParameterName = "@name";
        pInsertName.Value = workstation.Id.ToString();
        insertConn.Parameters.Add(pInsertName);

        var newIdObj = await insertConn.ExecuteScalarAsync();
        var connectionId = Convert.ToInt32(newIdObj);

        // Insert connection parameters
        var parameters = new Dictionary<string, string>
        {
            ["hostname"] = hostname,
            ["port"] = "3389",
            ["ignore-cert"] = "true",
            ["security"] = "any",
            ["resize-method"] = "display-update",
            ["color-depth"] = "16",
        };

        // Prefer workstation-specific credentials, fallback to global config
        var rdpUsername = !string.IsNullOrEmpty(workstation.RdpUsername) ? workstation.RdpUsername : _rdpUsername;
        var rdpPassword = !string.IsNullOrEmpty(workstation.RdpPassword) ? workstation.RdpPassword : _rdpPassword;
        _logger.LogInformation("Guacamole: credentials source - username={UserSource}, password={PassSource}",
            !string.IsNullOrEmpty(workstation.RdpUsername) ? "workstation" : "global",
            !string.IsNullOrEmpty(workstation.RdpPassword) ? "workstation" : "global");

        if (!string.IsNullOrEmpty(rdpUsername))
            parameters["username"] = rdpUsername;
        if (!string.IsNullOrEmpty(rdpPassword))
            parameters["password"] = rdpPassword;

        foreach (var kv in parameters)
        {
            await using var paramCmd = db.CreateCommand();
            paramCmd.CommandText = @"
                INSERT INTO guacamole_connection_parameter (connection_id, parameter_name, parameter_value)
                VALUES (@connId, @paramName, @paramValue)";

            var pConnId = paramCmd.CreateParameter();
            pConnId.ParameterName = "@connId";
            pConnId.Value = connectionId;

            var pParamName = paramCmd.CreateParameter();
            pParamName.ParameterName = "@paramName";
            pParamName.Value = kv.Key;

            var pParamValue = paramCmd.CreateParameter();
            pParamValue.ParameterName = "@paramValue";
            pParamValue.Value = kv.Value;

            paramCmd.Parameters.Add(pConnId);
            paramCmd.Parameters.Add(pParamName);
            paramCmd.Parameters.Add(pParamValue);

            await paramCmd.ExecuteNonQueryAsync();
        }

        // Grant READ permission to guacadmin
        await using var permCmd = db.CreateCommand();
        permCmd.CommandText = @"
            INSERT INTO guacamole_connection_permission (entity_id, connection_id, permission)
            SELECT entity_id, @connectionId, 'READ'::guacamole_object_permission_type
            FROM guacamole_entity WHERE name = 'guacadmin' AND type = 'USER'";

        var pConnIdPerm = permCmd.CreateParameter();
        pConnIdPerm.ParameterName = "@connectionId";
        pConnIdPerm.Value = connectionId;
        permCmd.Parameters.Add(pConnIdPerm);

        await permCmd.ExecuteNonQueryAsync();

        _logger.LogInformation("Guacamole: connection {ConnectionId} created for workstation {WorkstationId}", connectionId, workstation.Id);
        return BuildConnection(connectionId, workstation.Hostname);
    }

    private GuacamoleConnection BuildConnection(int connectionId, string hostname)
    {
        return new GuacamoleConnection
        {
            Id = connectionId,
            Name = hostname,
            Url = $"{_guacamoleUrl}/#/client/c/{connectionId}",
        };
    }
}
