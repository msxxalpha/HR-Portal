using System.ComponentModel.DataAnnotations;

namespace HRPortal.Models;

public class WarrantyCustomer
{
    public int Id { get; set; }
    [MaxLength(40)] public string CustomerCode { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(100)] public string ContactPerson { get; set; } = "";
    [MaxLength(40)] public string Phone { get; set; } = "";
    [MaxLength(200)] public string Email { get; set; } = "";
    [MaxLength(1000)] public string Address { get; set; } = "";
    [MaxLength(1000)] public string Notes { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WarrantyProduct
{
    public int Id { get; set; }
    [MaxLength(2)] public string Code { get; set; } = "";
    [MaxLength(250)] public string Title { get; set; } = "";
    public int? WarrantyDurationDays { get; set; }
    [MaxLength(1000)] public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WarrantyDateCodeMapping
{
    public int Id { get; set; }
    // Year, Month, or Day. DecodedValue is a Jalali year, month number, or day number.
    [MaxLength(20)] public string CodeType { get; set; } = "";
    [MaxLength(10)] public string EncodedCode { get; set; } = "";
    public int DecodedValue { get; set; }
    [MaxLength(100)] public string Title { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WarrantyShipment
{
    public int Id { get; set; }
    [MaxLength(40)] public string ShipmentNumber { get; set; } = "";
    public int CustomerId { get; set; }
    public int DeclaredQuantity { get; set; }
    public DateTime ShipmentDate { get; set; }
    [MaxLength(100)] public string WarehouseVoucherNumber { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = WarrantyShipmentStatuses.Draft;
    public int? CreatedByEmployeeId { get; set; }
    [MaxLength(200)] public string CreatedByName { get; set; } = "";
    [MaxLength(200)] public string CreatedByUserName { get; set; } = "";
    [MaxLength(50)] public string CreatedByPersonnelNumber { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ConfirmedByEmployeeId { get; set; }
    [MaxLength(200)] public string ConfirmedByName { get; set; } = "";
    public DateTime? ConfirmedAtUtc { get; set; }

    public WarrantyCustomer Customer { get; set; } = null!;
    public List<WarrantyRegistration> Registrations { get; set; } = [];
    public List<WarrantyScanAttempt> ScanAttempts { get; set; } = [];
}

public class WarrantyRegistration
{
    public long Id { get; set; }
    public int ShipmentId { get; set; }
    public int ProductId { get; set; }
    [MaxLength(64)] public string QrHash { get; set; } = "";
    public string QrProtected { get; set; } = "";
    [MaxLength(2)] public string ProductCodeSnapshot { get; set; } = "";
    [MaxLength(250)] public string ProductTitleSnapshot { get; set; } = "";
    public DateTime PackageDate { get; set; }
    public DateTime WarrantyStartDate { get; set; }
    public DateTime ScannedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ScannedByEmployeeId { get; set; }
    [MaxLength(200)] public string ScannedByName { get; set; } = "";
    [MaxLength(200)] public string ScannedByUserName { get; set; } = "";
    [MaxLength(50)] public string ScannedByPersonnelNumber { get; set; } = "";

    public WarrantyShipment Shipment { get; set; } = null!;
    public WarrantyProduct Product { get; set; } = null!;
    public List<WarrantyScanAttempt> ScanAttempts { get; set; } = [];
}

public class WarrantyScanAttempt
{
    public long Id { get; set; }
    public int ShipmentId { get; set; }
    public long? RegistrationId { get; set; }
    [MaxLength(64)] public string QrHash { get; set; } = "";
    public string QrProtected { get; set; } = "";
    [MaxLength(20)] public string ResultCode { get; set; } = "";
    [MaxLength(500)] public string Message { get; set; } = "";
    [MaxLength(2)] public string ProductCode { get; set; } = "";
    public DateTime ScannedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ScannedByEmployeeId { get; set; }
    [MaxLength(200)] public string ScannedByName { get; set; } = "";
    [MaxLength(200)] public string ScannedByUserName { get; set; } = "";
    [MaxLength(50)] public string ScannedByPersonnelNumber { get; set; } = "";

    public WarrantyShipment Shipment { get; set; } = null!;
    public WarrantyRegistration? Registration { get; set; }
}

public class WarrantyInquiryLog
{
    public long Id { get; set; }
    public long? RegistrationId { get; set; }
    public int? CustomerId { get; set; }
    [MaxLength(64)] public string QrHash { get; set; } = "";
    public string QrProtected { get; set; } = "";
    [MaxLength(200)] public string ReturnReference { get; set; } = "";
    [MaxLength(20)] public string ResultCode { get; set; } = "";
    public DateTime QueryDate { get; set; }
    public DateTime QueriedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ElapsedDays { get; set; }
    public int? DaysRemaining { get; set; }
    public bool? IsWithinWarranty { get; set; }
    [MaxLength(500)] public string Message { get; set; } = "";
    public int? QueriedByEmployeeId { get; set; }
    [MaxLength(200)] public string QueriedByName { get; set; } = "";
    [MaxLength(200)] public string QueriedByUserName { get; set; } = "";
    [MaxLength(50)] public string QueriedByPersonnelNumber { get; set; } = "";

    public WarrantyRegistration? Registration { get; set; }
    public WarrantyCustomer? Customer { get; set; }
}

public class WarrantyDataCleanupVm
{
    public int ShipmentCount { get; set; }
    public int RegistrationCount { get; set; }
    public int ScanAttemptCount { get; set; }
    public int InquiryLogCount { get; set; }
}

public static class WarrantyShipmentStatuses
{
    public const string Draft = "Draft";
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";

    public static string ToPersian(string status) => status switch
    {
        Draft => "در حال ثبت",
        Confirmed => "تأیید نهایی‌شده",
        Cancelled => "لغوشده",
        _ => status
    };
}

public static class WarrantyDateCodeTypes
{
    public const string Year = "Year";
    public const string Month = "Month";
    public const string Day = "Day";
    public const string DayCharacter = "DayCharacter";
    public const string DayKey = "DayKey";

    public static string ToPersian(string type) => type switch
    {
        Year => "سال",
        Month => "ماه",
        Day => "روز",
        DayCharacter => "جدول تبدیل کاراکتر روز",
        DayKey => "جدول مکمل روز",
        _ => type
    };
}
