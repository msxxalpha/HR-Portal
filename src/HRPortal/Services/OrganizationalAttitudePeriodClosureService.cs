using HRPortal.Data;
using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Services;

public sealed class OrganizationalAttitudePeriodClosureService(
    IServiceScopeFactory scopeFactory,
    ILogger<OrganizationalAttitudePeriodClosureService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CloseEligiblePeriodsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to evaluate organizational attitude survey periods for automatic closure.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task CloseEligiblePeriodsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HRPortalDbContext>();
        var today = MonthlyPerformanceService.NowIran().Date;

        var enabledPeriods = await db.OrganizationalAttitudePeriods
            .Where(x => !x.IsDeleted && x.IsEnabled)
            .ToListAsync(cancellationToken);
        if (enabledPeriods.Count == 0) return;

        var ids = enabledPeriods.Select(x => x.Id).ToArray();
        var responseCounts = await db.OrganizationalAttitudeResponses
            .Where(x => ids.Contains(x.PeriodId))
            .GroupBy(x => x.PeriodId)
            .Select(x => new { PeriodId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.PeriodId, x => x.Count, cancellationToken);

        var changed = false;
        foreach (var period in enabledPeriods)
        {
            var count = responseCounts.GetValueOrDefault(period.Id);
            if (count >= period.SampleSize)
            {
                period.IsEnabled = false;
                period.ClosedReason = "تکمیل حجم نمونه";
            }
            else if (period.ResponseEndDate.Date < today)
            {
                period.IsEnabled = false;
                period.ClosedReason = "پایان مهلت";
            }
            else
            {
                continue;
            }

            period.ClosedAtUtc = DateTime.UtcNow;
            period.UpdatedAtUtc = DateTime.UtcNow;
            changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Automatically closed {Count} organizational attitude survey period(s).",
                enabledPeriods.Count(x => !x.IsEnabled));
        }
    }
}