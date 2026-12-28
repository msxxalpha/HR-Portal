using System.Security.Claims;
using System.Text.Json;
using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Controllers;

[Authorize]
public sealed class EngineeringDocumentsController(
    HRPortalDbContext db,
    EngineeringDocumentFileStore fileStore,
    EngineeringDocumentImageStore imageStore,
    IAntiforgery antiforgery,
    InputQueryService inputQueries,
    AuditService audit) : Controller
{
    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> Manage(int? nodeId)
    {
        var nodes = await db.EngineeringDocumentNodes.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
            .Select(x => new { id = x.Id, parentId = x.ParentId, title = x.Title, sortOrder = x.SortOrder, isActive = x.IsActive })
            .ToListAsync();
        ViewBag.TreeJson = JsonSerializer.Serialize(nodes);
        ViewBag.SelectedNodeId = nodeId;
        ViewBag.Types = await db.EngineeringDocumentTypes.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        await audit.WriteAsync("مشاهده صفحه مدیریت مستندات مهندسی", nameof(EngineeringDocumentNode),
            nodeId?.ToString(), nodeId.HasValue ? "مدیریت آرشیو با گره انتخاب‌شده " + nodeId.Value : "ورود به مدیریت ساختار آرشیو");
        return View();
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> BasicInfo(int? editId)
    {
        ViewBag.Editing = editId.HasValue
            ? await db.EngineeringDocumentTypes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == editId.Value)
            : null;
        var types = await db.EngineeringDocumentTypes.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        await audit.WriteAsync("مشاهده فرم اطلاعات پایه مستندات مهندسی", nameof(EngineeringDocumentType),
            editId?.ToString(), editId.HasValue ? "مشاهده فرم ویرایش نوع مستند" : "مشاهده فهرست انواع مستند");
        return View(types);
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> NodeDocuments(int nodeId)
    {
        var exists = await db.EngineeringDocumentNodes.AsNoTracking().AnyAsync(x => x.Id == nodeId);
        if (!exists) return NotFound();

        var rows = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.NodeId == nodeId)
            .OrderBy(x => x.Title)
            .Select(x => new
            {
                x.Id,
                x.Title,
                x.TypeId,
                TypeTitle = x.Type.Title,
                x.DocumentNumber,
                x.RevisionLabel,
                x.RelatedProductCode,
                x.RelatedProductTitle,
                x.Keywords,
                x.Description,
                x.PublishDate,
                x.EffectiveDate,
                x.IsActive,
                x.IsPublished,
                x.HasBeenPublished,
                VersionNumber = x.Versions.Where(v => v.IsCurrent).Select(v => (int?)v.VersionNumber).FirstOrDefault() ?? 0,
                UploadedAtUtc = x.Versions.Where(v => v.IsCurrent).Select(v => (DateTime?)v.UploadedAtUtc).FirstOrDefault(),
                UploadedByName = x.Versions.Where(v => v.IsCurrent).Select(v => v.UploadedByName).FirstOrDefault() ?? ""
            })
            .ToListAsync();

        await audit.WriteAsync("مشاهده فهرست مستندهای گره آرشیو", nameof(EngineeringDocumentNode), nodeId.ToString(),
            "تعداد مستندهای بارگذاری‌شده در گره: " + rows.Count);
        return Json(rows.Select(x => new
        {
            x.Id, x.Title, x.TypeId, x.TypeTitle, x.DocumentNumber, x.RevisionLabel,
            x.RelatedProductCode, x.RelatedProductTitle, x.Keywords, x.Description,
            publishDate = x.PublishDate.HasValue ? PersianDateService.Format(x.PublishDate.Value) : "—",
            effectiveDate = x.EffectiveDate.HasValue ? PersianDateService.Format(x.EffectiveDate.Value) : "",
            x.IsActive, x.IsPublished, x.HasBeenPublished, x.VersionNumber,
            uploadedAt = x.UploadedAtUtc.HasValue ? PersianDateService.FormatDateTime(x.UploadedAtUtc.Value.ToLocalTime()) : "—",
            x.UploadedByName
        }));
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateNode(int? parentId, string title, int sortOrder = 0)
    {
        title = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Json(new { success = false, message = "عنوان گره الزامی و حداکثر ۲۰۰ نویسه است." });
        if (parentId.HasValue)
        {
            var parent = await db.EngineeringDocumentNodes.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == parentId.Value);
            if (parent is null)
                return Json(new { success = false, message = "گره والد پیدا نشد." });
            if (await db.EngineeringDocuments.AnyAsync(x => x.NodeId == parentId.Value))
                return Json(new { success = false, message = "گره‌ای که مستند دارد نمی‌تواند زیرگره جدید داشته باشد؛ ابتدا مستندها را به گره دیگری منتقل کنید." });
        }

        var lastOrder = await db.EngineeringDocumentNodes
            .Where(x => x.ParentId == parentId)
            .Select(x => (int?)x.SortOrder)
            .MaxAsync() ?? 0;
        var node = new EngineeringDocumentNode
        {
            ParentId = parentId,
            Title = title,
            SortOrder = sortOrder > 0 ? sortOrder : lastOrder + 10,
            IsActive = true
        };
        db.EngineeringDocumentNodes.Add(node);
        await db.SaveChangesAsync();
        await audit.WriteAsync("ایجاد گره آرشیو مستندات مهندسی", nameof(EngineeringDocumentNode), node.Id.ToString(), title);
        return Json(new { success = true, id = node.Id, title = node.Title, parentId = node.ParentId });
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateNode(int id, string title)
    {
        var node = await db.EngineeringDocumentNodes.FindAsync(id);
        if (node is null) return Json(new { success = false, message = "گره پیدا نشد." });
        title = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Json(new { success = false, message = "عنوان گره الزامی و حداکثر ۲۰۰ نویسه است." });
        node.Title = title;
        node.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync("ویرایش گره آرشیو مستندات مهندسی", nameof(EngineeringDocumentNode), id.ToString(), title);
        return Json(new { success = true, id = node.Id });
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteNode(int id)
    {
        var node = await db.EngineeringDocumentNodes.FindAsync(id);
        if (node is null) return Json(new { success = false, message = "گره پیدا نشد." });
        if (await db.EngineeringDocumentNodes.AnyAsync(x => x.ParentId == id))
            return Json(new { success = false, message = "ابتدا زیرگره‌های این گره را جابجا یا حذف کنید." });

        var documents = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.NodeId == id)
            .Select(x => new { x.Id, x.Title })
            .ToListAsync(HttpContext.RequestAborted);
        var isAdmin = User.HasClaim("IsAdmin", "1");
        if (documents.Count > 0 && !isAdmin)
            return Json(new { success = false, message = "حذف گره دارای مستند فقط برای مدیر سیستم مجاز است." });

        var documentIds = documents.Select(x => x.Id).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var versionQuery = db.EngineeringDocumentVersions
            .Where(x => documentIds.Contains(x.EngineeringDocumentId));
        var versionCount = documentIds.Length == 0
            ? 0
            : await versionQuery.CountAsync(HttpContext.RequestAborted);

        // Delete BLOB rows in SQL Server without materializing PDF byte arrays in application memory.
        if (documentIds.Length > 0)
        {
            await versionQuery.ExecuteDeleteAsync(HttpContext.RequestAborted);
            await db.EngineeringDocuments.Where(x => x.NodeId == id)
                .ExecuteDeleteAsync(HttpContext.RequestAborted);
        }

        db.EngineeringDocumentNodes.Remove(node);
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        imageStore.DeleteForDocuments(documentIds);

        var deletedTitles = string.Join("؛ ", documents.Select(x => $"{x.Id}:{x.Title}"));
        await audit.WriteAsync("حذف گره آرشیو مستندات مهندسی", nameof(EngineeringDocumentNode), id.ToString(),
            $"گره: {node.Title} | تعداد مستند حذف‌شده: {documents.Count} | تعداد نسخه و فایل PDF حذف‌شده: {versionCount} | اسناد: {deletedTitles}");
        return Json(new { success = true });
    }

        [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveNode(int id, int? parentId, int position)
    {
        var node = await db.EngineeringDocumentNodes.FindAsync(id);
        if (node is null) return Json(new { success = false, message = "گره مبدأ پیدا نشد." });
        var originalParentId = node.ParentId;
        if (parentId == id)
            return Json(new { success = false, message = "یک گره نمی‌تواند والد خودش باشد." });
        if (parentId.HasValue)
        {
            if (!await db.EngineeringDocumentNodes.AnyAsync(x => x.Id == parentId.Value))
                return Json(new { success = false, message = "گره مقصد پیدا نشد." });
            if (await db.EngineeringDocuments.AnyAsync(x => x.NodeId == parentId.Value))
                return Json(new { success = false, message = "گره مقصد دارای مستند است و نمی‌تواند والد گره دیگری شود." });

            var ancestorId = parentId;
            var visited = new HashSet<int>();
            while (ancestorId.HasValue && visited.Add(ancestorId.Value))
            {
                if (ancestorId.Value == id)
                    return Json(new { success = false, message = "جابجایی باعث ایجاد چرخه در درختواره می‌شود." });
                ancestorId = await db.EngineeringDocumentNodes.AsNoTracking()
                    .Where(x => x.Id == ancestorId.Value)
                    .Select(x => x.ParentId)
                    .FirstOrDefaultAsync();
            }
        }

        var oldParentTitle = originalParentId.HasValue
            ? await db.EngineeringDocumentNodes.Where(x => x.Id == originalParentId.Value)
                .Select(x => x.Title).FirstOrDefaultAsync()
            : "ریشه";
        var newParentTitle = parentId.HasValue
            ? await db.EngineeringDocumentNodes.Where(x => x.Id == parentId.Value)
                .Select(x => x.Title).FirstOrDefaultAsync()
            : "ریشه";

        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var destinationSiblings = await db.EngineeringDocumentNodes
            .Where(x => x.ParentId == parentId && x.Id != id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
            .ToListAsync(HttpContext.RequestAborted);
        var insertAt = Math.Clamp(position, 0, destinationSiblings.Count);
        destinationSiblings.Insert(insertAt, node);
        node.ParentId = parentId;
        node.UpdatedAtUtc = DateTime.UtcNow;
        for (var index = 0; index < destinationSiblings.Count; index++)
            destinationSiblings[index].SortOrder = (index + 1) * 10;

        if (originalParentId != parentId)
        {
            var oldSiblings = await db.EngineeringDocumentNodes
                .Where(x => x.ParentId == originalParentId && x.Id != id)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
                .ToListAsync(HttpContext.RequestAborted);
            for (var index = 0; index < oldSiblings.Count; index++)
                oldSiblings[index].SortOrder = (index + 1) * 10;
        }

        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await audit.WriteAsync("جابجایی و مرتب‌سازی گره آرشیو مستندات مهندسی", nameof(EngineeringDocumentNode), id.ToString(),
            $"گره «{node.Title}» از «{oldParentTitle}» به «{newParentTitle}» منتقل و در موقعیت {insertAt + 1} مرتب شد.");
        return Json(new { success = true });
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveType(int id, string title, string? description, int sortOrder = 0, bool isActive = true)
    {
        title = (title ?? "").Trim();
        description = (description ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 150)
        {
            TempData["Error"] = "عنوان نوع مستند الزامی و حداکثر ۱۵۰ نویسه است.";
            return RedirectToAction(nameof(BasicInfo));
        }
        if (description.Length > 500)
        {
            TempData["Error"] = "شرح نوع مستند نمی‌تواند بیش از ۵۰۰ نویسه باشد.";
            return RedirectToAction(nameof(BasicInfo));
        }
        if (await db.EngineeringDocumentTypes.AnyAsync(x => x.Id != id && x.Title == title))
        {
            TempData["Error"] = "این عنوان نوع مستند قبلاً ثبت شده است.";
            return RedirectToAction(nameof(BasicInfo), new { editId = id > 0 ? id : (int?)null });
        }

        EngineeringDocumentType type;
        if (id > 0)
        {
            type = await db.EngineeringDocumentTypes.FindAsync(id) ?? throw new InvalidOperationException("نوع مستند پیدا نشد.");
        }
        else
        {
            type = new EngineeringDocumentType();
            db.EngineeringDocumentTypes.Add(type);
        }
        type.Title = title;
        type.Description = description;
        type.SortOrder = Math.Max(0, sortOrder);
        type.IsActive = isActive;
        type.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync(id > 0 ? "ویرایش نوع مستند مهندسی" : "ایجاد نوع مستند مهندسی",
            nameof(EngineeringDocumentType), type.Id.ToString(), title);
        TempData["Success"] = "اطلاعات نوع مستند ذخیره شد.";
        return RedirectToAction(nameof(BasicInfo));
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleType(int id)
    {
        var type = await db.EngineeringDocumentTypes.FindAsync(id);
        if (type is null) return NotFound();
        type.IsActive = !type.IsActive;
        type.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync(type.IsActive ? "فعال‌سازی نوع مستند مهندسی" : "غیرفعال‌سازی نوع مستند مهندسی",
            nameof(EngineeringDocumentType), id.ToString(), type.Title);
        return RedirectToAction(nameof(BasicInfo));
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ProductLookup()
    {
        var result = await inputQueries.ExecuteLookupAsync("لیست کالاها");
        await audit.WriteAsync(result.Success ? "دریافت فهرست کالاها برای مستند مهندسی" : "خطا در دریافت فهرست کالاها برای مستند مهندسی",
            "InputQuery", "لیست کالاها", result.Success ? "تعداد اقلام: " + result.Items.Count : result.ErrorMessage);
        if (!result.Success)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { success = false, message = result.ErrorMessage });

        return Json(new
        {
            success = true,
            items = result.Items.Select(x => new { code = x.Code, title = x.Title })
        });
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken, RequestSizeLimit(40_000_000)]
    public async Task<IActionResult> Upload(
        int nodeId, int documentId, int typeId, string title,
        string? effectiveDate, string? documentNumber, string? revisionLabel,
        string? relatedProductCode, string? keywords, string? description, string? changeNote, IFormFile? file)
    {
        title = (title ?? "").Trim();
        if (title.Length is < 1 or > 250)
            return UploadError(nodeId, "عنوان مستند الزامی و حداکثر ۲۵۰ نویسه است.");

        DateTime? parsedEffectiveDate = null;
        if (!string.IsNullOrWhiteSpace(effectiveDate))
        {
            if (!PersianDateService.TryParse(effectiveDate, out var effective))
                return UploadError(nodeId, "تاریخ اجرا معتبر نیست.");
            parsedEffectiveDate = effective;
        }

        documentNumber = (documentNumber ?? "").Trim();
        revisionLabel = (revisionLabel ?? "").Trim();
        relatedProductCode = (relatedProductCode ?? "").Trim();
        keywords = (keywords ?? "").Trim();
        description = (description ?? "").Trim();
        changeNote = (changeNote ?? "").Trim();
        if (documentNumber.Length > 100 || revisionLabel.Length > 50 || relatedProductCode.Length > 100 ||
            keywords.Length > 500 || description.Length > 2000 || changeNote.Length > 500)
            return UploadError(nodeId, "طول یکی از فیلدهای شماره، بازنگری، کلیدواژه، شرح یا یادداشت نسخه بیش از حد مجاز است.");

        var node = await db.EngineeringDocumentNodes.FirstOrDefaultAsync(x => x.Id == nodeId && x.IsActive);
        if (node is null) return UploadError(nodeId, "گره انتخاب‌شده پیدا نشده یا غیرفعال است.");
        if (await db.EngineeringDocumentNodes.AnyAsync(x => x.ParentId == nodeId))
            return UploadError(nodeId, "بارگذاری مستند فقط در آخرین گره هر شاخه مجاز است.");
        if (!await db.EngineeringDocumentTypes.AnyAsync(x => x.Id == typeId && x.IsActive))
            return UploadError(nodeId, "نوع مستند معتبر و فعال را انتخاب کنید.");
        EngineeringDocument? document = null;
        if (documentId > 0)
        {
            document = await db.EngineeringDocuments.FirstOrDefaultAsync(x => x.Id == documentId && x.NodeId == nodeId);
            if (document is null) return UploadError(nodeId, "مستند انتخاب‌شده متعلق به این گره نیست یا پیدا نشد.");
        }

        var isUnpublishedDraftEdit = document is not null && !document.IsPublished && !document.HasBeenPublished;
        var hasNewFile = file is { Length: > 0 };
        if (!hasNewFile && !isUnpublishedDraftEdit)
            return UploadError(nodeId, "برای ثبت مستند یا بارگذاری نسخه جدید، انتخاب فایل PDF الزامی است. فقط پیش‌نویسی که تاکنون منتشر نشده باشد بدون فایل قابل ویرایش است.");

        var relatedProductTitle = "";
        if (!string.IsNullOrWhiteSpace(relatedProductCode))
        {
            if (document is not null &&
                string.Equals(document.RelatedProductCode, relatedProductCode, StringComparison.OrdinalIgnoreCase))
            {
                // Keep the saved display snapshot when a catalog item has since
                // been removed from the source lookup query.
                relatedProductTitle = document.RelatedProductTitle;
            }
            else
            {
                var products = await inputQueries.ExecuteLookupAsync("لیست کالاها");
                if (!products.Success)
                    return UploadError(nodeId, "اعتبارسنجی محصول/قطعه انجام نشد: " + products.ErrorMessage);

                var selectedProduct = products.Items.FirstOrDefault(x =>
                    string.Equals(x.Code, relatedProductCode, StringComparison.OrdinalIgnoreCase));
                if (selectedProduct is null)
                    return UploadError(nodeId, "محصول/قطعه انتخاب‌شده در فهرست فعال کالاها وجود ندارد؛ دوباره آن را انتخاب کنید.");

                relatedProductTitle = selectedProduct.Title;
            }
        }

        byte[]? pdfContent = null;
        if (hasNewFile)
        {
            try
            {
                pdfContent = await fileStore.ReadPdfAsync(file!, HttpContext.RequestAborted);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                return UploadError(nodeId, exception.Message);
            }
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
            var actorName = GetCurrentUserName();
            var personnelNumber = User.FindFirst("PersonnelNumber")?.Value ?? "";

            if (document is null)
            {
                document = new EngineeringDocument
                {
                    NodeId = nodeId,
                    CreatedByName = actorName,
                    CreatedByPersonnelNumber = personnelNumber
                };
                db.EngineeringDocuments.Add(document);
            }

            document.TypeId = typeId;
            document.Title = title;
            document.DocumentNumber = documentNumber;
            document.RevisionLabel = revisionLabel;
            document.RelatedProductCode = relatedProductCode;
            document.RelatedProductTitle = relatedProductTitle;
            document.PublishDate = null;
            document.IsPublished = false;
            document.EffectiveDate = parsedEffectiveDate;
            document.Keywords = keywords;
            document.Description = description;
            document.IsActive = true;
            document.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(HttpContext.RequestAborted);

            var previousVersions = new List<EngineeringDocumentVersion>();
            int? nextVersion = null;
            string? originalName = null;
            if (pdfContent is not null)
            {
                previousVersions = await db.EngineeringDocumentVersions
                    .Where(x => x.EngineeringDocumentId == document.Id && x.IsCurrent)
                    .ToListAsync(HttpContext.RequestAborted);
                foreach (var previous in previousVersions) previous.IsCurrent = false;

                nextVersion = (await db.EngineeringDocumentVersions
                    .Where(x => x.EngineeringDocumentId == document.Id)
                    .Select(x => (int?)x.VersionNumber)
                    .MaxAsync(HttpContext.RequestAborted) ?? 0) + 1;

                originalName = (file!.FileName ?? "document.pdf").Replace('\\', '/').Split('/').Last();
                if (originalName.Length > 260) originalName = originalName[^260..];
                db.EngineeringDocumentVersions.Add(new EngineeringDocumentVersion
                {
                    EngineeringDocumentId = document.Id,
                    VersionNumber = nextVersion.Value,
                    PdfContent = pdfContent,
                    Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pdfContent)),
                    OriginalFileName = originalName,
                    ContentType = "application/pdf",
                    FileSize = file.Length,
                    IsCurrent = true,
                    UploadedAtUtc = DateTime.UtcNow,
                    UploadedByName = actorName,
                    UploadedByPersonnelNumber = personnelNumber,
                    ChangeNote = changeNote
                });
            }

            await db.SaveChangesAsync(HttpContext.RequestAborted);
            await transaction.CommitAsync(HttpContext.RequestAborted);

            if (pdfContent is not null)
                imageStore.DeleteForDocuments([document.Id]);

            var action = nextVersion.HasValue
                ? nextVersion.Value > 1 ? "بارگذاری نسخه جدید مستند مهندسی" : "بارگذاری پیش‌نویس مستند مهندسی"
                : "ویرایش اطلاعات پیش‌نویس مستند مهندسی";
            var versionDescription = nextVersion.HasValue ? "V" + nextVersion.Value : "نسخه جاری بدون تغییر";
            await audit.WriteAsync(action, nameof(EngineeringDocument), document.Id.ToString(),
                $"عنوان: {title} | محصول/قطعه: {(string.IsNullOrWhiteSpace(relatedProductCode) ? "—" : relatedProductCode + " - " + relatedProductTitle)} | نسخه جاری: {versionDescription} | فایل: {originalName ?? "بدون تغییر"} | نسخه‌های قبلی غیرفعال‌شده: {previousVersions.Count}");
            TempData["Success"] = nextVersion.HasValue
                ? nextVersion.Value > 1
                    ? "نسخه جدید ثبت شد؛ نسخه قبلی غیرفعال و مستند تا انتشار نسخه جدید از فهرست مشاهده خارج شد."
                    : "مستند با وضعیت «انتشار نیافته» ثبت شد و پس از انتشار در فهرست مشاهده قرار می‌گیرد."
                : "مشخصات پیش‌نویس ذخیره شد؛ فایل PDF و نسخه جاری بدون تغییر باقی ماند.";
            return RedirectToAction(nameof(Manage), new { nodeId });
        }
        catch (Exception exception)
        {
            await audit.WriteAsync("خطا در بارگذاری مستند مهندسی", nameof(EngineeringDocument),
                document?.Id.ToString() ?? nodeId.ToString(), "خطا: " + exception.Message);
            TempData["Error"] = "ثبت مستند انجام نشد: " + exception.Message;
            return RedirectToAction(nameof(Manage), new { nodeId });
        }
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDocument(int id, int nodeId)
    {
        var document = await db.EngineeringDocuments
            .FirstOrDefaultAsync(x => x.Id == id && x.NodeId == nodeId);
        if (document is null) return NotFound();
        if (document.IsPublished || document.HasBeenPublished)
        {
            TempData["Error"] = "مستندی که قبلاً منتشر شده است قابل حذف نیست؛ فقط می‌توانید آن را غیرفعال یا نسخه جدید بارگذاری کنید.";
            return RedirectToAction(nameof(Manage), new { nodeId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var versionsQuery = db.EngineeringDocumentVersions
            .Where(x => x.EngineeringDocumentId == id);
        var versionCount = await versionsQuery.CountAsync(HttpContext.RequestAborted);
        await versionsQuery.ExecuteDeleteAsync(HttpContext.RequestAborted);
        db.EngineeringDocuments.Remove(document);
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        imageStore.DeleteForDocuments([id]);

        await audit.WriteAsync("حذف پیش‌نویس مستند مهندسی", nameof(EngineeringDocument), id.ToString(),
            $"عنوان: {document.Title} | تعداد نسخه‌ها و فایل‌های حذف‌شده: {versionCount}");
        TempData["Success"] = "پیش‌نویس و تمام فایل‌های نسخه‌های آن حذف شد.";
        return RedirectToAction(nameof(Manage), new { nodeId });
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> PublishDetails(int id)
    {
        var document = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive && !x.IsPublished && x.Node.IsActive &&
                !x.Node.Children.Any())
            .Select(x => new
            {
                x.Id, x.Title, TypeTitle = x.Type.Title, NodeTitle = x.Node.Title,
                x.DocumentNumber, x.RevisionLabel, x.RelatedProductCode, x.RelatedProductTitle,
                x.EffectiveDate, x.Keywords, x.Description, x.HasBeenPublished,
                CurrentVersion = x.Versions.Where(v => v.IsCurrent).Select(v => new
                {
                    v.VersionNumber, v.OriginalFileName, v.FileSize, v.UploadedAtUtc,
                    v.UploadedByName, v.UploadedByPersonnelNumber, v.ChangeNote
                }).FirstOrDefault()
            })
            .FirstOrDefaultAsync();

        if (document is null || document.CurrentVersion is null)
            return NotFound();

        await audit.WriteAsync("مشاهده اطلاعات مستند پیش از انتشار", nameof(EngineeringDocument), id.ToString(),
            $"عنوان: {document.Title} | نوع: {document.TypeTitle} | نسخه آماده انتشار: V{document.CurrentVersion.VersionNumber}");
        return View(new EngineeringDocumentPublishDetailsViewModel
        {
            Id = document.Id,
            Title = document.Title,
            TypeTitle = document.TypeTitle,
            NodeTitle = document.NodeTitle,
            DocumentNumber = document.DocumentNumber,
            RevisionLabel = document.RevisionLabel,
            RelatedProductCode = document.RelatedProductCode,
            RelatedProductTitle = document.RelatedProductTitle,
            EffectiveDate = document.EffectiveDate,
            Keywords = document.Keywords,
            Description = document.Description,
            HasBeenPublished = document.HasBeenPublished,
            VersionNumber = document.CurrentVersion.VersionNumber,
            OriginalFileName = document.CurrentVersion.OriginalFileName,
            FileSize = document.CurrentVersion.FileSize,
            UploadedAtUtc = document.CurrentVersion.UploadedAtUtc,
            UploadedByName = document.CurrentVersion.UploadedByName,
            UploadedByPersonnelNumber = document.CurrentVersion.UploadedByPersonnelNumber,
            ChangeNote = document.CurrentVersion.ChangeNote
        });
    }

    [HttpGet]
    public async Task<IActionResult> VersionHistory(int id)
    {
        var canManage = User.HasClaim("IsAdmin", "1") ||
            User.HasClaim("Permission", "EngineeringDocuments.Manage");
        var canView = canManage || User.HasClaim("Permission", "EngineeringDocuments.View");
        if (!canView) return Forbid();

        var query = db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive);
        if (!canManage)
            query = query.Where(x => x.IsPublished && x.PublishDate.HasValue &&
                x.Node.IsActive && !x.Node.Children.Any());

        var document = await query.Select(x => new
        {
            x.Id, x.Title, TypeTitle = x.Type.Title, NodeTitle = x.Node.Title,
            x.DocumentNumber, x.RevisionLabel, x.RelatedProductCode, x.RelatedProductTitle,
            x.PublishDate, x.IsPublished
        }).FirstOrDefaultAsync();
        if (document is null) return NotFound();

        var versions = await db.EngineeringDocumentVersions.AsNoTracking()
            .Where(x => x.EngineeringDocumentId == id)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => new EngineeringDocumentVersionHistoryItem
            {
                Id = x.Id,
                VersionNumber = x.VersionNumber,
                OriginalFileName = x.OriginalFileName,
                FileSize = x.FileSize,
                UploadedAtUtc = x.UploadedAtUtc,
                UploadedByName = x.UploadedByName,
                UploadedByPersonnelNumber = x.UploadedByPersonnelNumber,
                ChangeNote = x.ChangeNote,
                IsCurrent = x.IsCurrent
            }).ToListAsync();

        await audit.WriteAsync("مشاهده سوابق نسخه‌های مستند مهندسی", nameof(EngineeringDocument), id.ToString(),
            $"عنوان: {document.Title} | تعداد نسخه‌ها: {versions.Count} | نمایش به مدیر: {canManage}");
        return View(new EngineeringDocumentVersionHistoryViewModel
        {
            DocumentId = document.Id,
            Title = document.Title,
            TypeTitle = document.TypeTitle,
            NodeTitle = document.NodeTitle,
            DocumentNumber = document.DocumentNumber,
            RevisionLabel = document.RevisionLabel,
            RelatedProductCode = document.RelatedProductCode,
            RelatedProductTitle = document.RelatedProductTitle,
            PublishDate = document.PublishDate,
            IsPublished = document.IsPublished,
            Versions = versions
        });
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var document = await db.EngineeringDocuments
            .Include(x => x.Versions)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (document is null) return NotFound();
        if (document.IsPublished)
        {
            TempData["Error"] = "این سند قبلاً منتشر شده است؛ برای انتشار مجدد ابتدا باید نسخه جدیدی بارگذاری شود.";
            return RedirectToAction(nameof(PublishList));
        }
        if (!document.IsActive)
        {
            TempData["Error"] = "سند غیرفعال قابل انتشار نیست؛ ابتدا نسخه جدید آن را بارگذاری کنید.";
            return RedirectToAction(nameof(PublishList));
        }
        if (!document.Versions.Any(x => x.IsCurrent))
        {
            TempData["Error"] = "برای انتشار، نسخه جاری و فایل معتبر لازم است.";
            return RedirectToAction(nameof(PublishList));
        }
        if (!await db.EngineeringDocumentNodes.AnyAsync(x => x.Id == document.NodeId && x.IsActive && !x.Children.Any()))
        {
            TempData["Error"] = "گره آرشیو غیرفعال شده یا دیگر گره انتهایی نیست؛ انتشار انجام نشد.";
            return RedirectToAction(nameof(PublishList));
        }

        var publishDate = GetTehranToday();
        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        document.IsPublished = true;
        document.HasBeenPublished = true;
        document.PublishDate = publishDate;
        document.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);

        await audit.WriteAsync("انتشار مستند مهندسی", nameof(EngineeringDocument), id.ToString(),
            $"عنوان: {document.Title} | شماره نسخه: {document.Versions.Where(x => x.IsCurrent).Select(x => x.VersionNumber).FirstOrDefault()} | تاریخ انتشار: {PersianDateService.Format(publishDate)}");
        TempData["Success"] = $"مستند «{document.Title}» با تاریخ انتشار {PersianDateService.Format(publishDate)} منتشر شد.";
        return RedirectToAction(nameof(PublishList));
    }

    [HttpPost, Authorize(Policy = "EngineeringDocuments.Manage"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateDocument(int id, int nodeId)
    {
        var document = await db.EngineeringDocuments.FirstOrDefaultAsync(x => x.Id == id && x.NodeId == nodeId);
        if (document is null) return NotFound();
        if (!document.IsPublished)
        {
            TempData["Error"] = "فقط مستند منتشرشده قابل غیرفعال‌سازی است.";
            return RedirectToAction(nameof(Manage), new { nodeId });
        }
        if (!document.IsActive)
        {
            TempData["Error"] = "این مستند قبلاً غیرفعال شده است.";
            return RedirectToAction(nameof(Manage), new { nodeId });
        }

        document.IsActive = false;
        document.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        imageStore.DeleteForDocuments([id]);
        await audit.WriteAsync("غیرفعال‌سازی مستند مهندسی", nameof(EngineeringDocument), id.ToString(),
            $"عنوان: {document.Title} | تاریخ انتشار: {(document.PublishDate.HasValue ? PersianDateService.Format(document.PublishDate.Value) : "—")}");
        TempData["Success"] = "مستند غیرفعال شد و از صفحه مشاهده خارج گردید؛ سوابق نسخه‌ها حفظ شدند.";
        return RedirectToAction(nameof(Manage), new { nodeId });
    }

        [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> PublishList(string? q, int page = 1, int pageSize = 20)
    {
        var query = db.EngineeringDocuments.AsNoTracking()
            .Where(x => !x.IsPublished && x.IsActive && x.Node.IsActive &&
                !x.Node.Children.Any() && x.Versions.Any(v => v.IsCurrent));

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                x.Title.Contains(term) || x.DocumentNumber.Contains(term) ||
                x.RevisionLabel.Contains(term) || x.Keywords.Contains(term) ||
                x.Description.Contains(term) || x.Node.Title.Contains(term) ||
                x.Type.Title.Contains(term) ||
                x.Versions.Any(v => v.IsCurrent &&
                    (v.OriginalFileName.Contains(term) || v.UploadedByName.Contains(term))));
        }

        var total = await query.CountAsync();
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        var documents = await query
            .OrderBy(x => x.UpdatedAtUtc).ThenBy(x => x.Title)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new EngineeringDocumentPublishItem
            {
                Id = x.Id,
                Title = x.Title,
                TypeTitle = x.Type.Title,
                NodeTitle = x.Node.Title,
                DocumentNumber = x.DocumentNumber,
                RevisionLabel = x.RevisionLabel,
                VersionNumber = x.Versions.Where(v => v.IsCurrent).Select(v => v.VersionNumber).FirstOrDefault(),
                HasBeenPublished = x.HasBeenPublished,
                OriginalFileName = x.Versions.Where(v => v.IsCurrent).Select(v => v.OriginalFileName).FirstOrDefault() ?? "",
                UploadedAtUtc = x.Versions.Where(v => v.IsCurrent).Select(v => (DateTime?)v.UploadedAtUtc).FirstOrDefault() ?? x.UpdatedAtUtc,
                UploadedByName = x.Versions.Where(v => v.IsCurrent).Select(v => v.UploadedByName).FirstOrDefault() ?? "",
                Description = x.Description,
                Keywords = x.Keywords
            })
            .ToListAsync();

        await audit.WriteAsync("مشاهده لیست انتشار مستندات مهندسی", nameof(EngineeringDocument),
            null, $"جستجو: {q?.Trim()} | صفحه: {page} | تعداد نتایج: {total}");
        return View(new EngineeringDocumentPublishViewModel
        {
            Documents = documents,
            Search = q?.Trim() ?? "",
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            PageCount = pageCount
        });
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.View")]
    public async Task<IActionResult> Index(
        string? q, int? nodeId, int? typeId, string? fromDate, string? toDate,
        string sort = "published", bool descending = true, int page = 1, int pageSize = 20)
    {
        var query = db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.IsActive && x.IsPublished && x.PublishDate.HasValue &&
                x.Node.IsActive && !x.Node.Children.Any() && x.Versions.Any(v => v.IsCurrent));

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                x.Title.Contains(term) ||
                x.DocumentNumber.Contains(term) ||
                x.RevisionLabel.Contains(term) ||
                x.Keywords.Contains(term) ||
                x.Description.Contains(term) ||
                x.Node.Title.Contains(term) ||
                x.Type.Title.Contains(term) ||
                x.Versions.Any(v => v.IsCurrent &&
                    (v.OriginalFileName.Contains(term) || v.UploadedByName.Contains(term))));
        }
        if (nodeId.HasValue) query = query.Where(x => x.NodeId == nodeId.Value);
        if (typeId.HasValue) query = query.Where(x => x.TypeId == typeId.Value);
        if (PersianDateService.TryParse(fromDate, out var from)) query = query.Where(x => x.PublishDate >= from);
        if (PersianDateService.TryParse(toDate, out var to)) query = query.Where(x => x.PublishDate <= to);

        IOrderedQueryable<EngineeringDocument> ordered = sort switch
        {
            "title" => descending ? query.OrderByDescending(x => x.Title) : query.OrderBy(x => x.Title),
            "type" => descending ? query.OrderByDescending(x => x.Type.Title) : query.OrderBy(x => x.Type.Title),
            "node" => descending ? query.OrderByDescending(x => x.Node.Title) : query.OrderBy(x => x.Node.Title),
            "number" => descending ? query.OrderByDescending(x => x.DocumentNumber) : query.OrderBy(x => x.DocumentNumber),
            "uploaded" => descending ? query.OrderByDescending(x => x.UpdatedAtUtc) : query.OrderBy(x => x.UpdatedAtUtc),
            _ => descending ? query.OrderByDescending(x => x.PublishDate).ThenBy(x => x.Title) : query.OrderBy(x => x.PublishDate).ThenBy(x => x.Title)
        };

        var total = await query.CountAsync();
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);

        var rows = await ordered.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new EngineeringDocumentListItem
            {
                Id = x.Id,
                Title = x.Title,
                TypeTitle = x.Type.Title,
                NodeTitle = x.Node.Title,
                DocumentNumber = x.DocumentNumber,
                RevisionLabel = x.RevisionLabel,
                PublishDate = x.PublishDate!.Value,
                EffectiveDate = x.EffectiveDate,
                Keywords = x.Keywords,
                Description = x.Description,
                VersionNumber = x.Versions.Where(v => v.IsCurrent).Select(v => v.VersionNumber).FirstOrDefault(),
                OriginalFileName = x.Versions.Where(v => v.IsCurrent).Select(v => v.OriginalFileName).FirstOrDefault() ?? "",
                UploadedAtUtc = x.Versions.Where(v => v.IsCurrent).Select(v => v.UploadedAtUtc).FirstOrDefault(),
                UploadedByName = x.Versions.Where(v => v.IsCurrent).Select(v => v.UploadedByName).FirstOrDefault() ?? ""
            })
            .ToListAsync();

        ViewBag.Types = await db.EngineeringDocumentTypes.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync();
        ViewBag.Nodes = await db.EngineeringDocumentNodes.AsNoTracking()
            .Where(x => x.IsActive && !x.Children.Any())
            .OrderBy(x => x.Title).ToListAsync();

        await audit.WriteAsync("مشاهده فهرست مستندات مهندسی", nameof(EngineeringDocument), null,
            $"جستجو: {q?.Trim()} | گره: {nodeId} | نوع: {typeId} | بازه تاریخ: {fromDate} تا {toDate} | صفحه: {page} | نتایج: {total}");
        return View(new EngineeringDocumentListViewModel
        {
            Documents = rows,
            Search = q?.Trim() ?? "",
            NodeId = nodeId,
            TypeId = typeId,
            FromDate = fromDate ?? "",
            ToDate = toDate ?? "",
            Sort = sort,
            Descending = descending,
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            PageCount = pageCount
        });
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.View")]
    public async Task<IActionResult> ViewDocument(int id)
    {
        var document = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive && x.IsPublished && x.PublishDate.HasValue &&
                x.Node.IsActive && !x.Node.Children.Any())
            .Select(x => new
            {
                x.Title,
                x.DocumentNumber,
                CurrentVersion = x.Versions.Where(v => v.IsCurrent).OrderByDescending(v => v.VersionNumber)
                    .Select(v => new { v.Id, v.VersionNumber, v.PdfContent }).FirstOrDefault()
            })
            .FirstOrDefaultAsync();
        if (document?.CurrentVersion?.PdfContent is not { Length: > 0 })
            return NotFound();

        return await RenderDocumentViewerAsync(
            id, document.CurrentVersion.Id, document.CurrentVersion.VersionNumber,
            document.CurrentVersion.PdfContent, "published",
            "مشاهده تصویر مستند مهندسی",
            $"عنوان: {document.Title} | شماره: {document.DocumentNumber} | نسخه: V{document.CurrentVersion.VersionNumber}");
    }

    [HttpGet, Authorize(Policy = "EngineeringDocuments.Manage")]
    public async Task<IActionResult> PreviewPendingDocument(int id)
    {
        var document = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive && !x.IsPublished && x.Node.IsActive && !x.Node.Children.Any())
            .Select(x => new
            {
                x.Title, x.DocumentNumber,
                CurrentVersion = x.Versions.Where(v => v.IsCurrent)
                    .Select(v => new { v.Id, v.VersionNumber, v.PdfContent }).FirstOrDefault()
            })
            .FirstOrDefaultAsync();
        if (document?.CurrentVersion?.PdfContent is not { Length: > 0 })
            return NotFound();

        return await RenderDocumentViewerAsync(
            id, document.CurrentVersion.Id, document.CurrentVersion.VersionNumber,
            document.CurrentVersion.PdfContent, "publish-preview",
            "پیش‌نمایش مستند پیش از انتشار",
            $"عنوان: {document.Title} | شماره: {document.DocumentNumber} | نسخه آماده انتشار: V{document.CurrentVersion.VersionNumber}");
    }

    [HttpGet]
    public async Task<IActionResult> ViewVersion(int id, int versionId)
    {
        var canManage = User.HasClaim("IsAdmin", "1") ||
            User.HasClaim("Permission", "EngineeringDocuments.Manage");
        var canView = canManage || User.HasClaim("Permission", "EngineeringDocuments.View");
        if (!canView) return Forbid();

        var document = await db.EngineeringDocuments.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive && x.Node.IsActive && !x.Node.Children.Any())
            .Select(x => new { x.Title, x.DocumentNumber, x.IsPublished, x.PublishDate })
            .FirstOrDefaultAsync();
        if (document is null || (!canManage && (!document.IsPublished || !document.PublishDate.HasValue)))
            return NotFound();

        var version = await db.EngineeringDocumentVersions.AsNoTracking()
            .Where(x => x.Id == versionId && x.EngineeringDocumentId == id)
            .Select(x => new { x.Id, x.VersionNumber, x.PdfContent })
            .FirstOrDefaultAsync();
        if (version?.PdfContent is not { Length: > 0 })
            return NotFound();

        return await RenderDocumentViewerAsync(
            id, version.Id, version.VersionNumber, version.PdfContent, "version-history",
            "مشاهده نسخه مستند مهندسی",
            $"عنوان: {document.Title} | شماره: {document.DocumentNumber} | نسخه تاریخی: V{version.VersionNumber}");
    }

    private async Task<IActionResult> RenderDocumentViewerAsync(
        int documentId, int versionId, int versionNumber, byte[] pdfContent,
        string viewMode, string action, string description)
    {
        try
        {
            var ownerKey = ReportTempOwner.GetKey(User);
            var watermark = GetCurrentUserName() + " | " +
                (User.FindFirst("PersonnelNumber")?.Value ?? User.FindFirst("AdminUsername")?.Value ?? "کاربر سامانه");
            var images = await imageStore.CreateAsync(
                pdfContent, documentId, ownerKey, watermark, HttpContext.RequestAborted, versionId);

            var canManage = User.HasClaim("IsAdmin", "1") ||
                User.HasClaim("Permission", "EngineeringDocuments.Manage");
            var currentVersionQuery = db.EngineeringDocuments.AsNoTracking()
                .Where(x => x.Id == documentId && x.IsActive && x.Node.IsActive && !x.Node.Children.Any() &&
                    x.Versions.Any(v => v.Id == versionId && v.EngineeringDocumentId == documentId));
            if (viewMode == "published")
                currentVersionQuery = currentVersionQuery.Where(x => x.IsPublished && x.PublishDate.HasValue &&
                    x.Versions.Any(v => v.Id == versionId && v.IsCurrent));
            else if (viewMode == "publish-preview")
            {
                if (!canManage)
                {
                    imageStore.Delete(ownerKey, images.Token);
                    return Forbid();
                }
                currentVersionQuery = currentVersionQuery.Where(x => !x.IsPublished &&
                    x.Versions.Any(v => v.Id == versionId && v.IsCurrent));
            }
            else if (viewMode == "version-history")
            {
                if (!canManage)
                    currentVersionQuery = currentVersionQuery.Where(x => x.IsPublished && x.PublishDate.HasValue);
            }
            else
            {
                imageStore.Delete(ownerKey, images.Token);
                return NotFound();
            }

            var stillAllowed = await currentVersionQuery.AnyAsync(HttpContext.RequestAborted);
            if (!stillAllowed)
            {
                imageStore.Delete(ownerKey, images.Token);
                return NotFound();
            }

            var tokens = antiforgery.GetAndStoreTokens(HttpContext);
            SetPrivateHeaders();
            await audit.WriteAsync(action, nameof(EngineeringDocument), documentId.ToString(),
                description + " | نوع مشاهده: " + viewMode);
            return View("~/Views/Shared/SecureReportViewer.cshtml", new SecureReportViewerVm
            {
                Token = images.Token,
                PageCount = images.PageCount,
                PageUrl = Url.Action(nameof(DocumentPage), "EngineeringDocuments",
                    new { documentId, versionId, viewMode })!,
                CloseUrl = Url.Action(nameof(CloseDocument), "EngineeringDocuments",
                    new { documentId, versionId, viewMode })!,
                AntiForgeryToken = tokens.RequestToken ?? "",
                Title = action + " | " + description
            });
        }
        catch (Exception exception)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Content("نمایش تصویری مستند انجام نشد. موتور داخلی تبدیل PDF به تصویر نتوانست مستند را پردازش کند. جزئیات: " +
                System.Net.WebUtility.HtmlEncode(exception.Message), "text/plain; charset=utf-8");
        }
    }

    [HttpGet]
    public async Task<IActionResult> DocumentPage(
        string token, int page, int? documentId, int? versionId, string? viewMode)
    {
        var ownerKey = ReportTempOwner.GetKey(User);
        try
        {
            if (!imageStore.TryGetIdentity(ownerKey, token, out var tokenDocumentId, out var tokenVersionId))
                return NotFound();

            if (documentId.HasValue || versionId.HasValue || !string.IsNullOrWhiteSpace(viewMode))
            {
                if (!documentId.HasValue || !versionId.HasValue ||
                    documentId.Value != tokenDocumentId || tokenVersionId != versionId.Value)
                    return NotFound();

                var canManage = User.HasClaim("IsAdmin", "1") ||
                    User.HasClaim("Permission", "EngineeringDocuments.Manage");
                var canView = canManage || User.HasClaim("Permission", "EngineeringDocuments.View");
                if (!canView) return Forbid();

                var documentQuery = db.EngineeringDocuments.AsNoTracking()
                    .Where(x => x.Id == documentId.Value && x.IsActive && x.Node.IsActive && !x.Node.Children.Any() &&
                        x.Versions.Any(v => v.Id == versionId.Value && v.EngineeringDocumentId == x.Id));
                if (viewMode == "published")
                    documentQuery = documentQuery.Where(x => x.IsPublished && x.PublishDate.HasValue &&
                        x.Versions.Any(v => v.Id == versionId.Value && v.IsCurrent));
                else if (viewMode == "publish-preview")
                {
                    if (!canManage) return Forbid();
                    documentQuery = documentQuery.Where(x => !x.IsPublished &&
                        x.Versions.Any(v => v.Id == versionId.Value && v.IsCurrent));
                }
                else if (viewMode == "version-history")
                {
                    if (!canManage)
                        documentQuery = documentQuery.Where(x => x.IsPublished && x.PublishDate.HasValue);
                }
                else
                    return NotFound();

                var access = await documentQuery.Select(x => new
                {
                    x.Title,
                    VersionNumber = x.Versions.Where(v => v.Id == versionId.Value)
                        .Select(v => v.VersionNumber).FirstOrDefault()
                }).FirstOrDefaultAsync();
                if (access is null) return NotFound();

                await audit.WriteAsync("مشاهده صفحه تصویر مستند مهندسی", nameof(EngineeringDocument),
                    documentId.Value.ToString(),
                    $"عنوان: {access.Title} | نسخه: V{access.VersionNumber} | صفحه تصویر: {page + 1} | نوع مشاهده: {viewMode}");
            }

            var path = imageStore.GetPagePath(ownerKey, token, page);
            if (!System.IO.File.Exists(path)) return NotFound();
            SetPrivateHeaders();
            Response.Headers.ContentDisposition = "inline";
            return PhysicalFile(path, "image/png");
        }
        catch (ArgumentException) { return NotFound(); }
        catch (IOException) { return NotFound(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseDocument(
        string token, int? documentId, int? versionId, string? viewMode)
    {
        var canManage = User.HasClaim("IsAdmin", "1") ||
            User.HasClaim("Permission", "EngineeringDocuments.Manage");
        var canView = canManage || User.HasClaim("Permission", "EngineeringDocuments.View");
        if (!canView) return Forbid();

        var ownerKey = ReportTempOwner.GetKey(User);
        try
        {
            if (!imageStore.TryGetIdentity(ownerKey, token, out var tokenDocumentId, out var tokenVersionId))
                return NotFound();
            if (documentId.HasValue && documentId.Value != tokenDocumentId ||
                versionId.HasValue && versionId != tokenVersionId)
                return NotFound();

            imageStore.Delete(ownerKey, token);
            if (documentId.HasValue && versionId.HasValue)
            {
                var versionNumber = await db.EngineeringDocumentVersions.AsNoTracking()
                    .Where(x => x.Id == versionId.Value && x.EngineeringDocumentId == documentId.Value)
                    .Select(x => (int?)x.VersionNumber).FirstOrDefaultAsync();
                await audit.WriteAsync("خروج از نمایش تصویری مستند مهندسی", nameof(EngineeringDocument),
                    documentId.Value.ToString(),
                    $"نسخه: {(versionNumber.HasValue ? "V" + versionNumber.Value : "نامشخص")} | نوع مشاهده: {viewMode}");
            }
            return NoContent();
        }
        catch (IOException) { return NotFound(); }
    }

    private IActionResult UploadError(int nodeId, string message)
    {
        _ = audit.WriteAsync("عدم موفقیت در ثبت یا بارگذاری مستند مهندسی", nameof(EngineeringDocumentNode),
            nodeId.ToString(), message);
        TempData["Error"] = message;
        return RedirectToAction(nameof(Manage), new { nodeId });
    }

    private static DateTime GetTehranToday()
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        }
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
    }

    private string GetCurrentUserName() =>
        User.FindFirst(ClaimTypes.Name)?.Value ??
        User.FindFirst("AdminUsername")?.Value ??
        User.Identity?.Name ??
        User.FindFirst("PersonnelNumber")?.Value ??
        "کاربر سامانه";

    private void SetPrivateHeaders()
    {
        Response.Headers["Cache-Control"] = "private, no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
        Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; img-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'self';";
    }
}