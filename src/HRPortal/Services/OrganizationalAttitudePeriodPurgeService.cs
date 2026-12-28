using System.Data;
using HRPortal.Data;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Services;

public sealed class OrganizationalAttitudePeriodPurgeService(HRPortalDbContext db)
{
    public async Task<OrganizationalAttitudePeriodPurgeResult?> DeleteArchivedPeriodAsync(
        int periodId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var period = await db.OrganizationalAttitudePeriods
            .AsNoTracking()
            .Where(x => x.Id == periodId)
            .Select(x => new { x.Id, x.Code, x.Title, x.IsDeleted })
            .SingleOrDefaultAsync(cancellationToken);

        if (period is null)
            return null;

        if (!period.IsDeleted)
            throw new InvalidOperationException(
                "حذف قطعی فقط برای دوره‌هایی مجاز است که قبلاً به بایگانی منتقل شده‌اند.");

        var responseCount = await db.OrganizationalAttitudeResponses
            .CountAsync(x => x.PeriodId == periodId, cancellationToken);
        var extensionCount = await db.OrganizationalAttitudePeriodExtensions
            .CountAsync(x => x.PeriodId == periodId, cancellationToken);
        var sampleRowCount = await db.OrganizationalAttitudeSampleSizeRows
            .CountAsync(x => x.PeriodId == periodId, cancellationToken);

        // Responses must be removed before sample rows and the period because
        // their foreign keys intentionally preserve history with Restrict/SetNull.
        // Answer rows are deleted by the configured Response -> Answers cascade.
        await db.OrganizationalAttitudeResponses
            .Where(x => x.PeriodId == periodId)
            .ExecuteDeleteAsync(cancellationToken);

        await db.OrganizationalAttitudePeriodExtensions
            .Where(x => x.PeriodId == periodId)
            .ExecuteDeleteAsync(cancellationToken);

        await db.OrganizationalAttitudeSampleSizeRows
            .Where(x => x.PeriodId == periodId)
            .ExecuteDeleteAsync(cancellationToken);

        var deletedPeriods = await db.OrganizationalAttitudePeriods
            .Where(x => x.Id == periodId && x.IsDeleted)
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedPeriods != 1)
            throw new InvalidOperationException(
                "وضعیت بایگانی دوره در حین عملیات تغییر کرده است؛ هیچ تغییری ثبت نشد.");

        await transaction.CommitAsync(cancellationToken);

        return new OrganizationalAttitudePeriodPurgeResult(
            period.Id, period.Code, period.Title,
            responseCount, extensionCount, sampleRowCount);
    }
}

public sealed record OrganizationalAttitudePeriodPurgeResult(
    int PeriodId,
    string Code,
    string Title,
    int ResponseCount,
    int ExtensionCount,
    int SampleRowCount);
