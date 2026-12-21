namespace HRPortal.Models;
public sealed class EmployeePositionAssignmentEvent
{
 public long Id { get; set; } public int RevisionId { get; set; }
 public string RevisionCodeSnapshot { get; set; } = ""; public string RevisionTitleSnapshot { get; set; } = "";
 public DateTime EffectiveDate { get; set; } public DateTime OccurredAtUtc { get; set; }
 public int EmployeeId { get; set; } public string PersonnelNumberSnapshot { get; set; } = "";
 public string EmployeeNameSnapshot { get; set; } = ""; public string EventType { get; set; } = "";
 public string FromPositionCode { get; set; } = ""; public string FromPositionTitle { get; set; } = "";
 public string ToPositionCode { get; set; } = ""; public string ToPositionTitle { get; set; } = "";
 public string RankTypeSnapshot { get; set; } = ""; public string ActorUserName { get; set; } = "";
 public bool IsReconstructed { get; set; }
}