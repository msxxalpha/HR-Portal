using HRPortal.Data;
using HRPortal.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Controllers;

[Authorize(Policy = "OrganizationalAttitude.Reports")]
public class OrganizationalAttitudeReportsController(HRPortalDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? periodId)
    {
        var periods = await db.OrganizationalAttitudePeriods.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.PeriodStartDate)
            .ToListAsync();
        var period = periods.FirstOrDefault(x => x.Id == periodId) ?? periods.FirstOrDefault();
        var vm = new OrganizationalAttitudeReportVm
        {
            Periods = periods,
            Period = period,
            SampleSize = period?.SampleSize ?? 0
        };
        if (period is null) return View(vm);

        var sampleRows = await db.OrganizationalAttitudeSampleSizeRows.AsNoTracking()
            .Where(x => x.PeriodId == period.Id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.OrganizationNodeTitleSnapshot)
            .ToListAsync();
        var responses = await db.OrganizationalAttitudeResponses.AsNoTracking()
            .Where(x => x.PeriodId == period.Id)
            .Include(x => x.Answers)
            .OrderBy(x => x.SubmittedAtUtc)
            .ToListAsync();

        var countsBySampleRow = responses
            .Where(x => x.SampleSizeRowId.HasValue)
            .GroupBy(x => x.SampleSizeRowId!.Value)
            .ToDictionary(x => x.Key, x => x.Count());

        vm.ResponseCount = responses.Count;
        vm.GeneratedResponseCount = responses.Count(x => x.IsGenerated);
        vm.ParticipantRows = responses.Select(response =>
        {
            var answerCount = response.Answers.Count;
            var position = !string.IsNullOrWhiteSpace(response.PositionTitleSnapshot)
                ? response.PositionTitleSnapshot
                : !string.IsNullOrWhiteSpace(response.PositionRankTitleSnapshot)
                    ? response.PositionRankTitleSnapshot
                    : "نامشخص";
            return new OrganizationalAttitudeParticipantRowVm
            {
                Age = response.AgeAtPeriodStart,
                Gender = string.IsNullOrWhiteSpace(response.GenderSnapshot) ? "نامشخص" : response.GenderSnapshot,
                Education = string.IsNullOrWhiteSpace(response.EducationLevelSnapshot) ? "ثبت‌نشده" : response.EducationLevelSnapshot,
                ServiceYears = response.ServiceYearsAtPeriodStart,
                OrganizationUnit = string.IsNullOrWhiteSpace(response.OrganizationUnitSnapshot)
                    ? "نامشخص" : response.OrganizationUnitSnapshot,
                SampleUnit = string.IsNullOrWhiteSpace(response.SampleGroupTitleSnapshot)
                    ? "نامشخص" : response.SampleGroupTitleSnapshot,
                Position = position,
                IsGenerated = response.IsGenerated,
                AnswerCount = answerCount,
                TotalScore = response.TotalScore,
                AverageScore = answerCount == 0 ? 0m : Math.Round(response.TotalScore / (decimal)answerCount, 2),
                AttitudePercent = answerCount == 0 ? 0m : Math.Round(response.TotalScore * 100m / (answerCount * 5m), 1)
            };
        }).ToList();
        vm.CompletionPercent = period.SampleSize <= 0
            ? 0
            : Math.Round(responses.Count * 100m / period.SampleSize, 1);
        vm.UnitSampleProgress = sampleRows.Select(row =>
        {
            var count = countsBySampleRow.GetValueOrDefault(row.Id);
            return new OrganizationalAttitudeUnitSampleProgressVm
            {
                Title = row.OrganizationNodeTitleSnapshot,
                PopulationN = row.PopulationN,
                CalculatedSampleSize = row.CalculatedSampleSize,
                RequiredParticipants = row.RequiredParticipants,
                ResponseCount = count,
                Remaining = Math.Max(0, row.RequiredParticipants - count),
                CompletionPercent = row.RequiredParticipants <= 0
                    ? 0m
                    : Math.Min(100m, Math.Round(count * 100m / row.RequiredParticipants, 1))
            };
        }).ToList();

        vm.TotalQuestionCount = responses.SelectMany(x => x.Answers)
            .Select(x => x.QuestionId).Distinct().Count();
        if (vm.TotalQuestionCount == 0)
            vm.TotalQuestionCount = await db.OrganizationalAttitudeQuestions.CountAsync(x => x.IsActive);

        if (responses.Count == 0) return View(vm);

        var responsePercentages = responses.Select(x =>
            x.Answers.Count == 0 ? 0m :
            x.TotalScore * 100m / (x.Answers.Count * 5m)).ToList();
        vm.AverageTotalScore = Math.Round(responses.Average(x => (decimal)x.TotalScore), 2);
        vm.AverageTotalPercent = Math.Round(responsePercentages.Average(), 1);

        var allAnswers = responses.SelectMany(x => x.Answers).ToList();
        vm.TypeMetrics = allAnswers.GroupBy(x => x.QuestionTypeSnapshot)
            .Select(group =>
            {
                var responseValues = responses
                    .Select(response => response.Answers.Where(a => a.QuestionTypeSnapshot == group.Key).ToList())
                    .Where(items => items.Count > 0)
                    .Select(items => new
                    {
                        Score = items.Sum(x => x.Score),
                        Percent = items.Sum(x => x.Score) * 100m / (items.Count * 5m)
                    }).ToList();
                return new OrganizationalAttitudeMetricVm
                {
                    Title = group.Key,
                    AverageScore = Math.Round(responseValues.Average(x => (decimal)x.Score), 2),
                    Percent = Math.Round(responseValues.Average(x => x.Percent), 1),
                    Count = responseValues.Count,
                    QuestionCount = group.Select(x => x.QuestionId).Distinct().Count()
                };
            })
            .OrderBy(x => TypeOrder(x.Title))
            .ThenBy(x => x.Title)
            .ToList();

        vm.QuestionMetrics = allAnswers
            .GroupBy(x => new { x.QuestionId, x.QuestionCodeSnapshot, x.QuestionTitleSnapshot })
            .Select(group => new OrganizationalAttitudeMetricVm
            {
                Title = $"{group.Key.QuestionCodeSnapshot} ـ {group.Key.QuestionTitleSnapshot}",
                AverageScore = Math.Round(group.Average(x => (decimal)x.Score), 2),
                Percent = Math.Round(group.Average(x => (decimal)x.Score) * 20m, 1),
                Count = group.Count()
            })
            .OrderBy(x => x.Percent).ToList();

        vm.AgeMetrics = BuildBreakdown(responses,
            x => x.AgeAtPeriodStart is null ? "نامشخص" :
                x.AgeAtPeriodStart < 25 ? "کمتر از ۲۵ سال" :
                x.AgeAtPeriodStart < 35 ? "۲۵ تا ۳۴ سال" :
                x.AgeAtPeriodStart < 45 ? "۳۵ تا ۴۴ سال" :
                x.AgeAtPeriodStart < 55 ? "۴۵ تا ۵۴ سال" : "۵۵ سال و بیشتر");

        vm.GenderMetrics = BuildBreakdown(responses,
            x => string.IsNullOrWhiteSpace(x.GenderSnapshot) ? "نامشخص" : x.GenderSnapshot);

        vm.SeniorityMetrics = BuildBreakdown(responses,
            x => x.ServiceYearsAtPeriodStart is null ? "نامشخص" :
                x.ServiceYearsAtPeriodStart < 5 ? "کمتر از ۵ سال" :
                x.ServiceYearsAtPeriodStart < 10 ? "۵ تا ۹ سال" :
                x.ServiceYearsAtPeriodStart < 15 ? "۱۰ تا ۱۴ سال" :
                x.ServiceYearsAtPeriodStart < 20 ? "۱۵ تا ۱۹ سال" : "۲۰ سال و بیشتر");

        vm.EducationMetrics = BuildBreakdown(responses,
            x => string.IsNullOrWhiteSpace(x.EducationLevelSnapshot) ? "ثبت‌نشده" : x.EducationLevelSnapshot);

        vm.UnitMetrics = BuildBreakdown(responses,
            x => string.IsNullOrWhiteSpace(x.SampleGroupTitleSnapshot)
                ? (string.IsNullOrWhiteSpace(x.OrganizationUnitSnapshot) ? "نامشخص" : x.OrganizationUnitSnapshot)
                : x.SampleGroupTitleSnapshot);

        return View(vm);
    }

    private static int TypeOrder(string title)
    {
        var index = Array.IndexOf(OrganizationalAttitudeQuestionTypes.All, title);
        return index < 0 ? 999 : index;
    }

    private static List<OrganizationalAttitudeMetricVm> BuildBreakdown(
        List<OrganizationalAttitudeResponse> responses, Func<OrganizationalAttitudeResponse, string> keySelector)
    {
        return responses.GroupBy(keySelector)
            .Select(group =>
            {
                var percentages = group.Select(x => x.Answers.Count == 0
                    ? 0m : x.TotalScore * 100m / (x.Answers.Count * 5m)).ToList();
                return new OrganizationalAttitudeMetricVm
                {
                    Title = group.Key,
                    AverageScore = Math.Round(group.Average(x => (decimal)x.TotalScore), 2),
                    Percent = Math.Round(percentages.Average(), 1),
                    Count = group.Count()
                };
            })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Title)
            .ToList();
    }
}