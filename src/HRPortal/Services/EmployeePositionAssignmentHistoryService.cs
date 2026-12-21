using HRPortal.Data;
using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Services;

/// <summary>
/// Captures immutable employee/position assignments for finalized organization
/// revisions. Records are deliberately independent of revision/employee foreign
/// keys, allowing the HR history report to survive later administrative cleanup.
/// </summary>
public static class EmployeePositionAssignmentHistoryService
{
    public static async Task BackfillMissingRevisionsAsync(HRPortalDbContext db)
    {
        var revisionIds = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized)
            .OrderBy(x => x.EffectiveDate).ThenBy(x => x.FinalizedAt).ThenBy(x => x.Id)
            .Select(x => x.Id)
            .ToListAsync();

        foreach (var revisionId in revisionIds)
            await CaptureRevisionAsync(db, revisionId);
    }

    public static async Task CaptureRevisionAsync(HRPortalDbContext db, int revisionId,
        DateTime? effectiveDateOverride = null, bool forceNewSnapshot = false)
    {
        if (!forceNewSnapshot &&
            await db.EmployeePositionAssignmentSnapshots.AnyAsync(x => x.RevisionId == revisionId))
            return;

        var revision = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.Id == revisionId && x.IsFinalized)
            .Select(x => new
            {
                x.Id,
                x.RevisionCode,
                x.Title,
                x.EffectiveDate,
                x.FinalizedAt
            })
            .FirstOrDefaultAsync();
        if (revision is null) return;

        var nodes = await db.OrganizationNodes.AsNoTracking()
            .Where(x => x.OrganizationStructureRevisionId == revisionId && x.IsActive)
            .Select(x => new
            {
                x.Code,
                x.Title,
                x.RankType,
                x.PositionHolderEmployeeId,
                x.AssignedEmployeeIdsCsv
            })
            .ToListAsync();

        var assignments = nodes
            .SelectMany(node => WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                    node.AssignedEmployeeIdsCsv, node.PositionHolderEmployeeId)
                .Select(employeeId => new
                {
                    EmployeeId = employeeId,
                    node.Code,
                    node.Title,
                    node.RankType
                }))
            .ToList();

        var employeeIds = assignments.Select(x => x.EmployeeId).Distinct().ToArray();
        var employees = employeeIds.Length == 0
            ? new Dictionary<int, (string PersonnelNumber, string FullName)>()
            : await db.Employees.AsNoTracking()
                .Where(x => employeeIds.Contains(x.Id))
                .Select(x => new
                {
                    x.Id,
                    x.PersonnelNumber,
                    FullName = x.FirstName + " " + x.LastName
                })
                .ToDictionaryAsync(
                    x => x.Id,
                    x => (x.PersonnelNumber, x.FullName));

        var capturedAt = DateTime.UtcNow;
        var batchId = Guid.NewGuid();
        var effectiveDate = effectiveDateOverride?.Date ?? revision.EffectiveDate.Date;
        var rows = new List<EmployeePositionAssignmentSnapshot>();
        foreach (var assignment in assignments)
        {
            employees.TryGetValue(assignment.EmployeeId, out var employee);
            rows.Add(new EmployeePositionAssignmentSnapshot
            {
                RevisionId = revision.Id,
                SnapshotBatchId = batchId,
                RevisionCodeSnapshot = revision.RevisionCode,
                RevisionTitleSnapshot = revision.Title,
                EffectiveDate = effectiveDate,
                FinalizedAtSnapshot = revision.FinalizedAt,
                EmployeeId = assignment.EmployeeId,
                PersonnelNumberSnapshot = employee.PersonnelNumber ?? $"شناسه {assignment.EmployeeId}",
                EmployeeNameSnapshot = string.IsNullOrWhiteSpace(employee.FullName)
                    ? $"کارمند با شناسه {assignment.EmployeeId}"
                    : employee.FullName,
                PositionCode = assignment.Code,
                PositionTitle = assignment.Title,
                RankType = assignment.RankType,
                CapturedAtUtc = capturedAt
            });
        }

        // Preserve vacant active positions in every snapshot so occupancy
        // metrics are based on the actual structure, not only occupied rows.
        foreach (var node in nodes.Where(node => !assignments.Any(a =>
                     string.Equals(a.Code, node.Code, StringComparison.OrdinalIgnoreCase))))
        {
            rows.Add(new EmployeePositionAssignmentSnapshot
            {
                RevisionId = revision.Id,
                SnapshotBatchId = batchId,
                RevisionCodeSnapshot = revision.RevisionCode,
                RevisionTitleSnapshot = revision.Title,
                EffectiveDate = effectiveDate,
                FinalizedAtSnapshot = revision.FinalizedAt,
                EmployeeId = null,
                PersonnelNumberSnapshot = "",
                EmployeeNameSnapshot = "",
                PositionCode = node.Code,
                PositionTitle = node.Title,
                RankType = node.RankType,
                CapturedAtUtc = capturedAt
            });
        }

        // Keep a marker row only when the structure itself has no active positions.
        if (rows.Count == 0)
        {
            rows.Add(new EmployeePositionAssignmentSnapshot
            {
                RevisionId = revision.Id,
                SnapshotBatchId = batchId,
                RevisionCodeSnapshot = revision.RevisionCode,
                RevisionTitleSnapshot = revision.Title,
                EffectiveDate = effectiveDate,
                FinalizedAtSnapshot = revision.FinalizedAt,
                EmployeeId = null,
                PersonnelNumberSnapshot = "",
                EmployeeNameSnapshot = "",
                PositionCode = "",
                PositionTitle = "",
                RankType = "",
                CapturedAtUtc = capturedAt
            });
        }

        db.EmployeePositionAssignmentSnapshots.AddRange(rows);
        await db.SaveChangesAsync();
    }
}
