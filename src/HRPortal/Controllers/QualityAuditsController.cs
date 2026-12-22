using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace HRPortal.Controllers;

[Authorize]
public class QualityAuditsController(HRPortalDbContext db, AuditService audit) : Controller
{
    private static readonly string[] ManagementRanks = ["مدیریت", "ریاست"];
    private static readonly (string Key, string Title)[] SixMRoots =
    [
        ("Men", "نیروی انسانی (Men)"),
        ("Method", "روش (Method)"),
        ("Machine", "ماشین‌آلات (Machine)"),
        ("Material", "مواد (Material)"),
        ("Milieu", "محیط (Milieu)"),
        ("Measurement", "اندازه‌گیری (Measurement)")
    ];

    private int? ActorId => int.TryParse(User.FindFirst("EmployeeId")?.Value, out var id) ? id : null;
    private bool IsAdmin => User.HasClaim("IsAdmin", "1");
    private static DateTime NowIran() => MonthlyPerformanceService.NowIran();

    private async Task<int?> CurrentRevisionIdAsync()
    {
        var effectiveOn = NowIran().Date;
        return await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.EffectiveDate <= effectiveOn)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.FinalizedAt).ThenByDescending(x => x.Id)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync();
    }

    private async Task<List<OrganizationNode>> CurrentNodesAsync()
    {
        var revisionId = await CurrentRevisionIdAsync();
        if (!revisionId.HasValue) return [];
        return await db.OrganizationNodes.AsNoTracking()
            .Where(x => x.OrganizationStructureRevisionId == revisionId.Value && x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
    }

    private async Task<List<int>> ActiveStructureEmployeeIdsAsync()
    {
        var nodes = await CurrentNodesAsync();
        var ids = nodes.SelectMany(x => WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                x.AssignedEmployeeIdsCsv, x.PositionHolderEmployeeId))
            .Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await db.Employees.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.Status == "فعال")
            .Select(x => x.Id).ToListAsync();
    }

    private async Task<List<QualityAuditEmployeeOption>> ActiveStructureEmployeesAsync()
    {
        var nodes = await CurrentNodesAsync();
        var nodeByEmployee = new Dictionary<int, string>();
        foreach (var node in nodes)
        foreach (var employeeId in WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                     node.AssignedEmployeeIdsCsv, node.PositionHolderEmployeeId))
            nodeByEmployee.TryAdd(employeeId, node.Title);

        var ids = nodeByEmployee.Keys.ToArray();
        if (ids.Length == 0) return [];
        var employees = await db.Employees.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.Status == "فعال")
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .ToListAsync();
        return employees.Select(x => new QualityAuditEmployeeOption
        {
            Id = x.Id, PersonnelNumber = x.PersonnelNumber,
            FullName = (x.FirstName + " " + x.LastName).Trim(),
            PositionTitle = nodeByEmployee.GetValueOrDefault(x.Id, "")
        }).ToList();
    }

    private async Task<List<QualityAuditEmployeeOption>> ManagementEmployeesAsync()
    {
        var nodes = (await CurrentNodesAsync())
            .Where(x => ManagementRanks.Contains(x.RankType?.Trim() ?? "", StringComparer.OrdinalIgnoreCase))
            .ToList();
        var positionByEmployee = new Dictionary<int, string>();
        foreach (var node in nodes)
        foreach (var employeeId in WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                     node.AssignedEmployeeIdsCsv, node.PositionHolderEmployeeId))
            positionByEmployee.TryAdd(employeeId, node.Title);
        var ids = positionByEmployee.Keys.ToArray();
        if (ids.Length == 0) return [];
        var employees = await db.Employees.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.Status == "فعال")
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName).ToListAsync();
        return employees.Select(x => new QualityAuditEmployeeOption
        {
            Id = x.Id,
            PersonnelNumber = x.PersonnelNumber,
            FullName = (x.FirstName + " " + x.LastName).Trim(),
            PositionTitle = positionByEmployee.GetValueOrDefault(x.Id, "")
        }).ToList();
    }

    private async Task<List<QualityAuditEmployeeOption>> SubordinatesAsync(int managerEmployeeId)
    {
        var nodes = await CurrentNodesAsync();
        var managerPositionIds = nodes
            .Where(x => WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                x.AssignedEmployeeIdsCsv, x.PositionHolderEmployeeId).Contains(managerEmployeeId))
            .Select(x => x.Id).ToHashSet();
        if (managerPositionIds.Count == 0) return [];

        var childrenByParent = nodes.Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.Select(n => n.Id).ToList());
        var descendants = new HashSet<int>();
        var pending = new Queue<int>(managerPositionIds);
        while (pending.Count > 0)
        {
            var parentId = pending.Dequeue();
            if (!childrenByParent.TryGetValue(parentId, out var children)) continue;
            foreach (var childId in children)
                if (descendants.Add(childId)) pending.Enqueue(childId);
        }

        var subordinateIds = nodes.Where(x => descendants.Contains(x.Id))
            .SelectMany(x => WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                x.AssignedEmployeeIdsCsv, x.PositionHolderEmployeeId))
            .Where(x => x != managerEmployeeId).Distinct().ToArray();
        if (subordinateIds.Length == 0) return [];
        var positionByEmployee = new Dictionary<int, string>();
        foreach (var node in nodes.Where(x => descendants.Contains(x.Id)))
        foreach (var id in WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                     node.AssignedEmployeeIdsCsv, node.PositionHolderEmployeeId))
            if (id != managerEmployeeId) positionByEmployee.TryAdd(id, node.Title);
        var employees = await db.Employees.AsNoTracking()
            .Where(x => subordinateIds.Contains(x.Id) && x.Status == "فعال")
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName).ToListAsync();
        return employees.Select(x => new QualityAuditEmployeeOption
        {
            Id = x.Id, PersonnelNumber = x.PersonnelNumber,
            FullName = (x.FirstName + " " + x.LastName).Trim(),
            PositionTitle = positionByEmployee.GetValueOrDefault(x.Id, "")
        }).ToList();
    }

    private async Task<QualityAuditTask?> GetPendingTaskAsync(int taskId, int actorId, string taskType)
    {
        return await db.QualityAuditTasks
            .Include(x => x.Nonconformity).ThenInclude(x => x.Period).ThenInclude(x => x.AuditType)
            .Include(x => x.Nonconformity).ThenInclude(x => x.Process)
            .Include(x => x.Nonconformity).ThenInclude(x => x.OrganizationNode)
            .Include(x => x.Nonconformity).ThenInclude(x => x.Reference)
            .Include(x => x.Nonconformity).ThenInclude(x => x.Clause)
            .Include(x => x.Nonconformity).ThenInclude(x => x.ResponsibleEmployee)
            .Include(x => x.Nonconformity).ThenInclude(x => x.SubmittedByEmployee)
            .FirstOrDefaultAsync(x => x.Id == taskId && x.AssignedEmployeeId == actorId &&
                x.TaskType == taskType && x.Status == "Pending" && !x.Nonconformity.IsDeleted);
    }

    private async Task AddHistoryAsync(QualityAuditNonconformity nc, int? actorId, string action,
        string from, string to, string? comment = null)
    {
        db.QualityAuditHistories.Add(new QualityAuditHistory
        {
            NonconformityId = nc.Id, ActorEmployeeId = actorId, Action = action,
            FromStatus = from, ToStatus = to,
            Comment = string.IsNullOrWhiteSpace(comment) ? null :
                (comment.Trim().Length > 2000 ? comment.Trim()[..2000] : comment.Trim()),
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private const int MaxNonconformityAttachmentCount = 10;
    private const long MaxNonconformityAttachmentBytes = 25L * 1024 * 1024;
    private const long MaxSingleNonconformityAttachmentBytes = 10L * 1024 * 1024;
    private static readonly HashSet<string> AllowedNonconformityAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".png", ".jpg", ".jpeg", ".gif", ".txt", ".csv"
    };

    private static string NormalizeExampleTitle(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormKC).Trim();
        return string.Join(" ", normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();
    }

    private async Task<List<string>> LoadNonconformityExampleTitlesAsync(int nonconformityId) =>
        await db.QualityAuditNonconformityExamples.AsNoTracking()
            .Where(x => x.NonconformityId == nonconformityId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .Select(x => x.Example.Title).ToListAsync();

    private async Task<List<string>> LoadNonconformityExampleSuggestionsAsync(string? term = null)
    {
        var query = db.QualityAuditExampleCatalogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(term))
            query = query.Where(x => x.Title.Contains(term.Trim()));
        return await query.OrderBy(x => x.Title).Select(x => x.Title).Take(20).ToListAsync();
    }

    private async Task<List<QualityAuditAttachmentInfo>> LoadNonconformityAttachmentsAsync(int nonconformityId) =>
        await db.QualityAuditAttachments.AsNoTracking()
            .Where(x => x.NonconformityId == nonconformityId)
            .OrderByDescending(x => x.UploadedAtUtc)
            .Select(x => new QualityAuditAttachmentInfo
            {
                Id = x.Id, OriginalFileName = x.OriginalFileName, ContentType = x.ContentType,
                FileSize = x.FileSize, UploadedAtUtc = x.UploadedAtUtc
            }).ToListAsync();

    private void ValidateNonconformityAttachments(List<IFormFile>? files, int existingCount, long existingBytes)
    {
        var uploads = files?.Where(x => x is not null && x.Length > 0).ToList() ?? [];
        if (existingCount + uploads.Count > MaxNonconformityAttachmentCount)
            ModelState.AddModelError("Attachments", $"حداکثر {MaxNonconformityAttachmentCount} فایل برای هر عدم انطباق قابل نگهداری است.");

        long totalBytes = existingBytes;
        foreach (var file in uploads)
        {
            var extension = Path.GetExtension(file.FileName);
            if (!AllowedNonconformityAttachmentExtensions.Contains(extension))
                ModelState.AddModelError("Attachments", $"قالب فایل «{Path.GetFileName(file.FileName)}» مجاز نیست.");
            if (file.Length > MaxSingleNonconformityAttachmentBytes)
                ModelState.AddModelError("Attachments", "حجم هر فایل نباید بیشتر از ۱۰ مگابایت باشد.");
            totalBytes += file.Length;
        }

        if (totalBytes > MaxNonconformityAttachmentBytes)
            ModelState.AddModelError("Attachments", "مجموع حجم پیوست‌های هر عدم انطباق نباید بیشتر از ۲۵ مگابایت باشد.");
    }

    private static string SafeAttachmentFileName(string fileName, string extension)
    {
        var originalName = Path.GetFileName((fileName ?? "").Replace('\\', '/'));
        originalName = new string(originalName.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(originalName)) originalName = "attachment" + extension;
        return originalName.Length > 255 ? originalName[^255..] : originalName;
    }

    private static string AttachmentContentType(string extension) => extension.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".ppt" => "application/vnd.ms-powerpoint",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".txt" => "text/plain",
        ".csv" => "text/csv",
        _ => "application/octet-stream"
    };

    [HttpGet, Authorize(Policy = "QualityAudits.View")]
    public async Task<IActionResult> Dashboard()
    {
        var actorId = ActorId;
        var periods = await db.QualityAuditPeriods.AsNoTracking()
            .Include(x => x.AuditType).OrderByDescending(x => x.StartDate).Take(8).ToListAsync();
        IQueryable<QualityAuditNonconformity> query = db.QualityAuditNonconformities.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Include(x => x.Period).Include(x => x.Process)
            .Include(x => x.ResponsibleEmployee);
        var canViewAll = IsAdmin || User.HasClaim("Permission", "QualityAudits.Manage") ||
                         User.HasClaim("Permission", "QualityAudits.Reports");
        if (!canViewAll && actorId.HasValue)
            query = query.Where(x => x.SubmittedByEmployeeId == actorId.Value ||
                x.ResponsibleEmployeeId == actorId.Value || x.DelegatedToEmployeeId == actorId.Value);
        var latest = await query.OrderByDescending(x => x.CreatedAtUtc).Take(10).ToListAsync();
        var vm = new QualityAuditDashboardVm
        {
            ActivePeriodCount = await db.QualityAuditPeriods.CountAsync(x => x.Status == QualityAuditPeriodStatuses.Active),
            ProcessCount = await db.QualityAuditProcesses.CountAsync(x => x.IsActive),
            OpenNonconformityCount = await db.QualityAuditNonconformities.CountAsync(x =>
                !x.IsDeleted && x.Status != QualityAuditNonconformityStatuses.PlanSubmitted),
            SubmittedPlanCount = await db.QualityAuditNonconformities.CountAsync(x =>
                !x.IsDeleted && x.Status == QualityAuditNonconformityStatuses.PlanSubmitted),
            RecentPeriods = periods,
            RecentNonconformities = latest,
            MyPendingTaskCount = actorId.HasValue
                ? await db.QualityAuditTasks.CountAsync(x => x.AssignedEmployeeId == actorId.Value && x.Status == "Pending" && !x.Nonconformity.IsDeleted)
                : 0
        };
        return View(vm);
    }

    // -------------------- Process map --------------------

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> ProcessMap()
    {
        var rows = await db.QualityAuditProcesses.AsNoTracking()
            .OrderBy(x => x.Level).ThenBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        ViewBag.Processes = rows;
        return View(rows);
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProcess(int id, string? title, string? processType,
        string? description, int level, int? parentProcessId, int sortOrder)
    {
        title = (title ?? "").Trim();
        processType = (processType ?? "").Trim();
        if (title.Length == 0 || processType.Length == 0 || level is < 0 or > 4)
        {
            TempData["Error"] = "عنوان، نوع و سطح فرایند از صفر تا چهار الزامی است.";
            return RedirectToAction(nameof(ProcessMap));
        }
        if (parentProcessId == id && id > 0)
        {
            TempData["Error"] = "فرایند نمی‌تواند والد خودش باشد.";
            return RedirectToAction(nameof(ProcessMap));
        }
        if (parentProcessId.HasValue)
        {
            var parent = await db.QualityAuditProcesses.FirstOrDefaultAsync(x => x.Id == parentProcessId.Value);
            if (parent is null)
            {
                TempData["Error"] = "فرایند والد یافت نشد.";
                return RedirectToAction(nameof(ProcessMap));
            }
            var cursor = parent;
            var visited = new HashSet<int>();
            while (cursor is not null && visited.Add(cursor.Id))
            {
                if (cursor.Id == id && id > 0)
                {
                    TempData["Error"] = "این انتخاب باعث ایجاد حلقه در نقشه فرایندی می‌شود.";
                    return RedirectToAction(nameof(ProcessMap));
                }
                cursor = cursor.ParentProcessId.HasValue
                    ? await db.QualityAuditProcesses.FirstOrDefaultAsync(x => x.Id == cursor.ParentProcessId.Value)
                    : null;
            }
        }

        QualityAuditProcess entity;
        if (id == 0)
        {
            entity = new QualityAuditProcess();
            db.QualityAuditProcesses.Add(entity);
        }
        else
        {
            entity = await db.QualityAuditProcesses.FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("فرایند انتخاب‌شده یافت نشد.");
        }
        entity.Title = title;
        entity.ProcessType = processType;
        entity.Description = (description ?? "").Trim();
        entity.Level = level;
        entity.ParentProcessId = parentProcessId;
        entity.SortOrder = sortOrder;
        entity.IsActive = true;
        await db.SaveChangesAsync();
        await audit.WriteAsync(id == 0 ? "ایجاد فرایند نقشه ممیزی" : "ویرایش فرایند نقشه ممیزی",
            "QualityAuditProcess", entity.Id.ToString(), entity.Title);
        TempData["Success"] = "اطلاعات فرایند ذخیره شد.";
        return RedirectToAction(nameof(ProcessMap));
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateProcess(int id)
    {
        var item = await db.QualityAuditProcesses.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        if (await db.QualityAuditProcessAssignments.AnyAsync(x => x.ProcessId == id) ||
            await db.QualityAuditNonconformities.AnyAsync(x => x.ProcessId == id))
        {
            item.IsActive = false;
            await db.SaveChangesAsync();
            TempData["Success"] = "این فرایند سابقه ممیزی دارد و برای حفظ سوابق، غیرفعال شد.";
        }
        else
        {
            item.IsActive = false;
            await db.SaveChangesAsync();
            TempData["Success"] = "فرایند غیرفعال شد.";
        }
        await audit.WriteAsync("غیرفعال‌سازی فرایند نقشه ممیزی", "QualityAuditProcess", id.ToString(), item.Title);
        return RedirectToAction(nameof(ProcessMap));
    }

    // -------------------- Audit types and standards --------------------

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> AuditTypes()
    {
        return View(await db.QualityAuditTypes.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync());
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAuditType(int id, string? code, string? title, int sortOrder)
    {
        code = (code ?? "").Trim();
        title = (title ?? "").Trim();
        if (code.Length == 0 || title.Length == 0)
        {
            TempData["Error"] = "کد و عنوان نوع ممیزی الزامی است.";
            return RedirectToAction(nameof(AuditTypes));
        }
        if (await db.QualityAuditTypes.AnyAsync(x => x.Id != id && x.Code == code))
        {
            TempData["Error"] = "این کد نوع ممیزی تکراری است.";
            return RedirectToAction(nameof(AuditTypes));
        }
        var item = id == 0 ? new QualityAuditType() :
            await db.QualityAuditTypes.FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new InvalidOperationException("نوع ممیزی یافت نشد.");
        item.Code = code; item.Title = title; item.SortOrder = sortOrder; item.IsActive = true;
        if (id == 0) db.QualityAuditTypes.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync("ثبت نوع ممیزی", "QualityAuditType", item.Id.ToString(), item.Title);
        TempData["Success"] = "نوع ممیزی ذخیره شد.";
        return RedirectToAction(nameof(AuditTypes));
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateAuditType(int id)
    {
        var item = await db.QualityAuditTypes.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        if (await db.QualityAuditPeriods.AnyAsync(x => x.AuditTypeId == id))
        {
            item.IsActive = false;
            TempData["Success"] = "نوع ممیزی سابقه دارد؛ برای حفظ سوابق غیرفعال شد.";
        }
        else
        {
            item.IsActive = false;
            TempData["Success"] = "نوع ممیزی غیرفعال شد.";
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی نوع ممیزی", "QualityAuditType", id.ToString(), item.Title);
        return RedirectToAction(nameof(AuditTypes));
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> References(int? referenceId = null)
    {
        var vm = new QualityAuditReferenceAdminVm
        {
            References = await db.QualityAuditReferences.AsNoTracking()
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync(),
            Clauses = await db.QualityAuditClauses.AsNoTracking()
                .Where(x => !referenceId.HasValue || x.ReferenceId == referenceId.Value)
                .Include(x => x.Reference).OrderBy(x => x.ReferenceId).ThenBy(x => x.SortOrder).ThenBy(x => x.ClauseCode).ToListAsync(),
            SelectedReferenceId = referenceId
        };
        return View(vm);
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReference(int id, string? code, string? title, int sortOrder)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        title = (title ?? "").Trim();
        if (code.Length == 0 || title.Length == 0 ||
            await db.QualityAuditReferences.AnyAsync(x => x.Id != id && x.Code == code))
        {
            TempData["Error"] = "کد و عنوان مرجع الزامی است و کد نباید تکراری باشد.";
            return RedirectToAction(nameof(References));
        }
        var item = id == 0 ? new QualityAuditReference() :
            await db.QualityAuditReferences.FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new InvalidOperationException("مرجع استاندارد یافت نشد.");
        item.Code = code; item.Title = title; item.SortOrder = sortOrder; item.IsActive = true;
        if (id == 0) db.QualityAuditReferences.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync("ثبت مرجع ممیزی", "QualityAuditReference", item.Id.ToString(), item.Title);
        TempData["Success"] = "مرجع استاندارد ذخیره شد.";
        return RedirectToAction(nameof(References), new { referenceId = item.Id });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveClause(int id, int referenceId, string? clauseCode, string? title, int sortOrder)
    {
        clauseCode = (clauseCode ?? "").Trim();
        title = (title ?? "").Trim();
        if (!await db.QualityAuditReferences.AnyAsync(x => x.Id == referenceId) ||
            clauseCode.Length == 0 ||
            await db.QualityAuditClauses.AnyAsync(x => x.Id != id && x.ReferenceId == referenceId && x.ClauseCode == clauseCode))
        {
            TempData["Error"] = "مرجع معتبر و شماره بند یکتا الزامی است.";
            return RedirectToAction(nameof(References), new { referenceId });
        }
        var item = id == 0 ? new QualityAuditClause() :
            await db.QualityAuditClauses.FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new InvalidOperationException("بند انتخاب‌شده یافت نشد.");
        item.ReferenceId = referenceId; item.ClauseCode = clauseCode;
        item.Title = title; item.SortOrder = sortOrder; item.IsActive = true;
        if (id == 0) db.QualityAuditClauses.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync("ثبت بند مرجع ممیزی", "QualityAuditClause", item.Id.ToString(),
            (await db.QualityAuditReferences.Where(x => x.Id == referenceId).Select(x => x.Title).FirstAsync()) + " / " + clauseCode);
        TempData["Success"] = "بند مرجع ذخیره شد.";
        return RedirectToAction(nameof(References), new { referenceId });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateClause(int id)
    {
        var item = await db.QualityAuditClauses.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی بند مرجع ممیزی", "QualityAuditClause", id.ToString(), item.ClauseCode);
        return RedirectToAction(nameof(References), new { referenceId = item.ReferenceId });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateReference(int id)
    {
        var item = await db.QualityAuditReferences.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی مرجع ممیزی", "QualityAuditReference", id.ToString(), item.Title);
        return RedirectToAction(nameof(References));
    }

    // -------------------- Audit period wizard --------------------

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> Periods()
    {
        var rows = await db.QualityAuditPeriods.AsNoTracking()
            .Include(x => x.AuditType).Include(x => x.Members).Include(x => x.ProcessAssignments)
            .OrderByDescending(x => x.StartDate).ThenByDescending(x => x.Id).ToListAsync();
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> CreatePeriod()
    {
        ViewBag.AuditTypes = await db.QualityAuditTypes.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.SortOrder).ToListAsync();
        return View(new QualityAuditPeriod());
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> EditPeriod(int id)
    {
        var period = await db.QualityAuditPeriods.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();
        ViewBag.AuditTypes = await db.QualityAuditTypes.AsNoTracking()
            .Where(x => x.IsActive || x.Id == period.AuditTypeId).OrderBy(x => x.SortOrder).ToListAsync();
        return View("CreatePeriod", period);
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePeriodBasics(int id, string? title, int auditTypeId,
        string? startDateJalali, string? endDateJalali)
    {
        var validAuditType = await db.QualityAuditTypes.AnyAsync(x => x.Id == auditTypeId && x.IsActive);
        if (!validAuditType && id > 0)
            validAuditType = await db.QualityAuditPeriods.AnyAsync(x => x.Id == id && x.AuditTypeId == auditTypeId);

        if ((!ActorId.HasValue && !IsAdmin) || string.IsNullOrWhiteSpace(title) ||
            !PersianDateService.TryParse(startDateJalali, out var startDate) ||
            !PersianDateService.TryParse(endDateJalali, out var endDate) ||
            endDate.Date < startDate.Date || !validAuditType)
        {
            TempData["Error"] = "عنوان، نوع ممیزی و تاریخ‌های شمسی معتبر را وارد کنید؛ تاریخ پایان نباید قبل از شروع باشد.";
            if (id == 0) return RedirectToAction(nameof(CreatePeriod));
            return RedirectToAction(nameof(EditPeriod), new { id });
        }

        var actor = ActorId.HasValue
            ? await db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == ActorId.Value)
            : null;
        if (actor is null && !IsAdmin) return Forbid();

        var creatorName = actor is not null
            ? (actor.FirstName + " " + actor.LastName).Trim()
            : User.FindFirst("AdminDisplayName")?.Value ?? User.Identity?.Name ?? "مدیر سامانه";

        QualityAuditPeriod item;
        if (id == 0)
        {
            item = new QualityAuditPeriod
            {
                CreatedByEmployeeId = actor?.Id,
                CreatedByName = creatorName,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.QualityAuditPeriods.Add(item);
        }
        else
        {
            item = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("دوره ممیزی یافت نشد.");
            if (item.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();
            var hasOutOfRangeAssignment = await db.QualityAuditProcessAssignments.AnyAsync(x =>
                x.PeriodId == id &&
                (x.StartDate < startDate.Date || x.EndDate > endDate.Date));
            if (hasOutOfRangeAssignment)
            {
                TempData["Error"] = "بازه جدید دوره با زمان‌بندی فرایندهای تخصیص‌یافته سازگار نیست؛ ابتدا زمان‌بندی فرایندها را اصلاح کنید.";
                return RedirectToAction(nameof(EditPeriod), new { id });
            }
        }

        item.Title = title.Trim();
        item.AuditTypeId = auditTypeId;
        item.StartDate = startDate.Date;
        item.EndDate = endDate.Date;
        if (id == 0) item.Status = QualityAuditPeriodStatuses.Draft;

        await db.SaveChangesAsync();
        await audit.WriteAsync(id == 0 ? "ایجاد پیش‌نویس دوره ممیزی" : "ویرایش اطلاعات دوره ممیزی",
            "QualityAuditPeriod", item.Id.ToString(), item.Title);

        if (id == 0)
            return RedirectToAction(nameof(PeriodMembers), new { id = item.Id });
        return RedirectToAction(nameof(PeriodMembers), new { id = item.Id });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> PeriodMembers(int id)
    {
        var period = await db.QualityAuditPeriods.AsNoTracking()
            .Include(x => x.AuditType).Include(x => x.Members).ThenInclude(x => x.Employee)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return RedirectToAction(nameof(Periods));
        return View(new QualityAuditPeriodMembersVm
        {
            Period = period,
            Members = period.Members.OrderByDescending(x => x.IsLeadAuditor).ThenBy(x => x.Id).ToList(),
            Employees = await ActiveStructureEmployeesAsync(),
            NewMember = new QualityAuditPeriodMember()
        });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPeriodMember(int periodId, int? employeeId,
        string? externalFirstName, string? externalLastName, bool isLeadAuditor)
    {
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();

        var member = new QualityAuditPeriodMember { PeriodId = periodId, IsLeadAuditor = isLeadAuditor };
        if (employeeId.HasValue)
        {
            var activeIds = await ActiveStructureEmployeeIdsAsync();
            var employee = await db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == employeeId.Value && x.Status == "فعال" && activeIds.Contains(x.Id));
            if (employee is null)
            {
                TempData["Error"] = "ممیز انتخاب‌شده در نسخه فعال ساختار سازمانی، کارمند فعال نیست.";
                return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
            }
            if (await db.QualityAuditPeriodMembers.AnyAsync(x => x.PeriodId == periodId && x.EmployeeId == employeeId))
            {
                TempData["Error"] = "این کارمند قبلاً به تیم ممیزی اضافه شده است.";
                return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
            }
            member.EmployeeId = employee.Id;
        }
        else
        {
            member.ExternalFirstName = (externalFirstName ?? "").Trim();
            member.ExternalLastName = (externalLastName ?? "").Trim();
            if (member.ExternalFirstName.Length == 0 || member.ExternalLastName.Length == 0)
            {
                TempData["Error"] = "برای ممیز خارج از ساختار، نام و نام خانوادگی الزامی است.";
                return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
            }
        }
        if (isLeadAuditor)
        {
            var currentLeads = await db.QualityAuditPeriodMembers.Where(x => x.PeriodId == periodId && x.IsLeadAuditor).ToListAsync();
            foreach (var current in currentLeads) current.IsLeadAuditor = false;
        }
        db.QualityAuditPeriodMembers.Add(member);
        await db.SaveChangesAsync();
        await audit.WriteAsync("افزودن عضو تیم ممیزی", "QualityAuditPeriodMember", member.Id.ToString(),
            member.EmployeeId?.ToString() ?? (member.ExternalFirstName + " " + member.ExternalLastName));
        TempData["Success"] = "عضو تیم ممیزی اضافه شد.";
        return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLeadAuditor(int periodId, int memberId)
    {
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();
        var members = await db.QualityAuditPeriodMembers.Where(x => x.PeriodId == periodId).ToListAsync();
        if (!members.Any(x => x.Id == memberId))
        {
            TempData["Error"] = "عضو انتخاب‌شده در تیم این دوره وجود ندارد.";
            return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
        }
        foreach (var member in members)
            member.IsLeadAuditor = member.Id == memberId;
        await db.SaveChangesAsync();
        await audit.WriteAsync("تعیین سرممیز دوره", "QualityAuditPeriod", periodId.ToString(),
            "عضو تیم " + memberId);
        TempData["Success"] = "سرممیز دوره تغییر کرد.";
        return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateExternalPeriodMember(int periodId, int memberId,
        string? externalFirstName, string? externalLastName, bool isLeadAuditor)
    {
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();

        var member = await db.QualityAuditPeriodMembers
            .FirstOrDefaultAsync(x => x.Id == memberId && x.PeriodId == periodId);
        if (member is null) return NotFound();
        if (member.EmployeeId.HasValue) return Forbid();

        var firstName = (externalFirstName ?? "").Trim();
        var lastName = (externalLastName ?? "").Trim();
        if (firstName.Length == 0 || lastName.Length == 0)
        {
            TempData["Error"] = "نام و نام خانوادگی ممیز خارج از ساختار الزامی است.";
            return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
        }

        if (isLeadAuditor)
        {
            var members = await db.QualityAuditPeriodMembers.Where(x => x.PeriodId == periodId).ToListAsync();
            foreach (var current in members) current.IsLeadAuditor = current.Id == memberId;
        }
        else
        {
            member.IsLeadAuditor = false;
        }

        member.ExternalFirstName = firstName;
        member.ExternalLastName = lastName;
        await db.SaveChangesAsync();
        await audit.WriteAsync("ویرایش اطلاعات ممیز خارج از ساختار", "QualityAuditPeriodMember",
            memberId.ToString(), firstName + " " + lastName);
        TempData["Success"] = "اطلاعات ممیز خارج از ساختار ویرایش شد.";
        return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePeriodMember(int periodId, int memberId)
    {
        var item = await db.QualityAuditPeriodMembers.FirstOrDefaultAsync(x => x.Id == memberId && x.PeriodId == periodId);
        if (item is null) return NotFound();
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null || (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin)) return Forbid();
        if (await db.QualityAuditProcessAuditors.AnyAsync(x => x.PeriodMemberId == memberId))
        {
            TempData["Error"] = "این عضو در تخصیص فرایند ممیزی استفاده شده است؛ ابتدا تخصیص‌های فرایندی را اصلاح کنید.";
            return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
        }
        db.QualityAuditPeriodMembers.Remove(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync("حذف عضو از تیم ممیزی", "QualityAuditPeriodMember", memberId.ToString(), "دوره " + periodId);
        return RedirectToAction(nameof(PeriodMembers), new { id = periodId });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> ProcessAssignments(int id)
    {
        var period = await db.QualityAuditPeriods.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return RedirectToAction(nameof(Periods));
        var processes = await db.QualityAuditProcesses.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Level).ThenBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        var members = await db.QualityAuditPeriodMembers.AsNoTracking().Include(x => x.Employee)
            .Where(x => x.PeriodId == id).OrderByDescending(x => x.IsLeadAuditor).ThenBy(x => x.Id).ToListAsync();
        var current = await db.QualityAuditProcessAssignments.AsNoTracking().Include(x => x.Auditors)
            .Where(x => x.PeriodId == id).ToListAsync();
        return View(new QualityAuditProcessAssignmentsVm
        {
            Period = period, Processes = processes, Members = members,
            Assignments = processes.Select(process =>
            {
                var old = current.FirstOrDefault(x => x.ProcessId == process.Id);
                return new QualityAuditProcessAssignmentInput
                {
                    ProcessId = process.Id,
                    StartDateJalali = old is null ? PersianDateService.Format(period.StartDate) : PersianDateService.Format(old.StartDate),
                    EndDateJalali = old is null ? PersianDateService.Format(period.EndDate) : PersianDateService.Format(old.EndDate),
                    MemberIds = old?.Auditors.Select(x => x.PeriodMemberId).ToList() ?? []
                };
            }).ToList()
        });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProcessAssignments(int periodId, List<QualityAuditProcessAssignmentInput>? assignments)
    {
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == periodId);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft && !IsAdmin) return Forbid();
        var processes = await db.QualityAuditProcesses.AsNoTracking().Where(x => x.IsActive).Select(x => x.Id).ToListAsync();
        var members = await db.QualityAuditPeriodMembers.AsNoTracking()
            .Where(x => x.PeriodId == periodId).Select(x => x.Id).ToListAsync();
        var inputs = assignments ?? [];
        var errors = new List<string>();
        foreach (var processId in processes)
        {
            var row = inputs.FirstOrDefault(x => x.ProcessId == processId);
            if (row is null || row.MemberIds is null || row.MemberIds.Count == 0)
            {
                errors.Add("برای همه فرایندهای فعال باید حداقل یک ممیز تعیین شود.");
                break;
            }
            if ((row.MemberIds ?? []).Except(members).Any())
            {
                errors.Add("یکی از اعضای انتخاب‌شده در تیم این دوره وجود ندارد.");
                break;
            }
            if (!PersianDateService.TryParse(row.StartDateJalali, out var start) ||
                !PersianDateService.TryParse(row.EndDateJalali, out var end) ||
                end.Date < start.Date || start.Date < period.StartDate.Date || end.Date > period.EndDate.Date)
            {
                errors.Add("تاریخ شروع و پایان هر فرایند باید شمسی، معتبر و در محدوده دوره ممیزی باشد.");
                break;
            }
        }
        if (inputs.Select(x => x.ProcessId).Distinct().Count() != inputs.Count ||
            inputs.Any(x => !processes.Contains(x.ProcessId)))
            errors.Add("فهرست فرایندهای تخصیص‌یافته معتبر نیست.");

        if (errors.Count > 0)
        {
            TempData["Error"] = string.Join(" ", errors);
            return RedirectToAction(nameof(ProcessAssignments), new { id = periodId });
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var old = await db.QualityAuditProcessAssignments.Include(x => x.Auditors)
            .Where(x => x.PeriodId == periodId).ToListAsync();
        db.QualityAuditProcessAuditors.RemoveRange(old.SelectMany(x => x.Auditors));
        db.QualityAuditProcessAssignments.RemoveRange(old);
        await db.SaveChangesAsync();

        foreach (var row in inputs)
        {
            PersianDateService.TryParse(row.StartDateJalali, out var start);
            PersianDateService.TryParse(row.EndDateJalali, out var end);
            var assignment = new QualityAuditProcessAssignment
            {
                PeriodId = periodId, ProcessId = row.ProcessId, StartDate = start.Date, EndDate = end.Date
            };
            db.QualityAuditProcessAssignments.Add(assignment);
            await db.SaveChangesAsync();
            foreach (var memberId in row.MemberIds.Distinct())
                db.QualityAuditProcessAuditors.Add(new QualityAuditProcessAuditor
                {
                    ProcessAssignmentId = assignment.Id, PeriodMemberId = memberId
                });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await audit.WriteAsync("تخصیص فرایندها به ممیزان دوره", "QualityAuditPeriod", periodId.ToString(),
            inputs.Count + " فرایند");
        return RedirectToAction(nameof(PeriodPreview), new { id = periodId });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> PeriodPreview(int id)
    {
        var period = await db.QualityAuditPeriods.AsNoTracking()
            .Include(x => x.AuditType)
            .Include(x => x.Members).ThenInclude(x => x.Employee)
            .Include(x => x.ProcessAssignments).ThenInclude(x => x.Process)
            .Include(x => x.ProcessAssignments).ThenInclude(x => x.Auditors).ThenInclude(x => x.PeriodMember).ThenInclude(x => x.Employee)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        return View(period);
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPeriod(int id)
    {
        var period = await db.QualityAuditPeriods
            .Include(x => x.Members)
            .Include(x => x.ProcessAssignments).ThenInclude(x => x.Auditors)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Draft) return Forbid();
        var activeProcesses = await db.QualityAuditProcesses.CountAsync(x => x.IsActive);
        if (activeProcesses == 0 || period.Members.Count == 0 || period.Members.Count(x => x.IsLeadAuditor) != 1 ||
            period.ProcessAssignments.Count != activeProcesses ||
            period.ProcessAssignments.Any(x => x.Auditors.Count == 0))
        {
            TempData["Error"] = "برای تأیید دوره، یک سرممیز، حداقل یک عضو تیم و تخصیص تمام فرایندهای فعال به یک یا چند ممیز الزامی است.";
            return RedirectToAction(nameof(PeriodPreview), new { id });
        }
        period.Status = QualityAuditPeriodStatuses.Active;
        period.ActivatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync("فعال‌سازی دوره ممیزی", "QualityAuditPeriod", id.ToString(), period.Title);
        TempData["Success"] = "دوره ممیزی فعال شد.";
        return RedirectToAction(nameof(Periods));
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ClosePeriod(int id)
    {
        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();
        if (period.Status != QualityAuditPeriodStatuses.Active) return Forbid();
        period.Status = QualityAuditPeriodStatuses.Closed;
        await db.SaveChangesAsync();
        await audit.WriteAsync("بستن دوره ممیزی", "QualityAuditPeriod", id.ToString(), period.Title);
        return RedirectToAction(nameof(Periods));
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePeriod(int id)
    {
        if (!IsAdmin) return Forbid();

        var period = await db.QualityAuditPeriods.FirstOrDefaultAsync(x => x.Id == id);
        if (period is null) return NotFound();

        var nonconformityCount = await db.QualityAuditNonconformities.CountAsync(x => x.PeriodId == id);
        if (nonconformityCount > 0)
        {
            TempData["Error"] = $"این دوره دارای {nonconformityCount} سابقه عدم انطباق است؛ برای حفظ سوابق ممیزی و گردش اقدام اصلاحی، حذف کامل آن مجاز نیست. اطلاعات دوره را می‌توانید ویرایش کنید.";
            return RedirectToAction(nameof(Periods));
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var assignments = await db.QualityAuditProcessAssignments
            .Include(x => x.Auditors).Where(x => x.PeriodId == id).ToListAsync();
        db.QualityAuditProcessAuditors.RemoveRange(assignments.SelectMany(x => x.Auditors));
        db.QualityAuditProcessAssignments.RemoveRange(assignments);

        var members = await db.QualityAuditPeriodMembers.Where(x => x.PeriodId == id).ToListAsync();
        db.QualityAuditPeriodMembers.RemoveRange(members);
        db.QualityAuditPeriods.Remove(period);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        await audit.WriteAsync("حذف کامل دوره ممیزی", "QualityAuditPeriod", id.ToString(), period.Title);
        TempData["Success"] = "دوره ممیزی و اطلاعات وابسته آن حذف شد.";
        return RedirectToAction(nameof(Periods));
    }

    // -------------------- Nonconformity wizard --------------------

    [HttpGet, Authorize(Policy = "QualityAudits.Audit")]
    public async Task<IActionResult> CreateNonconformity()
    {
        if (!ActorId.HasValue) return Forbid();
        var periods = await db.QualityAuditPeriods.AsNoTracking()
            .Include(x => x.AuditType).Include(x => x.ProcessAssignments).ThenInclude(x => x.Process)
            .Include(x => x.ProcessAssignments).ThenInclude(x => x.Auditors).ThenInclude(x => x.PeriodMember)
            .Where(x => x.Status != QualityAuditPeriodStatuses.Draft &&
                (x.Members.Any(m => m.EmployeeId == ActorId.Value && m.IsLeadAuditor) ||
                 x.ProcessAssignments.Any(a => a.Auditors.Any(pa => pa.PeriodMember.EmployeeId == ActorId.Value))))
            .OrderByDescending(x => x.StartDate).ToListAsync();
        var nodes = (await CurrentNodesAsync())
            .Where(x => ManagementRanks.Contains(x.RankType?.Trim() ?? "", StringComparer.OrdinalIgnoreCase))
            .ToList();
        var availableAssignments = await db.QualityAuditProcessAssignments.AsNoTracking()
            .Include(x => x.Process).Include(x => x.Period)
            .Where(x => x.Period.Status != QualityAuditPeriodStatuses.Draft &&
                (x.Auditors.Any(a => a.PeriodMember.EmployeeId == ActorId.Value) ||
                 x.Period.Members.Any(m => m.EmployeeId == ActorId.Value && m.IsLeadAuditor)))
            .OrderBy(x => x.Period.StartDate).ThenBy(x => x.Process.Level).ThenBy(x => x.Process.Title)
            .ToListAsync();
        return View(new QualityAuditCreateVm
        {
            Periods = periods, OrganizationUnits = nodes, AvailableAssignments = availableAssignments
        });
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Audit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNonconformityStage1(int periodId, int processId, int organizationNodeId)
    {
        if (!ActorId.HasValue) return Forbid();
        var validAssignment = await db.QualityAuditProcessAssignments.AnyAsync(a =>
            a.PeriodId == periodId && a.ProcessId == processId &&
            a.Period.Status != QualityAuditPeriodStatuses.Draft &&
            a.Auditors.Any(m => m.PeriodMember.EmployeeId == ActorId.Value) ||
            a.Period.Members.Any(m => m.EmployeeId == ActorId.Value && m.IsLeadAuditor));
        var node = (await CurrentNodesAsync()).FirstOrDefault(x => x.Id == organizationNodeId &&
            ManagementRanks.Contains(x.RankType?.Trim() ?? "", StringComparer.OrdinalIgnoreCase));
        if (!validAssignment || node is null)
        {
            TempData["Error"] = "دوره، فرایند یا واحد سازمانی انتخاب‌شده معتبر نیست یا فرایند به شما تخصیص داده نشده است.";
            return RedirectToAction(nameof(CreateNonconformity));
        }
        var nc = new QualityAuditNonconformity
        {
            NonconformityCode = "DRAFT-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
            PeriodId = periodId, ProcessId = processId, OrganizationNodeId = organizationNodeId,
            SubmittedByEmployeeId = ActorId.Value, ResponsibleEmployeeId = ActorId.Value,
            Status = QualityAuditNonconformityStatuses.Draft,
            RequirementSource = "Standard", Severity = "Minor"
        };
        db.QualityAuditNonconformities.Add(nc);
        await db.SaveChangesAsync();
        nc.NonconformityCode = "NC-" + DateTime.Now.ToString("yyMMdd") + "-" + nc.Id.ToString("00000");
        await db.SaveChangesAsync();
        await audit.WriteAsync("ایجاد پیش‌نویس عدم انطباق", "QualityAuditNonconformity", nc.Id.ToString(), nc.NonconformityCode);
        return RedirectToAction(nameof(NonconformityDetails), new { id = nc.Id });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Audit")]
    public async Task<IActionResult> NonconformityDetails(int id)
    {
        var nc = await db.QualityAuditNonconformities.AsNoTracking()
            .Include(x => x.Period).Include(x => x.Process).Include(x => x.OrganizationNode)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();
        if (nc.Status != QualityAuditNonconformityStatuses.Draft || nc.SubmittedByEmployeeId != ActorId)
            return Forbid();
        var references = await db.QualityAuditReferences.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder).ToListAsync();
        var clauses = nc.ReferenceId.HasValue
            ? await db.QualityAuditClauses.AsNoTracking().Where(x => x.ReferenceId == nc.ReferenceId && x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.ClauseCode).ToListAsync()
            : [];
        return View(new QualityAuditNonconformityDetailsVm
        {
            Nonconformity = nc, References = references, Clauses = clauses,
            ResponsibleEmployees = await ManagementEmployeesAsync(),
            ExampleTitles = await LoadNonconformityExampleTitlesAsync(id),
            ExampleSuggestions = await LoadNonconformityExampleSuggestionsAsync(),
            Attachments = await LoadNonconformityAttachmentsAsync(id)
        });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Audit")]
    public async Task<IActionResult> GetClauses(int referenceId)
    {
        var clauses = await db.QualityAuditClauses.AsNoTracking()
            .Where(x => x.ReferenceId == referenceId && x.IsActive && x.Reference.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.ClauseCode)
            .Select(x => new { x.Id, x.ClauseCode, x.Title }).ToListAsync();
        return Json(clauses);
    }

    [HttpGet]
    public async Task<IActionResult> GetNonconformityExampleSuggestions(string? term)
    {
        if (string.IsNullOrWhiteSpace(term) || term.Trim().Length < 2)
            return Json(Array.Empty<string>());
        return Json(await LoadNonconformityExampleSuggestionsAsync(term));
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> EditNonconformity(int id)
    {
        var nc = await db.QualityAuditNonconformities.AsNoTracking()
            .Include(x => x.Period).Include(x => x.Process).Include(x => x.OrganizationNode)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (nc is null) return NotFound();
        var draftOwner = nc.Status == QualityAuditNonconformityStatuses.Draft && nc.SubmittedByEmployeeId == ActorId;
        if (!draftOwner && !await CanManageNonconformityAsync(id)) return Forbid();
        ViewBag.IsAdministrativeEdit = !draftOwner;
        var references = await db.QualityAuditReferences.AsNoTracking().Where(x => x.IsActive || x.Id == nc.ReferenceId)
            .OrderBy(x => x.SortOrder).ToListAsync();
        var clauses = nc.ReferenceId.HasValue
            ? await db.QualityAuditClauses.AsNoTracking().Where(x => x.ReferenceId == nc.ReferenceId && (x.IsActive || x.Id == nc.ClauseId))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.ClauseCode).ToListAsync()
            : [];
        return View("NonconformityDetails", new QualityAuditNonconformityDetailsVm
        {
            Nonconformity = nc, References = references, Clauses = clauses,
            ResponsibleEmployees = await ManagementEmployeesAsync(),
            ExampleTitles = await LoadNonconformityExampleTitlesAsync(id),
            ExampleSuggestions = await LoadNonconformityExampleSuggestionsAsync(),
            Attachments = await LoadNonconformityAttachmentsAsync(id)
        });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken, RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> SaveNonconformityDetails(int id, int? referenceId,
        string? requirementSource, int? clauseId, string? externalRequirementReference,
        string? severity, string? description, bool isNew, bool isRepeat,
        bool potentialOtherProducts, bool potentialOtherProcesses, int responsibleEmployeeId,
        List<string>? exampleTitles, List<IFormFile>? files)
    {
        var nc = await db.QualityAuditNonconformities.FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();
        var draftOwner = nc.Status == QualityAuditNonconformityStatuses.Draft && nc.SubmittedByEmployeeId == ActorId;
        if (!draftOwner && !await CanManageNonconformityAsync(id)) return Forbid();
        if (nc.IsDeleted) return Forbid();

        if (nc.Status == QualityAuditNonconformityStatuses.AwaitingLeadReview)
        {
            TempData["Error"] = "در زمان بررسی بسته توسط سرممیز، ویرایش عدم انطباق مجاز نیست. پس از بازگشت برای بازنگری، امکان اصلاح فراهم می‌شود.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var requiresPackageReReview = nc.Status is QualityAuditNonconformityStatuses.ReviewApproved or
            QualityAuditNonconformityStatuses.Closed or QualityAuditNonconformityStatuses.ManagementReview;
        if (requiresPackageReReview && !ActorId.HasValue)
        {
            TempData["Error"] = "برای تغییر بسته تأییدشده و ارسال مجدد آن به سرممیز، حساب کاربری باید به یک کارمند متصل باشد.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (requiresPackageReReview && !await db.QualityAuditPeriodMembers.AnyAsync(x =>
            x.PeriodId == nc.PeriodId && x.IsLeadAuditor && x.EmployeeId.HasValue))
        {
            TempData["Error"] = "برای این دوره سرممیز فعال و قابل ارجاع در کارتابل تعریف نشده است.";
            return RedirectToAction(nameof(Details), new { id });
        }

        requirementSource = (requirementSource ?? "").Trim();
        severity = (severity ?? "").Trim();
        description = (description ?? "").Trim();
        externalRequirementReference = (externalRequirementReference ?? "").Trim();
        var validResponsible = (await ManagementEmployeesAsync()).Any(x => x.Id == responsibleEmployeeId);
        var validSource = requirementSource is "Standard" or "Customer" or "Organization";
        var validSeverity = severity is "Major" or "Minor";
        var validClause = requirementSource == "Standard"
            ? referenceId.HasValue && clauseId.HasValue &&
              await db.QualityAuditClauses.AnyAsync(x => x.Id == clauseId.Value &&
                  x.ReferenceId == referenceId.Value && x.IsActive && x.Reference.IsActive)
            : !string.IsNullOrWhiteSpace(externalRequirementReference);
        if (!validSource || !validSeverity || description.Length == 0 || !validResponsible || !validClause ||
            (requirementSource == "Standard" && !await db.QualityAuditReferences.AnyAsync(x => x.Id == referenceId && x.IsActive)))
        {
            TempData["Error"] = "مرجع الزام، منشا الزام، بند استاندارد یا شماره فصل، نوع مغایرت، شرح و مسئول مغایرت را بررسی کنید.";
            return draftOwner
                ? RedirectToAction(nameof(NonconformityDetails), new { id })
                : RedirectToAction(nameof(EditNonconformity), new { id });
        }

        var cleanedExamples = new List<(string Title, string Normalized)>();
        var seenExamples = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawTitle in exampleTitles ?? [])
        {
            var title = (rawTitle ?? "").Trim();
            if (title.Length == 0) continue;
            if (title.Length > 300)
            {
                TempData["Error"] = "عنوان هر مصداق حداکثر باید ۳۰۰ نویسه باشد.";
                return draftOwner
                    ? RedirectToAction(nameof(NonconformityDetails), new { id })
                    : RedirectToAction(nameof(EditNonconformity), new { id });
            }
            var normalized = NormalizeExampleTitle(title);
            if (normalized.Length > 0 && seenExamples.Add(normalized))
                cleanedExamples.Add((title, normalized));
        }
        if (cleanedExamples.Count > 20)
        {
            TempData["Error"] = "برای هر عدم انطباق حداکثر ۲۰ مصداق می‌توان ثبت کرد.";
            return draftOwner
                ? RedirectToAction(nameof(NonconformityDetails), new { id })
                : RedirectToAction(nameof(EditNonconformity), new { id });
        }

        var existingAttachmentStats = await db.QualityAuditAttachments.AsNoTracking()
            .Where(x => x.NonconformityId == id)
            .GroupBy(x => x.NonconformityId)
            .Select(g => new { Count = g.Count(), Bytes = g.Sum(x => x.FileSize) })
            .FirstOrDefaultAsync();
        ValidateNonconformityAttachments(files, existingAttachmentStats?.Count ?? 0, existingAttachmentStats?.Bytes ?? 0);
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).Where(x => !string.IsNullOrWhiteSpace(x)));
            return draftOwner
                ? RedirectToAction(nameof(NonconformityDetails), new { id })
                : RedirectToAction(nameof(EditNonconformity), new { id });
        }

        var beforeExamples = await LoadNonconformityExampleTitlesAsync(id);
        var beforeReference = nc.ReferenceId.HasValue
            ? await db.QualityAuditReferences.Where(x => x.Id == nc.ReferenceId).Select(x => x.Title).FirstOrDefaultAsync() ?? ""
            : "";
        var beforeClause = nc.ClauseId.HasValue
            ? await db.QualityAuditClauses.Where(x => x.Id == nc.ClauseId).Select(x => x.ClauseCode + " — " + x.Title).FirstOrDefaultAsync() ?? ""
            : "";
        var beforeResponsible = await db.Employees.Where(x => x.Id == nc.ResponsibleEmployeeId)
            .Select(x => (x.FirstName + " " + x.LastName).Trim()).FirstOrDefaultAsync() ?? "";
        var before = new
        {
            RequirementSource = nc.RequirementSource,
            Reference = beforeReference,
            Clause = beforeClause,
            ExternalRequirementReference = nc.ExternalRequirementReference,
            Severity = nc.Severity,
            Description = nc.Description,
            IsNew = nc.IsNew,
            IsRepeat = nc.IsRepeat,
            PotentialOtherProducts = nc.PotentialOtherProducts,
            PotentialOtherProcesses = nc.PotentialOtherProcesses,
            ResponsibleEmployee = beforeResponsible,
            Examples = string.Join("؛ ", beforeExamples)
        };

        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);

        nc.RequirementSource = requirementSource;
        nc.ReferenceId = requirementSource == "Standard" ? referenceId : null;
        nc.ClauseId = requirementSource == "Standard" ? clauseId : null;
        nc.ExternalRequirementReference = requirementSource == "Standard" ? "" : externalRequirementReference;
        nc.Severity = severity;
        nc.Description = description;
        nc.IsNew = isNew;
        nc.IsRepeat = isRepeat;
        nc.PotentialOtherProducts = potentialOtherProducts;
        nc.PotentialOtherProcesses = potentialOtherProcesses;
        nc.ResponsibleEmployeeId = responsibleEmployeeId;

        var normalizedTitles = cleanedExamples.Select(x => x.Normalized).ToArray();
        var catalogItems = normalizedTitles.Length == 0
            ? new List<QualityAuditExampleCatalog>()
            : await db.QualityAuditExampleCatalogs.Where(x => normalizedTitles.Contains(x.NormalizedTitle)).ToListAsync();
        var catalogByNormalized = catalogItems.ToDictionary(x => x.NormalizedTitle, StringComparer.Ordinal);
        foreach (var item in cleanedExamples)
        {
            if (catalogByNormalized.ContainsKey(item.Normalized)) continue;
            var catalog = new QualityAuditExampleCatalog
            {
                Title = item.Title,
                NormalizedTitle = item.Normalized,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.QualityAuditExampleCatalogs.Add(catalog);
            catalogByNormalized[item.Normalized] = catalog;
        }

        var oldExampleLinks = await db.QualityAuditNonconformityExamples
            .Include(x => x.Example)
            .Where(x => x.NonconformityId == id).ToListAsync();
        var desiredExampleKeys = cleanedExamples.Select(x => x.Normalized).ToHashSet(StringComparer.Ordinal);
        foreach (var oldLink in oldExampleLinks)
        {
            if (!desiredExampleKeys.Contains(oldLink.Example.NormalizedTitle))
                db.QualityAuditNonconformityExamples.Remove(oldLink);
        }
        var existingLinkedKeys = oldExampleLinks
            .Where(x => desiredExampleKeys.Contains(x.Example.NormalizedTitle))
            .Select(x => x.Example.NormalizedTitle).ToHashSet(StringComparer.Ordinal);
        for (var index = 0; index < cleanedExamples.Count; index++)
        {
            var entry = cleanedExamples[index];
            if (existingLinkedKeys.Contains(entry.Normalized)) continue;
            db.QualityAuditNonconformityExamples.Add(new QualityAuditNonconformityExample
            {
                NonconformityId = id,
                Example = catalogByNormalized[entry.Normalized],
                SortOrder = (index + 1) * 10,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        var uploadedNames = new List<string>();
        foreach (var file in files?.Where(x => x is not null && x.Length > 0) ?? [])
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream, HttpContext.RequestAborted);
            var originalName = SafeAttachmentFileName(file.FileName, extension);
            uploadedNames.Add(originalName);
            db.QualityAuditAttachments.Add(new QualityAuditAttachment
            {
                NonconformityId = id,
                OriginalFileName = originalName,
                ContentType = AttachmentContentType(extension),
                FileSize = file.Length,
                FileContent = stream.ToArray(),
                UploadedAtUtc = DateTime.UtcNow,
                UploadedByEmployeeId = ActorId
            });
        }

        await db.SaveChangesAsync(HttpContext.RequestAborted);

        var afterReference = nc.ReferenceId.HasValue
            ? await db.QualityAuditReferences.Where(x => x.Id == nc.ReferenceId).Select(x => x.Title).FirstOrDefaultAsync() ?? ""
            : "";
        var afterClause = nc.ClauseId.HasValue
            ? await db.QualityAuditClauses.Where(x => x.Id == nc.ClauseId).Select(x => x.ClauseCode + " — " + x.Title).FirstOrDefaultAsync() ?? ""
            : "";
        var afterResponsible = await db.Employees.Where(x => x.Id == nc.ResponsibleEmployeeId)
            .Select(x => (x.FirstName + " " + x.LastName).Trim()).FirstOrDefaultAsync() ?? "";
        var afterExamples = string.Join("؛ ", cleanedExamples.Select(x => x.Title));
        var after = new
        {
            RequirementSource = nc.RequirementSource,
            Reference = afterReference,
            Clause = afterClause,
            ExternalRequirementReference = nc.ExternalRequirementReference,
            Severity = nc.Severity,
            Description = nc.Description,
            IsNew = nc.IsNew,
            IsRepeat = nc.IsRepeat,
            PotentialOtherProducts = nc.PotentialOtherProducts,
            PotentialOtherProcesses = nc.PotentialOtherProcesses,
            ResponsibleEmployee = afterResponsible,
            Examples = afterExamples
        };

        static string PersianSource(string value) => value switch
        {
            "Standard" => "استاندارد",
            "Customer" => "مشتری",
            "Organization" => "سازمان",
            _ => value
        };
        static string PersianSeverity(string value) => value switch
        {
            "Major" => "اساسی",
            "Minor" => "جزئی",
            _ => value
        };
        static string ClipHistoryValue(string? value)
        {
            value = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
            return value.Length > 100 ? value[..100] + "…" : value;
        }
        var changes = new List<string>();
        void TrackChange(string label, string? oldValue, string? newValue)
        {
            if (!string.Equals(oldValue ?? "", newValue ?? "", StringComparison.Ordinal))
                changes.Add($"{label}: «{ClipHistoryValue(oldValue)}» ← «{ClipHistoryValue(newValue)}»");
        }
        TrackChange("منشأ الزام", PersianSource(before.RequirementSource), PersianSource(after.RequirementSource));
        TrackChange("مرجع استاندارد", before.Reference, after.Reference);
        TrackChange("بند الزام", before.Clause, after.Clause);
        TrackChange("مرجع خارجی", before.ExternalRequirementReference, after.ExternalRequirementReference);
        TrackChange("نوع مغایرت", PersianSeverity(before.Severity), PersianSeverity(after.Severity));
        TrackChange("شرح عدم انطباق", before.Description, after.Description);
        TrackChange("مغایرت جدید", before.IsNew ? "بله" : "خیر", after.IsNew ? "بله" : "خیر");
        TrackChange("مغایرت تکراری", before.IsRepeat ? "بله" : "خیر", after.IsRepeat ? "بله" : "خیر");
        TrackChange("احتمال وقوع در سایر محصولات", before.PotentialOtherProducts ? "بله" : "خیر", after.PotentialOtherProducts ? "بله" : "خیر");
        TrackChange("احتمال وقوع در سایر فرایندها", before.PotentialOtherProcesses ? "بله" : "خیر", after.PotentialOtherProcesses ? "بله" : "خیر");
        TrackChange("مسئول مغایرت", before.ResponsibleEmployee, after.ResponsibleEmployee);
        TrackChange("مصادیق عدم انطباق", before.Examples, after.Examples);
        if (uploadedNames.Count > 0)
            changes.Add("پیوست‌های افزوده‌شده: " + string.Join("، ", uploadedNames.Select(ClipHistoryValue)));

        await AddHistoryAsync(nc, ActorId, "EditNonconformity", nc.Status, nc.Status,
            changes.Count == 0 ? "فرم بدون تغییر محتوایی ذخیره شد." : string.Join("؛ ", changes));
        await transaction.CommitAsync(HttpContext.RequestAborted);

        if (requiresPackageReReview &&
            !await ReopenRootCauseReviewAsync(nc, ActorId!.Value, "ویرایش مشخصات عدم انطباق توسط مدیر/سرممیز؛ بررسی مجدد بسته اقدام"))
        {
            TempData["Error"] = "اطلاعات ویرایش شد، اما ایجاد وظیفه بررسی مجدد ممکن نشد. سرممیز دوره را بررسی کنید.";
            return RedirectToAction(nameof(Details), new { id });
        }
        await audit.WriteAsync("ویرایش مشخصات عدم انطباق", "QualityAuditNonconformity", id.ToString(), nc.NonconformityCode);
        TempData["Success"] = "اطلاعات عدم انطباق، مصادیق و پیوست‌ها با ثبت سوابق تغییرات ذخیره شد.";
        return draftOwner
            ? RedirectToAction(nameof(NonconformityPreview), new { id })
            : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteNonconformity(int id, string? reason)
    {
        var nc = await db.QualityAuditNonconformities
            .Include(x => x.Tasks)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (nc is null) return NotFound();
        if (!await CanManageNonconformityAsync(id)) return Forbid();

        nc.IsDeleted = true;
        nc.DeletedAtUtc = DateTime.UtcNow;
        nc.DeletedByEmployeeId = ActorId;
        nc.DeletionReason = string.IsNullOrWhiteSpace(reason) ? "حذف نرم توسط مدیر/سرممیز" : reason.Trim();
        foreach (var task in nc.Tasks.Where(x => x.Status == "Pending"))
        {
            task.Status = "Cancelled";
            task.CompletedAtUtc = DateTime.UtcNow;
            task.Comment = "لغو خودکار به علت حذف نرم عدم انطباق";
        }
        await db.SaveChangesAsync();
        await AddHistoryAsync(nc, ActorId, "SoftDeleteNonconformity", nc.Status, "Deleted", nc.DeletionReason);
        await audit.WriteAsync("حذف نرم عدم انطباق با حفظ سوابق", "QualityAuditNonconformity", id.ToString(), nc.NonconformityCode);
        TempData["Success"] = "عدم انطباق از فهرست جاری خارج شد؛ اطلاعات، تحلیل‌ها و تاریخچه آن برای سوابق ممیزی حفظ شده است.";
        return RedirectToAction(nameof(Nonconformities));
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> PermanentlyDeleteNonconformity(int id)
    {
        if (!IsAdmin) return Forbid();

        var nc = await db.QualityAuditNonconformities
            .FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();

        var nonconformityCode = nc.NonconformityCode;
        await using var tx = await db.Database.BeginTransactionAsync();

        // Detach self-referencing cause nodes first so every level can be deleted safely.
        var causeNodes = await db.QualityAuditCauseNodes
            .Where(x => x.NonconformityId == id).ToListAsync();
        foreach (var node in causeNodes) node.ParentId = null;
        if (causeNodes.Count > 0) await db.SaveChangesAsync();

        db.QualityAuditTasks.RemoveRange(await db.QualityAuditTasks
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditReviewRounds.RemoveRange(await db.QualityAuditReviewRounds
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditHistories.RemoveRange(await db.QualityAuditHistories
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditAttachments.RemoveRange(await db.QualityAuditAttachments
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditNonconformityExamples.RemoveRange(await db.QualityAuditNonconformityExamples
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditActions.RemoveRange(await db.QualityAuditActions
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditWhys.RemoveRange(await db.QualityAuditWhys
            .Where(x => x.NonconformityId == id).ToListAsync());
        db.QualityAuditCauseNodes.RemoveRange(causeNodes);
        db.QualityAuditNonconformities.Remove(nc);

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        await audit.WriteAsync("حذف قطعی عدم انطباق و تمام اطلاعات وابسته",
            "QualityAuditNonconformity", id.ToString(), nonconformityCode);
        TempData["Success"] = "عدم انطباق و تمام رکوردهای وابسته به آن به‌صورت قطعی حذف شدند.";
        return RedirectToAction(nameof(Nonconformities));
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Audit")]
    public async Task<IActionResult> NonconformityPreview(int id)
    {
        var nc = await db.QualityAuditNonconformities.AsNoTracking()
            .Include(x => x.Period).ThenInclude(x => x.AuditType)
            .Include(x => x.Process).Include(x => x.OrganizationNode)
            .Include(x => x.Reference).Include(x => x.Clause)
            .Include(x => x.ResponsibleEmployee)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();
        if (nc.Status != QualityAuditNonconformityStatuses.Draft || nc.SubmittedByEmployeeId != ActorId)
            return Forbid();
        ViewBag.ExampleTitles = await LoadNonconformityExampleTitlesAsync(id);
        ViewBag.Attachments = await LoadNonconformityAttachmentsAsync(id);
        return View(nc);
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Audit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitNonconformity(int id)
    {
        var nc = await db.QualityAuditNonconformities.FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();
        if (!ActorId.HasValue || nc.Status != QualityAuditNonconformityStatuses.Draft ||
            nc.SubmittedByEmployeeId != ActorId.Value || string.IsNullOrWhiteSpace(nc.Description) ||
            nc.ResponsibleEmployeeId <= 0)
            return Forbid();

        var activeResponsible = await ManagementEmployeesAsync();
        if (!activeResponsible.Any(x => x.Id == nc.ResponsibleEmployeeId))
        {
            TempData["Error"] = "مسئول مغایرت دیگر در جایگاه مدیریتی/ریاست فعال نیست؛ مسئول را اصلاح کنید.";
            return RedirectToAction(nameof(NonconformityDetails), new { id });
        }
        var assignmentStillActive = await db.QualityAuditProcessAssignments.AnyAsync(a =>
            a.PeriodId == nc.PeriodId && a.ProcessId == nc.ProcessId &&
            a.Period.Status != QualityAuditPeriodStatuses.Draft &&
            a.Auditors.Any(m => m.PeriodMember.EmployeeId == ActorId.Value) ||
            a.Period.Members.Any(m => m.EmployeeId == ActorId.Value && m.IsLeadAuditor));
        if (!assignmentStillActive)
        {
            TempData["Error"] = "تخصیص ممیزی برای شما معتبر نیست یا دوره هنوز تأیید نشده است؛ امکان ثبت نهایی عدم انطباق وجود ندارد.";
            return RedirectToAction(nameof(Nonconformities));
        }
        var from = nc.Status;
        nc.Status = QualityAuditNonconformityStatuses.Open;
        nc.SubmittedAtUtc = DateTime.UtcNow;
        db.QualityAuditTasks.Add(new QualityAuditTask
        {
            NonconformityId = nc.Id, AssignedEmployeeId = nc.ResponsibleEmployeeId,
            AssignedByEmployeeId = ActorId.Value, TaskType = QualityAuditTaskTypes.ManagerReferral,
            Status = "Pending", CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await AddHistoryAsync(nc, ActorId, "SubmitNonconformity", from, nc.Status);
        await audit.WriteAsync("ثبت عدم انطباق و درخواست اقدام اصلاحی", "QualityAuditNonconformity", id.ToString(), nc.NonconformityCode);
        TempData["Success"] = "عدم انطباق ثبت شد و برای ارجاع به مسئول مغایرت در کارتابل او قرار گرفت.";
        return RedirectToAction(nameof(Nonconformities));
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Audit")]
    public async Task<IActionResult> Nonconformities()
    {
        IQueryable<QualityAuditNonconformity> query = db.QualityAuditNonconformities.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Include(x => x.Period).Include(x => x.Process).Include(x => x.OrganizationNode)
            .Include(x => x.ResponsibleEmployee).Include(x => x.DelegatedToEmployee);
        if (!IsAdmin && !User.HasClaim("Permission", "QualityAudits.Manage") &&
            !User.HasClaim("Permission", "QualityAudits.Reports") && ActorId.HasValue)
            query = query.Where(x => x.SubmittedByEmployeeId == ActorId.Value ||
                x.ResponsibleEmployeeId == ActorId.Value || x.DelegatedToEmployeeId == ActorId.Value ||
                x.Period.Members.Any(m => m.EmployeeId == ActorId.Value && m.IsLeadAuditor) ||
                x.Period.ProcessAssignments.Any(a => a.ProcessId == x.ProcessId &&
                    a.Auditors.Any(m => m.PeriodMember.EmployeeId == ActorId.Value)));
        return View(await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync());
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> Details(int id, string? returnTo = null)
    {
        var nc = await LoadNonconformityDetailsAsync(id);
        if (nc is null) return NotFound();
        var actor = ActorId;
        var canManageRecords = await CanManageNonconformityAsync(id);
        if (nc.IsDeleted && !canManageRecords) return NotFound();
        var allowed = IsAdmin || User.HasClaim("Permission", "QualityAudits.Manage") ||
            User.HasClaim("Permission", "QualityAudits.Reports") ||
            (actor.HasValue && (nc.SubmittedByEmployeeId == actor || nc.ResponsibleEmployeeId == actor || nc.DelegatedToEmployeeId == actor ||
              await db.QualityAuditTasks.AnyAsync(x => x.NonconformityId == id && x.AssignedEmployeeId == actor) ||
              await IsLeadAuditorForNonconformityAsync(id, actor.Value) ||
              await db.QualityAuditProcessAssignments.AnyAsync(a => a.PeriodId == nc.PeriodId &&
                  a.ProcessId == nc.ProcessId && a.Auditors.Any(m => m.PeriodMember.EmployeeId == actor.Value))));
        if (!allowed) return Forbid();
        ViewBag.BackToListUrl = string.Equals(returnTo, "Reports", StringComparison.OrdinalIgnoreCase)
            ? (Url.Action(nameof(Reports)) ?? "/QualityAudits/Reports")
            : (Url.Action(nameof(Nonconformities)) ?? "/QualityAudits/Nonconformities");
        ViewBag.ExampleTitles = await LoadNonconformityExampleTitlesAsync(id);
        ViewBag.Attachments = await LoadNonconformityAttachmentsAsync(id);
        ViewBag.History = await db.QualityAuditHistories.AsNoTracking().Include(x => x.ActorEmployee)
            .Where(x => x.NonconformityId == id).OrderBy(x => x.CreatedAtUtc).ToListAsync();
        ViewBag.CauseNodes = await db.QualityAuditCauseNodes.AsNoTracking()
            .Where(x => x.NonconformityId == id).OrderBy(x => x.SortOrder).ToListAsync();
        ViewBag.Whys = await db.QualityAuditWhys.AsNoTracking().Where(x => x.NonconformityId == id)
            .OrderBy(x => x.WhyNumber).ToListAsync();
        ViewBag.Actions = await db.QualityAuditActions.AsNoTracking().Include(x => x.AssignedEmployee)
            .Include(x => x.ReviewedByEmployee)
            .Where(x => x.NonconformityId == id).OrderBy(x => x.ActionType).ThenBy(x => x.StartDate).ToListAsync();
        ViewBag.CanReviewActions = ActorId.HasValue &&
            (await IsLeadAuditorForNonconformityAsync(id, ActorId.Value) ||
             await db.QualityAuditProcessAssignments.AnyAsync(a => a.PeriodId == nc.PeriodId &&
                 a.ProcessId == nc.ProcessId && a.Auditors.Any(m => m.PeriodMember.EmployeeId == ActorId.Value)));
        ViewBag.IsLeadAuditor = ActorId.HasValue && await IsLeadAuditorForNonconformityAsync(id, ActorId.Value);
        ViewBag.CanManageRecords = canManageRecords;
        ViewBag.IsDeleted = nc.IsDeleted;
        ViewBag.ActionEmployees = canManageRecords ? await ActiveStructureEmployeesAsync() : [];
        ViewBag.ReviewRounds = await db.QualityAuditReviewRounds.AsNoTracking()
            .Include(x => x.SubmittedByEmployee).Include(x => x.ReviewedByEmployee).Include(x => x.Reason)
            .Where(x => x.NonconformityId == id).OrderByDescending(x => x.RoundNumber).ToListAsync();
        ViewBag.TodayIran = MonthlyPerformanceService.NowIran().Date;
        return View(nc);
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> DownloadNonconformityAttachment(int id)
    {
        var attachment = await db.QualityAuditAttachments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (attachment is null) return NotFound();

        var nc = await db.QualityAuditNonconformities.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == attachment.NonconformityId);
        if (nc is null) return NotFound();

        var actor = ActorId;
        var canManageRecords = await CanManageNonconformityAsync(nc.Id);
        if (nc.IsDeleted && !canManageRecords) return NotFound();
        var allowed = IsAdmin || User.HasClaim("Permission", "QualityAudits.Manage") ||
            User.HasClaim("Permission", "QualityAudits.Reports") ||
            (actor.HasValue && (nc.SubmittedByEmployeeId == actor || nc.ResponsibleEmployeeId == actor ||
             nc.DelegatedToEmployeeId == actor ||
             await db.QualityAuditTasks.AnyAsync(x => x.NonconformityId == nc.Id && x.AssignedEmployeeId == actor) ||
             await IsLeadAuditorForNonconformityAsync(nc.Id, actor.Value) ||
             await db.QualityAuditProcessAssignments.AnyAsync(a => a.PeriodId == nc.PeriodId &&
                 a.ProcessId == nc.ProcessId && a.Auditors.Any(m => m.PeriodMember.EmployeeId == actor.Value))));
        if (!allowed) return Forbid();

        return File(attachment.FileContent, "application/octet-stream", attachment.OriginalFileName);
    }

    private async Task<QualityAuditNonconformity?> LoadNonconformityDetailsAsync(int id) =>
        await db.QualityAuditNonconformities.AsNoTracking()
            .Include(x => x.Period).ThenInclude(x => x.AuditType)
            .Include(x => x.Process).Include(x => x.OrganizationNode)
            .Include(x => x.Reference).Include(x => x.Clause)
            .Include(x => x.ResponsibleEmployee).Include(x => x.SubmittedByEmployee)
            .Include(x => x.DelegatedToEmployee)
            .FirstOrDefaultAsync(x => x.Id == id);

    // -------------------- Assignment from manager to subordinate --------------------

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> Referral(int id)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(id, ActorId.Value, QualityAuditTaskTypes.ManagerReferral);
        if (task is null) return NotFound();
        return View(new QualityAuditReferralVm
        {
            Task = task,
            Nonconformity = task.Nonconformity,
            Subordinates = await SubordinatesAsync(ActorId.Value)
        });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignSubordinate(int taskId, int delegatedEmployeeId, string? comment)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.ManagerReferral);
        if (task is null) return NotFound();
        var subordinates = await SubordinatesAsync(ActorId.Value);
        if (!subordinates.Any(x => x.Id == delegatedEmployeeId))
        {
            TempData["Error"] = "کارمند انتخاب‌شده در زیرمجموعه فعال شما در ساختار سازمانی قرار ندارد.";
            return RedirectToAction(nameof(Referral), new { id = taskId });
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var nc = task.Nonconformity;
        task.Status = "Completed"; task.CompletedAtUtc = DateTime.UtcNow; task.Comment = (comment ?? "").Trim();
        var from = nc.Status;
        nc.DelegatedToEmployeeId = delegatedEmployeeId;
        nc.DelegatedAtUtc = DateTime.UtcNow;
        nc.Status = QualityAuditNonconformityStatuses.Open;
        db.QualityAuditTasks.Add(new QualityAuditTask
        {
            NonconformityId = nc.Id, AssignedEmployeeId = delegatedEmployeeId,
            AssignedByEmployeeId = ActorId.Value, TaskType = QualityAuditTaskTypes.RootCauseAnalysis,
            Status = "Pending", CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        db.QualityAuditHistories.Add(new QualityAuditHistory
        {
            NonconformityId = nc.Id, ActorEmployeeId = ActorId.Value,
            Action = "DelegateToSubordinate", FromStatus = from, ToStatus = nc.Status,
            Comment = comment?.Trim(), CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await audit.WriteAsync("ارجاع عدم انطباق به زیرمجموعه", "QualityAuditNonconformity", nc.Id.ToString(),
            "کارمند " + delegatedEmployeeId);
        TempData["Success"] = "عدم انطباق به کارمند منتخب ارجاع شد و در کارتابل او قرار گرفت.";
        return RedirectToAction(nameof(Details), new { id = nc.Id });
    }

    // -------------------- 6M cause tree, 5Why and action plan wizard --------------------

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> RootCauseStep1(int id, int taskId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return NotFound();

        if (task.Nonconformity.Status == QualityAuditNonconformityStatuses.ReviewRejected)
        {
            var lastReturnedRound = await db.QualityAuditReviewRounds.AsNoTracking()
                .Include(x => x.ReviewedByEmployee)
                .Where(x => x.NonconformityId == id && x.Status == "Rejected")
                .OrderByDescending(x => x.RoundNumber)
                .FirstOrDefaultAsync();

            ViewBag.LeadAuditorFeedback = lastReturnedRound is null ? null : new
            {
                lastReturnedRound.RoundNumber,
                Reason = lastReturnedRound.ReasonTitleSnapshot,
                Comment = lastReturnedRound.ReviewerComment,
                ReviewerName = lastReturnedRound.ReviewedByEmployee is null
                    ? null
                    : (lastReturnedRound.ReviewedByEmployee.FirstName + " " +
                       lastReturnedRound.ReviewedByEmployee.LastName).Trim(),
                ReviewedAt = lastReturnedRound.ReviewedAtUtc.HasValue
                    ? PersianDateService.FormatDateTime(lastReturnedRound.ReviewedAtUtc.Value.ToLocalTime())
                    : null
            };
        }

        return View(task.Nonconformity);
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> CauseTree(int id, int taskId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return NotFound();
        await EnsureSixMRootsAsync(id);
        var nodes = await db.QualityAuditCauseNodes.AsNoTracking()
            .Where(x => x.NonconformityId == id).OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        var rows = new List<QualityAuditCauseTreeRowVm>();
        // Nullable ParentId values must not be used as Dictionary keys: a null root
        // parent is represented separately, while child groups use non-null IDs only.
        var roots = nodes.Where(x => !x.ParentId.HasValue).ToList();
        var byParent = nodes.Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.ToList());
        void AddChildren(IEnumerable<QualityAuditCauseNode> children, int depth, HashSet<int> path)
        {
            foreach (var child in children)
            {
                if (!path.Add(child.Id)) continue;
                rows.Add(new QualityAuditCauseTreeRowVm { Node = child, Depth = depth });
                if (byParent.TryGetValue(child.Id, out var descendants))
                    AddChildren(descendants, depth + 1, path);
                path.Remove(child.Id);
            }
        }
        AddChildren(roots, 0, []);
        return View(new QualityAuditRootCauseVm
        {
            Nonconformity = task.Nonconformity, Task = task, CauseNodes = rows
        });
    }

    private async Task EnsureSixMRootsAsync(int nonconformityId)
    {
        if (await db.QualityAuditCauseNodes.AnyAsync(x => x.NonconformityId == nonconformityId && x.IsSystemRoot))
            return;
        var order = 10;
        foreach (var root in SixMRoots)
        {
            db.QualityAuditCauseNodes.Add(new QualityAuditCauseNode
            {
                NonconformityId = nonconformityId, RootKey = root.Key,
                Title = root.Title, Description = "", IsSystemRoot = true, SortOrder = order
            });
            order += 10;
        }
        await db.SaveChangesAsync();
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCauseNode(int id, int taskId, int parentId, string? title, string? description)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        var parent = await db.QualityAuditCauseNodes.FirstOrDefaultAsync(x =>
            x.Id == parentId && x.NonconformityId == id);
        if (task is null || task.NonconformityId != id || parent is null ||
            string.IsNullOrWhiteSpace(title))
            return Forbid();
        var siblings = await db.QualityAuditCauseNodes.CountAsync(x => x.NonconformityId == id && x.ParentId == parentId);
        var causeNode = new QualityAuditCauseNode
        {
            NonconformityId = id, ParentId = parentId, RootKey = parent.RootKey,
            Title = title.Trim(), Description = (description ?? "").Trim(),
            IsSystemRoot = false, SortOrder = (siblings + 1) * 10
        };
        db.QualityAuditCauseNodes.Add(causeNode);
        await db.SaveChangesAsync();
        await AddHistoryAsync(task.Nonconformity, ActorId, "Add6MCause",
            task.Nonconformity.Status, task.Nonconformity.Status, causeNode.Title + " — " + causeNode.Description);
        await audit.WriteAsync("افزودن عامل درختواره 6M", "QualityAuditCauseNode", causeNode.Id.ToString(), causeNode.Title);
        return RedirectToAction(nameof(CauseTree), new { id, taskId });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCauseNode(int id, int taskId, int nodeId,
        string? title, string? description)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return Forbid();

        var node = await db.QualityAuditCauseNodes.FirstOrDefaultAsync(x =>
            x.Id == nodeId && x.NonconformityId == id && !x.IsSystemRoot);
        if (node is null) return NotFound();
        title = (title ?? "").Trim();
        description = (description ?? "").Trim();
        if (title.Length == 0 || title.Length > 300 || description.Length > 2000)
        {
            TempData["Error"] = "عنوان گره الزامی است و طول عنوان و شرح باید در محدوده مجاز باشد.";
            return RedirectToAction(nameof(CauseTree), new { id, taskId });
        }

        var before = new { node.Title, node.Description };
        node.Title = title;
        node.Description = description;
        await db.SaveChangesAsync();
        var after = new { node.Title, node.Description };
        var change = System.Text.Json.JsonSerializer.Serialize(new { Before = before, After = after });
        await AddHistoryAsync(task.Nonconformity, ActorId, "Update6MCause",
            task.Nonconformity.Status, task.Nonconformity.Status, change);
        await audit.WriteAsync("ویرایش عامل درختواره 6M", "QualityAuditCauseNode", node.Id.ToString(), node.Title);
        TempData["Success"] = "گره 6M ویرایش و تغییرات آن در تاریخچه ثبت شد.";
        return RedirectToAction(nameof(CauseTree), new { id, taskId });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCauseNode(int id, int taskId, int nodeId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return Forbid();
        var node = await db.QualityAuditCauseNodes.FirstOrDefaultAsync(x =>
            x.Id == nodeId && x.NonconformityId == id && !x.IsSystemRoot);
        if (node is null) return NotFound();
        if (await db.QualityAuditCauseNodes.AnyAsync(x => x.ParentId == nodeId))
        {
            TempData["Error"] = "ابتدا گره‌های زیرمجموعه این علت را حذف کنید.";
            return RedirectToAction(nameof(CauseTree), new { id, taskId });
        }
        db.QualityAuditCauseNodes.Remove(node);
        await db.SaveChangesAsync();
        await AddHistoryAsync(task.Nonconformity, ActorId, "Delete6MCause",
            task.Nonconformity.Status, task.Nonconformity.Status, node.Title + " — " + node.Description);
        await audit.WriteAsync("حذف گره از درختواره 6M", "QualityAuditCauseNode", nodeId.ToString(), node.Title);
        return RedirectToAction(nameof(CauseTree), new { id, taskId });
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> FiveWhy(int id, int taskId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return NotFound();
        var rows = await db.QualityAuditWhys.AsNoTracking().Where(x => x.NonconformityId == id)
            .OrderBy(x => x.WhyNumber).ToListAsync();
        ViewBag.Task = task;
        ViewBag.Whys = rows;
        return View(task.Nonconformity);
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveFiveWhy(int id, int taskId, List<string>? explanations)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return Forbid();
        explanations ??= [];
        if (explanations.Count != 5 || explanations.Any(x => string.IsNullOrWhiteSpace(x)))
        {
            TempData["Error"] = "برای تکمیل روش 5Why، هر پنج مرحله باید با شرح علت تکمیل شود.";
            return RedirectToAction(nameof(FiveWhy), new { id, taskId });
        }
        var old = await db.QualityAuditWhys.Where(x => x.NonconformityId == id).OrderBy(x => x.WhyNumber).ToListAsync();
        var previousWhys = old.Select(x => new { x.WhyNumber, x.Explanation }).ToList();
        db.QualityAuditWhys.RemoveRange(old);
        var normalizedExplanations = explanations.Select(x => x.Trim()).ToList();
        for (var i = 0; i < 5; i++)
            db.QualityAuditWhys.Add(new QualityAuditWhy
            {
                NonconformityId = id, WhyNumber = i + 1, Explanation = normalizedExplanations[i]
            });
        await db.SaveChangesAsync();
        var currentWhys = normalizedExplanations.Select((value, index) =>
            new { WhyNumber = index + 1, Explanation = value }).ToList();
        var whyHistory = System.Text.Json.JsonSerializer.Serialize(new
        {
            Before = previousWhys,
            After = currentWhys
        });
        await AddHistoryAsync(task.Nonconformity, ActorId, "UpdateFiveWhy",
            task.Nonconformity.Status, task.Nonconformity.Status, whyHistory);
        await audit.WriteAsync("ثبت تحلیل 5Why", "QualityAuditNonconformity", id.ToString(), "پنج علت ریشه‌ای ثبت شد");
        return RedirectToAction(nameof(RootCauseActions), new { id, taskId, actionType = QualityAuditActionTypes.Reactive });
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> RootCauseActions(int id, int taskId, string actionType)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id ||
            actionType is not (QualityAuditActionTypes.Reactive or QualityAuditActionTypes.Corrective))
            return NotFound();
        return View(new QualityAuditRootCauseVm
        {
            Task = task, Nonconformity = task.Nonconformity,
            ActionType = actionType,
            Actions = await db.QualityAuditActions.AsNoTracking().Include(x => x.AssignedEmployee)
                .Where(x => x.NonconformityId == id && x.ActionType == actionType && !x.IsDeleted)
                .OrderBy(x => x.StartDate).ThenBy(x => x.Id).ToListAsync(),
            Employees = await ActiveStructureEmployeesAsync()
        });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRootCauseAction(int id, int taskId, string actionType,
        string? title, string? description, string? startDateJalali, string? endDateJalali, int assignedEmployeeId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id ||
            actionType is not (QualityAuditActionTypes.Reactive or QualityAuditActionTypes.Corrective))
            return Forbid();
        if (string.IsNullOrWhiteSpace(title) ||
            !PersianDateService.TryParse(startDateJalali, out var start) ||
            !PersianDateService.TryParse(endDateJalali, out var end) || end.Date < start.Date ||
            !(await ActiveStructureEmployeeIdsAsync()).Contains(assignedEmployeeId))
        {
            TempData["Error"] = "عنوان اقدام، تاریخ‌های شمسی معتبر و مسئول فعال در ساختار سازمانی را بررسی کنید.";
            return RedirectToAction(nameof(RootCauseActions), new { id, taskId, actionType });
        }
        var action = new QualityAuditAction
        {
            NonconformityId = id, ActionType = actionType, Title = title.Trim(),
            Description = (description ?? "").Trim(), StartDate = start.Date, EndDate = end.Date,
            AssignedEmployeeId = assignedEmployeeId, Status = "Planned"
        };
        db.QualityAuditActions.Add(action);
        await db.SaveChangesAsync();
        await AddHistoryAsync(task.Nonconformity, ActorId, "AddRootCauseAction",
            task.Nonconformity.Status, task.Nonconformity.Status,
            (actionType == QualityAuditActionTypes.Reactive ? "اقدام واکنشی: " : "اقدام اصلاحی: ") +
            action.Title + " — مسئول: " + assignedEmployeeId + " — مهلت: " +
            PersianDateService.Format(action.StartDate) + " تا " + PersianDateService.Format(action.EndDate));
        await audit.WriteAsync("افزودن اقدام " + (actionType == QualityAuditActionTypes.Reactive ? "واکنشی" : "اصلاحی"),
            "QualityAuditAction", action.Id.ToString(), action.Title);
        return RedirectToAction(nameof(RootCauseActions), new { id, taskId, actionType });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRootCauseAction(int id, int actionId, string actionType,
        string? title, string? description, string? startDateJalali, string? endDateJalali,
        int assignedEmployeeId, int? taskId = null)
    {
        if (!ActorId.HasValue && !IsAdmin) return Forbid();
        var canManage = await CanManageNonconformityAsync(id);
        var task = taskId.HasValue && ActorId.HasValue
            ? await GetPendingTaskAsync(taskId.Value, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis)
            : null;
        if (!canManage && (task is null || task.NonconformityId != id)) return Forbid();
        if (actionType is not (QualityAuditActionTypes.Reactive or QualityAuditActionTypes.Corrective))
            return BadRequest();

        var item = await db.QualityAuditActions.Include(x => x.Nonconformity)
            .FirstOrDefaultAsync(x => x.Id == actionId && x.NonconformityId == id && !x.IsDeleted);
        if (item is null) return NotFound();
        if (item.Nonconformity.Status == QualityAuditNonconformityStatuses.AwaitingLeadReview)
            return Forbid();
        var wasPackageApproved = item.Nonconformity.Status is QualityAuditNonconformityStatuses.ReviewApproved or
            QualityAuditNonconformityStatuses.Closed or QualityAuditNonconformityStatuses.ManagementReview;
        if (wasPackageApproved && (!ActorId.HasValue ||
            !await db.QualityAuditPeriodMembers.AnyAsync(x => x.PeriodId == item.Nonconformity.PeriodId &&
                x.IsLeadAuditor && x.EmployeeId.HasValue)))
        {
            TempData["Error"] = "برای ویرایش بسته تأییدشده، حساب کاربری متصل به کارمند و سرممیز فعال دوره لازم است.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (item.ActionType != actionType &&
            await db.QualityAuditActions.CountAsync(x => x.NonconformityId == id &&
                x.ActionType == item.ActionType && !x.IsDeleted) <= 1)
        {
            TempData["Error"] = "برای هر یک از دو نوع اقدام، حداقل یک ردیف فعال باید باقی بماند.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (string.IsNullOrWhiteSpace(title) ||
            !PersianDateService.TryParse(startDateJalali, out var start) ||
            !PersianDateService.TryParse(endDateJalali, out var end) || end.Date < start.Date ||
            !(await ActiveStructureEmployeeIdsAsync()).Contains(assignedEmployeeId))
        {
            TempData["Error"] = "عنوان اقدام، تاریخ‌های شمسی معتبر و مسئول فعال در ساختار سازمانی را بررسی کنید.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var before = System.Text.Json.JsonSerializer.Serialize(new
        {
            item.ActionType, item.Title, item.Description, item.StartDate, item.EndDate, item.AssignedEmployeeId
        });
        item.ActionType = actionType;
        item.Title = title.Trim();
        item.Description = (description ?? "").Trim();
        item.StartDate = start.Date;
        item.EndDate = end.Date;
        item.AssignedEmployeeId = assignedEmployeeId;
        item.ReviewStatus = QualityAuditActionReviewStatuses.Pending;
        item.ReviewComment = null;
        item.ReviewedByEmployeeId = null;
        item.ReviewedAtUtc = null;
        item.ExtensionUsed = false;
        item.ExtendedEndDate = null;
        await db.SaveChangesAsync();
        if (wasPackageApproved &&
            !await ReopenRootCauseReviewAsync(item.Nonconformity, ActorId!.Value,
                "ویرایش اقدام پس از تأیید بسته؛ ارسال نسخه اصلاح‌شده برای بررسی مجدد سرممیز"))
        {
            TempData["Error"] = "اقدام ذخیره شد، اما وظیفه بررسی مجدد ساخته نشد. وضعیت دوره و سرممیز را بررسی کنید.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var after = System.Text.Json.JsonSerializer.Serialize(new
        {
            item.ActionType, item.Title, item.Description, item.StartDate, item.EndDate, item.AssignedEmployeeId
        });
        var auditText = "قبل: " + before + " | بعد: " + after;
        if (auditText.Length > 1950) auditText = auditText[..1950];
        await AddHistoryAsync(item.Nonconformity, ActorId, "EditCorrectiveAction", item.Nonconformity.Status,
            item.Nonconformity.Status, auditText);
        await audit.WriteAsync("ویرایش اقدام برنامه ممیزی", "QualityAuditAction", item.Id.ToString(), item.Title);
        TempData["Success"] = "اقدام با حفظ سابقه قبلی و ثبت تغییرات ویرایش شد.";
        return taskId.HasValue && task is not null
            ? RedirectToAction(nameof(RootCauseActions), new { id, taskId = taskId.Value, actionType })
            : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRootCauseAction(int id, int actionId, string actionType,
        int? taskId = null, string? reason = null)
    {
        if (!ActorId.HasValue && !IsAdmin) return Forbid();
        var canManage = await CanManageNonconformityAsync(id);
        var task = taskId.HasValue && ActorId.HasValue
            ? await GetPendingTaskAsync(taskId.Value, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis)
            : null;
        if (!canManage && (task is null || task.NonconformityId != id)) return Forbid();

        var item = await db.QualityAuditActions.Include(x => x.Nonconformity).FirstOrDefaultAsync(x =>
            x.Id == actionId && x.NonconformityId == id && x.ActionType == actionType && !x.IsDeleted);
        if (item is null) return NotFound();
        if (item.Nonconformity.Status == QualityAuditNonconformityStatuses.AwaitingLeadReview)
            return Forbid();
        if (await db.QualityAuditActions.CountAsync(x => x.NonconformityId == id &&
            x.ActionType == item.ActionType && !x.IsDeleted) <= 1)
        {
            TempData["Error"] = "حذف آخرین اقدام فعال از یک نوع مجاز نیست؛ برای حفظ کامل بودن بسته، ابتدا اقدام جایگزین ثبت کنید.";
            return taskId.HasValue ? RedirectToAction(nameof(RootCauseActions), new { id, taskId = taskId.Value, actionType }) :
                RedirectToAction(nameof(Details), new { id });
        }
        var wasPackageApproved = item.Nonconformity.Status is QualityAuditNonconformityStatuses.ReviewApproved or
            QualityAuditNonconformityStatuses.Closed or QualityAuditNonconformityStatuses.ManagementReview;
        if (wasPackageApproved && (!ActorId.HasValue ||
            !await db.QualityAuditPeriodMembers.AnyAsync(x => x.PeriodId == item.Nonconformity.PeriodId &&
                x.IsLeadAuditor && x.EmployeeId.HasValue)))
        {
            TempData["Error"] = "برای حذف اقدام از بسته تأییدشده، حساب کاربری متصل به کارمند و سرممیز فعال دوره لازم است.";
            return RedirectToAction(nameof(Details), new { id });
        }
        item.IsDeleted = true;
        item.DeletedAtUtc = DateTime.UtcNow;
        item.DeletedByEmployeeId = ActorId;
        item.DeletionReason = string.IsNullOrWhiteSpace(reason) ? "حذف نرم توسط مدیر/سرممیز یا کاربر مسئول اصلاح" : reason.Trim();
        await db.SaveChangesAsync();
        if (wasPackageApproved &&
            !await ReopenRootCauseReviewAsync(item.Nonconformity, ActorId!.Value,
                "حذف اقدام از بسته تأییدشده؛ ارسال نسخه اصلاح‌شده برای بررسی مجدد سرممیز"))
        {
            TempData["Error"] = "اقدام از برنامه جاری خارج شد، اما وظیفه بررسی مجدد ساخته نشد. وضعیت دوره و سرممیز را بررسی کنید.";
            return RedirectToAction(nameof(Details), new { id });
        }
        await AddHistoryAsync(item.Nonconformity, ActorId, "SoftDeleteCorrectiveAction",
            item.ReviewStatus, "Deleted", item.Title + " — " + item.DeletionReason);
        await audit.WriteAsync("حذف نرم اقدام برنامه ممیزی با حفظ سوابق", "QualityAuditAction", actionId.ToString(), item.Title);
        TempData["Success"] = "اقدام از برنامه جاری خارج شد و سابقه آن حفظ گردید.";
        return taskId.HasValue && task is not null
            ? RedirectToAction(nameof(RootCauseActions), new { id, taskId = taskId.Value, actionType })
            : RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> RootCausePreview(int id, int taskId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return NotFound();
        var causes = await db.QualityAuditCauseNodes.AsNoTracking().Where(x => x.NonconformityId == id).ToListAsync();
        var whys = await db.QualityAuditWhys.AsNoTracking().Where(x => x.NonconformityId == id).OrderBy(x => x.WhyNumber).ToListAsync();
        var actions = await db.QualityAuditActions.AsNoTracking().Include(x => x.AssignedEmployee)
            .Where(x => x.NonconformityId == id && !x.IsDeleted).OrderBy(x => x.ActionType).ThenBy(x => x.StartDate).ToListAsync();
        if (!causes.Any(x => x.ParentId.HasValue) || whys.Count != 5 ||
            actions.Count(x => x.ActionType == QualityAuditActionTypes.Reactive) == 0 ||
            actions.Count(x => x.ActionType == QualityAuditActionTypes.Corrective) == 0)
        {
            TempData["Error"] = "برای پیش‌نمایش نهایی حداقل یک عامل زیرمجموعه 6M، پنج پاسخ 5Why و حداقل یک اقدام واکنشی و یک اقدام اصلاحی لازم است.";
            return RedirectToAction(nameof(CauseTree), new { id, taskId });
        }
        ViewBag.CauseNodes = causes;
        ViewBag.Whys = whys;
        ViewBag.Actions = actions;
        return View(task);
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitRootCause(int id, int taskId, string? comment)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseAnalysis);
        if (task is null || task.NonconformityId != id) return NotFound();
        var causeCount = await db.QualityAuditCauseNodes.CountAsync(x => x.NonconformityId == id && !x.IsSystemRoot);
        var whyCount = await db.QualityAuditWhys.CountAsync(x => x.NonconformityId == id);
        var reactiveCount = await db.QualityAuditActions.CountAsync(x => x.NonconformityId == id && x.ActionType == QualityAuditActionTypes.Reactive && !x.IsDeleted);
        var correctiveCount = await db.QualityAuditActions.CountAsync(x => x.NonconformityId == id && x.ActionType == QualityAuditActionTypes.Corrective && !x.IsDeleted);
        if (causeCount == 0 || whyCount != 5 || reactiveCount == 0 || correctiveCount == 0)
        {
            TempData["Error"] = "اطلاعات تحلیل علل و اقدامات کامل نیست.";
            return RedirectToAction(nameof(RootCausePreview), new { id, taskId });
        }

        var nc = task.Nonconformity;
        var from = nc.Status;
        await using var tx = await db.Database.BeginTransactionAsync();
        task.Status = "Completed";
        task.CompletedAtUtc = DateTime.UtcNow;
        var submissionComment = (comment ?? "").Trim();
        task.Comment = submissionComment.Length > 1000 ? submissionComment[..1000] : submissionComment;
        nc.Status = QualityAuditNonconformityStatuses.AwaitingLeadReview;
        nc.PlanSubmittedAtUtc = DateTime.UtcNow;

        if (!await CreateRootCauseReviewRoundAsync(nc, ActorId.Value, comment))
        {
            await tx.RollbackAsync();
            TempData["Error"] = "برای این دوره سرممیز کارمند و قابل ارجاع در کارتابل تعریف نشده است. ابتدا عضویت سرممیز را اصلاح کنید.";
            return RedirectToAction(nameof(RootCausePreview), new { id, taskId });
        }

        await AddHistoryAsync(nc, ActorId, "SubmitRootCauseForLeadReview", from, nc.Status,
            "ارسال بسته تحلیل و برنامه اقدام به سرممیز. " + (comment ?? "").Trim());
        await tx.CommitAsync();
        await audit.WriteAsync("ارسال تحلیل علل و برنامه اقدام برای بررسی سرممیز", "QualityAuditNonconformity", id.ToString(), nc.NonconformityCode);
        TempData["Success"] = "بسته تحلیل و برنامه اقدام برای بررسی به کارتابل سرممیز دوره ارسال شد.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet, Authorize(Policy = "Workflow.Inbox")]
    public async Task<IActionResult> ReviewRootCause(int id, int taskId)
    {
        if (!ActorId.HasValue) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseReview);
        if (task is null || task.NonconformityId != id ||
            !await IsLeadAuditorForNonconformityAsync(id, ActorId.Value)) return NotFound();
        var round = await db.QualityAuditReviewRounds.AsNoTracking()
            .Include(x => x.SubmittedByEmployee)
            .FirstOrDefaultAsync(x => x.NonconformityId == id && x.Status == "Pending");
        if (round is null) return NotFound();

        return View(new QualityAuditReviewVm
        {
            Task = task, Nonconformity = task.Nonconformity, Round = round,
            CauseNodes = await db.QualityAuditCauseNodes.AsNoTracking().Where(x => x.NonconformityId == id)
                .OrderBy(x => x.SortOrder).ToListAsync(),
            Whys = await db.QualityAuditWhys.AsNoTracking().Where(x => x.NonconformityId == id)
                .OrderBy(x => x.WhyNumber).ToListAsync(),
            Actions = await db.QualityAuditActions.AsNoTracking().Include(x => x.AssignedEmployee)
                .Where(x => x.NonconformityId == id && !x.IsDeleted)
                .OrderBy(x => x.ActionType).ThenBy(x => x.StartDate).ToListAsync(),
            Reasons = await db.QualityAuditReviewReasons.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync()
        });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideRootCauseReview(int id, int taskId, string decision,
        int? reasonId, string? comment)
    {
        if (!ActorId.HasValue || decision is not ("Approved" or "Rejected")) return Forbid();
        var task = await GetPendingTaskAsync(taskId, ActorId.Value, QualityAuditTaskTypes.RootCauseReview);
        if (task is null || task.NonconformityId != id ||
            !await IsLeadAuditorForNonconformityAsync(id, ActorId.Value)) return Forbid();
        var round = await db.QualityAuditReviewRounds
            .FirstOrDefaultAsync(x => x.NonconformityId == id && x.Status == "Pending");
        if (round is null) return NotFound();

        QualityAuditReviewReason? reason = null;
        if (decision == "Rejected")
        {
            reason = reasonId.HasValue
                ? await db.QualityAuditReviewReasons.FirstOrDefaultAsync(x => x.Id == reasonId.Value && x.IsActive)
                : null;
            if (reason is null)
            {
                TempData["Error"] = "برای عدم تأیید، انتخاب علت از فهرست دلایل فعال الزامی است.";
                return RedirectToAction(nameof(ReviewRootCause), new { id, taskId });
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var nc = task.Nonconformity;
        var from = nc.Status;
        round.Status = decision;
        round.ReviewedByEmployeeId = ActorId.Value;
        round.ReviewedAtUtc = DateTime.UtcNow;
        round.ReasonId = reason?.Id;
        round.ReasonTitleSnapshot = reason?.Title ?? "";
        round.ReviewerComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        task.Status = "Completed";
        task.CompletedAtUtc = DateTime.UtcNow;
        var taskDecisionComment = (decision == "Approved" ? "تأیید سرممیز" : "عدم تأیید: " + reason!.Title) +
            (string.IsNullOrWhiteSpace(comment) ? "" : " — " + comment.Trim());
        task.Comment = taskDecisionComment.Length > 1000 ? taskDecisionComment[..1000] : taskDecisionComment;

        if (decision == "Approved")
        {
            nc.Status = QualityAuditNonconformityStatuses.ReviewApproved;
        }
        else
        {
            nc.Status = QualityAuditNonconformityStatuses.ReviewRejected;
            db.QualityAuditTasks.Add(new QualityAuditTask
            {
                NonconformityId = id,
                AssignedEmployeeId = round.SubmittedByEmployeeId,
                AssignedByEmployeeId = ActorId.Value,
                TaskType = QualityAuditTaskTypes.RootCauseAnalysis,
                Status = "Pending",
                Comment = "بازگشت برای بازنگری. علت: " + reason!.Title,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
        var historyComment = decision == "Rejected"
            ? "علت عدم تأیید: " + reason!.Title + "؛ ملاحظات سرممیز: " + (comment ?? "")
            : "بسته تحلیل علل و برنامه اقدام توسط سرممیز تأیید شد. ملاحظات: " + (comment ?? "");
        await AddHistoryAsync(nc, ActorId, decision == "Approved" ? "RootCauseReviewApproved" : "RootCauseReviewReturned",
            from, nc.Status, historyComment);
        await tx.CommitAsync();
        await audit.WriteAsync(decision == "Approved" ? "تأیید بسته تحلیل علل توسط سرممیز" : "بازگشت بسته تحلیل علل برای بازنگری",
            "QualityAuditNonconformity", id.ToString(), "دور " + round.RoundNumber + " · " + (reason?.Title ?? decision));
        TempData["Success"] = decision == "Approved"
            ? "تحلیل علل و برنامه اقدام تأیید شد."
            : "بسته برای اصلاح به کارتابل همان کاربری که آن را ارسال کرده بود بازگردانده شد.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Manage")]
    public async Task<IActionResult> ReviewReasons()
    {
        return View(await db.QualityAuditReviewReasons.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync());
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReviewReason(int id, string? title, int sortOrder)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0 || title.Length > 200 ||
            await db.QualityAuditReviewReasons.AnyAsync(x => x.Id != id && x.Title == title))
        {
            TempData["Error"] = "عنوان علت عدم تأیید الزامی است و نباید تکراری باشد.";
            return RedirectToAction(nameof(ReviewReasons));
        }
        var item = id == 0 ? new QualityAuditReviewReason() :
            await db.QualityAuditReviewReasons.FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new InvalidOperationException("علت عدم تأیید یافت نشد.");
        item.Title = title; item.SortOrder = sortOrder; item.IsActive = true;
        if (id == 0) db.QualityAuditReviewReasons.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync(id == 0 ? "افزودن علت عدم تأیید ممیزی" : "ویرایش علت عدم تأیید ممیزی",
            "QualityAuditReviewReason", item.Id.ToString(), item.Title);
        TempData["Success"] = "علت عدم تأیید ذخیره شد.";
        return RedirectToAction(nameof(ReviewReasons));
    }

    [HttpPost, Authorize(Policy = "QualityAudits.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateReviewReason(int id)
    {
        var item = await db.QualityAuditReviewReasons.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        item.IsActive = false;
        await db.SaveChangesAsync();
        await audit.WriteAsync("غیرفعال‌سازی علت عدم تأیید ممیزی", "QualityAuditReviewReason", id.ToString(), item.Title);
        TempData["Success"] = "علت غیرفعال شد؛ سوابق قبلی با عنوان ذخیره‌شده حفظ می‌شوند.";
        return RedirectToAction(nameof(ReviewReasons));
    }

    [HttpGet, Authorize(Policy = "QualityAudits.Reports")]
    public async Task<IActionResult> Reports()
    {
        var rows = await db.QualityAuditNonconformities.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Include(x => x.Period).Include(x => x.Process).Include(x => x.Reference)
            .Include(x => x.ResponsibleEmployee)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync();
        ViewBag.SeverityCounts = rows.GroupBy(x => x.Severity).ToDictionary(x => x.Key, x => x.Count());
        ViewBag.StatusCounts = rows.GroupBy(x => x.Status).ToDictionary(x => x.Key, x => x.Count());
        var actionRows = await db.QualityAuditActions.AsNoTracking()
            .Where(x => !x.IsDeleted && !x.Nonconformity.IsDeleted)
            .Include(x => x.Nonconformity).ThenInclude(x => x.Period)
            .Include(x => x.Nonconformity).ThenInclude(x => x.Process)
            .Include(x => x.AssignedEmployee)
            .OrderBy(x => x.EndDate).ThenBy(x => x.NonconformityId).ToListAsync();
        var today = MonthlyPerformanceService.NowIran().Date;
        ViewBag.ActionRows = actionRows;
        ViewBag.ActionStatusCounts = actionRows.GroupBy(x => QualityAuditActionReviewStatuses.MonitoringStatus(x, today))
            .ToDictionary(x => x.Key, x => x.Count());
        ViewBag.ActionTotal = actionRows.Count;
        return View(rows);
    }
    private async Task<bool> CanManageNonconformityAsync(int id)
    {
        if (IsAdmin || User.HasClaim("Permission", "QualityAudits.Manage")) return true;
        return ActorId.HasValue && await IsLeadAuditorForNonconformityAsync(id, ActorId.Value);
    }

    private async Task<bool> ReopenRootCauseReviewAsync(QualityAuditNonconformity nc,
        int actorEmployeeId, string? reason)
    {
        if (!await db.QualityAuditPeriodMembers.AnyAsync(x =>
            x.PeriodId == nc.PeriodId && x.IsLeadAuditor && x.EmployeeId.HasValue))
            return false;

        var previousStatus = nc.Status;
        nc.Status = QualityAuditNonconformityStatuses.AwaitingLeadReview;
        await db.SaveChangesAsync();
        if (!await CreateRootCauseReviewRoundAsync(nc, actorEmployeeId, reason))
        {
            nc.Status = previousStatus;
            await db.SaveChangesAsync();
            return false;
        }

        await AddHistoryAsync(nc, actorEmployeeId, "ReopenRootCauseReview",
            previousStatus, nc.Status, reason ?? "نسخه تأییدشده تغییر کرد و برای بررسی مجدد ارسال شد.");
        return true;
    }

    private async Task<bool> CreateRootCauseReviewRoundAsync(QualityAuditNonconformity nc,
        int submittedByEmployeeId, string? submissionComment)
    {
        var leadEmployeeId = await db.QualityAuditPeriodMembers.AsNoTracking()
            .Where(x => x.PeriodId == nc.PeriodId && x.IsLeadAuditor && x.EmployeeId.HasValue)
            .Select(x => x.EmployeeId).FirstOrDefaultAsync();
        if (!leadEmployeeId.HasValue) return false;
        if (await db.QualityAuditTasks.AnyAsync(x => x.NonconformityId == nc.Id &&
            x.TaskType == QualityAuditTaskTypes.RootCauseReview && x.Status == "Pending"))
            return false;

        var lastRoundNumber = await db.QualityAuditReviewRounds
            .Where(x => x.NonconformityId == nc.Id)
            .MaxAsync(x => (int?)x.RoundNumber);
        var roundNumber = (lastRoundNumber ?? 0) + 1;
        var causes = await db.QualityAuditCauseNodes.AsNoTracking()
            .Where(x => x.NonconformityId == nc.Id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.ParentId, x.RootKey, x.Title, x.Description, x.IsSystemRoot, x.SortOrder })
            .ToListAsync();
        var whys = await db.QualityAuditWhys.AsNoTracking()
            .Where(x => x.NonconformityId == nc.Id)
            .OrderBy(x => x.WhyNumber).Select(x => new { x.WhyNumber, x.Explanation }).ToListAsync();
        var actions = await db.QualityAuditActions.AsNoTracking()
            .Where(x => x.NonconformityId == nc.Id && !x.IsDeleted)
            .OrderBy(x => x.ActionType).ThenBy(x => x.StartDate).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.ActionType, x.Title, x.Description, x.StartDate, x.EndDate, x.AssignedEmployeeId, x.Status })
            .ToListAsync();
        var snapshot = System.Text.Json.JsonSerializer.Serialize(new
        {
            CapturedAtUtc = DateTime.UtcNow,
            Nonconformity = new
            {
                nc.Id, nc.NonconformityCode, nc.RequirementSource, nc.ReferenceId, nc.ClauseId,
                nc.ExternalRequirementReference, nc.Severity, nc.Description, nc.IsNew, nc.IsRepeat,
                nc.PotentialOtherProducts, nc.PotentialOtherProcesses, nc.ResponsibleEmployeeId
            },
            CauseNodes = causes, FiveWhy = whys, Actions = actions
        });

        db.QualityAuditReviewRounds.Add(new QualityAuditReviewRound
        {
            NonconformityId = nc.Id, RoundNumber = roundNumber,
            SubmittedByEmployeeId = submittedByEmployeeId, SubmittedAtUtc = DateTime.UtcNow,
            Status = "Pending",
            SubmissionComment = string.IsNullOrWhiteSpace(submissionComment) ? null : submissionComment.Trim(),
            SnapshotJson = snapshot
        });
        db.QualityAuditTasks.Add(new QualityAuditTask
        {
            NonconformityId = nc.Id, AssignedEmployeeId = leadEmployeeId.Value,
            AssignedByEmployeeId = submittedByEmployeeId, TaskType = QualityAuditTaskTypes.RootCauseReview,
            Status = "Pending", Comment = "بررسی بسته تحلیل و برنامه اقدام؛ دور " + roundNumber,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }

    private async Task<bool> IsLeadAuditorAsync(int periodId, int employeeId) =>
        await db.QualityAuditPeriodMembers.AnyAsync(m => m.PeriodId == periodId && m.EmployeeId == employeeId && m.IsLeadAuditor);

    private async Task<bool> IsLeadAuditorForNonconformityAsync(int id, int employeeId)
    {
        var periodId = await db.QualityAuditNonconformities.Where(x => x.Id == id).Select(x => x.PeriodId).FirstOrDefaultAsync();
        return periodId > 0 && await IsLeadAuditorAsync(periodId, employeeId);
    }

    private async Task<bool> CanReviewActionAsync(int actionId, int employeeId)
    {
        var action = await db.QualityAuditActions.AsNoTracking().Where(a => a.Id == actionId)
            .Select(a => new { a.Nonconformity.PeriodId, a.Nonconformity.ProcessId }).FirstOrDefaultAsync();
        if (action is null) return false;
        if (await IsLeadAuditorAsync(action.PeriodId, employeeId)) return true;
        return await db.QualityAuditProcessAssignments.AnyAsync(a => a.PeriodId == action.PeriodId &&
            a.ProcessId == action.ProcessId && a.Auditors.Any(m => m.PeriodMember.EmployeeId == employeeId));
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAction(int id, int actionId, string decision, string? comment)
    {
        if (!ActorId.HasValue || decision is not (QualityAuditActionReviewStatuses.Approved or QualityAuditActionReviewStatuses.Rejected)) return Forbid();
        var action = await db.QualityAuditActions.Include(x => x.Nonconformity).FirstOrDefaultAsync(x => x.Id == actionId && x.NonconformityId == id);
        if (action is null || action.IsDeleted) return NotFound();
        if (!await CanReviewActionAsync(actionId, ActorId.Value)) return Forbid();
        if (action.Nonconformity.Status is not (QualityAuditNonconformityStatuses.ReviewApproved or QualityAuditNonconformityStatuses.Open))
            return Forbid();
        var previous = action.ReviewStatus;
        action.ReviewStatus = decision;
        action.ReviewComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        action.ReviewedByEmployeeId = ActorId.Value;
        action.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        db.QualityAuditHistories.Add(new QualityAuditHistory {
            NonconformityId = id, ActorEmployeeId = ActorId.Value,
            Action = decision == QualityAuditActionReviewStatuses.Approved ? "ApproveAction" : "RejectAction",
            FromStatus = previous, ToStatus = decision, Comment = $"اقدام {action.Title}: {action.ReviewComment}".Trim(),
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await audit.WriteAsync("ارزیابی اقدام ممیزی", "QualityAuditAction", actionId.ToString(), decision + " · " + action.Title);
        TempData["Success"] = "نتیجه ارزیابی اقدام ثبت شد.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ExtendActionDeadline(int id, int actionId, string? newEndDateJalali, string? comment)
    {
        if (!ActorId.HasValue) return Forbid();
        var action = await db.QualityAuditActions.Include(x => x.Nonconformity).FirstOrDefaultAsync(x => x.Id == actionId && x.NonconformityId == id);
        if (action is null || action.IsDeleted) return NotFound();
        if (!await CanReviewActionAsync(actionId, ActorId.Value)) return Forbid();
        if (action.Nonconformity.Status is not (QualityAuditNonconformityStatuses.ReviewApproved or QualityAuditNonconformityStatuses.Open))
            return Forbid();
        if (action.ExtensionUsed || action.ReviewStatus != QualityAuditActionReviewStatuses.Pending ||
            !PersianDateService.TryParse(newEndDateJalali, out var newEnd) || newEnd.Date <= action.EffectiveEndDate.Date)
        {
            TempData["Error"] = "تمدید مهلت فقط یک‌بار و با تاریخی بعد از مهلت جاری امکان‌پذیر است.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (action.Nonconformity.Status is QualityAuditNonconformityStatuses.Closed or QualityAuditNonconformityStatuses.ManagementReview) return Forbid();
        var oldEnd = action.EffectiveEndDate;
        action.ExtendedEndDate = newEnd.Date; action.ExtensionUsed = true;
        await db.SaveChangesAsync();
        db.QualityAuditHistories.Add(new QualityAuditHistory {
            NonconformityId = id, ActorEmployeeId = ActorId.Value, Action = "ExtendActionDeadline",
            FromStatus = oldEnd.ToString("yyyy-MM-dd"), ToStatus = newEnd.ToString("yyyy-MM-dd"),
            Comment = string.IsNullOrWhiteSpace(comment) ? "تمدید یک‌باره مهلت اقدام" : comment.Trim(), CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await audit.WriteAsync("تمدید یک‌باره مهلت اقدام", "QualityAuditAction", actionId.ToString(), newEnd.ToString("yyyy-MM-dd"));
        TempData["Success"] = "مهلت اقدام با موفقیت تمدید شد.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "Workflow.Inbox"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SetNonconformityOutcome(int id, string outcome, string? comment)
    {
        if (!ActorId.HasValue || outcome is not ("Closed" or "ManagementReview")) return Forbid();
        var nc = await db.QualityAuditNonconformities.FirstOrDefaultAsync(x => x.Id == id);
        if (nc is null) return NotFound();
        if (!await IsLeadAuditorForNonconformityAsync(id, ActorId.Value)) return Forbid();
        if (nc.Status is QualityAuditNonconformityStatuses.Closed or QualityAuditNonconformityStatuses.ManagementReview) return Forbid();
        if (nc.Status is not (QualityAuditNonconformityStatuses.ReviewApproved or QualityAuditNonconformityStatuses.Open))
        {
            TempData["Error"] = "تصمیم نهایی فقط پس از تأیید بسته تحلیل و برنامه اقدام توسط سرممیز امکان‌پذیر است.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var actions = await db.QualityAuditActions.Where(x => x.NonconformityId == id && !x.IsDeleted).ToListAsync();
        if (actions.Count == 0 || actions.Any(x => x.ReviewStatus == QualityAuditActionReviewStatuses.Pending))
        {
            TempData["Error"] = "تا زمانی که همه اقدامات واکنشی و اصلاحی تعیین تکلیف نشده‌اند، تغییر وضعیت نهایی ممکن نیست.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (outcome == "Closed" && actions.Any(x => x.ReviewStatus != QualityAuditActionReviewStatuses.Approved))
        {
            TempData["Error"] = "بستن عدم‌انطباق فقط در صورت تأیید همه اقدامات واکنشی و اصلاحی امکان‌پذیر است.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (outcome == "ManagementReview" && actions.All(x => x.ReviewStatus == QualityAuditActionReviewStatuses.Approved))
        {
            TempData["Error"] = "ارجاع به بازنگری مدیریت زمانی مجاز است که حداقل یک اقدام تأیید نشده باشد.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var from = nc.Status;
        nc.Status = outcome == "Closed" ? QualityAuditNonconformityStatuses.Closed : QualityAuditNonconformityStatuses.ManagementReview;
        await db.SaveChangesAsync();
        await AddHistoryAsync(nc, ActorId, outcome == "Closed" ? "CloseNonconformity" : "ReferToManagementReview", from, nc.Status, comment);
        await audit.WriteAsync("تغییر وضعیت نهایی عدم انطباق", "QualityAuditNonconformity", id.ToString(), nc.Status);
        TempData["Success"] = outcome == "Closed" ? "عدم‌انطباق بسته شد." : "عدم‌انطباق به بازنگری مدیریت ارجاع شد.";
        return RedirectToAction(nameof(Details), new { id });
    }

}
