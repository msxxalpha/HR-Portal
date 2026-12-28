using System.Data;
using System.Globalization;
using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Controllers;

[Authorize(Policy = "OrganizationalAttitude.Participate")]
public class OrganizationalAttitudeController(
    HRPortalDbContext db,
    OrganizationalAttitudeSamplingService sampling) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Participate()
    {
        if (!TryGetEmployeeId(out var employeeId))
            return Forbid();

        var employee = await db.Employees.AsNoTracking()
            .Include(x => x.OrganizationUnit)
            .Include(x => x.OrganizationDepartment)
            .Include(x => x.OrganizationSection)
            .FirstOrDefaultAsync(x => x.Id == employeeId && x.Status == "فعال");
        if (employee is null) return Forbid();

        var today = MonthlyPerformanceService.NowIran().Date;
        var periods = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsEnabled &&
                x.ResponseStartDate <= today && x.ResponseEndDate >= today)
            .OrderBy(x => x.ResponseEndDate)
            .ToListAsync();

        var vm = new OrganizationalAttitudeParticipationVm();
        var activeUnits = await sampling.GetEligibleUnitsAsync();
        var employeeUnit = OrganizationalAttitudeSamplingService.ResolveEmployeeUnit(employee, activeUnits);
        vm.CurrentUnitTitle = employeeUnit?.Title ?? "";

        if (periods.Count > 0 && employeeUnit is null)
        {
            vm.AlreadySubmittedMessage =
                "برای شما در ساختار سازمانی فعال، واحد نمونه‌گیری معتبر شناسایی نشد؛ انتساب سازمانی خود را با واحد منابع انسانی بررسی کنید.";
        }
        else if (periods.Count > 0)
        {
            var periodIds = periods.Select(x => x.Id).ToArray();
            var sampleRows = await db.OrganizationalAttitudeSampleSizeRows.AsNoTracking()
                .Where(x => periodIds.Contains(x.PeriodId))
                .ToListAsync();

            var responseRows = await db.OrganizationalAttitudeResponses.AsNoTracking()
                .Where(x => periodIds.Contains(x.PeriodId))
                .Select(x => new { x.PeriodId, x.SampleSizeRowId })
                .ToListAsync();
            var totalCounts = responseRows.GroupBy(x => x.PeriodId)
                .ToDictionary(x => x.Key, x => x.Count());
            var rowCounts = responseRows.GroupBy(x => (x.PeriodId, x.SampleSizeRowId))
                .ToDictionary(x => x.Key, x => x.Count());
            var submittedIds = (await db.OrganizationalAttitudeResponses.AsNoTracking()
                .Where(x => x.EmployeeId == employeeId && periodIds.Contains(x.PeriodId))
                .Select(x => x.PeriodId)
                .ToListAsync()).ToHashSet();

            var quotaReached = false;
            var missingQuota = false;
            foreach (var period in periods)
            {
                if (submittedIds.Contains(period.Id))
                    continue;

                var row = FindEmployeeSampleRow(sampleRows.Where(x => x.PeriodId == period.Id), employeeUnit!);
                if (row is null)
                {
                    missingQuota = true;
                    continue;
                }

                var totalCount = totalCounts.GetValueOrDefault(period.Id);
                var unitCount = rowCounts.GetValueOrDefault((period.Id, (int?)row.Id));
                if (totalCount >= period.SampleSize || unitCount >= row.RequiredParticipants)
                {
                    quotaReached = true;
                    continue;
                }

                vm.Periods.Add(new OrganizationalAttitudePeriodOptionVm
                {
                    Id = period.Id,
                    Title = period.Title,
                    DateRange = $"{PersianDateService.Format(period.PeriodStartDate)} تا {PersianDateService.Format(period.PeriodEndDate)}",
                    ResponseCount = totalCount,
                    SampleSize = period.SampleSize,
                    UnitTitle = row.OrganizationNodeTitleSnapshot,
                    UnitResponseCount = unitCount,
                    UnitSampleSize = row.RequiredParticipants,
                    UnitRemaining = Math.Max(0, row.RequiredParticipants - unitCount)
                });
            }

            if (submittedIds.Count > 0)
                vm.AlreadySubmittedMessage = "برای یک یا چند دوره فعال، قبلاً پاسخ نهایی شما ثبت شده است و امکان ثبت مجدد وجود ندارد.";
            else if (vm.Periods.Count == 0 && quotaReached)
                vm.AlreadySubmittedMessage = $"سهمیه مشارکت واحد «{employeeUnit!.Title}» برای دوره‌های فعال تکمیل شده است؛ امکان ثبت پاسخ جدید در این دوره‌ها وجود ندارد.";
            else if (vm.Periods.Count == 0 && missingQuota)
                vm.AlreadySubmittedMessage = "برای واحد سازمانی شما در بعضی دوره‌ها ردیف سهمیه‌ای وجود ندارد؛ مدیر ماژول باید جدول حجم نمونه دوره را بررسی کند.";
        }

        var questions = await db.OrganizationalAttitudeQuestions.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToListAsync();

        vm.Groups = OrganizationalAttitudeQuestionTypes.All
            .Select(type => new OrganizationalAttitudeQuestionGroupVm
            {
                Type = type,
                Questions = questions.Where(x => x.Type == type).ToList()
            })
            .Where(x => x.Questions.Count > 0)
            .ToList();

        if (vm.Periods.Count > 0 && vm.Groups.Count == 0)
            vm.AlreadySubmittedMessage = "برای این ماژول هنوز پرسش فعال تعریف نشده است.";

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int periodId)
    {
        if (!TryGetEmployeeId(out var employeeId))
            return Forbid();

        var form = await Request.ReadFormAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var period = await db.OrganizationalAttitudePeriods
                .FirstOrDefaultAsync(x => x.Id == periodId && !x.IsDeleted);
            if (period is null)
                throw new InvalidOperationException("دوره انتخاب‌شده یافت نشد.");

            var today = MonthlyPerformanceService.NowIran().Date;
            if (!period.IsEnabled || today < period.ResponseStartDate.Date || today > period.ResponseEndDate.Date)
                throw new InvalidOperationException("مهلت ثبت پاسخ این دوره فعال نیست یا پایان یافته است.");

            var employee = await db.Employees
                .Include(x => x.OrganizationUnit)
                .Include(x => x.OrganizationDepartment)
                .Include(x => x.OrganizationSection)
                .Include(x => x.OrganizationPosition)
                .FirstOrDefaultAsync(x => x.Id == employeeId && x.Status == "فعال");
            if (employee is null)
                throw new InvalidOperationException("پرونده کارمند فعال برای حساب کاربری یافت نشد.");

            if (await db.OrganizationalAttitudeResponses.AnyAsync(x =>
                    x.PeriodId == periodId && x.EmployeeId == employeeId))
                throw new InvalidOperationException("پاسخ نهایی این دوره قبلاً توسط شما ثبت شده است.");

            var responseCount = await db.OrganizationalAttitudeResponses
                .CountAsync(x => x.PeriodId == periodId);
            if (responseCount >= period.SampleSize)
            {
                CloseForSampleCompletion(period);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Error"] = "حجم نمونه کل دوره تکمیل شده و دوره به‌صورت خودکار نهایی شده است.";
                return RedirectToAction(nameof(Participate));
            }

            var activeUnits = await sampling.GetEligibleUnitsAsync();
            var employeeUnit = OrganizationalAttitudeSamplingService.ResolveEmployeeUnit(employee, activeUnits);
            if (employeeUnit is null)
                throw new InvalidOperationException("واحد نمونه‌گیری سازمانی شما قابل شناسایی نیست؛ انتساب سازمانی را بررسی کنید.");

            var sampleRows = await db.OrganizationalAttitudeSampleSizeRows
                .Where(x => x.PeriodId == periodId)
                .ToListAsync();
            var sampleRow = FindEmployeeSampleRow(sampleRows, employeeUnit);
            if (sampleRow is null)
                throw new InvalidOperationException($"برای واحد «{employeeUnit.Title}» در جدول حجم نمونه این دوره سهمیه‌ای تعریف نشده است.");

            var unitResponseCount = await db.OrganizationalAttitudeResponses
                .CountAsync(x => x.PeriodId == periodId && x.SampleSizeRowId == sampleRow.Id);
            if (sampleRow.RequiredParticipants <= 0 || unitResponseCount >= sampleRow.RequiredParticipants)
                throw new InvalidOperationException($"سهمیه مشارکت واحد «{sampleRow.OrganizationNodeTitleSnapshot}» تکمیل شده است و ثبت پاسخ جدید برای کارکنان این واحد امکان‌پذیر نیست.");

            var questions = await db.OrganizationalAttitudeQuestions.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .ToListAsync();
            if (questions.Count == 0)
                throw new InvalidOperationException("پرسش فعالی برای ثبت ارزشیابی وجود ندارد.");

            var answers = new List<OrganizationalAttitudeAnswer>();
            foreach (var question in questions)
            {
                var raw = form[$"scores[{question.Id}]"].ToString();
                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var score) ||
                    score is < 1 or > 5)
                    throw new InvalidOperationException($"برای پرسش «{question.Code}» یکی از پنج گزینه ارزشیابی را انتخاب کنید.");

                answers.Add(new OrganizationalAttitudeAnswer
                {
                    QuestionId = question.Id,
                    QuestionCodeSnapshot = question.Code,
                    QuestionTitleSnapshot = question.Title,
                    QuestionTypeSnapshot = question.Type,
                    SortOrderSnapshot = question.SortOrder,
                    Score = score
                });
            }

            var periodStart = period.PeriodStartDate.Date;
            var age = CalculateAge(employee.BirthDate, periodStart);
            var serviceYears = CalculateServiceYears(employee.HireDate, periodStart);
            var positionRankTitle = await ResolvePositionRankTitleAsync(employee);
            var response = new OrganizationalAttitudeResponse
            {
                PeriodId = period.Id,
                EmployeeId = employee.Id,
                SampleSizeRowId = sampleRow.Id,
                SampleGroupNodeId = sampleRow.OrganizationNodeId,
                SampleGroupTitleSnapshot = sampleRow.OrganizationNodeTitleSnapshot,
                PersonnelNumberSnapshot = employee.PersonnelNumber,
                FullNameSnapshot = $"{employee.FirstName} {employee.LastName}".Trim(),
                GenderSnapshot = employee.Gender,
                EducationLevelSnapshot = employee.EducationLevel,
                PositionTitleSnapshot = (employee.PositionTitle ?? "").Trim()[..Math.Min(300, (employee.PositionTitle ?? "").Trim().Length)],
                PositionRankTitleSnapshot = positionRankTitle ?? "",
                AgeAtPeriodStart = age,
                ServiceYearsAtPeriodStart = serviceYears,
                AgeGroupCode = OrganizationalAttitudeDemographicGroups.GetAgeCode(age),
                EducationGroupCode = OrganizationalAttitudeDemographicGroups.GetEducationCode(employee.EducationLevel),
                ServiceYearsGroupCode = OrganizationalAttitudeDemographicGroups.GetServiceYearsCode(serviceYears),
                PositionGroupCode = OrganizationalAttitudeDemographicGroups.GetPositionCode(
                    positionRankTitle,
                    employee.PositionTitle,
                    employee.OrganizationSection?.RankType,
                    employee.OrganizationDepartment?.RankType,
                    employee.OrganizationUnit?.RankType,
                    employee.OrganizationPosition?.RankType),
                GenderGroupCode = OrganizationalAttitudeDemographicGroups.GetGenderCode(employee.Gender),
                OrganizationUnitSnapshot = OrganizationLabel(employee),
                TotalScore = answers.Sum(x => x.Score),
                SubmittedAtUtc = DateTime.UtcNow,
                Answers = answers
            };

            db.OrganizationalAttitudeResponses.Add(response);
            await db.SaveChangesAsync();

            if (responseCount + 1 >= period.SampleSize)
            {
                CloseForSampleCompletion(period);
                await db.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            TempData["Success"] = "پاسخ نگرش‌سنجی شما با موفقیت و به‌صورت نهایی ثبت شد. از مشارکت شما سپاسگزاریم.";
            return RedirectToAction(nameof(Participate));
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Participate));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "ثبت پاسخ انجام نشد. ممکن است سهمیه واحد یا ثبت پاسخ کارمند به‌صورت هم‌زمان تکمیل شده باشد.";
            return RedirectToAction(nameof(Participate));
        }
    }

    private async Task<string?> ResolvePositionRankTitleAsync(Employee employee)
    {
        // Match the employee classification used by monthly performance evaluation:
        // explicit employee rank, then exact rank/position grade/prefix, then org-node rank.
        if (employee.PerformanceRankId is int rankId)
        {
            var selectedRank = await db.MonthlyPerformanceRanks.AsNoTracking()
                .Where(x => x.Id == rankId)
                .Select(x => x.Title)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(selectedRank)) return selectedRank;
        }

        var ranks = await db.MonthlyPerformanceRanks.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Title)
            .Select(x => x.Title)
            .ToListAsync();
        var positionTitle = employee.PositionTitle?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(positionTitle))
        {
            var exact = ranks.FirstOrDefault(x =>
                string.Equals(x, positionTitle, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;

            var grade = await db.OrganizationPositionDefinitions.AsNoTracking()
                .Where(x => x.Title == positionTitle)
                .Select(x => x.Grade)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(grade))
            {
                var byGrade = ranks.FirstOrDefault(x =>
                    string.Equals(x, grade.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byGrade is not null) return byGrade;
            }

            var byPrefix = ranks
                .Where(x => positionTitle.StartsWith(x + " ", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.Length)
                .FirstOrDefault();
            if (byPrefix is not null) return byPrefix;
        }

        return employee.OrganizationSection?.RankType
            ?? employee.OrganizationDepartment?.RankType
            ?? employee.OrganizationUnit?.RankType
            ?? employee.OrganizationPosition?.RankType;
    }

    private static OrganizationalAttitudeSampleSizeRow? FindEmployeeSampleRow(
        IEnumerable<OrganizationalAttitudeSampleSizeRow> rows,
        OrganizationalAttitudeUnitPopulation employeeUnit)
    {
        var list = rows.ToList();
        var byId = list.FirstOrDefault(x => x.OrganizationNodeId == employeeUnit.NodeId);
        if (byId is not null) return byId;

        if (!string.IsNullOrWhiteSpace(employeeUnit.Code))
        {
            var byCode = list.FirstOrDefault(x =>
                string.Equals(x.OrganizationNodeCodeSnapshot, employeeUnit.Code, StringComparison.OrdinalIgnoreCase));
            if (byCode is not null) return byCode;
        }

        return null;
    }

    private static void CloseForSampleCompletion(OrganizationalAttitudePeriod period)
    {
        period.IsEnabled = false;
        period.ClosedReason = "تکمیل حجم نمونه";
        period.ClosedAtUtc = DateTime.UtcNow;
        period.UpdatedAtUtc = DateTime.UtcNow;
    }

    private bool TryGetEmployeeId(out int employeeId) =>
        int.TryParse(User.FindFirst("EmployeeId")?.Value, out employeeId) && employeeId > 0;

    private static int? CalculateAge(DateTime? birthDate, DateTime referenceDate)
    {
        if (!birthDate.HasValue || birthDate.Value.Date > referenceDate.Date) return null;
        var age = referenceDate.Year - birthDate.Value.Year;
        if (birthDate.Value.Date > referenceDate.Date.AddYears(-age)) age--;
        return age >= 0 ? age : null;
    }

    private static decimal? CalculateServiceYears(DateTime? hireDate, DateTime referenceDate)
    {
        if (!hireDate.HasValue || hireDate.Value.Date > referenceDate.Date) return null;
        return Math.Round((decimal)(referenceDate.Date - hireDate.Value.Date).TotalDays / 365.2425m, 2);
    }

    private static string OrganizationLabel(Employee employee)
    {
        var parts = new[]
        {
            employee.OrganizationUnit?.Title,
            employee.OrganizationDepartment?.Title,
            employee.OrganizationSection?.Title
        }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
        if (parts.Length == 0) return "نامشخص";
        var label = string.Join(" / ", parts);
        return label.Length <= 500 ? label : label[..500];
    }
}
