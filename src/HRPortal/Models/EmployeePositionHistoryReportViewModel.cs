namespace HRPortal.Models;

public sealed class EmployeePositionHistoryReportViewModel
{
    public int? EmployeeId { get; set; }
    public string Position { get; set; } = "";
    public string ChangeType { get; set; } = "all";
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public DateTime? StatusAsOf { get; set; }
    public int AssignedEmployees { get; set; }
    public int TotalActivePositions { get; set; }
    public int OccupiedPositions { get; set; }
    public int VacantPositions { get; set; }
    public int TotalEmployees { get; set; }
    public int UnassignedEmployees { get; set; }
    public int TotalChangesCount { get; set; }
    public int TransferCount { get; set; }
    public int AssignedCount { get; set; }
    public int UnassignedCount { get; set; }
    public int MultiEmployeePositions { get; set; }
    public int EmployeesWithMultipleAssignments { get; set; }
    public double AssignmentCoveragePercent { get; set; }
    public double PositionOccupancyPercent { get; set; }
    public List<EmployeePositionHistoryRow> Rows { get; set; } = [];
    public List<EmployeePositionHistoryEmployeeOption> EmployeeOptions { get; set; } = [];
}

public sealed class EmployeePositionHistoryEmployeeOption
{
    public int Id { get; set; }
    public string PersonnelNumber { get; set; } = "";
    public string FullName { get; set; } = "";
}

public sealed class EmployeePositionHistoryRow
{
    public int EmployeeId { get; set; }
    public string PersonnelNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public DateTime EffectiveDate { get; set; }
    public string ChangeType { get; set; } = "";
    public string FromPositionCode { get; set; } = "";
    public string FromPositionTitle { get; set; } = "";
    public string ToPositionCode { get; set; } = "";
    public string ToPositionTitle { get; set; } = "";
    public string RankType { get; set; } = "";
    public string RevisionCode { get; set; } = "";
    public string RevisionTitle { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; }
    public string ActorUserName { get; set; } = "";
    public bool IsReconstructed { get; set; }
}
