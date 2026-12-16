using ClosedXML.Excel;
using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace HRPortal.Controllers;

[Authorize]
public class ProductWarrantyController(
    HRPortalDbContext db,
    AuditService audit,
    IDataProtectionProvider protection) : Controller
{
    private IDataProtector QrProtector => protection.CreateProtector("HRPortal.ProductWarranty.QR.v1");
    private static DateTime NowIran() => MonthlyPerformanceService.NowIran();

    private sealed record WarrantyActor(int? EmployeeId, string Name, string UserName, string PersonnelNumber);
    private sealed record QrDecodeResult(WarrantyProduct? Product, DateTime? PackageDate, string ResultCode, string ErrorMessage)
    {
        public bool Success => Product is not null && PackageDate.HasValue;
    }

    private async Task<WarrantyActor> GetActorAsync()
    {
        int? employeeId = int.TryParse(User.FindFirst("EmployeeId")?.Value, out var parsedId) ? parsedId : null;
        var employee = employeeId.HasValue
            ? await db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == employeeId.Value)
            : null;
        var name = User.FindFirst("AdminDisplayName")?.Value;
        if (string.IsNullOrWhiteSpace(name) && employee is not null)
            name = employee.FirstName + " " + employee.LastName;
        if (string.IsNullOrWhiteSpace(name))
            name = User.Identity?.Name ?? "کاربر سامانه";
        var userName = User.FindFirst("AdminUsername")?.Value ?? User.Identity?.Name ?? "";
        return new WarrantyActor(employeeId, name.Trim(), userName.Trim(), employee?.PersonnelNumber ?? "");
    }

    private static string HashQr(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeDigits(value.Trim()))));

    private static string NormalizeDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(chars[i]);
            if (digit >= 0) chars[i] = (char)('0' + digit);
        }
        return new string(chars);
    }

    private static string NormalizeHeader(string value) =>
        (value ?? "").Trim().Replace("ي", "ی", StringComparison.Ordinal)
            .Replace("ك", "ک", StringComparison.Ordinal)
            .Replace("‌", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);

    private static string Cell(IXLWorksheet ws, int row, int column) =>
        column > 0 ? ws.Cell(row, column).GetFormattedString().Trim() : "";

    private static int Header(IXLWorksheet ws, params string[] aliases)
    {
        var last = ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 1; c <= last; c++)
        {
            var key = NormalizeHeader(ws.Cell(1, c).GetString());
            if (!string.IsNullOrWhiteSpace(key) && !headers.ContainsKey(key))
                headers[key] = c;
        }
        foreach (var alias in aliases)
            if (headers.TryGetValue(NormalizeHeader(alias), out var column))
                return column;
        return 0;
    }

    private static void AddProductSourceValue(List<string> parts, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parts.Add(label + ": " + value.Trim());
    }

    private static byte[] BuildTemplate(string sheetName, params string[] headers)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(sheetName);
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;
        ws.Row(1).Style.Fill.BackgroundColor = XLColor.LightBlue;
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private async Task<QrDecodeResult> DecodeQrAsync(string qr)
    {
        // A production QR contains a six-character product/date prefix followed by
        // additional trace/serial characters. Keep the whole QR for uniqueness, but
        // decode only the first six meaningful characters for product and package date.
        var normalized = NormalizeDigits(qr ?? "");
        var normalizedQr = new string(normalized.Where(c =>
            !char.IsWhiteSpace(c) &&
            !char.IsControl(c) &&
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format).ToArray());

        if (normalizedQr.Length < 6 ||
            !normalizedQr[..2].All(char.IsAsciiDigit) ||
            !char.IsAsciiLetterOrDigit(normalizedQr[2]) ||
            !char.IsAsciiLetter(normalizedQr[3]) ||
            !char.IsAsciiDigit(normalizedQr[4]) ||
            !char.IsAsciiDigit(normalizedQr[5]))
        {
            return new QrDecodeResult(null, null, "InvalidStructure",
                "ساختار QR معتبر نیست؛ شش نویسه ابتدایی باید شامل کد دو رقمی محصول، کد سال، حرف ماه و روز دو رقمی باشد.");
        }

        var prefix = normalizedQr[..6];
        var productCode = prefix[..2];
        var yearCode = prefix.Substring(2, 1).ToUpperInvariant();
        var monthCode = prefix.Substring(3, 1).ToUpperInvariant();
        var dayText = prefix.Substring(4, 2);

        var product = await db.ProductWarrantyProducts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IsActive && x.Code.Trim() == productCode);
        if (product is null)
        {
            return new QrDecodeResult(null, null, "ProductNotFound",
                $"کد محصول «{productCode}» در فهرست محصولات فعال پیدا نشد؛ وضعیت فعال‌بودن محصول را بررسی کنید.");
        }

        // Match normalized values in memory so lower/upper-case and accidental
        // padding in existing imported rows do not make a valid QR fail.
        var mappings = await db.ProductWarrantyDateCodeMappings.AsNoTracking()
            .Where(x => x.IsActive &&
                (x.CodeType == WarrantyDateCodeTypes.Year || x.CodeType == WarrantyDateCodeTypes.Month))
            .ToListAsync();

        static string NormalizeMapCode(string? value) =>
            NormalizeDigits(value ?? "").Trim().ToUpperInvariant();

        var yearMap = mappings.FirstOrDefault(x =>
            string.Equals(x.CodeType?.Trim(), WarrantyDateCodeTypes.Year, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(NormalizeMapCode(x.EncodedCode), yearCode, StringComparison.OrdinalIgnoreCase));
        if (yearMap is null)
        {
            return new QrDecodeResult(null, null, "YearMappingMissing",
                $"برای کد سال «{yearCode}» نگاشت فعال در گروه سال جدول رمزگشایی وجود ندارد.");
        }

        var monthMap = mappings.FirstOrDefault(x =>
            string.Equals(x.CodeType?.Trim(), WarrantyDateCodeTypes.Month, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(NormalizeMapCode(x.EncodedCode), monthCode, StringComparison.OrdinalIgnoreCase));
        if (monthMap is null)
        {
            return new QrDecodeResult(null, null, "MonthMappingMissing",
                $"برای کد ماه «{monthCode}» نگاشت فعال در گروه ماه جدول رمزگشایی وجود ندارد.");
        }

        var year = yearMap.DecodedValue;
        var month = monthMap.DecodedValue;
        if (!int.TryParse(dayText, NumberStyles.None, CultureInfo.InvariantCulture, out var day) ||
            year is < 1 or > 9378 || month is < 1 or > 12 || day is < 1 or > 31)
        {
            return new QrDecodeResult(null, null, "InvalidPackageDate",
                $"تاریخ رمزگشایی‌شده معتبر نیست (سال {year}، ماه {month}، روز {dayText}).");
        }

        try
        {
            var packageDate = new PersianCalendar().ToDateTime(year, month, day, 0, 0, 0, 0);
            return new QrDecodeResult(product, packageDate.Date, "Accepted", "");
        }
        catch (ArgumentOutOfRangeException)
        {
            return new QrDecodeResult(null, null, "InvalidPackageDate",
                $"تاریخ بسته‌بندی حاصل از QR معتبر نیست: {year:0000}/{month:00}/{day:00}.");
        }
    }

    private WarrantyScanAttempt NewScanAttempt(
        int shipmentId, string qrHash, string qrProtected, string resultCode,
        string message, string productCode, WarrantyActor actor, WarrantyRegistration? registration = null)
    {
        return new WarrantyScanAttempt
        {
            ShipmentId = shipmentId,
            Registration = registration,
            QrHash = qrHash,
            QrProtected = qrProtected,
            ResultCode = resultCode,
            Message = message,
            ProductCode = productCode,
            ScannedAtUtc = DateTime.UtcNow,
            ScannedByEmployeeId = actor.EmployeeId,
            ScannedByName = actor.Name,
            ScannedByUserName = actor.UserName,
            ScannedByPersonnelNumber = actor.PersonnelNumber
        };
    }

    private async Task<WarrantyScanVm?> BuildScanVmAsync(int shipmentId)
    {
        var shipment = await db.ProductWarrantyShipments.AsNoTracking()
            .Include(x => x.Customer)
            .FirstOrDefaultAsync(x => x.Id == shipmentId);
        if (shipment is null) return null;
        var registrations = await db.ProductWarrantyRegistrations.AsNoTracking()
            .Where(x => x.ShipmentId == shipmentId)
            .OrderBy(x => x.ScannedAtUtc)
            .Select(x => new WarrantyScanRowVm
            {
                Id = x.Id, ProductCode = x.ProductCodeSnapshot, ProductTitle = x.ProductTitleSnapshot,
                PackageDate = PersianDateService.Format(x.PackageDate),
                WarrantyStartDate = PersianDateService.Format(x.WarrantyStartDate),
                ScannedAt = PersianDateService.FormatDateTime(PersianDateService.ToTehran(x.ScannedAtUtc))
            }).ToListAsync();
        return new WarrantyScanVm
        {
            Shipment = shipment, CustomerName = shipment.Customer.Name,
            RegisteredCount = registrations.Count, Registrations = registrations
        };
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Reports")]
    public async Task<IActionResult> Dashboard()
    {
        var today = NowIran().Date;
        var calendar = new PersianCalendar();
        var currentMonthStart = calendar.ToDateTime(calendar.GetYear(today), calendar.GetMonth(today), 1, 0, 0, 0, 0);
        var trendStart = calendar.AddMonths(currentMonthStart, -11);

        var confirmed = db.ProductWarrantyRegistrations.AsNoTracking()
            .Where(x => x.Shipment.Status == WarrantyShipmentStatuses.Confirmed);

        var startDates = await confirmed.Where(x => x.WarrantyStartDate >= trendStart)
            .Select(x => x.WarrantyStartDate).ToListAsync();
        var trendGroups = startDates.GroupBy(x => (calendar.GetYear(x), calendar.GetMonth(x)))
            .ToDictionary(g => g.Key, g => g.Count());
        var monthly = new List<WarrantyMonthlyTrendVm>();
        for (var i = 0; i < 12; i++)
        {
            var date = calendar.AddMonths(trendStart, i);
            var year = calendar.GetYear(date);
            var month = calendar.GetMonth(date);
            monthly.Add(new WarrantyMonthlyTrendVm
            {
                MonthTitle = year.ToString("0000", CultureInfo.InvariantCulture) + "/" + month.ToString("00", CultureInfo.InvariantCulture),
                Count = trendGroups.GetValueOrDefault((year, month))
            });
        }

        var durationCandidates = await confirmed
            .Where(x => x.Product.WarrantyDurationDays.HasValue)
            .Select(x => new { x.WarrantyStartDate, Duration = x.Product.WarrantyDurationDays })
            .ToListAsync();
        var activeCount = durationCandidates.Count(x =>
            Math.Max(0, (today - x.WarrantyStartDate.Date).Days) <= x.Duration!.Value);
        var expiredCount = durationCandidates.Count(x =>
            Math.Max(0, (today - x.WarrantyStartDate.Date).Days) > x.Duration!.Value);
        var undefinedDurationCount = await confirmed.CountAsync(x => !x.Product.WarrantyDurationDays.HasValue);

        var productCounts = await confirmed
            .GroupBy(x => new { x.ProductCodeSnapshot, x.ProductTitleSnapshot })
            .Select(g => new { g.Key.ProductCodeSnapshot, g.Key.ProductTitleSnapshot, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.ProductCodeSnapshot).Take(6).ToListAsync();
        var customerCounts = await confirmed
            .GroupBy(x => x.Shipment.Customer.Name)
            .Select(g => new { Title = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Title).Take(6).ToListAsync();
        var productMax = Math.Max(1, productCounts.Select(x => x.Count).DefaultIfEmpty(1).Max());
        var customerMax = Math.Max(1, customerCounts.Select(x => x.Count).DefaultIfEmpty(1).Max());

        var recent = await confirmed
            .Include(x => x.Product)
            .Include(x => x.Shipment).ThenInclude(x => x.Customer)
            .OrderByDescending(x => x.ScannedAtUtc).Take(12).ToListAsync();
        var shipments = await db.ProductWarrantyShipments.AsNoTracking()
            .Include(x => x.Customer).Include(x => x.Registrations)
            .OrderByDescending(x => x.CreatedAtUtc).Take(8).ToListAsync();

        var vm = new WarrantyDashboardVm
        {
            CustomerCount = await db.ProductWarrantyCustomers.CountAsync(x => x.IsActive),
            ProductCount = await db.ProductWarrantyProducts.CountAsync(x => x.IsActive),
            RegistrationCount = await confirmed.CountAsync(),
            ThisMonthCount = await confirmed.CountAsync(x =>
                x.WarrantyStartDate >= currentMonthStart && x.WarrantyStartDate <= today),
            InquiryCount = await db.ProductWarrantyInquiryLogs.CountAsync(),
            ThisMonthInquiryCount = await db.ProductWarrantyInquiryLogs.CountAsync(x =>
                x.QueryDate >= currentMonthStart && x.QueryDate <= today),
            ActiveWarrantyCount = activeCount,
            ExpiredWarrantyCount = expiredCount,
            WarrantyDurationUndefinedCount = undefinedDurationCount,
            MonthlyTrend = monthly,
            TopProducts = productCounts.Select(x => new WarrantyBreakdownVm
            {
                Title = x.ProductTitleSnapshot,
                Subtitle = "کد محصول " + x.ProductCodeSnapshot,
                Count = x.Count,
                Percent = (int)Math.Round(x.Count * 100.0 / productMax)
            }).ToList(),
            TopCustomers = customerCounts.Select(x => new WarrantyBreakdownVm
            {
                Title = x.Title,
                Subtitle = "تعداد محصولات دارای شروع گارانتی",
                Count = x.Count,
                Percent = (int)Math.Round(x.Count * 100.0 / customerMax)
            }).ToList(),
            RecentRegistrations = recent.Select(x => new WarrantyRecentRegistrationVm
            {
                Id = x.Id, ProductTitle = x.ProductTitleSnapshot, ProductCode = x.ProductCodeSnapshot,
                CustomerName = x.Shipment.Customer.Name, ShipmentNumber = x.Shipment.ShipmentNumber,
                WarrantyStartDate = PersianDateService.Format(x.WarrantyStartDate),
                PackageDate = PersianDateService.Format(x.PackageDate)
            }).ToList(),
            RecentShipments = shipments.Select(x => new WarrantyRecentShipmentVm
            {
                Id = x.Id, ShipmentNumber = x.ShipmentNumber, CustomerName = x.Customer.Name,
                DeclaredQuantity = x.DeclaredQuantity, RegisteredQuantity = x.Registrations.Count,
                ShipmentDate = PersianDateService.Format(x.ShipmentDate),
                Status = WarrantyShipmentStatuses.ToPersian(x.Status)
            }).ToList()
        };
        return View(vm);
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public async Task<IActionResult> Customers()
    {
        ViewBag.ImportMessage = TempData["ImportMessage"];
        var rows = await db.ProductWarrantyCustomers.AsNoTracking()
            .OrderBy(x => x.Name).ToListAsync();
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public async Task<IActionResult> CustomerForm(int? id)
    {
        var customer = id.HasValue
            ? await db.ProductWarrantyCustomers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id.Value)
            : new WarrantyCustomer();
        if (customer is null) return NotFound();
        return View(new WarrantyCustomerFormVm { Customer = customer });
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCustomer(WarrantyCustomerFormVm model)
    {
        var input = model.Customer;
        input.Name = (input.Name ?? "").Trim();
        input.CustomerCode = (input.CustomerCode ?? "").Trim();
        input.ContactPerson = (input.ContactPerson ?? "").Trim();
        input.Phone = (input.Phone ?? "").Trim();
        input.Email = (input.Email ?? "").Trim();
        input.Address = (input.Address ?? "").Trim();
        input.Notes = (input.Notes ?? "").Trim();

        // These are the only two required customer fields. Ignore validation
        // entries generated for optional fields by model metadata/browser input.
        foreach (var optionalField in new[]
        {
            "Customer.ContactPerson", "Customer.Phone", "Customer.Email",
            "Customer.Address", "Customer.Notes"
        })
            ModelState.Remove(optionalField);

        if (input.CustomerCode.Length == 0)
            ModelState.AddModelError("Customer.CustomerCode", "کد مشتری الزامی است.");
        if (input.Name.Length == 0)
            ModelState.AddModelError("Customer.Name", "عنوان / نام مشتری الزامی است.");

        if (input.CustomerCode.Length > 0 &&
            await db.ProductWarrantyCustomers.AnyAsync(x => x.Id != input.Id && x.CustomerCode == input.CustomerCode))
            ModelState.AddModelError("Customer.CustomerCode", "این کد مشتری قبلاً ثبت شده است.");

        if (!ModelState.IsValid)
            return View("CustomerForm", new WarrantyCustomerFormVm { Customer = input });

        WarrantyCustomer entity;
        if (input.Id == 0)
        {
            entity = input;
            entity.CreatedAtUtc = DateTime.UtcNow;
            entity.UpdatedAtUtc = DateTime.UtcNow;
            db.ProductWarrantyCustomers.Add(entity);
        }
        else
        {
            entity = await db.ProductWarrantyCustomers.FirstOrDefaultAsync(x => x.Id == input.Id)
                ?? throw new InvalidOperationException("مشتری موردنظر یافت نشد.");
            entity.CustomerCode = input.CustomerCode; entity.Name = input.Name;
            entity.ContactPerson = input.ContactPerson?.Trim() ?? "";
            entity.Phone = input.Phone?.Trim() ?? ""; entity.Email = input.Email?.Trim() ?? "";
            entity.Address = input.Address?.Trim() ?? ""; entity.Notes = input.Notes?.Trim() ?? "";
            entity.IsActive = input.IsActive; entity.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(input.Id == 0 ? "ایجاد مشتری گارانتی" : "ویرایش مشتری گارانتی", "ProductWarrantyCustomer", entity.Id.ToString(), entity.Name);
        TempData["Success"] = "اطلاعات مشتری ذخیره شد.";
        return RedirectToAction(nameof(Customers));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateCustomer(int id)
    {
        var item = await db.ProductWarrantyCustomers.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false; item.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی مشتری گارانتی", "ProductWarrantyCustomer", id.ToString(), item.Name);
        return RedirectToAction(nameof(Customers));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        var item = await db.ProductWarrantyCustomers.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        var inUse = await db.ProductWarrantyShipments.AnyAsync(x => x.CustomerId == id) ||
                    await db.ProductWarrantyInquiryLogs.AnyAsync(x => x.CustomerId == id);
        if (inUse)
        {
            item.IsActive = false;
            item.UpdatedAtUtc = DateTime.UtcNow;
            TempData["Success"] = "این مشتری سابقه محموله یا استعلام دارد؛ برای حفظ سوابق، به‌جای حذف غیرفعال شد.";
        }
        else
        {
            db.ProductWarrantyCustomers.Remove(item);
            TempData["Success"] = "مشتری حذف شد.";
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync("حذف یا غیرفعال‌سازی مشتری گارانتی", "ProductWarrantyCustomer", id.ToString(), item.Name);
        return RedirectToAction(nameof(Customers));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> ImportCustomers(IFormFile? file)
    {
        if (file is null || file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ImportMessage"] = "فایل معتبر Excel با پسوند xlsx انتخاب کنید.";
            return RedirectToAction(nameof(Customers));
        }

        var errors = new List<string>();
        var imported = 0;
        using var stream = file.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var ws = workbook.Worksheet(1);
        var nameCol = Header(ws, "نام مشتری", "نام", "مشتری");
        var codeCol = Header(ws, "کد مشتری", "کد");
        var contactCol = Header(ws, "نام رابط", "رابط", "مسئول تماس");
        var phoneCol = Header(ws, "تلفن", "شماره تماس", "موبایل");
        var emailCol = Header(ws, "ایمیل");
        var addressCol = Header(ws, "نشانی", "آدرس");
        var notesCol = Header(ws, "توضیحات", "یادداشت");
        if (nameCol == 0 || codeCol == 0)
        {
            TempData["ImportMessage"] = "ستون‌های «کد مشتری» و «نام مشتری» در ردیف اول فایل الزامی هستند.";
            return RedirectToAction(nameof(Customers));
        }

        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (var row = 2; row <= lastRow; row++)
        {
            var name = Cell(ws, row, nameCol);
            var code = Cell(ws, row, codeCol);
            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(code)) continue;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
            {
                errors.Add("ردیف " + row + ": کد و نام مشتری هر دو الزامی هستند.");
                continue;
            }
            var item = await db.ProductWarrantyCustomers
                .FirstOrDefaultAsync(x => x.CustomerCode == code);
            if (item is null)
            {
                item = new WarrantyCustomer { Name = name, CustomerCode = code, CreatedAtUtc = DateTime.UtcNow };
                db.ProductWarrantyCustomers.Add(item);
            }
            else item.Name = name;
            item.CustomerCode = code;
            item.ContactPerson = Cell(ws, row, contactCol);
            item.Phone = Cell(ws, row, phoneCol);
            item.Email = Cell(ws, row, emailCol);
            item.Address = Cell(ws, row, addressCol);
            item.Notes = Cell(ws, row, notesCol);
            item.IsActive = true; item.UpdatedAtUtc = DateTime.UtcNow;
            try { await db.SaveChangesAsync(); imported++; }
            catch (DbUpdateException)
            {
                errors.Add("ردیف " + row + ": کد مشتری تکراری یا نامعتبر است.");
                db.ChangeTracker.Clear();
            }
        }
        TempData["ImportMessage"] = imported + " مشتری وارد یا به‌روزرسانی شد." +
            (errors.Count == 0 ? "" : " خطاها: " + string.Join(" | ", errors.Take(8)));
        await audit.WriteAsync("ورود گروهی مشتریان گارانتی از Excel", "ProductWarrantyCustomer", null, imported + " ردیف");
        return RedirectToAction(nameof(Customers));
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public IActionResult CustomerTemplate() => File(
        BuildTemplate("مشتریان", "کد مشتری", "نام مشتری", "نام رابط", "تلفن", "ایمیل", "آدرس", "توضیحات"),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "قالب-ورود-مشتریان-گارانتی.xlsx");

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public async Task<IActionResult> Products()
    {
        ViewBag.ImportMessage = TempData["ImportMessage"];
        var rows = await db.ProductWarrantyProducts.AsNoTracking().OrderBy(x => x.Code).ToListAsync();
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public async Task<IActionResult> ProductForm(int? id)
    {
        var product = id.HasValue
            ? await db.ProductWarrantyProducts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id.Value)
            : new WarrantyProduct();
        if (product is null) return NotFound();
        return View(new WarrantyProductFormVm { Product = product });
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProduct(WarrantyProductFormVm model)
    {
        var input = model.Product;
        input.Code = NormalizeDigits((input.Code ?? "").Trim());
        input.Title = (input.Title ?? "").Trim();
        if (input.Code.Length != 2 || !input.Code.All(char.IsAsciiDigit))
            ModelState.AddModelError("Product.Code", "کد محصول باید دقیقاً دو رقم باشد.");
        if (input.Title.Length == 0) ModelState.AddModelError("Product.Title", "عنوان محصول الزامی است.");
        if (input.WarrantyDurationDays is <= 0)
            ModelState.AddModelError("Product.WarrantyDurationDays", "مدت گارانتی باید عدد مثبت باشد یا خالی بماند.");
        if (await db.ProductWarrantyProducts.AnyAsync(x => x.Id != input.Id && x.Code == input.Code))
            ModelState.AddModelError("Product.Code", "این کد محصول قبلاً ثبت شده است.");
        if (!ModelState.IsValid)
            return View("ProductForm", new WarrantyProductFormVm { Product = input });

        WarrantyProduct entity;
        if (input.Id == 0)
        {
            entity = input;
            entity.CreatedAtUtc = DateTime.UtcNow; entity.UpdatedAtUtc = DateTime.UtcNow;
            db.ProductWarrantyProducts.Add(entity);
        }
        else
        {
            entity = await db.ProductWarrantyProducts.FirstOrDefaultAsync(x => x.Id == input.Id)
                ?? throw new InvalidOperationException("محصول موردنظر یافت نشد.");
            entity.Code = input.Code; entity.Title = input.Title;
            entity.WarrantyDurationDays = input.WarrantyDurationDays;
            entity.Description = input.Description?.Trim() ?? "";
            entity.IsActive = input.IsActive; entity.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(input.Id == 0 ? "ایجاد محصول گارانتی" : "ویرایش محصول گارانتی", "ProductWarrantyProduct", entity.Id.ToString(), entity.Code + " - " + entity.Title);
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateProduct(int id)
    {
        var item = await db.ProductWarrantyProducts.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false; item.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی محصول گارانتی", "ProductWarrantyProduct", id.ToString(), item.Code + " - " + item.Title);
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var item = await db.ProductWarrantyProducts.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        var inUse = await db.ProductWarrantyRegistrations.AnyAsync(x => x.ProductId == id);
        if (inUse)
        {
            item.IsActive = false;
            item.UpdatedAtUtc = DateTime.UtcNow;
            TempData["ImportMessage"] = "این محصول سابقه شروع گارانتی دارد؛ برای حفظ سوابق، به‌جای حذف غیرفعال شد.";
        }
        else
        {
            db.ProductWarrantyProducts.Remove(item);
            TempData["ImportMessage"] = "محصول حذف شد.";
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync("حذف یا غیرفعال‌سازی محصول گارانتی", "ProductWarrantyProduct", id.ToString(), item.Code + " - " + item.Title);
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> ImportProducts(IFormFile? file)
    {
        if (file is null || file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ImportMessage"] = "فایل معتبر Excel با پسوند xlsx انتخاب کنید.";
            return RedirectToAction(nameof(Products));
        }

        using var stream = file.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var ws = workbook.Worksheet(1);
        // Supports both the module's Persian import template and the supplied
        // product master workbook (CodeTrace / NameObject).
        var codeCol = Header(ws, "کد محصول", "کد", "CodeTrace");
        var titleCol = Header(ws, "عنوان محصول", "نام محصول", "عنوان", "NameObject");
        var durationCol = Header(ws, "مدت گارانتی روز", "مدت گارانتی", "روز گارانتی");
        var descCol = Header(ws, "توضیحات", "شرح");
        var noFaniCol = Header(ws, "NoFani");
        var noFaniSamtCol = Header(ws, "NoFani_Samt");
        var duplicateLabelCol = Header(ws, "DuplicateLabel");
        var qtyPackingCol = Header(ws, "Qty_Packing");
        var qtyPalletCol = Header(ws, "Qty_Pallet");
        if (codeCol == 0 || titleCol == 0)
        {
            TempData["ImportMessage"] = "ستون‌های «کد محصول» و «عنوان محصول» در فایل الزامی هستند.";
            return RedirectToAction(nameof(Products));
        }

        var imported = 0; var errors = new List<string>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (var row = 2; row <= lastRow; row++)
        {
            var code = NormalizeDigits(Cell(ws, row, codeCol));
            if (code.Length == 1 && char.IsAsciiDigit(code[0])) code = "0" + code;
            var title = Cell(ws, row, titleCol);
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(title)) continue;
            if (code.Length != 2 || !code.All(char.IsAsciiDigit) || title.Length == 0)
            {
                errors.Add("ردیف " + row + ": کد دو رقمی و عنوان محصول معتبر نیست.");
                continue;
            }
            int? duration = null;
            if (durationCol > 0)
            {
                var durationText = NormalizeDigits(Cell(ws, row, durationCol));
                if (!string.IsNullOrWhiteSpace(durationText))
                {
                    if (!int.TryParse(durationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) || days <= 0)
                    {
                        errors.Add("ردیف " + row + ": مدت گارانتی باید عدد صحیح مثبت باشد.");
                        continue;
                    }
                    duration = days;
                }
            }

            var item = await db.ProductWarrantyProducts.FirstOrDefaultAsync(x => x.Code == code);
            if (item is null)
            {
                item = new WarrantyProduct { Code = code, Title = title, CreatedAtUtc = DateTime.UtcNow };
                db.ProductWarrantyProducts.Add(item);
            }
            item.Title = title;
            if (durationCol > 0) item.WarrantyDurationDays = duration;

            var descriptionParts = new List<string>();
            var suppliedDescription = Cell(ws, row, descCol);
            if (!string.IsNullOrWhiteSpace(suppliedDescription)) descriptionParts.Add(suppliedDescription);
            AddProductSourceValue(descriptionParts, "شماره فنی", Cell(ws, row, noFaniCol));
            AddProductSourceValue(descriptionParts, "شماره فنی سامت", Cell(ws, row, noFaniSamtCol));
            AddProductSourceValue(descriptionParts, "برچسب تکراری", Cell(ws, row, duplicateLabelCol));
            AddProductSourceValue(descriptionParts, "تعداد بسته‌بندی", Cell(ws, row, qtyPackingCol));
            AddProductSourceValue(descriptionParts, "تعداد پالت", Cell(ws, row, qtyPalletCol));
            if (descCol > 0 || noFaniCol > 0 || noFaniSamtCol > 0 ||
                duplicateLabelCol > 0 || qtyPackingCol > 0 || qtyPalletCol > 0)
                item.Description = string.Join(" | ", descriptionParts);

            item.IsActive = true; item.UpdatedAtUtc = DateTime.UtcNow;
            try { await db.SaveChangesAsync(); imported++; }
            catch (DbUpdateException)
            {
                errors.Add("ردیف " + row + ": خطای ثبت محصول.");
                db.ChangeTracker.Clear();
            }
        }
        TempData["ImportMessage"] = imported + " محصول وارد یا به‌روزرسانی شد." +
            (errors.Count == 0 ? "" : " خطاها: " + string.Join(" | ", errors.Take(8)));
        await audit.WriteAsync("ورود گروهی محصولات گارانتی از Excel", "ProductWarrantyProduct", null, imported + " ردیف");
        return RedirectToAction(nameof(Products));
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public IActionResult ProductTemplate() => File(
        BuildTemplate("محصولات", "کد محصول", "عنوان محصول", "مدت گارانتی روز", "توضیحات"),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "قالب-ورود-محصولات-گارانتی.xlsx");

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public async Task<IActionResult> CodeMaps()
    {
        ViewBag.ImportMessage = TempData["ImportMessage"];
        var vm = new WarrantyCodeMapFormVm
        {
            Mappings = await db.ProductWarrantyDateCodeMappings.AsNoTracking()
                .OrderBy(x => x.CodeType).ThenBy(x => x.EncodedCode).ToListAsync(),
            Mapping = new WarrantyDateCodeMapping()
        };
        return View(vm);
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCodeMap(WarrantyCodeMapFormVm model)
    {
        var input = model.Mapping;
        input.CodeType = (input.CodeType ?? "").Trim();
        input.EncodedCode = NormalizeDigits((input.EncodedCode ?? "").Trim()).ToUpperInvariant();
        input.Title = (input.Title ?? "").Trim();
        var expectedLength = input.CodeType switch
        {
            WarrantyDateCodeTypes.Year or WarrantyDateCodeTypes.Month or WarrantyDateCodeTypes.DayCharacter => 1,
            WarrantyDateCodeTypes.Day or WarrantyDateCodeTypes.DayKey => 2,
            _ => 0
        };
        var validFormat = input.CodeType switch
        {
            WarrantyDateCodeTypes.Year => input.EncodedCode.All(char.IsAsciiLetterOrDigit),
            WarrantyDateCodeTypes.Month => input.EncodedCode.All(char.IsAsciiLetter),
            WarrantyDateCodeTypes.Day => input.EncodedCode.All(char.IsAsciiLetterOrDigit),
            WarrantyDateCodeTypes.DayCharacter => input.EncodedCode.All(char.IsAsciiLetterOrDigit),
            WarrantyDateCodeTypes.DayKey => input.EncodedCode.All(char.IsAsciiDigit),
            _ => false
        };
        if (expectedLength == 0 || input.EncodedCode.Length != expectedLength || !validFormat)
            ModelState.AddModelError("Mapping.EncodedCode", "نوع، طول یا قالب کد واردشده معتبر نیست.");

        if (input.CodeType == WarrantyDateCodeTypes.Year && input.DecodedValue is < 1300 or > 1500)
            ModelState.AddModelError("Mapping.DecodedValue", "سال رمزگشایی‌شده باید سال شمسی معتبر باشد.");
        if (input.CodeType == WarrantyDateCodeTypes.Month && input.DecodedValue is < 1 or > 12)
            ModelState.AddModelError("Mapping.DecodedValue", "ماه باید بین ۱ تا ۱۲ باشد.");
        if (input.CodeType == WarrantyDateCodeTypes.Day && input.DecodedValue is < 1 or > 31)
            ModelState.AddModelError("Mapping.DecodedValue", "روز باید بین ۱ تا ۳۱ باشد.");
        if (input.CodeType == WarrantyDateCodeTypes.DayCharacter && input.DecodedValue is < 1 or > 9)
            ModelState.AddModelError("Mapping.DecodedValue", "مقدار تبدیل کاراکتر باید بین ۱ تا ۹ باشد.");
        if (input.CodeType == WarrantyDateCodeTypes.DayKey &&
            (!int.TryParse(input.EncodedCode, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dayKey) ||
             dayKey is < 1 or > 30 || input.DecodedValue is < 1 or > 9))
            ModelState.AddModelError("Mapping.DecodedValue", "کلید روز باید بین ۰۱ تا ۳۰ و مقدار متناظر بین ۱ تا ۹ باشد.");

        if (await db.ProductWarrantyDateCodeMappings.AnyAsync(x =>
            x.Id != input.Id && x.CodeType == input.CodeType && x.EncodedCode == input.EncodedCode))
            ModelState.AddModelError("Mapping.EncodedCode", "این کد یا کلید قبلاً ثبت شده است.");

        if (!ModelState.IsValid)
        {
            var vm = new WarrantyCodeMapFormVm
            {
                Mapping = input,
                Mappings = await db.ProductWarrantyDateCodeMappings.AsNoTracking()
                    .OrderBy(x => x.CodeType).ThenBy(x => x.EncodedCode).ToListAsync()
            };
            return View("CodeMaps", vm);
        }

        if (input.Id == 0)
        {
            input.CreatedAtUtc = DateTime.UtcNow;
            db.ProductWarrantyDateCodeMappings.Add(input);
        }
        else
        {
            var item = await db.ProductWarrantyDateCodeMappings.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (item is null) return NotFound();
            item.CodeType = input.CodeType; item.EncodedCode = input.EncodedCode;
            item.DecodedValue = input.DecodedValue; item.Title = input.Title; item.IsActive = input.IsActive;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync("ثبت نگاشت کد تاریخ گارانتی", "ProductWarrantyDateCodeMapping", input.Id.ToString(), input.CodeType + ":" + input.EncodedCode);
        return RedirectToAction(nameof(CodeMaps));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateCodeMap(int id)
    {
        var item = await db.ProductWarrantyDateCodeMappings.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی نگاشت کد تاریخ گارانتی", "ProductWarrantyDateCodeMapping", id.ToString(), item.CodeType + ":" + item.EncodedCode);
        return RedirectToAction(nameof(CodeMaps));
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Manage"), ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> ImportCodeMaps(IFormFile? file)
    {
        if (file is null || file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ImportMessage"] = "فایل معتبر Excel با پسوند xlsx انتخاب کنید.";
            return RedirectToAction(nameof(CodeMaps));
        }

        using var stream = file.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var ws = workbook.Worksheet(1);

        // Native source workbook support: Grp / CodeKey / ValueKey.
        var groupCol = Header(ws, "Grp", "گروه");
        var sourceCodeCol = Header(ws, "CodeKey", "کلید کد");
        var sourceValueCol = Header(ws, "ValueKey", "کلید مقدار");
        var imported = 0;
        var errors = new List<string>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        if (groupCol > 0 && sourceCodeCol > 0 && sourceValueCol > 0)
        {
            for (var row = 2; row <= lastRow; row++)
            {
                var groupText = NormalizeDigits(Cell(ws, row, groupCol));
                var codeKey = NormalizeDigits(Cell(ws, row, sourceCodeCol)).Trim().ToUpperInvariant();
                var valueKey = NormalizeDigits(Cell(ws, row, sourceValueCol)).Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(groupText) && string.IsNullOrWhiteSpace(codeKey) &&
                    string.IsNullOrWhiteSpace(valueKey)) continue;

                if (!int.TryParse(groupText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var group))
                {
                    errors.Add("ردیف " + row + ": مقدار Grp معتبر نیست.");
                    continue;
                }

                string type;
                string encodedCode;
                int decodedValue;
                var valid = true;
                switch (group)
                {
                    case 1:
                        type = WarrantyDateCodeTypes.Year;
                        encodedCode = valueKey;
                        decodedValue = int.TryParse(codeKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)
                            ? year : 0;
                        valid = decodedValue is >= 1300 and <= 1500 &&
                            encodedCode.Length == 1 && encodedCode.All(char.IsAsciiLetterOrDigit);
                        break;
                    case 2:
                        type = WarrantyDateCodeTypes.Month;
                        encodedCode = valueKey;
                        decodedValue = int.TryParse(codeKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var month)
                            ? month : 0;
                        valid = decodedValue is >= 1 and <= 12 &&
                            encodedCode.Length == 1 && encodedCode.All(char.IsAsciiLetter);
                        break;
                    case 3:
                        type = WarrantyDateCodeTypes.DayCharacter;
                        encodedCode = codeKey;
                        decodedValue = int.TryParse(valueKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var characterValue)
                            ? characterValue : 0;
                        valid = encodedCode.Length == 1 && encodedCode.All(char.IsAsciiLetterOrDigit) &&
                            decodedValue is >= 1 and <= 9;
                        break;
                    case 4:
                        type = WarrantyDateCodeTypes.DayKey;
                        var parsedDay = int.TryParse(codeKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var day)
                            ? day : 0;
                        encodedCode = parsedDay.ToString("00", CultureInfo.InvariantCulture);
                        decodedValue = int.TryParse(valueKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var keyValue)
                            ? keyValue : 0;
                        valid = parsedDay is >= 1 and <= 30 && decodedValue is >= 1 and <= 9;
                        break;
                    default:
                        errors.Add("ردیف " + row + ": گروه باید یکی از مقادیر ۱ تا ۴ باشد.");
                        continue;
                }

                if (!valid)
                {
                    errors.Add("ردیف " + row + ": ترکیب CodeKey و ValueKey با قواعد گروه " + group + " سازگار نیست.");
                    continue;
                }

                var map = await db.ProductWarrantyDateCodeMappings
                    .FirstOrDefaultAsync(x => x.CodeType == type && x.EncodedCode == encodedCode);
                if (map is null)
                {
                    map = new WarrantyDateCodeMapping
                    {
                        CodeType = type,
                        EncodedCode = encodedCode,
                        CreatedAtUtc = DateTime.UtcNow
                    };
                    db.ProductWarrantyDateCodeMappings.Add(map);
                }
                map.DecodedValue = decodedValue;
                map.Title = $"گروه {group}؛ CodeKey={codeKey}؛ ValueKey={valueKey}";
                map.IsActive = true;
                try { await db.SaveChangesAsync(); imported++; }
                catch (DbUpdateException)
                {
                    errors.Add("ردیف " + row + ": خطای ثبت نگاشت.");
                    db.ChangeTracker.Clear();
                }
            }

            TempData["ImportMessage"] = imported + " ردیف از جدول کدینگ اصلی وارد یا به‌روزرسانی شد." +
                (errors.Count == 0 ? "" : " خطاها: " + string.Join(" | ", errors.Take(8)));
            await audit.WriteAsync("ورود جدول اصلی کدینگ QR گارانتی از Excel",
                "ProductWarrantyDateCodeMapping", null, imported + " ردیف");
            return RedirectToAction(nameof(CodeMaps));
        }

        // Normalized module template support remains available.
        var typeCol = Header(ws, "نوع کد", "نوع");
        var codeCol = Header(ws, "کد رمز", "کد رمزگذاری شده", "کد");
        var valueCol = Header(ws, "مقدار رمزگشایی", "مقدار", "مقدار واقعی");
        var titleCol = Header(ws, "عنوان", "شرح");
        if (typeCol == 0 || codeCol == 0 || valueCol == 0)
        {
            TempData["ImportMessage"] = "ستون‌های Grp، CodeKey و ValueKey یا قالب استاندارد نوع کد، کد رمز و مقدار رمزگشایی الزامی است.";
            return RedirectToAction(nameof(CodeMaps));
        }

        for (var row = 2; row <= lastRow; row++)
        {
            var rawType = Cell(ws, row, typeCol);
            var type = rawType switch
            {
                "سال" or "Year" => WarrantyDateCodeTypes.Year,
                "ماه" or "Month" => WarrantyDateCodeTypes.Month,
                "روز" or "Day" => WarrantyDateCodeTypes.Day,
                "کاراکتر روز" or "DayCharacter" => WarrantyDateCodeTypes.DayCharacter,
                "کلید روز" or "DayKey" => WarrantyDateCodeTypes.DayKey,
                _ => ""
            };
            var code = NormalizeDigits(Cell(ws, row, codeCol)).ToUpperInvariant();
            if (type == WarrantyDateCodeTypes.DayKey && code.Length == 1 && char.IsAsciiDigit(code[0]))
                code = "0" + code;
            if (string.IsNullOrWhiteSpace(rawType) && string.IsNullOrWhiteSpace(code)) continue;
            if (!int.TryParse(NormalizeDigits(Cell(ws, row, valueCol)), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var value))
            {
                errors.Add("ردیف " + row + ": مقدار رمزگشایی عددی نیست.");
                continue;
            }
            var expectedLength = type switch
            {
                WarrantyDateCodeTypes.Year or WarrantyDateCodeTypes.Month or WarrantyDateCodeTypes.DayCharacter => 1,
                WarrantyDateCodeTypes.Day or WarrantyDateCodeTypes.DayKey => 2,
                _ => 0
            };
            var validValue = type switch
            {
                WarrantyDateCodeTypes.Year => value is >= 1300 and <= 1500,
                WarrantyDateCodeTypes.Month => value is >= 1 and <= 12,
                WarrantyDateCodeTypes.Day => value is >= 1 and <= 31,
                WarrantyDateCodeTypes.DayCharacter or WarrantyDateCodeTypes.DayKey => value is >= 1 and <= 9,
                _ => false
            };
            var validCode = type switch
            {
                WarrantyDateCodeTypes.Year or WarrantyDateCodeTypes.DayCharacter => code.All(char.IsAsciiLetterOrDigit),
                WarrantyDateCodeTypes.Month => code.All(char.IsAsciiLetter),
                WarrantyDateCodeTypes.Day => code.All(char.IsAsciiLetterOrDigit),
                WarrantyDateCodeTypes.DayKey => code.All(char.IsAsciiDigit),
                _ => false
            };
            if (expectedLength == 0 || code.Length != expectedLength || !validValue || !validCode)
            {
                errors.Add("ردیف " + row + ": نوع، کد یا مقدار خارج از محدوده است.");
                continue;
            }

            var item = await db.ProductWarrantyDateCodeMappings
                .FirstOrDefaultAsync(x => x.CodeType == type && x.EncodedCode == code);
            if (item is null)
            {
                item = new WarrantyDateCodeMapping { CodeType = type, EncodedCode = code, DecodedValue = value };
                db.ProductWarrantyDateCodeMappings.Add(item);
            }
            item.DecodedValue = value; item.Title = Cell(ws, row, titleCol); item.IsActive = true;
            try { await db.SaveChangesAsync(); imported++; }
            catch (DbUpdateException)
            {
                errors.Add("ردیف " + row + ": خطای ثبت نگاشت.");
                db.ChangeTracker.Clear();
            }
        }
        TempData["ImportMessage"] = imported + " نگاشت کد تاریخ وارد یا به‌روزرسانی شد." +
            (errors.Count == 0 ? "" : " خطاها: " + string.Join(" | ", errors.Take(8)));
        await audit.WriteAsync("ورود نگاشت کدهای تاریخ گارانتی از Excel",
            "ProductWarrantyDateCodeMapping", null, imported + " ردیف");
        return RedirectToAction(nameof(CodeMaps));
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Manage")]
    public IActionResult CodeMapTemplate() => File(
        BuildTemplate("کدهای تاریخ", "نوع کد", "کد رمز", "مقدار رمزگشایی", "عنوان"),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "قالب-کدهای-تاریخ-گارانتی.xlsx");

    [HttpGet, Authorize(Policy = "ProductWarranty.Register")]
    public async Task<IActionResult> Shipments()
    {
        var rows = await db.ProductWarrantyShipments.AsNoTracking()
            .Include(x => x.Customer).Include(x => x.Registrations)
            .OrderByDescending(x => x.CreatedAtUtc).Take(500).ToListAsync();
        return View(new WarrantyShipmentsVm
        {
            Shipments = rows,
            RegisteredCounts = rows.ToDictionary(x => x.Id, x => x.Registrations.Count)
        });
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Register")]
    public async Task<IActionResult> CreateShipment()
    {
        return View(new WarrantyShipmentFormVm
        {
            Shipment = new WarrantyShipment { ShipmentDate = NowIran().Date, DeclaredQuantity = 1 },
            Customers = await db.ProductWarrantyCustomers.AsNoTracking()
                .Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync()
        });
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Register"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveShipment(WarrantyShipmentFormVm model, string? shipmentDateJalali)
    {
        var input = model.Shipment;
        if (!PersianDateService.TryParse(shipmentDateJalali, out var shipmentDate))
            ModelState.AddModelError("Shipment.ShipmentDate", "تاریخ ارسال را به‌صورت شمسی و معتبر وارد کنید.");
        var customerExists = await db.ProductWarrantyCustomers.AnyAsync(x => x.Id == input.CustomerId && x.IsActive);
        if (!customerExists) ModelState.AddModelError("Shipment.CustomerId", "مشتری انتخاب‌شده معتبر یا فعال نیست.");
        if (input.DeclaredQuantity is < 1 or > 100000)
            ModelState.AddModelError("Shipment.DeclaredQuantity", "تعداد محموله باید بین ۱ تا ۱۰۰٬۰۰۰ باشد.");
        // Customer is an EF navigation property and is intentionally not posted by the form.
        // CustomerId is validated against active customers above.
        ModelState.Remove("Shipment.Customer");
        if (!ModelState.IsValid)
        {
            return View("CreateShipment", new WarrantyShipmentFormVm
            {
                Shipment = input,
                Customers = await db.ProductWarrantyCustomers.AsNoTracking()
                    .Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync()
            });
        }

        var actor = await GetActorAsync();
        var shipment = new WarrantyShipment
        {
            ShipmentNumber = "GW-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            CustomerId = input.CustomerId, DeclaredQuantity = input.DeclaredQuantity,
            ShipmentDate = shipmentDate.Date,
            WarehouseVoucherNumber = input.WarehouseVoucherNumber?.Trim() ?? "",
            Description = input.Description?.Trim() ?? "",
            Status = WarrantyShipmentStatuses.Draft,
            CreatedByEmployeeId = actor.EmployeeId, CreatedByName = actor.Name,
            CreatedByUserName = actor.UserName, CreatedByPersonnelNumber = actor.PersonnelNumber,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.ProductWarrantyShipments.Add(shipment);
        await db.SaveChangesAsync();
        await audit.WriteAsync("ایجاد پیش‌نویس محموله گارانتی", "ProductWarrantyShipment", shipment.Id.ToString(), shipment.ShipmentNumber);
        return RedirectToAction(nameof(Scan), new { shipmentId = shipment.Id });
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Register")]
    public async Task<IActionResult> Scan(int shipmentId)
    {
        var shipment = await db.ProductWarrantyShipments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == shipmentId);
        if (shipment is null) return NotFound();
        if (shipment.Status != WarrantyShipmentStatuses.Draft)
            return RedirectToAction(nameof(Details), new { id = shipmentId });
        var vm = await BuildScanVmAsync(shipmentId);
        return View(vm);
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Register"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ScanQr(int shipmentId, string? qrCode)
    {
        var qr = (qrCode ?? "").Trim();
        if (qr.Length == 0 || qr.Length > 2800)
            return Json(new { ok = false, message = "محتوای QR خالی یا بیش از حد مجاز است." });

        var hash = HashQr(qr);
        var protectedQr = QrProtector.Protect(qr);
        var normalizedQr = NormalizeDigits(qr);
        var productCode = normalizedQr.Length >= 2 ? normalizedQr[..2] : "";
        var actor = await GetActorAsync();

        // Serializable isolation protects global QR uniqueness and shipment capacity
        // from two concurrent scanner requests.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var shipment = await db.ProductWarrantyShipments
            .FromSqlInterpolated($"SELECT * FROM dbo.ProductWarrantyShipments WITH (UPDLOCK, HOLDLOCK) WHERE Id = {shipmentId}")
            .AsNoTracking()
            .FirstOrDefaultAsync();
        if (shipment is null)
            return Json(new { ok = false, message = "محموله موردنظر پیدا نشد." });
        if (shipment.Status != WarrantyShipmentStatuses.Draft)
            return Json(new { ok = false, message = "این محموله بسته شده و امکان ثبت QR جدید ندارد." });

        async Task RecordRejectedAsync(string code, string message)
        {
            db.ProductWarrantyScanAttempts.Add(NewScanAttempt(
                shipmentId, hash, protectedQr, code, message, productCode, actor));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            await audit.WriteAsync("تلاش ناموفق اسکن QR گارانتی", "ProductWarrantyScanAttempt",
                shipmentId.ToString(), code + ": " + message);
        }

        var decoded = await DecodeQrAsync(qr);
        if (!decoded.Success)
        {
            var message = decoded.ErrorMessage + " کد ثبت نشد.";
            await RecordRejectedAsync(decoded.ResultCode, message);
            return Json(new { ok = false, message });
        }

        if (await db.ProductWarrantyRegistrations.AnyAsync(x => x.QrHash == hash))
        {
            const string message = "این QR قبلاً برای شروع گارانتی ثبت شده است؛ ثبت تکراری انجام نشد.";
            await RecordRejectedAsync("Duplicate", message);
            return Json(new { ok = false, message });
        }

        var registeredCount = await db.ProductWarrantyRegistrations.CountAsync(x => x.ShipmentId == shipmentId);
        if (registeredCount >= shipment.DeclaredQuantity)
        {
            const string message = "تعداد QRهای ثبت‌شده به سقف تعداد محموله رسیده است.";
            await RecordRejectedAsync("QuantityLimit", message);
            return Json(new { ok = false, message });
        }

        var product = decoded.Product!;
        var registration = new WarrantyRegistration
        {
            ShipmentId = shipmentId, ProductId = product.Id,
            QrHash = hash, QrProtected = protectedQr,
            ProductCodeSnapshot = product.Code, ProductTitleSnapshot = product.Title,
            PackageDate = decoded.PackageDate!.Value,
            WarrantyStartDate = NowIran().Date,
            ScannedAtUtc = DateTime.UtcNow,
            ScannedByEmployeeId = actor.EmployeeId, ScannedByName = actor.Name,
            ScannedByUserName = actor.UserName, ScannedByPersonnelNumber = actor.PersonnelNumber
        };
        db.ProductWarrantyRegistrations.Add(registration);
        db.ProductWarrantyScanAttempts.Add(NewScanAttempt(
            shipmentId, hash, protectedQr, "Accepted", "QR با موفقیت ثبت شد.",
            product.Code, actor, registration));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await audit.WriteAsync("ثبت شروع گارانتی محصول با QR", "ProductWarrantyRegistration",
            registration.Id.ToString(), product.Code + " - " + product.Title + " / " + PersianDateService.Format(registration.WarrantyStartDate));
        return Json(new
        {
            ok = true, message = "QR با موفقیت ثبت شد.",
            count = registeredCount + 1, expected = shipment.DeclaredQuantity,
            item = new
            {
                productCode = product.Code, productTitle = product.Title,
                packageDate = PersianDateService.Format(registration.PackageDate),
                warrantyStartDate = PersianDateService.Format(registration.WarrantyStartDate),
                scannedAt = PersianDateService.FormatDateTime(PersianDateService.ToTehran(registration.ScannedAtUtc))
            }
        });
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Register")]
    public async Task<IActionResult> Preview(int shipmentId)
    {
        var vm = await BuildPreviewAsync(shipmentId);
        if (vm is null) return NotFound();
        return View(vm);
    }

    private async Task<WarrantyShipmentPreviewVm?> BuildPreviewAsync(int shipmentId)
    {
        var shipment = await db.ProductWarrantyShipments.AsNoTracking()
            .Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == shipmentId);
        if (shipment is null) return null;
        var rows = await db.ProductWarrantyRegistrations.AsNoTracking()
            .Where(x => x.ShipmentId == shipmentId).OrderBy(x => x.ScannedAtUtc)
            .Select(x => new WarrantyScanRowVm
            {
                Id = x.Id, ProductCode = x.ProductCodeSnapshot, ProductTitle = x.ProductTitleSnapshot,
                PackageDate = PersianDateService.Format(x.PackageDate),
                WarrantyStartDate = PersianDateService.Format(x.WarrantyStartDate),
                ScannedAt = PersianDateService.FormatDateTime(PersianDateService.ToTehran(x.ScannedAtUtc))
            }).ToListAsync();
        return new WarrantyShipmentPreviewVm { Shipment = shipment, CustomerName = shipment.Customer.Name, Registrations = rows };
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Register"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmShipment(int shipmentId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var shipment = await db.ProductWarrantyShipments
            .FromSqlInterpolated($"SELECT * FROM dbo.ProductWarrantyShipments WITH (UPDLOCK, HOLDLOCK) WHERE Id = {shipmentId}")
            .Include(x => x.Registrations)
            .FirstOrDefaultAsync();
        if (shipment is null) return NotFound();
        if (shipment.Status != WarrantyShipmentStatuses.Draft)
        {
            await transaction.RollbackAsync();
            return RedirectToAction(nameof(Details), new { id = shipmentId });
        }
        if (shipment.Registrations.Count == 0)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "برای تأیید محموله، حداقل یک QR معتبر باید ثبت شده باشد.";
            return RedirectToAction(nameof(Preview), new { shipmentId });
        }
        if (shipment.Registrations.Count > shipment.DeclaredQuantity)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "تعداد QR ثبت‌شده از تعداد اعلامی محموله بیشتر است و تأیید امکان‌پذیر نیست.";
            return RedirectToAction(nameof(Preview), new { shipmentId });
        }

        var actor = await GetActorAsync();
        shipment.Status = WarrantyShipmentStatuses.Confirmed;
        shipment.ConfirmedAtUtc = DateTime.UtcNow;
        shipment.ConfirmedByEmployeeId = actor.EmployeeId;
        shipment.ConfirmedByName = actor.Name;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await audit.WriteAsync("تأیید نهایی محموله شروع گارانتی", "ProductWarrantyShipment",
            shipment.Id.ToString(), shipment.ShipmentNumber + " / " + shipment.Registrations.Count + " QR");
        TempData["Success"] = "محموله نهایی شد و شروع گارانتی QRهای ثبت‌شده قطعی گردید.";
        return RedirectToAction(nameof(Details), new { id = shipment.Id });
    }



    [HttpGet, Authorize(Policy = "ProductWarranty.Register")]
    public async Task<IActionResult> Details(int id)
    {
        var vm = await BuildPreviewAsync(id);
        if (vm is null) return NotFound();
        return View(vm);
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Inquiry")]
    public async Task<IActionResult> Inquiry()
    {
        return View(new WarrantyInquiryVm
        {
            Customers = await db.ProductWarrantyCustomers.AsNoTracking()
                .Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync()
        });
    }

    [HttpPost, Authorize(Policy = "ProductWarranty.Inquiry"), ValidateAntiForgeryToken]
    public async Task<IActionResult> QueryQr(string? qrCode, string? returnReference, int? customerId)
    {
        var qr = (qrCode ?? "").Trim();
        var actor = await GetActorAsync();
        if (qr.Length == 0 || qr.Length > 2800)
        {
            var invalidHash = HashQr(qr);
            var invalidLog = new WarrantyInquiryLog
            {
                RegistrationId = null, CustomerId = null, QrHash = invalidHash,
                QrProtected = QrProtector.Protect(qr), ReturnReference = (returnReference ?? "").Trim(),
                ResultCode = "Invalid", QueryDate = NowIran().Date, QueriedAtUtc = DateTime.UtcNow,
                Message = "کد QR خالی یا بیش از حد مجاز است.",
                QueriedByEmployeeId = actor.EmployeeId, QueriedByName = actor.Name,
                QueriedByUserName = actor.UserName, QueriedByPersonnelNumber = actor.PersonnelNumber
            };
            db.ProductWarrantyInquiryLogs.Add(invalidLog);
            await db.SaveChangesAsync();
            await audit.WriteAsync("استعلام نامعتبر QR گارانتی", "ProductWarrantyInquiryLog",
                invalidLog.Id.ToString(), "Invalid");
            return Json(new { ok = false, message = "کد QR خالی یا بیش از حد مجاز است." });
        }

        var hash = HashQr(qr);
        var protectedQr = QrProtector.Protect(qr);
        var today = NowIran().Date;
        var registration = await db.ProductWarrantyRegistrations.AsNoTracking()
            .Include(x => x.Product).Include(x => x.Shipment).ThenInclude(x => x.Customer)
            .FirstOrDefaultAsync(x => x.QrHash == hash &&
                x.Shipment.Status == WarrantyShipmentStatuses.Confirmed);
        var selectedCustomerId = customerId.HasValue &&
            await db.ProductWarrantyCustomers.AnyAsync(x => x.Id == customerId.Value)
                ? customerId : null;

        int? elapsed = null, remaining = null;
        bool? within = null;
        var resultCode = registration is null ? "NotFound" : "Found";
        var message = registration is null
            ? "برای این QR سابقه شروع گارانتی پیدا نشد."
            : "اطلاعات شروع گارانتی با موفقیت بازیابی شد.";
        if (registration is not null)
        {
            elapsed = Math.Max(0, (today - registration.WarrantyStartDate.Date).Days);
            if (registration.Product.WarrantyDurationDays.HasValue)
            {
                remaining = registration.Product.WarrantyDurationDays.Value - elapsed.Value;
                within = remaining.Value >= 0;
            }
        }

        var log = new WarrantyInquiryLog
        {
            RegistrationId = registration?.Id, CustomerId = selectedCustomerId,
            QrHash = hash, QrProtected = protectedQr,
            ReturnReference = (returnReference ?? "").Trim(),
            ResultCode = resultCode, QueryDate = today, QueriedAtUtc = DateTime.UtcNow,
            ElapsedDays = elapsed, DaysRemaining = remaining, IsWithinWarranty = within,
            Message = message, QueriedByEmployeeId = actor.EmployeeId,
            QueriedByName = actor.Name, QueriedByUserName = actor.UserName,
            QueriedByPersonnelNumber = actor.PersonnelNumber
        };
        db.ProductWarrantyInquiryLogs.Add(log);
        await db.SaveChangesAsync();
        await audit.WriteAsync("استعلام QR گارانتی محصول", "ProductWarrantyInquiryLog",
            log.Id.ToString(), resultCode + (registration is null ? "" : " / " + registration.ProductTitleSnapshot));

        if (registration is null)
            return Json(new { ok = true, found = false, message, queryDate = PersianDateService.Format(today) });

        return Json(new
        {
            ok = true, found = true, message,
            productCode = registration.ProductCodeSnapshot,
            productTitle = registration.ProductTitleSnapshot,
            customerName = registration.Shipment.Customer.Name,
            shipmentNumber = registration.Shipment.ShipmentNumber,
            packageDate = PersianDateService.Format(registration.PackageDate),
            warrantyStartDate = PersianDateService.Format(registration.WarrantyStartDate),
            queryDate = PersianDateService.Format(today),
            elapsedDays = elapsed,
            warrantyDurationDays = registration.Product.WarrantyDurationDays,
            daysRemaining = remaining,
            isWithinWarranty = within
        });
    }

    [HttpGet, Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> DataCleanup()
    {
        var model = new WarrantyDataCleanupVm
        {
            ShipmentCount = await db.ProductWarrantyShipments.CountAsync(),
            RegistrationCount = await db.ProductWarrantyRegistrations.CountAsync(),
            ScanAttemptCount = await db.ProductWarrantyScanAttempts.CountAsync(),
            InquiryLogCount = await db.ProductWarrantyInquiryLogs.CountAsync()
        };
        return View(model);
    }

    [HttpPost, Authorize(Policy = "AdminOnly"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteDataCleanup(bool confirmDelete, string? confirmationText)
    {
        // Require two independent confirmations. This is intentionally admin-only;
        // the normal module permissions do not grant access to destructive cleanup.
        if (!confirmDelete ||
            !string.Equals((confirmationText ?? "").Trim(), "پاکسازی", StringComparison.Ordinal))
        {
            TempData["Error"] = "برای اجرای پاکسازی، تیک تأیید را فعال و عبارت «پاکسازی» را دقیقاً وارد کنید.";
            return RedirectToAction(nameof(DataCleanup));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        // Delete dependants first because the warranty schema intentionally uses
        // restrictive foreign keys to protect production history.
        var deletedInquiryLogs = await db.ProductWarrantyInquiryLogs.ExecuteDeleteAsync();
        var deletedScanAttempts = await db.ProductWarrantyScanAttempts.ExecuteDeleteAsync();
        var deletedRegistrations = await db.ProductWarrantyRegistrations.ExecuteDeleteAsync();
        var deletedShipments = await db.ProductWarrantyShipments.ExecuteDeleteAsync();

        await transaction.CommitAsync();

        var summary = $"محموله‌ها: {deletedShipments}، ثبت‌های شروع گارانتی: {deletedRegistrations}، تلاش‌های اسکن: {deletedScanAttempts}، سوابق استعلام: {deletedInquiryLogs}";
        await audit.WriteAsync(
            "پاکسازی اطلاعات آزمایشی گارانتی",
            "ProductWarrantyDataCleanup",
            null,
            summary);

        TempData["Success"] = "پاکسازی با موفقیت انجام شد. " + summary +
            ". اطلاعات پایه مشتریان، محصولات، جدول رمزگشایی و گزارش ممیزی کاربران حفظ شدند.";
        return RedirectToAction(nameof(DataCleanup));
    }

    [HttpGet, Authorize(Policy = "ProductWarranty.Reports")]
    public async Task<IActionResult> InquiryHistory()
    {
        var rows = await db.ProductWarrantyInquiryLogs.AsNoTracking()
            .Include(x => x.Registration)
            .OrderByDescending(x => x.QueriedAtUtc).Take(500).ToListAsync();
        return View(rows);
    }
}
