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

public static class OrganizationalAttitudeDemographicGroups
{
    public static readonly IReadOnlyDictionary<int, string> AgeTitles = new Dictionary<int, string>
    {
        [1] = "زیر ۲۵ سال",
        [2] = "۲۵ تا ۳۵ سال",
        [3] = "۳۶ تا ۴۰ سال",
        [4] = "۴۱ تا ۴۵ سال",
        [5] = "۴۶ سال و بالاتر"
    };

    public static readonly IReadOnlyDictionary<int, string> EducationTitles = new Dictionary<int, string>
    {
        [1] = "زیر دیپلم",
        [2] = "دیپلم",
        [3] = "کاردانی",
        [4] = "کارشناسی",
        [5] = "کارشناسی ارشد و دکتری"
    };

    public static readonly IReadOnlyDictionary<int, string> ServiceYearsTitles = new Dictionary<int, string>
    {
        [1] = "کمتر از ۵ سال",
        [2] = "۵ تا ۱۰ سال",
        [3] = "۱۱ تا ۱۵ سال",
        [4] = "۱۶ تا ۲۰ سال",
        [5] = "۲۱ تا ۲۵ سال",
        [6] = "۲۶ سال و بالاتر"
    };

    public static readonly IReadOnlyDictionary<int, string> PositionTitles = new Dictionary<int, string>
    {
        [1] = "رده‌های کارگری / استادکار",
        [2] = "کاردان",
        [3] = "کارمند / تکنسین",
        [4] = "سرکارگر",
        [5] = "کارشناس",
        [6] = "مسئول / کارشناس مسئول / سرپرستی",
        [7] = "رئیس / معاونت / مدیریت / ریاست"
    };

    public static readonly IReadOnlyDictionary<int, string> GenderTitles = new Dictionary<int, string>
    {
        [1] = "مرد",
        [2] = "زن"
    };

    public static int? GetAgeCode(int? age)
    {
        if (!age.HasValue || age.Value < 0) return null;
        return age.Value < 25 ? 1 : age.Value <= 35 ? 2 : age.Value <= 40 ? 3 : age.Value <= 45 ? 4 : 5;
    }

    public static int? GetEducationCode(string? education)
    {
        var value = Normalize(education);
        if (value.Length == 0) return null;
        if (value.Contains("کارشناسیارشد") || value.Contains("دکتری")) return 5;
        if (value.Contains("زیردیپلم")) return 1;
        if (value == "دیپلم" || value.Contains("دیپلم")) return 2;
        if (value.Contains("کاردانی")) return 3;
        if (value.Contains("کارشناسی")) return 4;
        return null;
    }

    public static int? GetServiceYearsCode(decimal? serviceYears)
    {
        if (!serviceYears.HasValue || serviceYears.Value < 0) return null;
        return serviceYears.Value < 5m ? 1 :
            serviceYears.Value < 11m ? 2 :
            serviceYears.Value < 16m ? 3 :
            serviceYears.Value < 21m ? 4 :
            serviceYears.Value < 26m ? 5 : 6;
    }

    public static int? GetGenderCode(string? gender)
    {
        return Normalize(gender) switch
        {
            "مرد" => 1,
            "زن" => 2,
            _ => null
        };
    }

    public static int? GetPositionCode(string? positionTitle, params string?[] organizationRanks)
    {
        var code = GetPositionCodeFromText(positionTitle);
        if (code.HasValue) return code;
        foreach (var rank in organizationRanks)
        {
            code = GetPositionCodeFromText(rank);
            if (code.HasValue) return code;
        }
        return null;
    }

    private static int? GetPositionCodeFromText(string? text)
    {
        var value = Normalize(text);
        if (value.Length == 0) return null;
        if (value.Contains("سرکارگر")) return 4;
        if (value.Contains("استادکار") || value.Contains("ردههای کارگری") || value.Contains("کارگر")) return 1;
        if (value.Contains("کارشناسمسئول") || value.Contains("مسئول") || value.Contains("سرپرست")) return 6;
        if (value.Contains("رئیس") || value.Contains("ریاست") || value.Contains("معاون") ||
            value.Contains("مدیریت") || value.Contains("مدیر")) return 7;
        if (value.Contains("کاردان")) return 2;
        if (value.Contains("تکنسین") || value.Contains("کارمند")) return 3;
        if (value.Contains("کارشناس")) return 5;
        return null;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var normalizedCharacters = value.Trim()
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Where(character => !char.IsWhiteSpace(character) &&
                character != '\u200c' && character != '\u200f' &&
                character != '/' && character != '-' && character != 'ـ')
            .ToArray();

        return new string(normalizedCharacters);
    }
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
    public decimal SampleSizeCalculated { get; set; }
    [MaxLength(2000)] public string? Description { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsDeleted { get; set; }
    [MaxLength(80)] public string? ClosedReason { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<OrganizationalAttitudeResponse> Responses { get; set; } = new List<OrganizationalAttitudeResponse>();
    public ICollection<OrganizationalAttitudeSampleSizeRow> SampleSizeRows { get; set; } = new List<OrganizationalAttitudeSampleSizeRow>();
    public ICollection<OrganizationalAttitudePeriodExtension> Extensions { get; set; } = new List<OrganizationalAttitudePeriodExtension>();
}

public class OrganizationalAttitudeSampleSizeRow
{
    public int Id { get; set; }
    public int PeriodId { get; set; }
    public OrganizationalAttitudePeriod Period { get; set; } = null!;
    public int OrganizationNodeId { get; set; }
    [MaxLength(100)] public string OrganizationNodeCodeSnapshot { get; set; } = "";
    [MaxLength(300)] public string OrganizationNodeTitleSnapshot { get; set; } = "";
    public int SortOrder { get; set; }
    public decimal P { get; set; } = 0.5m;
    public decimal Q { get; set; } = 0.5m;
    public bool IsQOverridden { get; set; }
    public int PopulationN { get; set; }
    public decimal D { get; set; } = 0.1m;
    public decimal Z { get; set; } = 1.96m;
    public decimal Numerator { get; set; }
    public bool IsNumeratorOverridden { get; set; }
    public decimal Denominator { get; set; }
    public decimal CalculatedSampleSize { get; set; }
    public int RequiredParticipants { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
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
    public int? SampleSizeRowId { get; set; }
    public int? SampleGroupNodeId { get; set; }
    [MaxLength(500)] public string SampleGroupTitleSnapshot { get; set; } = "";
    public OrganizationalAttitudeSampleSizeRow? SampleSizeRow { get; set; }
    [MaxLength(50)] public string PersonnelNumberSnapshot { get; set; } = "";
    [MaxLength(250)] public string FullNameSnapshot { get; set; } = "";
    [MaxLength(20)] public string GenderSnapshot { get; set; } = "";
    [MaxLength(100)] public string? EducationLevelSnapshot { get; set; }
    [MaxLength(300)] public string PositionTitleSnapshot { get; set; } = "";
    [MaxLength(100)] public string PositionRankTitleSnapshot { get; set; } = "";
    public int? AgeAtPeriodStart { get; set; }
    public decimal? ServiceYearsAtPeriodStart { get; set; }
    public int? AgeGroupCode { get; set; }
    public int? EducationGroupCode { get; set; }
    public int? ServiceYearsGroupCode { get; set; }
    public int? PositionGroupCode { get; set; }
    public int? GenderGroupCode { get; set; }
    [MaxLength(500)] public string OrganizationUnitSnapshot { get; set; } = "";
    public int TotalScore { get; set; }
    public bool IsGenerated { get; set; }
    public Guid? GenerationBatchId { get; set; }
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

public class OrganizationalAttitudePeriodWizardVm
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public string Title { get; set; } = "";
    public string PeriodStartJalali { get; set; } = "";
    public string PeriodEndJalali { get; set; } = "";
    public string ResponseStartJalali { get; set; } = "";
    public string ResponseEndJalali { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public string? Description { get; set; }
    public bool ConfirmFinal { get; set; }
    public string? ErrorMessage { get; set; }
    public List<OrganizationalAttitudeSampleSizeInputVm> SampleRows { get; set; } = [];
}

public class OrganizationalAttitudeSampleSizeInputVm
{
    public int OrganizationNodeId { get; set; }
    public string OrganizationNodeCode { get; set; } = "";
    public string OrganizationNodeTitle { get; set; } = "";
    public int SortOrder { get; set; }
    public string P { get; set; } = "0.5";
    public string Q { get; set; } = "0.5";
    public int PopulationN { get; set; }
    public string D { get; set; } = "0.1";
    public string Z { get; set; } = "1.96";
    public string Numerator { get; set; } = "96.04";
    public bool IsQOverridden { get; set; }
    public bool IsNumeratorOverridden { get; set; }
    public decimal Denominator { get; set; }
    public decimal CalculatedSampleSize { get; set; }
    public int RequiredParticipants { get; set; }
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
    public string CurrentUnitTitle { get; set; } = "";
}

public class OrganizationalAttitudePeriodOptionVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string DateRange { get; set; } = "";
    public int ResponseCount { get; set; }
    public int SampleSize { get; set; }
    public string UnitTitle { get; set; } = "";
    public int UnitResponseCount { get; set; }
    public int UnitSampleSize { get; set; }
    public int UnitRemaining { get; set; }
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
    public int GeneratedResponseCount { get; set; }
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
    public List<OrganizationalAttitudeMetricVm> PositionMetrics { get; set; } = [];
    public List<OrganizationalAttitudeMetricVm> UnitMetrics { get; set; } = [];
    public List<OrganizationalAttitudeUnitSampleProgressVm> UnitSampleProgress { get; set; } = [];
    public List<OrganizationalAttitudeParticipantRowVm> ParticipantRows { get; set; } = [];
}

public class OrganizationalAttitudeParticipantRowVm
{
    public int? Age { get; set; }
    public string Gender { get; set; } = "";
    public string Education { get; set; } = "";
    public decimal? ServiceYears { get; set; }
    public string OrganizationUnit { get; set; } = "";
    public string SampleUnit { get; set; } = "";
    public string Position { get; set; } = "";
    public bool IsGenerated { get; set; }
    public int AnswerCount { get; set; }
    public int TotalScore { get; set; }
    public decimal AverageScore { get; set; }
    public decimal AttitudePercent { get; set; }
}

public class OrganizationalAttitudeMetricVm
{
    public int? CategoryCode { get; set; }
    public string Title { get; set; } = "";
    public decimal AverageScore { get; set; }
    public decimal Percent { get; set; }
    public int Count { get; set; }
    public int? QuestionCount { get; set; }
}
public class OrganizationalAttitudeUnitSampleProgressVm
{
    public string Title { get; set; } = "";
    public int PopulationN { get; set; }
    public decimal CalculatedSampleSize { get; set; }
    public int RequiredParticipants { get; set; }
    public int ResponseCount { get; set; }
    public int Remaining { get; set; }
    public decimal CompletionPercent { get; set; }
}
