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
public class OrganizationalAttitudeController(HRPortalDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Participate()
    {
        if (!TryGetEmployeeId(out var employeeId))
            return Forbid();

        var employeeExists = await db.Employees.AsNoTracking()
            .AnyAsync(x => x.Id == employeeId && x.Status == "فعال");
        if (!employeeExists) return Forbid();

        var today = MonthlyPerformanceService.NowIran().Date;
        var periods = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsEnabled &&
                x.ResponseStartDate <= today && x.ResponseEndDate >= today)
            .OrderBy(x => x.ResponseEndDate)
            .ToListAsync();

        var periodIds = periods.Select(x => x.Id).ToArray();
        var counts = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => periodIds.Contains(x.PeriodId))
            .GroupBy(x => x.PeriodId)
            .Select(x => new { PeriodId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.PeriodId, x => x.Count);
        var submittedIds = (await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => x.EmployeeId == employeeId && periodIds.Contains(x.PeriodId))
            .Select(x => x.PeriodId).ToListAsync()).ToHashSet();

        var vm = new OrganizationalAttitudeParticipationVm
        {
            Periods = periods
                .Where(x => counts.GetValueOrDefault(x.Id) < x.SampleSize && !submittedIds.Contains(x.Id))
                .Select(x => new OrganizationalAttitudePeriodOptionVm
                {
                    Id = x.Id,
                    Title = x.Title,
                    DateRange = $"{PersianDateService.Format(x.PeriodStartDate)} تا {PersianDateService.Format(x.PeriodEndDate)}",
                    ResponseCount = counts.GetValueOrDefault(x.Id),
                    SampleSize = x.SampleSize
                }).ToList(),
            AlreadySubmittedMessage = submittedIds.Count > 0
                ? "برای یک یا چند دوره فعال، قبلاً پاسخ نهایی شما ثبت شده است و امکان ثبت مجدد وجود ندارد."
                : null
        };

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
                period.IsEnabled = false;
                period.ClosedReason = "تکمیل حجم نمونه";
                period.ClosedAtUtc = DateTime.UtcNow;
                period.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Error"] = "حد نصاب شرکت‌کنندگان تکمیل شده و دوره به‌صورت خودکار بسته شده است.";
                return RedirectToAction(nameof(Participate));
            }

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
            var response = new OrganizationalAttitudeResponse
            {
                PeriodId = period.Id,
                EmployeeId = employee.Id,
                PersonnelNumberSnapshot = employee.PersonnelNumber,
                FullNameSnapshot = $"{employee.FirstName} {employee.LastName}".Trim(),
                GenderSnapshot = employee.Gender,
                EducationLevelSnapshot = employee.EducationLevel,
                AgeAtPeriodStart = age,
                ServiceYearsAtPeriodStart = serviceYears,
                OrganizationUnitSnapshot = OrganizationLabel(employee),
                TotalScore = answers.Sum(x => x.Score),
                SubmittedAtUtc = DateTime.UtcNow,
                Answers = answers
            };

            db.OrganizationalAttitudeResponses.Add(response);
            await db.SaveChangesAsync();

            if (responseCount + 1 >= period.SampleSize)
            {
                period.IsEnabled = false;
                period.ClosedReason = "تکمیل حجم نمونه";
                period.ClosedAtUtc = DateTime.UtcNow;
                period.UpdatedAtUtc = DateTime.UtcNow;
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
            TempData["Error"] = "ثبت پاسخ انجام نشد. ممکن است پاسخ این دوره قبلاً ثبت شده یا اطلاعات هم‌زمان تغییر کرده باشد.";
            return RedirectToAction(nameof(Participate));
        }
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