namespace Application.DTOs.Process;

public class ProcessSnapshotRequest
{
    public string MachineId { get; set; } = string.Empty;
    public List<ProcessInfoDto> Processes { get; set; } = [];
}

public class ProcessInfoDto
{
    public int Pid { get; set; }
    public int? ParentPid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
}
