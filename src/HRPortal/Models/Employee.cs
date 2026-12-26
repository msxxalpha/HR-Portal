using System.ComponentModel.DataAnnotations;
namespace HRPortal.Models;

public class Employee
{
    public int Id { get; set; }
    [Required, MaxLength(50)] public string PersonnelNumber { get; set; } = "";
    [MaxLength(100)] public string Identifier { get; set; } = "";
    [Required, MaxLength(20)] public string NationalId { get; set; } = "";
    [Required, MaxLength(100)] public string FirstName { get; set; } = "";
    [Required, MaxLength(150)] public string LastName { get; set; } = "";
    [Required, MaxLength(30)] public string Mobile { get; set; } = "";
    [Required, MaxLength(20)] public string Gender { get; set; } = "";
    public int? OrganizationUnitId { get; set; }
    public int? OrganizationDepartmentId { get; set; }
    public int? OrganizationSectionId { get; set; }
    public int? OrganizationPositionId { get; set; }
    public string? PositionTitle { get; set; }
    public string? EmploymentType { get; set; } = "قراردادی";
    public DateTime? ContractEndDate { get; set; } = new System.Globalization.PersianCalendar().ToDateTime(1405, 12, 29, 0, 0, 0, 0);
    // Optional personal and employment details. Nullable by design to preserve
    // compatibility with employees already stored before these fields existed.
    public DateTime? HireDate { get; set; }
    public DateTime? BirthDate { get; set; }
    [MaxLength(100)] public string? EducationLevel { get; set; }
    [MaxLength(30)] public string? BirthCertificateNumber { get; set; }
    [MaxLength(150)] public string? BirthCertificateIssuePlace { get; set; }
    [MaxLength(1000)] public string? Address { get; set; }
    [MaxLength(30)] public string? MilitaryServiceStatus { get; set; }
    [MaxLength(20)] public string? MaritalStatus { get; set; }
    public int? ChildrenCount { get; set; }
    [MaxLength(50)] public string? InsuranceNumber { get; set; }
    [MaxLength(1000)] public string? Skill { get; set; }
    [MaxLength(100)] public string? JobType { get; set; }
    public string? Email { get; set; }
    public string? FatherName { get; set; }
    public string Status { get; set; } = "فعال"; public bool IsSystemUser { get; set; } = true; [MaxLength(1000)] public string? PersonalPasswordHash { get; set; } public bool IsSystemAdministrator { get; set; } public bool IsPerformanceEvaluator { get; set; } public int? PerformanceRankId { get; set; } public bool MustChangeInitialPassword { get; set; }
    public int PasswordLoginFailedAttempts { get; set; }
    public DateTime? PasswordLoginLockedUntilUtc { get; set; }
    public DateTime? PasswordLoginLastFailedAtUtc { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public OrganizationNode? OrganizationUnit { get; set; }
    public OrganizationNode? OrganizationDepartment { get; set; }
    public OrganizationNode? OrganizationSection { get; set; }
    public OrganizationNode? OrganizationPosition { get; set; }
}