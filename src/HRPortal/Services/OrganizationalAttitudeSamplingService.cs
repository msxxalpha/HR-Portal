using HRPortal.Data;
using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Services;

public sealed class OrganizationalAttitudeSamplingService(HRPortalDbContext db)
{
    public async Task<List<OrganizationalAttitudeUnitPopulation>> GetEligibleUnitsAsync(
        CancellationToken cancellationToken = default)
    {
        var today = MonthlyPerformanceService.NowIran().Date;
        var revision = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.EffectiveDate <= today)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.FinalizedAt)
            .ThenByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (revision is null)
            return [];

        var nodes = await db.OrganizationNodes.AsNoTracking()
            .Where(x => x.OrganizationStructureRevisionId == revision.Id && x.IsActive)
            .Select(x => new SamplingNode(
                x.Id, x.ParentId, x.Code, x.Title, x.RankType, x.SortOrder, x.AssignedEmployeeIdsCsv, x.PositionHolderEmployeeId))
            .ToListAsync(cancellationToken);

        if (nodes.Count == 0)
            return [];

        var byId = nodes.ToDictionary(x => x.Id);
        var childrenByParent = nodes.Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.Select(n => n.Id).ToList());

        // Sample units include CEO-level managements and presidencies, plus
        // management nodes directly beneath a deputy directorate.
        var roots = nodes
            .Where(node =>
                node.ParentId.HasValue &&
                byId.TryGetValue(node.ParentId.Value, out var parent) &&
                ((node.RankType == "ریاست" && parent.RankType == "مدیرعامل") ||
                 (node.RankType == "مدیریت" &&
                    (parent.RankType == "مدیرعامل" || parent.RankType == "معاونت"))))
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Title)
            .ToList();

        if (roots.Count == 0)
            return [];

        var employees = await db.Employees.AsNoTracking()
            .Where(x => x.Status == "فعال")
            .Select(x => new EmployeeAssignment(
                x.Id, x.OrganizationUnitId, x.OrganizationDepartmentId,
                x.OrganizationSectionId, x.OrganizationPositionId))
            .ToListAsync(cancellationToken);

        var results = new List<OrganizationalAttitudeUnitPopulation>();
        foreach (var root in roots)
        {
            var descendantIds = GetDescendantIds(root.Id, childrenByParent);
            var explicitlyAssignedIds = nodes
                .Where(x => descendantIds.Contains(x.Id))
                .SelectMany(x => WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                    x.AssignedEmployeeIdsCsv, x.PositionHolderEmployeeId))
                .ToHashSet();

            var population = employees.Count(employee =>
                explicitlyAssignedIds.Contains(employee.EmployeeId) ||
                employee.AssignmentNodeIds.Any(descendantIds.Contains));

            results.Add(new OrganizationalAttitudeUnitPopulation(
                root.Id, root.Code, root.Title, root.RankType, root.SortOrder,
                population, descendantIds));
        }

        return results;
    }

    public static OrganizationalAttitudeUnitPopulation? ResolveEmployeeUnit(
        Employee employee,
        IReadOnlyCollection<OrganizationalAttitudeUnitPopulation> units)
    {
        var assignmentNodeIds = new[]
        {
            employee.OrganizationUnitId,
            employee.OrganizationDepartmentId,
            employee.OrganizationSectionId,
            employee.OrganizationPositionId
        }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToHashSet();

        if (assignmentNodeIds.Count == 0)
            return null;

        var matches = units
            .Where(unit => unit.DescendantNodeIds.Overlaps(assignmentNodeIds))
            .ToList();

        return matches.Count == 1 ? matches[0] : null;
    }

    private static HashSet<int> GetDescendantIds(
        int rootId,
        IReadOnlyDictionary<int, List<int>> childrenByParent)
    {
        var result = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(rootId);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!result.Add(current))
                continue;

            if (!childrenByParent.TryGetValue(current, out var children))
                continue;

            foreach (var child in children)
                pending.Push(child);
        }

        return result;
    }

    private sealed record SamplingNode(
        int Id, int? ParentId, string Code, string Title, string RankType,
        int SortOrder, string? AssignedEmployeeIdsCsv, int? PositionHolderEmployeeId);

    private sealed record EmployeeAssignment(
        int EmployeeId, int? OrganizationUnitId, int? OrganizationDepartmentId,
        int? OrganizationSectionId, int? OrganizationPositionId)
    {
        public IEnumerable<int> AssignmentNodeIds =>
            new[] { OrganizationUnitId, OrganizationDepartmentId, OrganizationSectionId, OrganizationPositionId }
                .Where(x => x.HasValue).Select(x => x!.Value);
    }
}

public sealed record OrganizationalAttitudeUnitPopulation(
    int NodeId,
    string Code,
    string Title,
    string RankType,
    int SortOrder,
    int Population,
    HashSet<int> DescendantNodeIds);
