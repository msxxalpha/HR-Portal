using System.ComponentModel.DataAnnotations;

namespace HRPortal.Models;

public static class OrganizationalAttitudeQuestionTypes
{
    public static readonly string[] All =
    [
        "رهبری و سرپرستی",
        "عدالت سازمانی",
        "عوامل مرتبط با شغل",
        "همکاران",
        "افتخار به سازمان",
        "عوامل و شرایط محیط کار (فیزیکی-روانشناختی)",
        "اهمیت-تعهد-احترام"
    ];
}

public class OrganizationalAttitudePeriod
{
    public int Id { get; set; }
    [MaxLength(100)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public DateTime ResponseStartDate { get; set; }
    public DateTime ResponseEndDate { get; set; }
    public int SampleSize { get; set; }
    [MaxLength(2000)] public string? Description { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsDeleted { get; set; }
    [MaxLength(80)] public string? ClosedReason { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<OrganizationalAttitudeResponse> Responses { get; set; } = new List<OrganizationalAttitudeResponse>();
    public ICollection<OrganizationalAttitudePeriodExtension> Extensions { get; set; } = new List<OrganizationalAttitudePeriodExtension>();
}

public class OrganizationalAttitudeQuestion
{
    public int Id { get; set; }
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(1000)] public string Title { get; set; } = "";
    [MaxLength(200)] public string Type { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [MaxLength(1000)] public string? Description { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class OrganizationalAttitudeResponse
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public OrganizationalAttitudePeriod Period { get; set; } = null!;
    public int EmployeeId { get; set; }
    [MaxLength(50)] public string PersonnelNumberSnapshot { get; set; } = "";
    [MaxLength(250)] public string FullNameSnapshot { get; set; } = "";
    [MaxLength(20)] public string GenderSnapshot { get; set; } = "";
    [MaxLength(100)] public string? EducationLevelSnapshot { get; set; }
    public int? AgeAtPeriodStart { get; set; }
    public decimal? ServiceYearsAtPeriodStart { get; set; }
    [MaxLength(500)] public string OrganizationUnitSnapshot { get; set; } = "";
    public int TotalScore { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public ICollection<OrganizationalAttitudeAnswer> Answers { get; set; } = new List<OrganizationalAttitudeAnswer>();
}

public class OrganizationalAttitudeAnswer
{
    public int Id { get; set; }
    public int ResponseId { get; set; }
    public OrganizationalAttitudeResponse Response { get; set; } = null!;
    public int QuestionId { get; set; }
    [MaxLength(50)] public string QuestionCodeSnapshot { get; set; } = "";
    [MaxLength(1000)] public string QuestionTitleSnapshot { get; set; } = "";
    [MaxLength(200)] public string QuestionTypeSnapshot { get; set; } = "";
    public int SortOrderSnapshot { get; set; }
    public int Score { get; set; }
}

public class OrganizationalAttitudePeriodExtension
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public OrganizationalAttitudePeriod Period { get; set; } = null!;
    public DateTime PreviousResponseEndDate { get; set; }
    public DateTime NewResponseEndDate { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    public int? ExtendedByEmployeeId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class OrganizationalAttitudePeriodsVm
{
    public List<OrganizationalAttitudePeriodRowVm> Rows { get; set; } = [];
    public OrganizationalAttitudePeriod? Editing { get; set; }
}

public class OrganizationalAttitudePeriodRowVm
{
    public OrganizationalAttitudePeriod Period { get; set; } = null!;
    public int ResponseCount { get; set; }
    public string State { get; set; } = "";
}

public class OrganizationalAttitudeQuestionsVm
{
    public List<OrganizationalAttitudeQuestion> Questions { get; set; } = [];
    public List<string> Types { get; set; } = [];
    public OrganizationalAttitudeQuestion? Editing { get; set; }
}

public class OrganizationalAttitudeParticipationVm
{
    public List<OrganizationalAttitudePeriodOptionVm> Periods { get; set; } = [];
    public List<OrganizationalAttitudeQuestionGroupVm> Groups { get; set; } = [];
    public string? AlreadySubmittedMessage { get; set; }
}

public class OrganizationalAttitudePeriodOptionVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string DateRange { get; set; } = "";
    public int ResponseCount { get; set; }
    public int SampleSize { get; set; }
}

public class OrganizationalAttitudeQuestionGroupVm
{
    public string Type { get; set; } = "";
    public List<OrganizationalAttitudeQuestion> Questions { get; set; } = [];
}

public class OrganizationalAttitudeReportVm
{
    public List<OrganizationalAttitudePeriod> Periods { get; set; } = [];
    public OrganizationalAttitudePeriod? Period { get; set; }
    public int ResponseCount { get; set; }
    public int SampleSize { get; set; }
    public decimal CompletionPercent { get; set; }
    public decimal AverageTotalScore { get; set; }
    public decimal AverageTotalPercent { get; set; }
    public int TotalQuestionCount { get; set; }
    public List<OrganizationalAttitudeMetricVm> TypeMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> QuestionMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> AgeMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> GenderMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> SeniorityMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> EducationMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> UnitMetrics { get; set; } = [];
}

public class OrganizationalAttitudeMetricVm
{
    public string Title { get; set; } = "";
    public decimal AverageScore { get; set; }
    public decimal Percent { get; set; }
    public int Count { get; set; }
    public int? QuestionCount { get; set; }
}