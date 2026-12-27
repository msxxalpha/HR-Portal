using ClosedXML.Excel;
using System.Globalization;
using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Controllers;

[Authorize(Policy = "OrganizationalAttitude.Manage")]
public class OrganizationalAttitudeAdminController(HRPortalDbContext db, AuditService audit, OrganizationalAttitudeSamplingService sampling) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Periods()
    {
        var periods = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .OrderByDescending(x => x.PeriodStartDate).ThenByDescending(x => x.Id).ToListAsync();
        var ids = periods.Select(x => x.Id).ToArray();
        var counts = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => ids.Contains(x.PeriodId))
            .GroupBy(x => x.PeriodId)
            .Select(x => new { PeriodId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.PeriodId, x => x.Count);

        var vm = new OrganizationalAttitudePeriodsVm
        {
            Rows = periods.Select(period => new OrganizationalAttitudePeriodRowVm
            {
                Period = period,
                ResponseCount = counts.GetValueOrDefault(period.Id),
                State = State(period, counts.GetValueOrDefault(period.Id), MonthlyPerformanceService.NowIran().Date)
            }).ToList()
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Wizard(int? id)
    {
        var vm = new OrganizationalAttitudePeriodWizardVm();
        if (id.HasValue && id.Value > 0)
        {
            var period = await db.OrganizationalAttitudePeriods.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id.Value && !x.IsDeleted);
            if (period is null) return NotFound();

            var responseCount = await db.OrganizationalAttitudeResponses.CountAsync(x => x.PeriodId == period.Id);
            if (responseCount > 0)
            {
                TempData["Error"] = "پس از ثبت اولین پاسخ، پارامترها و ردیف‌های حجم نمونه برای حفظ یکپارچگی سهمیه‌ها قابل تغییر نیستند.";
                return RedirectToAction(nameof(Periods));
            }

            vm.Id = period.Id;
            vm.Code = period.Code;
            vm.Title = period.Title;
            vm.PeriodStartJalali = PersianDateService.Format(period.PeriodStartDate);
            vm.PeriodEndJalali = PersianDateService.Format(period.PeriodEndDate);
            vm.ResponseStartJalali = PersianDateService.Format(period.ResponseStartDate);
            vm.ResponseEndJalali = PersianDateService.Format(period.ResponseEndDate);
            vm.IsEnabled = period.IsEnabled;
            vm.Description = period.Description;

            var savedRows = await db.OrganizationalAttitudeSampleSizeRows.AsNoTracking()
                .Where(x => x.PeriodId == period.Id)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.OrganizationNodeTitleSnapshot)
                .ToListAsync();
            if (savedRows.Count > 0)
            {
                vm.SampleRows = savedRows.Select(row => new OrganizationalAttitudeSampleSizeInputVm
                {
                    OrganizationNodeId = row.OrganizationNodeId,
                    OrganizationNodeCode = row.OrganizationNodeCodeSnapshot,
                    OrganizationNodeTitle = row.OrganizationNodeTitleSnapshot,
                    SortOrder = row.SortOrder,
                    P = DecimalText(row.P),
                    Q = DecimalText(row.Q),
                    PopulationN = row.PopulationN,
                    D = DecimalText(row.D),
                    Z = DecimalText(row.Z),
                    Numerator = DecimalText(row.Numerator),
                    IsQOverridden = row.IsQOverridden,
                    IsNumeratorOverridden = row.IsNumeratorOverridden,
                    Denominator = row.Denominator,
                    CalculatedSampleSize = row.CalculatedSampleSize,
                    RequiredParticipants = row.RequiredParticipants
                }).ToList();
            }
        }

        if (vm.SampleRows.Count == 0)
        {
            var units = await sampling.GetEligibleUnitsAsync();
            vm.SampleRows = units.Select(unit =>
            {
                const decimal p = 0.5m;
                const decimal q = 0.5m;
                const decimal d = 0.1m;
                const decimal z = 1.96m;
                var numerator = z * z * p * q / (d * d);
                var denominator = unit.Population <= 0 ? 0m : 1m + (1m / unit.Population) * (numerator - 1m);
                var calculated = denominator <= 0 ? 0m : numerator / denominator;
                return new OrganizationalAttitudeSampleSizeInputVm
                {
                    OrganizationNodeId = unit.NodeId,
                    OrganizationNodeCode = unit.Code,
                    OrganizationNodeTitle = unit.Title,
                    SortOrder = unit.SortOrder,
                    P = DecimalText(p),
                    Q = DecimalText(q),
                    PopulationN = unit.Population,
                    D = DecimalText(d),
                    Z = DecimalText(z),
                    Numerator = DecimalText(numerator),
                    Denominator = denominator,
                    CalculatedSampleSize = calculated,
                    RequiredParticipants = (int)Math.Ceiling(calculated)
                };
            }).ToList();
        }

        if (vm.SampleRows.Count == 0)
            vm.ErrorMessage = "در ساختار سازمانی فعال، مدیریت یا ریاست واجد شرایطی یافت نشد. ریاست‌های زیرمجموعه مستقیم مدیرعامل و مدیریت‌های زیرمجموعه مستقیم مدیرعامل یا معاونت در جدول حجم نمونه لحاظ می‌شوند.";

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveWizard([FromForm] OrganizationalAttitudePeriodWizardVm model)
    {
        try
        {
            if (!model.ConfirmFinal)
                throw new InvalidOperationException("برای ذخیره دوره باید مرحله پیش‌نمایش را مشاهده و تأیید نهایی کنید.");
            if (string.IsNullOrWhiteSpace(model.Title) || model.Title.Trim().Length > 200)
                throw new InvalidOperationException("عنوان دوره الزامی است و حداکثر باید ۲۰۰ نویسه باشد.");
            if ((model.Description?.Length ?? 0) > 2000)
                throw new InvalidOperationException("طول توضیحات نباید از ۲۰۰۰ نویسه بیشتر باشد.");
            if (!TryDate(model.PeriodStartJalali, out var periodStart) ||
                !TryDate(model.PeriodEndJalali, out var periodEnd) ||
                !TryDate(model.ResponseStartJalali, out var responseStart) ||
                !TryDate(model.ResponseEndJalali, out var responseEnd))
                throw new InvalidOperationException("همه تاریخ‌ها را با تقویم شمسی و به‌صورت معتبر وارد کنید.");
            if (periodStart > periodEnd)
                throw new InvalidOperationException("تاریخ شروع دوره نمی‌تواند بعد از تاریخ پایان آن باشد.");
            if (responseStart > responseEnd)
                throw new InvalidOperationException("تاریخ شروع ثبت پاسخ نمی‌تواند بعد از تاریخ پایان آن باشد.");
            if (model.SampleRows is null || model.SampleRows.Count == 0)
                throw new InvalidOperationException("جدول حجم نمونه خالی است؛ ساختار سازمانی فعال را بررسی کنید.");

            OrganizationalAttitudePeriod? period = null;
            List<OrganizationalAttitudeSampleSizeRow> previousRows = [];
            List<OrganizationalAttitudeUnitPopulation> activeUnits = [];

            if (model.Id > 0)
            {
                period = await db.OrganizationalAttitudePeriods
                    .FirstOrDefaultAsync(x => x.Id == model.Id && !x.IsDeleted)
                    ?? throw new InvalidOperationException("دوره موردنظر یافت نشد.");
                if (await db.OrganizationalAttitudeResponses.AnyAsync(x => x.PeriodId == period.Id))
                    throw new InvalidOperationException("این دوره دارای پاسخ ثبت‌شده است و پارامترهای حجم نمونه آن قابل تغییر نیست.");

                previousRows = await db.OrganizationalAttitudeSampleSizeRows
                    .Where(x => x.PeriodId == period.Id)
                    .OrderBy(x => x.SortOrder).ThenBy(x => x.OrganizationNodeTitleSnapshot)
                    .ToListAsync();
            }

            var expected = new List<(int NodeId, string Code, string Title, int SortOrder)>();
            if (previousRows.Count > 0)
            {
                expected.AddRange(previousRows.Select(x =>
                    (x.OrganizationNodeId, x.OrganizationNodeCodeSnapshot, x.OrganizationNodeTitleSnapshot, x.SortOrder)));
            }
            else
            {
                activeUnits = await sampling.GetEligibleUnitsAsync();
                expected.AddRange(activeUnits.Select(x => (x.NodeId, x.Code, x.Title, x.SortOrder)));
            }

            if (expected.Count == 0)
                throw new InvalidOperationException("برای محاسبه حجم نمونه، واحد مدیریتی یا ریاستی واجد شرایطی در ساختار فعال وجود ندارد.");

            var posted = model.SampleRows.ToDictionary(x => x.OrganizationNodeId);
            if (posted.Count != expected.Count || expected.Any(x => !posted.ContainsKey(x.NodeId)))
                throw new InvalidOperationException("ساختار ردیف‌های جدول حجم نمونه با ساختار فعال زمان تعریف دوره مطابقت ندارد؛ صفحه را دوباره بارگذاری کنید.");

            var calculatedRows = new List<OrganizationalAttitudeSampleSizeRow>();
            decimal totalCalculated = 0m;
            var totalRequired = 0;

            foreach (var unit in expected)
            {
                var input = posted[unit.NodeId];
                if (!TryDecimal(input.P, out var p) ||
                    !TryDecimal(input.D, out var d) ||
                    !TryDecimal(input.Z, out var z))
                    throw new InvalidOperationException($"مقادیر p، d یا z برای واحد «{unit.Title}» معتبر نیست.");

                var q = input.IsQOverridden
                    ? TryDecimal(input.Q, out var suppliedQ) ? suppliedQ : throw new InvalidOperationException($"مقدار q برای واحد «{unit.Title}» معتبر نیست.")
                    : 1m - p;

                if (p <= 0m || p > 1m || q <= 0m || q > 1m || d <= 0m || z <= 0m)
                    throw new InvalidOperationException($"مقادیر p، q، d و z برای واحد «{unit.Title}» باید مثبت و در دامنه معتبر باشند.");
                if (input.PopulationN < 0 || input.PopulationN > 10000000)
                    throw new InvalidOperationException($"مقدار N برای واحد «{unit.Title}» نامعتبر است.");

                var numerator = input.IsNumeratorOverridden
                    ? TryDecimal(input.Numerator, out var suppliedNumerator) ? suppliedNumerator : throw new InvalidOperationException($"صورت کسر برای واحد «{unit.Title}» معتبر نیست.")
                    : z * z * p * q / (d * d);

                if (numerator <= 0m || numerator > 99999999m)
                    throw new InvalidOperationException($"صورت کسر برای واحد «{unit.Title}» باید بزرگ‌تر از صفر و در دامنه مجاز باشد.");

                var denominator = input.PopulationN <= 0
                    ? 0m
                    : 1m + (1m / input.PopulationN) * (numerator - 1m);
                var calculated = input.PopulationN <= 0 || denominator <= 0m
                    ? 0m
                    : numerator / denominator;
                if (calculated > 1000000m)
                    throw new InvalidOperationException($"حجم نمونه واحد «{unit.Title}» بیش از حد مجاز است.");
                var required = (int)Math.Ceiling(calculated);

                totalCalculated += calculated;
                totalRequired += required;
                if (totalRequired > 1000000)
                    throw new InvalidOperationException("حجم نمونه کل دوره از سقف یک میلیون نفر بیشتر شده است.");
                calculatedRows.Add(new OrganizationalAttitudeSampleSizeRow
                {
                    PeriodId = model.Id,
                    OrganizationNodeId = unit.NodeId,
                    OrganizationNodeCodeSnapshot = unit.Code ?? "",
                    OrganizationNodeTitleSnapshot = unit.Title,
                    SortOrder = unit.SortOrder,
                    P = p,
                    Q = q,
                    IsQOverridden = input.IsQOverridden,
                    PopulationN = input.PopulationN,
                    D = d,
                    Z = z,
                    Numerator = numerator,
                    IsNumeratorOverridden = input.IsNumeratorOverridden,
                    Denominator = denominator,
                    CalculatedSampleSize = calculated,
                    RequiredParticipants = required,
                    CreatedAtUtc = DateTime.UtcNow,
                    UpdatedAtUtc = DateTime.UtcNow
                });
            }

            if (totalRequired < 1)
                throw new InvalidOperationException("حجم نمونه کل صفر محاسبه شده است؛ تعداد نفرات N و پارامترهای جدول را بررسی کنید.");

            if (period is null)
            {
                period = new OrganizationalAttitudePeriod
                {
                    Code = string.IsNullOrWhiteSpace(model.Code)
                        ? "OAS-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture)
                        : model.Code.Trim(),
                    CreatedAtUtc = DateTime.UtcNow
                };
                db.OrganizationalAttitudePeriods.Add(period);
            }
            else if (!string.IsNullOrWhiteSpace(model.Code))
            {
                period.Code = model.Code.Trim();
            }

            period.Title = model.Title.Trim();
            period.PeriodStartDate = periodStart;
            period.PeriodEndDate = periodEnd;
            period.ResponseStartDate = responseStart;
            period.ResponseEndDate = responseEnd;
            period.SampleSizeCalculated = totalCalculated;
            period.SampleSize = totalRequired;
            period.Description = model.Description?.Trim();
            period.IsEnabled = model.IsEnabled;
            period.ClosedReason = model.IsEnabled ? null : "غیرفعال توسط مدیر";
            period.ClosedAtUtc = model.IsEnabled ? null : DateTime.UtcNow;
            period.UpdatedAtUtc = DateTime.UtcNow;

            if (previousRows.Count > 0)
            {
                var oldByNode = previousRows.ToDictionary(x => x.OrganizationNodeId);
                foreach (var row in calculatedRows)
                {
                    if (!oldByNode.TryGetValue(row.OrganizationNodeId, out var saved))
                        throw new InvalidOperationException("یکی از ردیف‌های ذخیره‌شده جدول حجم نمونه یافت نشد.");

                    saved.OrganizationNodeCodeSnapshot = row.OrganizationNodeCodeSnapshot;
                    saved.OrganizationNodeTitleSnapshot = row.OrganizationNodeTitleSnapshot;
                    saved.SortOrder = row.SortOrder;
                    saved.P = row.P;
                    saved.Q = row.Q;
                    saved.IsQOverridden = row.IsQOverridden;
                    saved.PopulationN = row.PopulationN;
                    saved.D = row.D;
                    saved.Z = row.Z;
                    saved.Numerator = row.Numerator;
                    saved.IsNumeratorOverridden = row.IsNumeratorOverridden;
                    saved.Denominator = row.Denominator;
                    saved.CalculatedSampleSize = row.CalculatedSampleSize;
                    saved.RequiredParticipants = row.RequiredParticipants;
                    saved.UpdatedAtUtc = DateTime.UtcNow;
                }
            }
            else
            {
                foreach (var row in calculatedRows)
                {
                    row.Period = period;
                    db.OrganizationalAttitudeSampleSizeRows.Add(row);
                }
            }

            await db.SaveChangesAsync();
            await audit.WriteAsync(
                model.Id == 0 ? "تعریف دوره نگرش‌سنجی" : "ویرایش دوره نگرش‌سنجی",
                nameof(OrganizationalAttitudePeriod),
                period.Id.ToString(),
                $"عنوان: {period.Title} | حجم نمونه محاسباتی: {totalCalculated:0.####} | حد مشارکت: {totalRequired} | تعداد واحدها: {calculatedRows.Count}");

            TempData["Success"] = model.Id == 0
                ? "دوره نگرش‌سنجی پس از تأیید پیش‌نمایش ایجاد شد."
                : "اطلاعات دوره و جزئیات جدول حجم نمونه به‌روزرسانی شد.";
            return RedirectToAction(nameof(Periods));
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException or ArgumentException)
        {
            TempData["Error"] = ex is DbUpdateException
                ? "ذخیره دوره انجام نشد؛ کد دوره باید یکتا باشد و مقادیر جدول حجم نمونه معتبر باشند."
                : ex.Message;
            return RedirectToAction(nameof(Wizard), new { id = model.Id > 0 ? model.Id : (int?)null });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePeriod(int id)
    {
        var period = await db.OrganizationalAttitudePeriods
            .FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();

        var hasResponses = await db.OrganizationalAttitudeResponses.AnyAsync(x => x.PeriodId == id);
        var hasExtensions = await db.OrganizationalAttitudePeriodExtensions.AnyAsync(x => x.PeriodId == id);
        if (hasResponses || hasExtensions)
        {
            period.IsDeleted = true;
            period.IsEnabled = false;
            period.ClosedReason = "بایگانی توسط مدیر";
            period.ClosedAtUtc = DateTime.UtcNow;
        }
        else
        {
            db.OrganizationalAttitudePeriods.Remove(period);
        }
        await db.SaveChangesAsync();
        TempData["Success"] = hasResponses || hasExtensions
            ? "دوره دارای پاسخ یا سوابق تمدید، بدون حذف سوابق به بایگانی منتقل شد."
            : "دوره حذف شد.";
        return RedirectToAction(nameof(Periods));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Extend(int id, string newResponseEndJalali, string reason)
    {
        try
        {
            var period = await db.OrganizationalAttitudePeriods
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted)
                ?? throw new InvalidOperationException("دوره موردنظر یافت نشد.");
            if (!TryDate(newResponseEndJalali, out var newEnd))
                throw new InvalidOperationException("تاریخ جدید پایان ثبت پاسخ معتبر نیست.");
            if (newEnd <= period.ResponseEndDate.Date)
                throw new InvalidOperationException("تاریخ جدید باید بعد از مهلت فعلی باشد.");
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
                throw new InvalidOperationException("علت تمدید را حداکثر در ۵۰۰ نویسه وارد کنید.");

            var count = await db.OrganizationalAttitudeResponses.CountAsync(x => x.PeriodId == id);
            if (count >= period.SampleSize)
                throw new InvalidOperationException("حجم نمونه تکمیل شده است؛ برای فعال‌سازی مجدد، ابتدا حجم نمونه دوره را افزایش دهید.");

            db.OrganizationalAttitudePeriodExtensions.Add(new OrganizationalAttitudePeriodExtension
            {
                PeriodId = id,
                PreviousResponseEndDate = period.ResponseEndDate.Date,
                NewResponseEndDate = newEnd,
                Reason = reason.Trim(),
                ExtendedByEmployeeId = TryGetEmployeeId(out var actorId) ? actorId : null,
                CreatedAtUtc = DateTime.UtcNow
            });
            period.ResponseEndDate = newEnd;
            period.IsEnabled = true;
            period.ClosedReason = null;
            period.ClosedAtUtc = null;
            period.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            TempData["Success"] = "مهلت ثبت پاسخ تمدید و سابقه تمدید ثبت شد.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Periods));
    }

    private static bool TryDecimal(string? raw, out decimal value)
    {
        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return true;
        return decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
    }

    private static string DecimalText(decimal value) =>
        value.ToString("0.##########", CultureInfo.InvariantCulture);

    [HttpGet]
    public async Task<IActionResult> Questions(int? editId)
    {
        var vm = new OrganizationalAttitudeQuestionsVm
        {
            Types = OrganizationalAttitudeQuestionTypes.All.ToList(),
            Questions = await db.OrganizationalAttitudeQuestions.AsNoTracking()
                .OrderBy(x => x.Type).ThenBy(x => x.SortOrder).ThenBy(x => x.Id)
                .ToListAsync(),
            Editing = editId.HasValue
                ? await db.OrganizationalAttitudeQuestions.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == editId.Value)
                : null
        };
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveQuestion(
        int id, string title, string type, bool isActive, int sortOrder, string? description)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 1000)
                throw new InvalidOperationException("عنوان پرسش الزامی و حداکثر ۱۰۰۰ نویسه است.");
            if (!OrganizationalAttitudeQuestionTypes.All.Contains(type))
                throw new InvalidOperationException("نوع پرسش انتخاب‌شده معتبر نیست.");
            if (sortOrder < 0 || sortOrder > 100000)
                throw new InvalidOperationException("ترتیب نمایش معتبر نیست.");
            if ((description?.Length ?? 0) > 1000)
                throw new InvalidOperationException("توضیحات نمی‌تواند بیشتر از ۱۰۰۰ نویسه باشد.");

            OrganizationalAttitudeQuestion question;
            if (id == 0)
            {
                var codes = await db.OrganizationalAttitudeQuestions.AsNoTracking()
                    .Select(x => x.Code).ToListAsync();
                var max = codes.Select(CodeNumber).DefaultIfEmpty(0).Max();
                question = new OrganizationalAttitudeQuestion
                {
                    Code = $"q{max + 1}",
                    CreatedAtUtc = DateTime.UtcNow
                };
                db.OrganizationalAttitudeQuestions.Add(question);
            }
            else
            {
                question = await db.OrganizationalAttitudeQuestions.FindAsync(id)
                    ?? throw new InvalidOperationException("پرسش موردنظر یافت نشد.");
            }

            question.Title = title.Trim();
            question.Type = type;
            question.IsActive = isActive;
            question.SortOrder = sortOrder;
            question.Description = description?.Trim();
            question.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            TempData["Success"] = id == 0
                ? $"پرسش جدید با کد خودکار {question.Code} ثبت شد."
                : "پرسش با موفقیت ویرایش شد.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            TempData["Error"] = ex is DbUpdateException ? "ذخیره پرسش انجام نشد؛ کد پرسش تکراری است." : ex.Message;
        }
        return RedirectToAction(nameof(Questions));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuestion(int id)
    {
        var question = await db.OrganizationalAttitudeQuestions.FindAsync(id);
        if (question is null) return NotFound();

        // Preserve the question code and historical references; deletion is soft.
        question.IsActive = false;
        question.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Success"] = "پرسش غیرفعال شد؛ کد و سوابق آن برای حفظ یکپارچگی گزارش‌ها نگهداری می‌شود.";
        return RedirectToAction(nameof(Questions));
    }

    [HttpGet]
    public async Task<IActionResult> Responses(int? periodId)
    {
        var periods = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .OrderByDescending(x => x.PeriodStartDate)
            .ToListAsync();
        var selected = periods.FirstOrDefault(x => x.Id == periodId) ?? periods.FirstOrDefault();
        ViewBag.Periods = periods;
        ViewBag.SelectedPeriodId = selected?.Id;

        if (selected is null)
            return View(new List<OrganizationalAttitudeResponse>());

        var responses = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => x.PeriodId == selected.Id)
            .Include(x => x.Answers)
            .OrderBy(x => x.FullNameSnapshot)
            .ToListAsync();
        return View(responses);
    }

    [HttpGet]
    public async Task<IActionResult> EditResponse(int id)
    {
        var response = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Include(x => x.Period)
            .Include(x => x.Answers)
            .FirstOrDefaultAsync(x => x.Id == id);
        return response is null ? NotFound() : View(response);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveResponse(int id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            TempData["Error"] = "ثبت علت اصلاح (حداکثر ۵۰۰ نویسه) الزامی است.";
            return RedirectToAction(nameof(EditResponse), new { id });
        }

        var response = await db.OrganizationalAttitudeResponses
            .Include(x => x.Answers)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (response is null) return NotFound();

        var form = await Request.ReadFormAsync();
        var changes = new List<string>();
        var newTotal = 0;
        foreach (var answer in response.Answers)
        {
            var raw = form[$"scores[{answer.Id}]"].ToString();
            if (!int.TryParse(raw, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var score) ||
                score is < 1 or > 5)
            {
                TempData["Error"] = $"امتیاز معتبر برای پرسش {answer.QuestionCodeSnapshot} انتخاب نشده است.";
                return RedirectToAction(nameof(EditResponse), new { id });
            }

            if (answer.Score != score)
                changes.Add($"{answer.QuestionCodeSnapshot}:{answer.Score}->{score}");
            answer.Score = score;
            newTotal += score;
        }

        var oldTotal = response.TotalScore;
        response.TotalScore = newTotal;
        await db.SaveChangesAsync();

        var changeSummary = changes.Count == 0
            ? "بدون تغییر در امتیاز پرسش‌ها"
            : string.Join("، ", changes.Take(20));
        await audit.WriteAsync(
            "اصلاح پاسخ نگرش‌سنجی",
            "OrganizationalAttitudeResponse",
            response.Id.ToString(),
            $"علت: {reason.Trim()} | مجموع: {oldTotal} به {newTotal} | تغییرات: {changeSummary}");

        TempData["Success"] = "اصلاح امتیازهای پاسخ با ذکر علت و ثبت رویداد ممیزی انجام شد.";
        return RedirectToAction(nameof(Responses), new { periodId = response.PeriodId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteResponse(int id)
    {
        var response = await db.OrganizationalAttitudeResponses
            .Include(x => x.Period)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (response is null) return NotFound();

        var period = response.Period;
        db.OrganizationalAttitudeResponses.Remove(response);
        await db.SaveChangesAsync();

        var today = MonthlyPerformanceService.NowIran().Date;
        if (!period.IsDeleted && period.ClosedReason == "تکمیل حجم نمونه")
        {
            var remaining = await db.OrganizationalAttitudeResponses.CountAsync(x => x.PeriodId == period.Id);
            if (remaining < period.SampleSize)
            {
                if (period.ResponseStartDate.Date <= today && period.ResponseEndDate.Date >= today)
                {
                    period.IsEnabled = true;
                    period.ClosedReason = null;
                    period.ClosedAtUtc = null;
                }
                else if (today > period.ResponseEndDate.Date)
                {
                    period.IsEnabled = false;
                    period.ClosedReason = "پایان مهلت";
                    period.ClosedAtUtc = DateTime.UtcNow;
                }

                period.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
        }

        await audit.WriteAsync(
            "حذف پاسخ نگرش‌سنجی",
            "OrganizationalAttitudeResponse",
            response.Id.ToString(),
            $"{response.PersonnelNumberSnapshot} - {response.FullNameSnapshot}");

        TempData["Success"] = "پاسخ انتخاب‌شده حذف شد. در صورت فعال بودن مهلت و تکمیل‌نشدن حدنصاب، امکان ثبت مجدد برای کارمند فراهم است.";
        return RedirectToAction(nameof(Responses), new { periodId = period.Id });
    }

    [HttpGet]
    public async Task<IActionResult> ExportPeriod(int periodId)
    {
        var period = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null) return NotFound();

        var responses = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => x.PeriodId == periodId)
            .Include(x => x.Answers)
            .OrderBy(x => x.FullNameSnapshot)
            .ToListAsync();
        var sampleRows = await db.OrganizationalAttitudeSampleSizeRows.AsNoTracking()
            .Where(x => x.PeriodId == periodId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.OrganizationNodeTitleSnapshot)
            .ToListAsync();
        var quotaCounts = responses.Where(x => x.SampleSizeRowId.HasValue)
            .GroupBy(x => x.SampleSizeRowId!.Value)
            .ToDictionary(x => x.Key, x => x.Count());
        var bank = await db.OrganizationalAttitudeQuestions.AsNoTracking()
            .OrderBy(x => x.Type).ThenBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToListAsync();

        var questionVersions = new List<ExportQuestion>();
        foreach (var answer in responses.SelectMany(x => x.Answers))
        {
            var key = new ExportQuestion(answer.QuestionId, answer.QuestionCodeSnapshot,
                answer.QuestionTitleSnapshot, answer.QuestionTypeSnapshot, answer.SortOrderSnapshot);
            if (!questionVersions.Contains(key)) questionVersions.Add(key);
        }
        if (responses.Count == 0)
        {
            foreach (var q in bank.Where(x => x.IsActive))
                questionVersions.Add(new ExportQuestion(q.Id, q.Code, q.Title, q.Type, q.SortOrder));
        }

        var typeOrder = OrganizationalAttitudeQuestionTypes.All
            .Select((value, index) => new { value, index })
            .ToDictionary(x => x.value, x => x.index);
        var grouped = questionVersions
            .OrderBy(x => typeOrder.GetValueOrDefault(x.Type, 999))
            .ThenBy(x => x.Type)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.QuestionId)
            .ToList();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("نتایج نگرش‌سنجی");
        ws.RightToLeft = true;
        var demographics = new[]
        {
            "سن", "جنسیت", "تحصیلات", "سابقه کار (سال)",
            "واحد سازمانی", "واحد نمونه‌گیری", "شماره پرسنلی", "نام و نام خانوادگی"
        };
        for (var c = 0; c < demographics.Length; c++)
        {
            ws.Range(1, c + 1, 2, c + 1).Merge();
            ws.Cell(1, c + 1).Value = demographics[c];
        }

        var column = demographics.Length + 1;
        var columnsByType = grouped.GroupBy(x => x.Type).ToList();
        var subtotalColumns = new List<int>();
        var typeHeaderRanges = new List<(int StartColumn, int EndColumn)>();
        foreach (var group in columnsByType)
        {
            var questionStart = column;
            foreach (var q in group)
            {
                ws.Cell(2, column).Value = q.Title;
                ws.Cell(2, column).Style.Alignment.WrapText = true;
                column++;
            }
            var subtotalColumn = column++;
            subtotalColumns.Add(subtotalColumn);
            ws.Cell(2, subtotalColumn).Value = "مجموع امتیاز";
            if (subtotalColumn >= questionStart)
            {
                ws.Range(1, questionStart, 1, subtotalColumn).Merge();
                ws.Cell(1, questionStart).Value = group.Key;
                typeHeaderRanges.Add((questionStart, subtotalColumn));
            }
        }
        var totalColumn = column;
        ws.Range(1, totalColumn, 2, totalColumn).Merge();
        ws.Cell(1, totalColumn).Value = "مجموع امتیازها";

        for (var r = 0; r < responses.Count; r++)
        {
            var response = responses[r];
            var row = r + 3;
            if (response.AgeAtPeriodStart.HasValue)
                ws.Cell(row, 1).Value = response.AgeAtPeriodStart.Value;
            ws.Cell(row, 2).Value = response.GenderSnapshot;
            ws.Cell(row, 3).Value = response.EducationLevelSnapshot;
            if (response.ServiceYearsAtPeriodStart.HasValue)
                ws.Cell(row, 4).Value = response.ServiceYearsAtPeriodStart.Value;
            ws.Cell(row, 5).Value = response.OrganizationUnitSnapshot;
            ws.Cell(row, 6).Value = response.SampleGroupTitleSnapshot;
            ws.Cell(row, 7).Value = response.PersonnelNumberSnapshot;
            ws.Cell(row, 8).Value = response.FullNameSnapshot;

            var answerByKey = response.Answers.ToDictionary(
                x => new ExportQuestion(x.QuestionId, x.QuestionCodeSnapshot,
                    x.QuestionTitleSnapshot, x.QuestionTypeSnapshot, x.SortOrderSnapshot),
                x => x.Score);
            column = demographics.Length + 1;
            foreach (var group in columnsByType)
            {
                var typeTotal = 0;
                foreach (var q in group)
                {
                    if (answerByKey.TryGetValue(q, out var score))
                    {
                        ws.Cell(row, column).Value = score;
                        typeTotal += score;
                    }
                    column++;
                }
                ws.Cell(row, column).Value = typeTotal;
                column++;
            }
            ws.Cell(row, totalColumn).Value = response.TotalScore;
        }

        ws.Range(1, 1, 2, totalColumn).Style.Font.Bold = true;
        ws.Range(1, 1, 2, totalColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Range(1, 1, 2, totalColumn).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Range(1, 1, 2, totalColumn).Style.Fill.BackgroundColor = XLColor.FromHtml("#183650");
        ws.Range(1, 1, 2, totalColumn).Style.Font.FontColor = XLColor.White;

        // Group/type header bands use a light blue-grey fill to distinguish them
        // from the individual question headings underneath.
        foreach (var range in typeHeaderRanges)
        {
            var typeHeader = ws.Range(1, range.StartColumn, 1, range.EndColumn);
            typeHeader.Style.Fill.BackgroundColor = XLColor.FromHtml("#DCE7F0");
            typeHeader.Style.Font.FontColor = XLColor.FromHtml("#173650");
            typeHeader.Style.Font.Bold = true;
            typeHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            typeHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        // Every per-type subtotal column is visually separated and bold from
        // its header through all participant rows.
        var lastDataRow = Math.Max(2, responses.Count + 2);
        foreach (var subtotalColumn in subtotalColumns)
        {
            var subtotalRange = ws.Range(1, subtotalColumn, lastDataRow, subtotalColumn);
            subtotalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#EAF1F7");
            subtotalRange.Style.Font.FontColor = XLColor.FromHtml("#244E70");
            subtotalRange.Style.Font.Bold = true;
            subtotalRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Range(1, subtotalColumn, 2, subtotalColumn).Style.Fill.BackgroundColor =
                XLColor.FromHtml("#D2E0EC");
        }

        // The grand-total column receives a separate emphasis and remains bold
        // for every employee row as well as both merged header cells.
        var grandTotalRange = ws.Range(1, totalColumn, lastDataRow, totalColumn);
        grandTotalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#DCE7F0");
        grandTotalRange.Style.Font.FontColor = XLColor.FromHtml("#173650");
        grandTotalRange.Style.Font.Bold = true;
        grandTotalRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        var grandTotalHeader = ws.Range(1, totalColumn, 2, totalColumn);
        grandTotalHeader.Style.Fill.BackgroundColor = XLColor.FromHtml("#183650");
        grandTotalHeader.Style.Font.FontColor = XLColor.White;
        grandTotalHeader.Style.Font.Bold = true;

        ws.Row(1).Height = 28;
        ws.Row(2).Height = 105;
        ws.SheetView.FreezeRows(2);
        ws.SheetView.FreezeColumns(8);
        ws.Columns(1, totalColumn).AdjustToContents();
        ws.Column(1).Width = Math.Min(14, Math.Max(10, ws.Column(1).Width));
        ws.Column(3).Width = Math.Min(22, Math.Max(14, ws.Column(3).Width));
        for (var c = 9; c <= totalColumn; c++)
            ws.Column(c).Width = Math.Min(42, Math.Max(12, ws.Column(c).Width));

        var quotaSheet = workbook.Worksheets.Add("حجم نمونه");
        quotaSheet.RightToLeft = true;
        var quotaHeaders = new[]
        {
            "واحد سازمانی", "p", "q", "N (جامعه آماری)", "d", "z",
            "صورت کسر", "مخرج کسر", "تعداد نمونه محاسباتی", "سهمیه صحیح", "تعداد مشارکت", "باقی‌مانده"
        };
        for (var c = 0; c < quotaHeaders.Length; c++)
            quotaSheet.Cell(1, c + 1).Value = quotaHeaders[c];

        for (var r = 0; r < sampleRows.Count; r++)
        {
            var sample = sampleRows[r];
            var row = r + 2;
            var count = quotaCounts.GetValueOrDefault(sample.Id);
            quotaSheet.Cell(row, 1).Value = sample.OrganizationNodeTitleSnapshot;
            quotaSheet.Cell(row, 2).Value = sample.P;
            quotaSheet.Cell(row, 3).Value = sample.Q;
            quotaSheet.Cell(row, 4).Value = sample.PopulationN;
            quotaSheet.Cell(row, 5).Value = sample.D;
            quotaSheet.Cell(row, 6).Value = sample.Z;
            quotaSheet.Cell(row, 7).Value = sample.Numerator;
            quotaSheet.Cell(row, 8).Value = sample.Denominator;
            quotaSheet.Cell(row, 9).Value = sample.CalculatedSampleSize;
            quotaSheet.Cell(row, 10).Value = sample.RequiredParticipants;
            quotaSheet.Cell(row, 11).Value = count;
            quotaSheet.Cell(row, 12).Value = Math.Max(0, sample.RequiredParticipants - count);
        }

        var quotaLastRow = Math.Max(1, sampleRows.Count + 1);
        var quotaHeader = quotaSheet.Range(1, 1, 1, quotaHeaders.Length);
        quotaHeader.Style.Fill.BackgroundColor = XLColor.FromHtml("#183650");
        quotaHeader.Style.Font.FontColor = XLColor.White;
        quotaHeader.Style.Font.Bold = true;
        quotaHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        quotaSheet.Range(1, 1, quotaLastRow, quotaHeaders.Length).Style.Alignment.Vertical =
            XLAlignmentVerticalValues.Center;
        if (sampleRows.Count > 0)
            quotaSheet.Range(2, 2, quotaLastRow, 9).Style.NumberFormat.Format = "0.########";
        quotaSheet.Range(1, 1, quotaLastRow, quotaHeaders.Length).SetAutoFilter();
        quotaSheet.SheetView.FreezeRows(1);
        quotaSheet.Columns(1, quotaHeaders.Length).AdjustToContents();
        quotaSheet.Column(1).Width = Math.Min(42, Math.Max(22, quotaSheet.Column(1).Width));

        var summary = workbook.Worksheets.Add("شناسنامه دوره");
        summary.RightToLeft = true;
        summary.Cell(1, 1).Value = "عنوان دوره";
        summary.Cell(1, 2).Value = period.Title;
        summary.Cell(2, 1).Value = "بازه دوره";
        summary.Cell(2, 2).Value = $"{PersianDateService.Format(period.PeriodStartDate)} تا {PersianDateService.Format(period.PeriodEndDate)}";
        summary.Cell(3, 1).Value = "مهلت ثبت پاسخ";
        summary.Cell(3, 2).Value = $"{PersianDateService.Format(period.ResponseStartDate)} تا {PersianDateService.Format(period.ResponseEndDate)}";
        summary.Cell(4, 1).Value = "حجم نمونه";
        summary.Cell(4, 2).Value = period.SampleSize;
        summary.Cell(5, 1).Value = "تعداد پاسخ‌های ثبت‌شده";
        summary.Cell(5, 2).Value = responses.Count;
        summary.Cell(6, 1).Value = "تعداد پرسش‌های فعال در بانک";
        summary.Cell(6, 2).Value = bank.Count(x => x.IsActive);
        summary.Cell(7, 1).Value = "حجم نمونه محاسباتی";
        summary.Cell(7, 2).Value = period.SampleSizeCalculated;
        summary.Cell(8, 1).Value = "سهمیه صحیح نهایی";
        summary.Cell(8, 2).Value = period.SampleSize;
        summary.Cell(9, 1).Value = "تعداد واحدهای دارای سهمیه";
        summary.Cell(9, 2).Value = sampleRows.Count;
        summary.Column(1).Width = 28;
        summary.Column(2).Width = 55;
        summary.Range(1, 1, 9, 1).Style.Font.Bold = true;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var fileName = $"organizational-attitude-{period.Code}.xlsx";
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private static bool TryDate(string? value, out DateTime date)
    {
        if (PersianDateService.TryParse(value, out date))
        {
            date = date.Date;
            return true;
        }
        return false;
    }

    private static int CodeNumber(string code)
    {
        if (code.Length > 1 && (code[0] == 'q' || code[0] == 'Q') &&
            int.TryParse(code.AsSpan(1), out var number))
            return number;
        return 0;
    }

    private bool TryGetEmployeeId(out int employeeId) =>
        int.TryParse(User.FindFirst("EmployeeId")?.Value, out employeeId) && employeeId > 0;

    private static string State(OrganizationalAttitudePeriod period, int responseCount, DateTime today)
    {
        if (period.IsDeleted) return "بایگانی";
        if (responseCount >= period.SampleSize) return "تکمیل حجم نمونه";
        if (period.ClosedReason == "پایان مهلت") return "پایان مهلت";
        if (!period.IsEnabled) return period.ClosedReason ?? "غیرفعال توسط مدیر";
        if (today < period.ResponseStartDate.Date) return "در انتظار شروع";
        if (today > period.ResponseEndDate.Date) return "پایان مهلت";
        return "فعال";
    }

    private sealed record ExportQuestion(
        int QuestionId, string Code, string Title, string Type, int SortOrder);
}