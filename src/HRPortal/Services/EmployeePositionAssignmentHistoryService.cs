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
        await BackfillReconstructedEventsAsync(db);
    }

// Legacy snapshot comparisons are explicitly marked reconstructed; CapturedAtUtc is not asserted as the real assignment-change time.
    public static async Task BackfillReconstructedEventsAsync(HRPortalDbContext db)
    {
        var snapshots = await db.EmployeePositionAssignmentSnapshots.AsNoTracking()
            .OrderBy(x => x.CapturedAtUtc).ThenBy(x => x.RevisionId)
            .ThenBy(x => x.EmployeeId).ThenBy(x => x.PositionCode).ToListAsync();
        var batches = snapshots
            .GroupBy(x => new { x.RevisionId, x.SnapshotBatchId })
            .Select(g => new SnapshotBatch(g.Key.RevisionId, g.Key.SnapshotBatchId,
                g.Max(x => x.CapturedAtUtc), g.First().EffectiveDate, g.First().RevisionCodeSnapshot,
                g.First().RevisionTitleSnapshot, g.ToList()))
            .OrderBy(x => x.CapturedAtUtc).ThenBy(x => x.RevisionId).ToList();

        var existingEvents = await db.EmployeePositionAssignmentEvents.AsNoTracking().ToListAsync();
        var pending = new List<EmployeePositionAssignmentEvent>();
        Dictionary<int, Dictionary<string, EmployeePositionAssignmentSnapshot>> previous =
            new(StringComparer.Ordinal);

        foreach (var batch in batches)
        {
            var current = batch.Rows.Where(x => x.EmployeeId.HasValue && !string.IsNullOrWhiteSpace(x.PositionCode))
                .GroupBy(x => x.EmployeeId!.Value)
                .ToDictionary(g => g.Key, g => g.GroupBy(x => x.PositionCode, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g2 => g2.Key, g2 => g2.First(), StringComparer.OrdinalIgnoreCase));

            foreach (var employeeId in previous.Keys.Union(current.Keys).Distinct())
            {
                var oldPositions = previous.GetValueOrDefault(employeeId)
                    ?? new Dictionary<string, EmployeePositionAssignmentSnapshot>(StringComparer.OrdinalIgnoreCase);
                var newPositions = current.GetValueOrDefault(employeeId)
                    ?? new Dictionary<string, EmployeePositionAssignmentSnapshot>(StringComparer.OrdinalIgnoreCase);
                var removed = oldPositions.Where(x => !newPositions.ContainsKey(x.Key)).Select(x => x.Value)
                    .OrderBy(x => x.PositionCode).ToList();
                var added = newPositions.Where(x => !oldPositions.ContainsKey(x.Key)).Select(x => x.Value)
                    .OrderBy(x => x.PositionCode).ToList();
                if (removed.Count == 0 && added.Count == 0) continue;

                var person = newPositions.Values.FirstOrDefault() ?? oldPositions.Values.FirstOrDefault();
                if (person is null) continue;

                void Add(string type, EmployeePositionAssignmentSnapshot? from, EmployeePositionAssignmentSnapshot? to)
                {
                    var fromCode = from?.PositionCode ?? "";
                    var toCode = to?.PositionCode ?? "";
                    // A live event captured during finalization can be a few seconds newer
                    // than its snapshot. Match that event before creating a reconstructed duplicate.
                    var exists = existingEvents.Any(e => e.RevisionId == batch.RevisionId &&
                        e.EmployeeId == employeeId && e.EventType == type &&
                        e.FromPositionCode == fromCode && e.ToPositionCode == toCode &&
                        Math.Abs((e.OccurredAtUtc - batch.CapturedAtUtc).TotalSeconds) <= 30);
                    if (exists) return;
                    var item = new EmployeePositionAssignmentEvent
                    {
                        RevisionId = batch.RevisionId, RevisionCodeSnapshot = batch.RevisionCode,
                        RevisionTitleSnapshot = batch.RevisionTitle, EffectiveDate = batch.EffectiveDate.Date,
                        OccurredAtUtc = batch.CapturedAtUtc, EmployeeId = employeeId,
                        PersonnelNumberSnapshot = person.PersonnelNumberSnapshot,
                        EmployeeNameSnapshot = person.EmployeeNameSnapshot, EventType = type,
                        FromPositionCode = fromCode, FromPositionTitle = from?.PositionTitle ?? "",
                        ToPositionCode = toCode, ToPositionTitle = to?.PositionTitle ?? "",
                        RankTypeSnapshot = to?.RankType ?? from?.RankType ?? "",
                        ActorUserName = "", IsReconstructed = true
                    };
                    pending.Add(item);
                    existingEvents.Add(item);
                }

                var paired = Math.Min(removed.Count, added.Count);
                for (var i = 0; i < paired; i++) Add("Transfer", removed[i], added[i]);
                for (var i = paired; i < added.Count; i++) Add("Assigned", null, added[i]);
                for (var i = paired; i < removed.Count; i++) Add("Unassigned", removed[i], null);
            }
            previous = current;
        }

        if (pending.Count > 0)
        {
            db.EmployeePositionAssignmentEvents.AddRange(pending);
            await db.SaveChangesAsync();
        }
    }

    private sealed record SnapshotBatch(int RevisionId, Guid SnapshotBatchId, DateTime CapturedAtUtc,
        DateTime EffectiveDate, string RevisionCode, string RevisionTitle,
        List<EmployeePositionAssignmentSnapshot> Rows);

    public static async Task CaptureAssignmentEventsAsync(HRPortalDbContext db, int revisionId, string? actorUserName)
    {
        if (await db.EmployeePositionAssignmentEvents.AnyAsync(x => x.RevisionId == revisionId)) return;
        var revision = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.Id == revisionId && x.IsFinalized)
            .Select(x => new { x.Id, x.RevisionCode, x.Title, x.EffectiveDate }).FirstOrDefaultAsync();
        if (revision is null) return;
        var previousId = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.Id != revisionId &&
                (x.EffectiveDate < revision.EffectiveDate || (x.EffectiveDate == revision.EffectiveDate && x.Id < revisionId)))
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.FinalizedAt).ThenByDescending(x => x.Id)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync();
        async Task<Dictionary<int,List<(string Code,string Title,string Rank)>>> Read(int? id)
        {
            if (!id.HasValue) return new();
            var nodes=await db.OrganizationNodes.AsNoTracking().Where(x=>x.OrganizationStructureRevisionId==id.Value&&x.IsActive)
                .Select(x=>new{x.Code,x.Title,x.RankType,x.PositionHolderEmployeeId,x.AssignedEmployeeIdsCsv}).ToListAsync();
            return nodes.SelectMany(n=>WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(n.AssignedEmployeeIdsCsv,n.PositionHolderEmployeeId)
                .Select(eid=>new{EmployeeId=eid,n.Code,n.Title,n.RankType})).GroupBy(x=>x.EmployeeId)
                .ToDictionary(g=>g.Key,g=>g.Select(x=>(x.Code,x.Title,x.RankType)).ToList());
        }
        var oldMap=await Read(previousId); var newMap=await Read(revisionId);
        var ids=oldMap.Keys.Union(newMap.Keys).Distinct().ToArray(); if(ids.Length==0)return;
        var people=await db.Employees.AsNoTracking().Where(x=>ids.Contains(x.Id))
            .Select(x=>new{x.Id,x.PersonnelNumber,Name=x.FirstName+" "+x.LastName}).ToDictionaryAsync(x=>x.Id);
        var now=DateTime.UtcNow; var events=new List<EmployeePositionAssignmentEvent>();
        foreach(var id in ids)
        {
            var oldList=oldMap.GetValueOrDefault(id)??[]; var newList=newMap.GetValueOrDefault(id)??[];
            var oldBy=oldList.ToDictionary(x=>x.Code,StringComparer.OrdinalIgnoreCase);
            var newBy=newList.ToDictionary(x=>x.Code,StringComparer.OrdinalIgnoreCase);
            var removed=oldBy.Where(x=>!newBy.ContainsKey(x.Key)).Select(x=>x.Value).OrderBy(x=>x.Code).ToList();
            var added=newBy.Where(x=>!oldBy.ContainsKey(x.Key)).Select(x=>x.Value).OrderBy(x=>x.Code).ToList();
            if(removed.Count==0&&added.Count==0)continue; people.TryGetValue(id,out var person);
            void Add(string type,(string Code,string Title,string Rank)? from,(string Code,string Title,string Rank)? to)
            { events.Add(new EmployeePositionAssignmentEvent{RevisionId=revision.Id,RevisionCodeSnapshot=revision.RevisionCode,
              RevisionTitleSnapshot=revision.Title,EffectiveDate=revision.EffectiveDate.Date,OccurredAtUtc=now,EmployeeId=id,
              PersonnelNumberSnapshot=person?.PersonnelNumber??$"شناسه {id}",
              EmployeeNameSnapshot=string.IsNullOrWhiteSpace(person?.Name)?$"کارمند با شناسه {id}":person.Name,
              EventType=type,FromPositionCode=from?.Code??"",FromPositionTitle=from?.Title??"",
              ToPositionCode=to?.Code??"",ToPositionTitle=to?.Title??"",RankTypeSnapshot=to?.Rank??from?.Rank??"",
              ActorUserName=actorUserName??"",IsReconstructed=false}); }
            var paired=Math.Min(removed.Count,added.Count);
            for(var i=0;i<paired;i++)Add("Transfer",removed[i],added[i]);
            for(var i=paired;i<added.Count;i++)Add("Assigned",null,added[i]);
            for(var i=paired;i<removed.Count;i++)Add("Unassigned",removed[i],null);
        }
        if(events.Count>0){db.EmployeePositionAssignmentEvents.AddRange(events);await db.SaveChangesAsync();}
    }

    public static async Task CaptureCurrentRevisionChangeAsync(HRPortalDbContext db, int revisionId,
        string? actorUserName, DateTime? effectiveDateOverride = null)
    {
        var previousBatchId = await db.EmployeePositionAssignmentSnapshots.AsNoTracking()
            .Where(x => x.RevisionId == revisionId)
            .GroupBy(x => x.SnapshotBatchId)
            .Select(g => new { BatchId = g.Key, CapturedAt = g.Max(x => x.CapturedAtUtc) })
            .OrderByDescending(x => x.CapturedAt)
            .Select(x => (Guid?)x.BatchId)
            .FirstOrDefaultAsync();

        await CaptureRevisionAsync(db, revisionId, effectiveDateOverride, forceNewSnapshot: true);
        var latestBatch = await db.EmployeePositionAssignmentSnapshots.AsNoTracking()
            .Where(x => x.RevisionId == revisionId)
            .GroupBy(x => x.SnapshotBatchId)
            .Select(g => new { BatchId = g.Key, CapturedAt = g.Max(x => x.CapturedAtUtc) })
            .OrderByDescending(x => x.CapturedAt)
            .FirstOrDefaultAsync();
        if (latestBatch is null || latestBatch.BatchId == previousBatchId) return;

        var revision = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.Id == revisionId)
            .Select(x => new { x.RevisionCode, x.Title, x.EffectiveDate })
            .FirstOrDefaultAsync();
        if (revision is null) return;

        var oldRows = previousBatchId.HasValue
            ? await db.EmployeePositionAssignmentSnapshots.AsNoTracking()
                .Where(x => x.SnapshotBatchId == previousBatchId.Value).ToListAsync()
            : new List<EmployeePositionAssignmentSnapshot>();
        var newRows = await db.EmployeePositionAssignmentSnapshots.AsNoTracking()
            .Where(x => x.SnapshotBatchId == latestBatch.BatchId).ToListAsync();

        Dictionary<int, Dictionary<string, EmployeePositionAssignmentSnapshot>> Map(
            List<EmployeePositionAssignmentSnapshot> rows) =>
            rows.Where(x => x.EmployeeId.HasValue && !string.IsNullOrWhiteSpace(x.PositionCode))
                .GroupBy(x => x.EmployeeId!.Value)
                .ToDictionary(g => g.Key, g => g.GroupBy(x => x.PositionCode, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g2 => g2.Key, g2 => g2.First(), StringComparer.OrdinalIgnoreCase));

        var oldMap = Map(oldRows);
        var newMap = Map(newRows);
        var existing = await db.EmployeePositionAssignmentEvents.AsNoTracking()
            .Where(x => x.RevisionId == revisionId).ToListAsync();
        var pending = new List<EmployeePositionAssignmentEvent>();
        foreach (var employeeId in oldMap.Keys.Union(newMap.Keys).Distinct())
        {
            var oldPositions = oldMap.GetValueOrDefault(employeeId)
                ?? new Dictionary<string, EmployeePositionAssignmentSnapshot>(StringComparer.OrdinalIgnoreCase);
            var newPositions = newMap.GetValueOrDefault(employeeId)
                ?? new Dictionary<string, EmployeePositionAssignmentSnapshot>(StringComparer.OrdinalIgnoreCase);
            var removed = oldPositions.Where(x => !newPositions.ContainsKey(x.Key)).Select(x => x.Value)
                .OrderBy(x => x.PositionCode).ToList();
            var added = newPositions.Where(x => !oldPositions.ContainsKey(x.Key)).Select(x => x.Value)
                .OrderBy(x => x.PositionCode).ToList();
            var person = newPositions.Values.FirstOrDefault() ?? oldPositions.Values.FirstOrDefault();
            if (person is null) continue;

            void Add(string type, EmployeePositionAssignmentSnapshot? from, EmployeePositionAssignmentSnapshot? to)
            {
                var fromCode = from?.PositionCode ?? "";
                var toCode = to?.PositionCode ?? "";
                if (existing.Any(e => e.EmployeeId == employeeId && e.EventType == type &&
                    e.FromPositionCode == fromCode && e.ToPositionCode == toCode &&
                    Math.Abs((e.OccurredAtUtc - latestBatch.CapturedAt).TotalSeconds) <= 30)) return;
                pending.Add(new EmployeePositionAssignmentEvent
                {
                    RevisionId = revisionId, RevisionCodeSnapshot = revision.RevisionCode,
                    RevisionTitleSnapshot = revision.Title,
                    EffectiveDate = (effectiveDateOverride?.Date ?? revision.EffectiveDate.Date),
                    OccurredAtUtc = latestBatch.CapturedAt, EmployeeId = employeeId,
                    PersonnelNumberSnapshot = person.PersonnelNumberSnapshot,
                    EmployeeNameSnapshot = person.EmployeeNameSnapshot, EventType = type,
                    FromPositionCode = fromCode, FromPositionTitle = from?.PositionTitle ?? "",
                    ToPositionCode = toCode, ToPositionTitle = to?.PositionTitle ?? "",
                    RankTypeSnapshot = to?.RankType ?? from?.RankType ?? "",
                    ActorUserName = actorUserName ?? "", IsReconstructed = false
                });
            }

            var paired = Math.Min(removed.Count, added.Count);
            for (var i = 0; i < paired; i++) Add("Transfer", removed[i], added[i]);
            for (var i = paired; i < added.Count; i++) Add("Assigned", null, added[i]);
            for (var i = paired; i < removed.Count; i++) Add("Unassigned", removed[i], null);
        }
        if (pending.Count > 0)
        {
            db.EmployeePositionAssignmentEvents.AddRange(pending);
            await db.SaveChangesAsync();
        }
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
