namespace HRPortal.Models;

public class WarrantyDashboardVm
{
    public int CustomerCount { get; set; }
    public int ProductCount { get; set; }
    public int RegistrationCount { get; set; }
    public int ThisMonthCount { get; set; }
    public int InquiryCount { get; set; }
    public int ThisMonthInquiryCount { get; set; }
    public int ActiveWarrantyCount { get; set; }
    public int ExpiredWarrantyCount { get; set; }
    public int WarrantyDurationUndefinedCount { get; set; }
    public List<WarrantyMonthlyTrendVm> MonthlyTrend { get; set; } = [];
    public List<WarrantyBreakdownVm> TopProducts { get; set; } = [];
    public List<WarrantyBreakdownVm> TopCustomers { get; set; } = [];
    public List<WarrantyRecentRegistrationVm> RecentRegistrations { get; set; } = [];
    public List<WarrantyRecentShipmentVm> RecentShipments { get; set; } = [];
}
public class WarrantyBreakdownVm
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public int Count { get; set; }
    public int Percent { get; set; }
}
public class WarrantyMonthlyTrendVm
{
    public string MonthTitle { get; set; } = "";
    public int Count { get; set; }
}
public class WarrantyRecentRegistrationVm
{
    public long Id { get; set; }
    public string ProductTitle { get; set; } = "";
    public string ProductCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string ShipmentNumber { get; set; } = "";
    public string WarrantyStartDate { get; set; } = "";
    public string PackageDate { get; set; } = "";
}
public class WarrantyRecentShipmentVm
{
    public int Id { get; set; }
    public string ShipmentNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public int DeclaredQuantity { get; set; }
    public int RegisteredQuantity { get; set; }
    public string ShipmentDate { get; set; } = "";
    public string Status { get; set; } = "";
}

public class WarrantyCustomerFormVm
{
    public WarrantyCustomer Customer { get; set; } = new();
}
public class WarrantyProductFormVm
{
    public WarrantyProduct Product { get; set; } = new();
}
public class WarrantyCodeMapFormVm
{
    public WarrantyDateCodeMapping Mapping { get; set; } = new();
    public List<WarrantyDateCodeMapping> Mappings { get; set; } = [];
}
public class WarrantyShipmentFormVm
{
    public WarrantyShipment Shipment { get; set; } = new();
    public List<WarrantyCustomer> Customers { get; set; } = [];
}
public class WarrantyScanVm
{
    public WarrantyShipment Shipment { get; set; } = null!;
    public string CustomerName { get; set; } = "";
    public int RegisteredCount { get; set; }
    public List<WarrantyScanRowVm> Registrations { get; set; } = [];
}
public class WarrantyScanRowVm
{
    public long Id { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductTitle { get; set; } = "";
    public string PackageDate { get; set; } = "";
    public string WarrantyStartDate { get; set; } = "";
    public string ScannedAt { get; set; } = "";
}
public class WarrantyShipmentPreviewVm
{
    public WarrantyShipment Shipment { get; set; } = null!;
    public string CustomerName { get; set; } = "";
    public List<WarrantyScanRowVm> Registrations { get; set; } = [];
    public int RegisteredCount => Registrations.Count;
    public int Difference => Shipment.DeclaredQuantity - RegisteredCount;
}
public class WarrantyInquiryVm
{
    public string ReturnReference { get; set; } = "";
    public int? CustomerId { get; set; }
    public List<WarrantyCustomer> Customers { get; set; } = [];
    public bool HasResult { get; set; }
    public bool Found { get; set; }
    public string Message { get; set; } = "";
    public string ProductTitle { get; set; } = "";
    public string ProductCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string ShipmentNumber { get; set; } = "";
    public string WarrantyStartDate { get; set; } = "";
    public string PackageDate { get; set; } = "";
    public int ElapsedDays { get; set; }
    public int? WarrantyDurationDays { get; set; }
    public int? DaysRemaining { get; set; }
    public bool? IsWithinWarranty { get; set; }
}
public class WarrantyShipmentsVm
{
    public List<WarrantyShipment> Shipments { get; set; } = [];
    public Dictionary<int, int> RegisteredCounts { get; set; } = [];
}
