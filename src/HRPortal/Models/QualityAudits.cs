using System.ComponentModel.DataAnnotations;

namespace HRPortal.Models;

public class QualityAuditProcess
{
    public int Id { get; set; }
    public int? ParentProcessId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(100)] public string ProcessType { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public int Level { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public QualityAuditProcess? Parent { get; set; }
    public ICollection<QualityAuditProcess> Children { get; set; } = new List<QualityAuditProcess>();
}

public class QualityAuditType
{
    public int Id { get; set; }
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public class QualityAuditPeriod
{
    public int Id { get; set; }
    [MaxLength(250)] public string Title { get; set; } = "";
    public int AuditTypeId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    [MaxLength(30)] public string Status { get; set; } = QualityAuditPeriodStatuses.Draft;
    public int? CreatedByEmployeeId { get; set; }
    [MaxLength(200)] public string CreatedByName { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ActivatedAtUtc { get; set; }
    public QualityAuditType AuditType { get; set; } = null!;
    public ICollection<QualityAuditPeriodMember> Members { get; set; } = new List<QualityAuditPeriodMember>();
    public ICollection<QualityAuditProcessAssignment> ProcessAssignments { get; set; } = new List<QualityAuditProcessAssignment>();
}

public class QualityAuditPeriodMember
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public int? EmployeeId { get; set; }
    [MaxLength(100)] public string ExternalFirstName { get; set; } = "";
    [MaxLength(150)] public string ExternalLastName { get; set; } = "";
    public bool IsLeadAuditor { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
    public QualityAuditPeriod Period { get; set; } = null!;
    public Employee? Employee { get; set; }
    public ICollection<QualityAuditProcessAuditor> ProcessAssignments { get; set; } = new List<QualityAuditProcessAuditor>();
    public string DisplayName => Employee is not null
        ? (Employee.FirstName + " " + Employee.LastName).Trim()
        : (ExternalFirstName + " " + ExternalLastName).Trim();
}

public class QualityAuditProcessAssignment
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public int ProcessId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public QualityAuditPeriod Period { get; set; } = null!;
    public QualityAuditProcess Process { get; set; } = null!;
    public ICollection<QualityAuditProcessAuditor> Auditors { get; set; } = new List<QualityAuditProcessAuditor>();
}

public class QualityAuditProcessAuditor
{
    public int Id { get; set; }
    public int ProcessAssignmentId { get; set; }
    public int PeriodMemberId { get; set; }
    public QualityAuditProcessAssignment ProcessAssignment { get; set; } = null!;
    public QualityAuditPeriodMember PeriodMember { get; set; } = null!;
}

public class QualityAuditReference
{
    public int Id { get; set; }
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public ICollection<QualityAuditClause> Clauses { get; set; } = new List<QualityAuditClause>();
}

public class QualityAuditClause
{
    public int Id { get; set; }
    public int ReferenceId { get; set; }
    [MaxLength(30)] public string ClauseCode { get; set; } = "";
    [MaxLength(300)] public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public QualityAuditReference Reference { get; set; } = null!;
}

public class QualityAuditNonconformity
{
    public int Id { get; set; }
    [MaxLength(40)] public string NonconformityCode { get; set; } = "";
    public int PeriodId { get; set; }
    public int ProcessId { get; set; }
    public int OrganizationNodeId { get; set; }
    public int? ReferenceId { get; set; }
    public int? ClauseId { get; set; }
    [MaxLength(30)] public string RequirementSource { get; set; } = "Standard";
    [MaxLength(100)] public string ExternalRequirementReference { get; set; } = "";
    [MaxLength(20)] public string Severity { get; set; } = "Minor";
    [MaxLength(4000)] public string Description { get; set; } = "";
    public bool IsNew { get; set; }
    public bool IsRepeat { get; set; }
    public bool PotentialOtherProducts { get; set; }
    public bool PotentialOtherProcesses { get; set; }
    public int ResponsibleEmployeeId { get; set; }
    public int SubmittedByEmployeeId { get; set; }
    public int? DelegatedToEmployeeId { get; set; }
    [MaxLength(40)] public string Status { get; set; } = QualityAuditNonconformityStatuses.Draft;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? DelegatedAtUtc { get; set; }
    public DateTime? PlanSubmittedAtUtc { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public int? DeletedByEmployeeId { get; set; }
    [MaxLength(1000)] public string? DeletionReason { get; set; }
    public QualityAuditPeriod Period { get; set; } = null!;
    public QualityAuditProcess Process { get; set; } = null!;
    public OrganizationNode OrganizationNode { get; set; } = null!;
    public QualityAuditReference? Reference { get; set; }
    public QualityAuditClause? Clause { get; set; }
    public Employee ResponsibleEmployee { get; set; } = null!;
    public Employee SubmittedByEmployee { get; set; } = null!;
    public Employee? DelegatedToEmployee { get; set; }
    public ICollection<QualityAuditTask> Tasks { get; set; } = new List<QualityAuditTask>();
    public ICollection<QualityAuditCauseNode> CauseNodes { get; set; } = new List<QualityAuditCauseNode>();
    public ICollection<QualityAuditWhy> Whys { get; set; } = new List<QualityAuditWhy>();
    public ICollection<QualityAuditAction> Actions { get; set; } = new List<QualityAuditAction>();
    public ICollection<QualityAuditReviewRound> ReviewRounds { get; set; } = new List<QualityAuditReviewRound>();
    public ICollection<QualityAuditNonconformityExample> Examples { get; set; } = new List<QualityAuditNonconformityExample>();
    public ICollection<QualityAuditAttachment> Attachments { get; set; } = new List<QualityAuditAttachment>();
}

public class QualityAuditExampleCatalog
{
    public int Id { get; set; }
    [MaxLength(300)] public string Title { get; set; } = "";
    [MaxLength(300)] public string NormalizedTitle { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<QualityAuditNonconformityExample> Nonconformities { get; set; } = new List<QualityAuditNonconformityExample>();
}

public class QualityAuditNonconformityExample
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int ExampleCatalogId { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public QualityAuditExampleCatalog Example { get; set; } = null!;
}

public class QualityAuditAttachment
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    [MaxLength(255)] public string OriginalFileName { get; set; } = "";
    [MaxLength(150)] public string ContentType { get; set; } = "application/octet-stream";
    public long FileSize { get; set; }
    public byte[] FileContent { get; set; } = [];
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public int? UploadedByEmployeeId { get; set; }
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public Employee? UploadedByEmployee { get; set; }
}

public class QualityAuditAttachmentInfo
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long FileSize { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}

public class QualityAuditTask
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int AssignedEmployeeId { get; set; }
    public int AssignedByEmployeeId { get; set; }
    [MaxLength(40)] public string TaskType { get; set; } = QualityAuditTaskTypes.ManagerReferral;
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    [MaxLength(1000)] public string? Comment { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public Employee AssignedEmployee { get; set; } = null!;
    public Employee AssignedByEmployee { get; set; } = null!;
}

public class QualityAuditCauseNode
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int? ParentId { get; set; }
    [MaxLength(30)] public string RootKey { get; set; } = "";
    [MaxLength(300)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public bool IsSystemRoot { get; set; }
    public int SortOrder { get; set; }
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public QualityAuditCauseNode? Parent { get; set; }
    public ICollection<QualityAuditCauseNode> Children { get; set; } = new List<QualityAuditCauseNode>();
}

public class QualityAuditWhy
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int WhyNumber { get; set; }
    [MaxLength(2000)] public string Explanation { get; set; } = "";
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
}

public class QualityAuditAction
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    [MaxLength(20)] public string ActionType { get; set; } = QualityAuditActionTypes.Reactive;
    [MaxLength(300)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int AssignedEmployeeId { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Planned";
    [MaxLength(20)] public string ReviewStatus { get; set; } = QualityAuditActionReviewStatuses.Pending;
    [MaxLength(2000)] public string? ReviewComment { get; set; }
    public int? ReviewedByEmployeeId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public bool ExtensionUsed { get; set; }
    public DateTime? ExtendedEndDate { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public int? DeletedByEmployeeId { get; set; }
    [MaxLength(1000)] public string? DeletionReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime EffectiveEndDate => ExtendedEndDate ?? EndDate;
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public Employee AssignedEmployee { get; set; } = null!;
    public Employee? ReviewedByEmployee { get; set; }
}

public class QualityAuditHistory
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int? ActorEmployeeId { get; set; }
    [MaxLength(50)] public string Action { get; set; } = "";
    [MaxLength(100)] public string FromStatus { get; set; } = "";
    [MaxLength(100)] public string ToStatus { get; set; } = "";
    [MaxLength(2000)] public string? Comment { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public Employee? ActorEmployee { get; set; }
}

public class QualityAuditReviewReason
{
    public int Id { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public ICollection<QualityAuditReviewRound> ReviewRounds { get; set; } = new List<QualityAuditReviewRound>();
}

public class QualityAuditReviewRound
{
    public int Id { get; set; }
    public int NonconformityId { get; set; }
    public int RoundNumber { get; set; }
    public int SubmittedByEmployeeId { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ReviewedByEmployeeId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    public int? ReasonId { get; set; }
    [MaxLength(200)] public string ReasonTitleSnapshot { get; set; } = "";
    [MaxLength(2000)] public string? SubmissionComment { get; set; }
    [MaxLength(2000)] public string? ReviewerComment { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public Employee SubmittedByEmployee { get; set; } = null!;
    public Employee? ReviewedByEmployee { get; set; }
    public QualityAuditReviewReason? Reason { get; set; }
}

public static class QualityAuditPeriodStatuses
{
    public const string Draft = "Draft";
    public const string Active = "Active";
    public const string Closed = "Closed";

    public static string ToPersian(string status) => status switch
    {
        Draft => "پیش‌نویس",
        Active => "فعال",
        Closed => "بسته‌شده",
        _ => status
    };
}

public static class QualityAuditNonconformityStatuses
{
    public const string Draft = "Draft";
    public const string AwaitingReferral = "AwaitingReferral";
    public const string AwaitingRootCause = "AwaitingRootCause";
    public const string PlanSubmitted = "PlanSubmitted";
    public const string Open = "Open";
    public const string AwaitingLeadReview = "AwaitingLeadReview";
    public const string ReviewRejected = "ReviewRejected";
    public const string ReviewApproved = "ReviewApproved";
    public const string Closed = "Closed";
    public const string ManagementReview = "ManagementReview";

    public static string ToPersian(string status) => status switch
    {
        Draft => "پیش‌نویس",
        AwaitingReferral => "در انتظار ارجاع به زیرمجموعه",
        AwaitingRootCause => "در انتظار تحلیل علل و برنامه اقدام",
        PlanSubmitted => "تحلیل علل و برنامه اقدام ثبت‌شده",
        Open => "باز",
        AwaitingLeadReview => "در انتظار بررسی سرممیز",
        ReviewRejected => "عدم تأیید · در انتظار بازنگری",
        ReviewApproved => "بررسی و تأییدشده",
        Closed => "بسته‌شده",
        ManagementReview => "ارجاع به بازنگری مدیریت",
        _ => status
    };
}

public static class QualityAuditTaskTypes
{
    public const string ManagerReferral = "ManagerReferral";
    public const string RootCauseAnalysis = "RootCauseAnalysis";
    public const string RootCauseReview = "RootCauseReview";
}

public static class QualityAuditActionTypes
{
    public const string Reactive = "Reactive";
    public const string Corrective = "Corrective";
}
public static class QualityAuditActionReviewStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";

    public static string MonitoringStatus(QualityAuditAction action, DateTime today)
    {
        if (action.ReviewStatus == Approved) return Approved;
        if (action.ReviewStatus == Rejected) return Rejected;
        if (action.EffectiveEndDate.Date < today.Date) return "Overdue";
        if (action.ExtensionUsed) return "Extended";
        return Pending;
    }

    public static string MonitoringStatusToPersian(string status) => status switch
    {
        Approved => "تأییدشده",
        Rejected => "تأییدنـشده",
        "Extended" => "تمدید مهلت‌شده",
        "Overdue" => "سررسیدگذشته؛ بدون کنترل اثربخشی",
        _ => "در انتظار کنترل اثربخشی"
    };
}


public class QualityAuditEmployeeOption
{
    public int Id { get; set; }
    public string PersonnelNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string PositionTitle { get; set; } = "";
}

public class QualityAuditDashboardVm
{
    public int ActivePeriodCount { get; set; }
    public int ProcessCount { get; set; }
    public int OpenNonconformityCount { get; set; }
    public int SubmittedPlanCount { get; set; }
    public List<QualityAuditPeriod> RecentPeriods { get; set; } = [];
    public List<QualityAuditNonconformity> RecentNonconformities { get; set; } = [];
    public int MyPendingTaskCount { get; set; }
}

public class QualityAuditPeriodMembersVm
{
    public QualityAuditPeriod Period { get; set; } = null!;
    public List<QualityAuditPeriodMember> Members { get; set; } = [];
    public List<QualityAuditEmployeeOption> Employees { get; set; } = [];
    public QualityAuditPeriodMember NewMember { get; set; } = new();
}

public class QualityAuditProcessAssignmentInput
{
    public int ProcessId { get; set; }
    public string? StartDateJalali { get; set; }
    public string? EndDateJalali { get; set; }
    public List<int> MemberIds { get; set; } = [];
}

public class QualityAuditProcessAssignmentsVm
{
    public QualityAuditPeriod Period { get; set; } = null!;
    public List<QualityAuditProcess> Processes { get; set; } = [];
    public List<QualityAuditPeriodMember> Members { get; set; } = [];
    public List<QualityAuditProcessAssignmentInput> Assignments { get; set; } = [];
}

public class QualityAuditReferenceAdminVm
{
    public List<QualityAuditReference> References { get; set; } = [];
    public List<QualityAuditClause> Clauses { get; set; } = [];
    public int? SelectedReferenceId { get; set; }
}

public class QualityAuditCreateVm
{
    public List<QualityAuditPeriod> Periods { get; set; } = [];
    public List<QualityAuditProcessAssignment> AvailableAssignments { get; set; } = [];
    public List<OrganizationNode> OrganizationUnits { get; set; } = [];
}

public class QualityAuditNonconformityDetailsVm
{
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public List<QualityAuditReference> References { get; set; } = [];
    public List<QualityAuditClause> Clauses { get; set; } = [];
    public List<QualityAuditEmployeeOption> ResponsibleEmployees { get; set; } = [];
    public List<string> ExampleTitles { get; set; } = [];
    public List<string> ExampleSuggestions { get; set; } = [];
    public List<QualityAuditAttachmentInfo> Attachments { get; set; } = [];
}

public class QualityAuditCauseTreeRowVm
{
    public QualityAuditCauseNode Node { get; set; } = null!;
    public int Depth { get; set; }
}

public class QualityAuditRootCauseVm
{
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public QualityAuditTask Task { get; set; } = null!;
    public List<QualityAuditCauseTreeRowVm> CauseNodes { get; set; } = [];
    public List<QualityAuditWhy> Whys { get; set; } = [];
    public List<QualityAuditEmployeeOption> Employees { get; set; } = [];
    public List<QualityAuditAction> Actions { get; set; } = [];
    public string ActionType { get; set; } = "";
}

public class QualityAuditReviewVm
{
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public QualityAuditTask Task { get; set; } = null!;
    public QualityAuditReviewRound Round { get; set; } = null!;
    public List<QualityAuditCauseNode> CauseNodes { get; set; } = [];
    public List<QualityAuditWhy> Whys { get; set; } = [];
    public List<QualityAuditAction> Actions { get; set; } = [];
    public List<QualityAuditReviewReason> Reasons { get; set; } = [];
}

public class QualityAuditReferralVm
{
    public QualityAuditTask Task { get; set; } = null!;
    public QualityAuditNonconformity Nonconformity { get; set; } = null!;
    public List<QualityAuditEmployeeOption> Subordinates { get; set; } = [];
}
