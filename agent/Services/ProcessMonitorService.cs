using System.Diagnostics;
using System.Management;

namespace Agent.Services;

public class ProcessSnapshot
{
    public int Pid { get; set; }
    public int? ParentPid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
}

public class ProcessMonitorService
{
    private readonly ILogger<ProcessMonitorService> _logger;
    private readonly Dictionary<int, ProcessSnapshot> _previousSnapshot = new();
    private readonly Lock _lock = new();

    public ProcessMonitorService(ILogger<ProcessMonitorService> logger)
    {
        _logger = logger;
    }

    public List<ProcessSnapshot> CaptureSnapshot()
    {
        var snapshot = new List<ProcessSnapshot>();
        var processes = Process.GetProcesses();

        foreach (var proc in processes)
        {
            try
            {
                var info = new ProcessSnapshot
                {
                    Pid = proc.Id,
                    Name = proc.ProcessName,
                    Path = GetProcessPath(proc),
                    StartedAt = GetProcessStartTime(proc),
                };

                // Get parent PID and user from WMI
                (info.ParentPid, info.User) = GetWmiProcessInfo(proc.Id);

                snapshot.Add(info);
            }
            catch
            {
                // Ignore processes we can't access
            }
        }

        return snapshot;
    }

    public List<ProcessSnapshot> GetChanges(List<ProcessSnapshot> current)
    {
        lock (_lock)
        {
            var currentDict = current.ToDictionary(p => p.Pid);
            var changes = new List<ProcessSnapshot>();

            foreach (var proc in current)
            {
                if (!_previousSnapshot.ContainsKey(proc.Pid))
                {
                    changes.Add(proc);
                }
            }

            _previousSnapshot.Clear();
            foreach (var proc in current)
            {
                _previousSnapshot[proc.Pid] = proc;
            }

            return changes;
        }
    }

    private static string GetProcessPath(Process proc)
    {
        try
        {
            return proc.MainModule?.FileName ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static DateTime GetProcessStartTime(Process proc)
    {
        try
        {
            return proc.StartTime.ToUniversalTime();
        }
        catch
        {
            return DateTime.UtcNow;
        }
    }

    private static (int? parentPid, string user) GetWmiProcessInfo(int pid)
    {
        try
        {
            var query = $"SELECT ParentProcessId, Caption FROM Win32_Process WHERE ProcessId = {pid}";
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            foreach (ManagementObject obj in results)
            {
                var parentPid = Convert.ToInt32(obj["ParentProcessId"]);
                var user = "";

                try
                {
                    var owner = obj.InvokeMethod("GetOwner", null, null);
                    if (owner != null)
                    {
                        var userName = owner["User"]?.ToString() ?? "";
                        var domain = owner["Domain"]?.ToString() ?? "";
                        user = string.IsNullOrEmpty(domain) ? userName : $"{domain}\\{userName}";
                    }
                }
                catch
                {
                    // GetOwner may fail for system processes
                }

                return (parentPid, user);
            }
        }
        catch
        {
            // WMI query may fail
        }

        return (null, "");
    }
}
