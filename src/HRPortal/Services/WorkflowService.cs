using HRPortal.Data;
using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Services;

public class WorkflowService(HRPortalDbContext db, AuditService audit)
{
    public const string ReturnToRequesterTransitionTitle = "__RETURN_TO_REQUESTER__";

    public async Task<List<WorkflowDefinition>> GetDefinitionsAsync() =>
        await db.WorkflowDefinitions
            .Where(x => !x.IsRuntimeInstance && !x.Code.StartsWith("__internal_contractrenewal_"))
            .Include(x => x.Steps)
            .ThenInclude(x => x.OrganizationNode)
            .Include(x => x.Steps)
            .ThenInclude(x => x.Fields)
            .OrderBy(x => x.Title)
            .ToListAsync();

    public async Task<WorkflowDefinition?> GetDefinitionAsync(int id) =>
        await db.WorkflowDefinitions
            .Include(x => x.Steps)
            .ThenInclude(x => x.OrganizationNode)
            .Include(x => x.Steps)
            .ThenInclude(x => x.Fields)
            .Include(x => x.Steps)
            .ThenInclude(x => x.OutgoingTransitions)
            .ThenInclude(x => x.ToStep)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsRuntimeInstance && !x.Code.StartsWith("__internal_contractrenewal_"));

    public async Task<WorkflowDefinition?> GetByCodeAsync(string code) =>
        await db.WorkflowDefinitions
            .Include(x => x.Steps.OrderBy(s => s.SortOrder))
            .Where(x => x.Code == code && x.IsActive && !x.IsRuntimeInstance).OrderByDescending(x => x.Version).FirstOrDefaultAsync();

    public async Task<int> SaveDefinitionAsync(WorkflowDefinitionEditModel model)
    {
        var code = model.Code.Trim();
        var formCode = string.IsNullOrWhiteSpace(model.FormCode) ? null : model.FormCode.Trim();
        // OutSourceReqFlow is the established workflow code for the outsourced-services
        // form. Keep the form binding even when an older definition had no FormCode
        // and the editor posts an empty selection while creating its next version.
        if (string.Equals(code, "OutSourceReqFlow", StringComparison.OrdinalIgnoreCase))
            formCode = "OutsourcedServices";
        if (model.Id == 0 && formCode is null)
            throw new InvalidOperationException("برای گردش کار جدید، انتخاب فرم عملیاتی الزامی است.");
        if (formCode is not null && !await db.SystemFormDefinitions.AnyAsync(x => x.Code == formCode && x.IsActive && x.ImplementationType == "GenericWorkflow"))
            throw new InvalidOperationException("فرم انتخاب‌شده فعال نیست یا قابلیت گردش کار عمومی ندارد.");
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(model.Title))
            throw new InvalidOperationException("کد و عنوان گردش کار الزامی است.");
        if (model.Id == 0 && await db.WorkflowDefinitions.AnyAsync(x => x.Code == code && !x.IsRuntimeInstance))
            throw new InvalidOperationException("کد گردش کار قبلاً استفاده شده است.");

        WorkflowDefinition entity;
        if (model.Id == 0)
        {
            entity = new WorkflowDefinition { Code = code, Version = 1, FormCode = formCode };
            db.WorkflowDefinitions.Add(entity);
        }
        else
        {
            var current = await db.WorkflowDefinitions
                .Where(x => !x.IsRuntimeInstance)
                .Include(x => x.Steps).ThenInclude(x => x.Fields)
                .Include(x => x.Steps).ThenInclude(x => x.OutgoingTransitions)
                .FirstOrDefaultAsync(x => x.Id == model.Id)
                ?? throw new InvalidOperationException("گردش کار یافت نشد.");

            if (await db.WorkflowInstances.AnyAsync(x => x.WorkflowDefinitionId == current.Id || x.WorkflowDefinition.SourceDefinitionId == current.Id))
            {
                current.IsActive = false;
                current.UpdatedAt = DateTime.UtcNow;
                var maxVersion = await db.WorkflowDefinitions.Where(x => x.Code == code && !x.IsRuntimeInstance)
                    .Select(x => (int?)x.Version).MaxAsync() ?? 1;
                entity = new WorkflowDefinition
                {
                    Code = code, Title = model.Title.Trim(), Description = model.Description?.Trim(), FormCode = formCode ?? current.FormCode,
                    IsActive = model.IsActive, Version = maxVersion + 1,
                    CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
                };
                db.WorkflowDefinitions.Add(entity);
                await db.SaveChangesAsync();

                var stepMap = new Dictionary<int, WorkflowStep>();
                foreach (var source in current.Steps.OrderBy(x => x.SortOrder))
                {
                    var copy = new WorkflowStep
                    {
                        WorkflowDefinitionId = entity.Id, Code = source.Code, Title = source.Title,
                        SortOrder = source.SortOrder, AssignmentType = source.AssignmentType,
                        HierarchyStopRankType = source.HierarchyStopRankType, HierarchyVacancyPolicy = source.HierarchyVacancyPolicy, HierarchySubstitutePositionId = source.HierarchySubstitutePositionId, OrganizationNodeId = source.OrganizationNodeId, AssignedEmployeeId = source.AssignedEmployeeId, AssignmentFieldCode = source.AssignmentFieldCode, AssignmentMode = source.AssignmentMode,
                        AllowApprove = source.AllowApprove, AllowReject = source.AllowReject, AllowReturn = source.AllowReturn,
                        RequireCommentOnReject = source.RequireCommentOnReject,
                        RequireCommentOnReturn = source.RequireCommentOnReturn, IsFinalStep = source.IsFinalStep,
                        AllowEditPreviousData = source.AllowEditPreviousData, RequireNotes = source.RequireNotes
                    };
                    db.WorkflowSteps.Add(copy);
                    stepMap[source.Id] = copy;
                }
                await db.SaveChangesAsync();

                foreach (var source in current.Steps)
                foreach (var field in source.Fields)
                {
                    db.WorkflowStepFields.Add(new WorkflowStepField
                    {
                        WorkflowStepId = stepMap[source.Id].Id, Code = field.Code, Title = field.Title,
                        FieldType = field.FieldType, Options = field.Options, HelpText = field.HelpText,
                        SortOrder = field.SortOrder, IsRequired = field.IsRequired, MaxLength = field.MaxLength
                    });
                }
                foreach (var source in current.Steps)
                foreach (var transition in source.OutgoingTransitions)
                {
                    db.WorkflowTransitions.Add(new WorkflowTransition
                    {
                        WorkflowStepId = stepMap[source.Id].Id,
                        ToStepId = transition.ToStepId.HasValue && stepMap.TryGetValue(transition.ToStepId.Value, out var target)
                            ? target.Id : null,
                        Action = transition.Action, Title = transition.Title,
                        ConditionFieldCode = transition.ConditionFieldCode,
                        ConditionOperator = transition.ConditionOperator,
                        ConditionValue = transition.ConditionValue
                    });
                }
                await db.SaveChangesAsync();
            }
            else
            {
                entity = current;
                var otherMax = await db.WorkflowDefinitions.Where(x => x.Code == code && x.Id != current.Id && !x.IsRuntimeInstance)
                    .Select(x => (int?)x.Version).MaxAsync() ?? 0;
                entity.Version = Math.Max(entity.Version, otherMax + 1);
            }
        }

        entity.Code = code;
        entity.Title = model.Title.Trim();
        entity.Description = model.Description?.Trim();
        entity.FormCode = formCode ?? entity.FormCode;
        entity.IsActive = model.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;
        if (entity.IsActive)
        {
            var otherActive = await db.WorkflowDefinitions
                .Where(x => x.Id != entity.Id && x.IsActive &&
                    (x.Code == code || (entity.FormCode != null && x.FormCode == entity.FormCode)) && !x.IsRuntimeInstance)
                .ToListAsync();
            foreach (var older in otherActive) older.IsActive = false;
        }
        await db.SaveChangesAsync();
        return entity.Id;
    }

    public async Task DeleteDefinitionAsync(int id)
    {
        var definition = await db.WorkflowDefinitions
            .Include(x => x.Steps).ThenInclude(x => x.Fields)
            .Include(x => x.Steps).ThenInclude(x => x.OutgoingTransitions)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (definition is null) return;
        if (definition.IsRuntimeInstance)
            throw new InvalidOperationException("نسخه اجرایی گردش کار مستقیماً قابل حذف نیست.");
        if (await db.WorkflowDefinitions.AnyAsync(x => x.IsRuntimeInstance && x.SourceDefinitionId == id) ||
            await db.WorkflowInstances.AnyAsync(x => x.WorkflowDefinitionId == id || x.WorkflowDefinition.SourceDefinitionId == id) ||
            await db.WorkflowTasks.AnyAsync(x => x.WorkflowStep.WorkflowDefinitionId == id) ||
            await db.WorkflowHistory.AnyAsync(x => x.WorkflowStep != null && x.WorkflowStep.WorkflowDefinitionId == id) ||
            await db.WorkflowFieldValues.AnyAsync(x => x.WorkflowStepField.WorkflowStep.WorkflowDefinitionId == id))
            throw new InvalidOperationException("این گردش کار در درخواست‌ها یا سوابق استفاده شده است و قابل حذف نیست. فقط گردش کارهای استفاده‌نشده قابل حذف هستند.");
        db.WorkflowDefinitions.Remove(definition);
        await db.SaveChangesAsync();
    }

    public async Task SaveStepAsync(WorkflowStepEditModel model)
    {
        var definition = await db.WorkflowDefinitions.FindAsync(model.WorkflowDefinitionId)
            ?? throw new InvalidOperationException("گردش کار یافت نشد.");
        if (definition.IsRuntimeInstance)
            throw new InvalidOperationException("نسخه اجرایی یک درخواست قابل ویرایش نیست.");
        if (await db.WorkflowInstances.AnyAsync(x =>
                x.WorkflowDefinitionId == definition.Id || x.WorkflowDefinition.SourceDefinitionId == definition.Id))
            throw new InvalidOperationException("این گردش کار قبلاً استفاده شده است؛ ابتدا مشخصات آن را ذخیره کنید تا نسخه جدید ساخته شود، سپس مراحل را ویرایش کنید.");

        if (string.IsNullOrWhiteSpace(model.Code) || string.IsNullOrWhiteSpace(model.Title))
            throw new InvalidOperationException("کد و عنوان مرحله الزامی است.");
        if (model.SortOrder < 1)
            throw new InvalidOperationException("ترتیب نمایش مرحله باید عددی مثبت باشد.");

        var assignmentType = model.AssignmentType is "Hierarchy" or "Employee" or "Requester" or "FieldPosition" ? model.AssignmentType : "Position";
        if (assignmentType == "Position" && !model.OrganizationNodeId.HasValue)
            throw new InvalidOperationException("برای مرحله جایگاه ثابت، انتخاب جایگاه سازمانی الزامی است.");
        if (assignmentType == "FieldPosition")
        {
            if (string.IsNullOrWhiteSpace(model.AssignmentFieldCode) || model.AssignmentFieldCode.Length > 100)
                throw new InvalidOperationException("کد فیلد انتخاب جایگاه سازمانی الزامی است.");
            var positionFieldCount = await db.WorkflowStepFields.CountAsync(f => f.Code == model.AssignmentFieldCode.Trim() &&
                f.FieldType == "PositionPicker" && f.WorkflowStep.WorkflowDefinitionId == model.WorkflowDefinitionId &&
                f.WorkflowStep.SortOrder < model.SortOrder);
            if (positionFieldCount != 1)
                throw new InvalidOperationException("باید دقیقاً یک فیلد «انتخاب جایگاه سازمانی فعال» با این کد در یکی از مراحل قبلی گردش کار تعریف شده باشد.");
        }
        if (assignmentType == "Hierarchy" &&
            (string.IsNullOrWhiteSpace(model.HierarchyStopRankType) ||
             (model.HierarchyStopRankType != "__BeforeCEO__" &&
              !await db.OrganizationRankDefinitions.AnyAsync(x => x.Title == model.HierarchyStopRankType.Trim()))))
            throw new InvalidOperationException("رده توقف مسیر پویا باید از فهرست رده‌های سازمانی اطلاعات پایه انتخاب شود.");
        if (assignmentType == "Employee" && (!model.AssignedEmployeeId.HasValue || !await db.Employees.AnyAsync(x => x.Id == model.AssignedEmployeeId.Value && x.Status == "فعال")))
            throw new InvalidOperationException("برای مرحله اختصاص‌یافته به کارمند، انتخاب کارمند فعال الزامی است.");
        if (assignmentType == "Position" && model.OrganizationNodeId.HasValue &&
            !await db.OrganizationNodes.AnyAsync(x => x.Id == model.OrganizationNodeId.Value && x.IsActive))
            throw new InvalidOperationException("جایگاه سازمانی انتخاب‌شده معتبر یا فعال نیست.");

        if (await db.WorkflowSteps.AnyAsync(x =>
                x.WorkflowDefinitionId == model.WorkflowDefinitionId &&
                x.Code == model.Code.Trim() &&
                x.Id != model.Id))
            throw new InvalidOperationException("کد مرحله در این گردش کار تکراری است.");

        WorkflowStep entity;
        if (model.Id == 0)
        {
            entity = new WorkflowStep { WorkflowDefinitionId = definition.Id };
            db.WorkflowSteps.Add(entity);
        }
        else
        {
            entity = await db.WorkflowSteps.FirstOrDefaultAsync(x =>
                    x.Id == model.Id && x.WorkflowDefinitionId == definition.Id)
                ?? throw new InvalidOperationException("مرحله در گردش کار انتخاب‌شده یافت نشد.");
        }

        entity.Code = model.Code.Trim();
        entity.Title = model.Title.Trim();
        entity.SortOrder = model.SortOrder;
        entity.AssignmentType = assignmentType;
        entity.HierarchyStopRankType = model.HierarchyStopRankType;
        // Vacancy policy is edited through SaveStepRulesAsync; do not reset it when
        // unrelated stage properties are saved from the stage editor.
        entity.OrganizationNodeId = assignmentType == "Position" ? model.OrganizationNodeId : null;
        entity.AssignedEmployeeId = assignmentType == "Employee" ? model.AssignedEmployeeId : null;
        entity.AssignmentFieldCode = assignmentType == "FieldPosition" ? model.AssignmentFieldCode!.Trim() : null;
        entity.AssignmentMode = model.AssignmentMode is "All" ? "All" : "Any";
        entity.AllowApprove = model.AllowApprove;
        entity.AllowReject = model.AllowReject;
        entity.AllowReturn = model.AllowReturn;
        entity.RequireCommentOnReject = model.RequireCommentOnReject;
        entity.RequireCommentOnReturn = model.RequireCommentOnReturn;
        entity.IsFinalStep = model.IsFinalStep;
        // AllowEditPreviousData and RequireNotes are maintained by SaveStepRulesAsync.
        // This editor intentionally does not post those settings, so leaving them
        // untouched prevents a routine stage edit from silently resetting them.
        definition.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
    }

    public async Task SaveStepRulesAsync(int stepId, bool allowEditPreviousData, bool requireNotes, string hierarchyVacancyPolicy = "Skip", int? hierarchySubstitutePositionId = null)
    {
        var step = await db.WorkflowSteps.Include(x => x.WorkflowDefinition)
            .FirstOrDefaultAsync(x => x.Id == stepId)
            ?? throw new InvalidOperationException("مرحله یافت نشد.");
        if (step.WorkflowDefinition.IsRuntimeInstance)
            throw new InvalidOperationException("نسخه اجرایی درخواست قابل ویرایش نیست.");
        if (await db.WorkflowInstances.AnyAsync(x => x.WorkflowDefinitionId == step.WorkflowDefinitionId || x.WorkflowDefinition.SourceDefinitionId == step.WorkflowDefinitionId))
            throw new InvalidOperationException("این گردش کار قبلاً استفاده شده است؛ ابتدا مشخصات آن را ذخیره کنید تا نسخه جدید ساخته شود، سپس تنظیمات مرحله را تغییر دهید.");
        hierarchyVacancyPolicy = hierarchyVacancyPolicy is "Stop" or "Substitute" ? hierarchyVacancyPolicy : "Skip";
        if (step.AssignmentType == "Hierarchy" && hierarchyVacancyPolicy == "Substitute")
        {
            if (!hierarchySubstitutePositionId.HasValue)
                throw new InvalidOperationException("برای سیاست جانشین، انتخاب جایگاه جانشین الزامی است.");
            var substitute = await db.OrganizationNodes.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == hierarchySubstitutePositionId.Value && x.IsActive &&
                    x.Revision.IsFinalized && x.Revision.EffectiveDate <= DateTime.Today);
            if (substitute is null)
                throw new InvalidOperationException("جایگاه جانشین باید در ساختار نهایی و مؤثر سازمانی فعال باشد.");
            var holders = GetAssignedEmployeeIds(substitute);
            if (holders.Count == 0 || !await db.Employees.AnyAsync(x => holders.Contains(x.Id) && x.Status == "فعال"))
                throw new InvalidOperationException("جایگاه جانشین باید دست‌کم یک متصدی فعال داشته باشد.");
        }
        step.HierarchyVacancyPolicy = hierarchyVacancyPolicy;
        step.HierarchySubstitutePositionId = step.AssignmentType == "Hierarchy" && hierarchyVacancyPolicy == "Substitute" ? hierarchySubstitutePositionId : null;
        step.AllowEditPreviousData = allowEditPreviousData;
        step.RequireNotes = requireNotes;
        step.WorkflowDefinition.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task SaveTransitionAsync(int stepId, string action, int? toStepId,
        string? conditionFieldCode = null, string conditionOperator = "Equals", string? conditionValue = null,
        bool returnToRequester = false)
    {
        var step = await db.WorkflowSteps.Include(x => x.WorkflowDefinition).Include(x => x.Fields)
            .FirstOrDefaultAsync(x => x.Id == stepId)
            ?? throw new InvalidOperationException("مرحله یافت نشد.");
        if (step.WorkflowDefinition.IsRuntimeInstance)
            throw new InvalidOperationException("نسخه اجرایی درخواست قابل ویرایش نیست.");
        if (await db.WorkflowInstances.AnyAsync(x => x.WorkflowDefinitionId == step.WorkflowDefinitionId ||
            x.WorkflowDefinition.SourceDefinitionId == step.WorkflowDefinitionId))
            throw new InvalidOperationException("این گردش کار قبلاً استفاده شده است؛ ابتدا مشخصات آن را ذخیره کنید تا نسخه جدید ساخته شود، سپس مسیرها را تغییر دهید.");

        if (toStepId.HasValue && !await db.WorkflowSteps.AnyAsync(x =>
            x.Id == toStepId.Value && x.WorkflowDefinitionId == step.WorkflowDefinitionId))
            throw new InvalidOperationException("مرحله مقصد معتبر نیست.");

        action = NormalizeAction(action);
        conditionFieldCode = string.IsNullOrWhiteSpace(conditionFieldCode) ? null : conditionFieldCode.Trim();
        if (returnToRequester && action != "Return")
            throw new InvalidOperationException("بازگشت مستقیم به شروع‌کننده فقط برای عملیات برگشت قابل انتخاب است.");
        if (returnToRequester && conditionFieldCode is not null)
            throw new InvalidOperationException("بازگشت مستقیم به شروع‌کننده در مسیر اصلی برگشت تنظیم می‌شود، نه مسیر شرطی.");
        if (returnToRequester) toStepId = null;
        conditionOperator = conditionOperator is "NotEquals" or "Contains" or "IsEmpty" or "NotEmpty" ? conditionOperator : "Equals";
        if (conditionFieldCode is not null)
        {
            if (!step.Fields.Any(x => x.Code == conditionFieldCode))
                throw new InvalidOperationException("فیلد شرط باید از فیلدهای همین مرحله انتخاب شود.");
            if (conditionOperator is not ("IsEmpty" or "NotEmpty") && string.IsNullOrWhiteSpace(conditionValue))
                throw new InvalidOperationException("مقدار شرط الزامی است.");
        }
        else
        {
            conditionValue = null;
            conditionOperator = "Equals";
        }

        var query = db.WorkflowTransitions.Where(x => x.WorkflowStepId == stepId && x.Action == action);
        var transition = conditionFieldCode is null
            ? await query.FirstOrDefaultAsync(x => x.ConditionFieldCode == null)
            : await query.FirstOrDefaultAsync(x => x.ConditionFieldCode == conditionFieldCode &&
                x.ConditionOperator == conditionOperator && x.ConditionValue == conditionValue);
        if (transition is null)
        {
            transition = new WorkflowTransition { WorkflowStepId = stepId, Action = action };
            db.WorkflowTransitions.Add(transition);
        }
        transition.ToStepId = toStepId;
        transition.Title = returnToRequester
            ? ReturnToRequesterTransitionTitle
            : conditionFieldCode is null ? ActionTitle(action) : $"{ActionTitle(action)} — {conditionFieldCode}";
        transition.ConditionFieldCode = conditionFieldCode;
        transition.ConditionOperator = conditionOperator;
        transition.ConditionValue = conditionValue?.Trim();
        await db.SaveChangesAsync();
    }

    public async Task DeleteTransitionAsync(int id)
    {
        var transition = await db.WorkflowTransitions.Include(x => x.WorkflowStep)
            .ThenInclude(x => x.WorkflowDefinition)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (transition is null) return;
        if (transition.WorkflowStep.WorkflowDefinition.IsRuntimeInstance ||
            await db.WorkflowInstances.AnyAsync(x => x.WorkflowDefinitionId == transition.WorkflowStep.WorkflowDefinitionId ||
                x.WorkflowDefinition.SourceDefinitionId == transition.WorkflowStep.WorkflowDefinitionId))
            throw new InvalidOperationException("این گردش کار قبلاً استفاده شده است؛ برای حفظ سوابق، مسیرهای نسخه استفاده‌شده قابل حذف نیستند.");
        db.WorkflowTransitions.Remove(transition);
        await db.SaveChangesAsync();
    }

    public async Task DeleteStepAsync(int id)
    {
        var step = await db.WorkflowSteps.Include(x => x.WorkflowDefinition)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (step is null) return;
        if (step.WorkflowDefinition.IsRuntimeInstance)
            throw new InvalidOperationException("مرحله‌ای از نسخه اجرایی درخواست قابل حذف نیست.");

        var definitionId = step.WorkflowDefinitionId;
        if (await db.WorkflowInstances.AnyAsync(x =>
                x.WorkflowDefinitionId == definitionId || x.WorkflowDefinition.SourceDefinitionId == definitionId) ||
            await db.WorkflowTasks.AnyAsync(x => x.WorkflowStepId == id) ||
            await db.WorkflowHistory.AnyAsync(x => x.WorkflowStepId == id) ||
            await db.WorkflowFieldValues.AnyAsync(x => x.WorkflowStepId == id))
            throw new InvalidOperationException("این مرحله در درخواست یا سوابق گردش کار استفاده شده است؛ برای حفظ تاریخچه قابل حذف نیست. ابتدا مشخصات گردش کار را ذخیره کنید تا نسخه ویرایشی مستقل ایجاد شود.");

        // Remove both outgoing routes and routes from other stages that point here;
        // leaving a dangling destination would make the designer/runtime ambiguous.
        var relatedTransitions = await db.WorkflowTransitions
            .Where(x => x.WorkflowStepId == id || x.ToStepId == id)
            .ToListAsync();
        db.WorkflowTransitions.RemoveRange(relatedTransitions);

        var fields = await db.WorkflowStepFields.Where(x => x.WorkflowStepId == id).ToListAsync();
        db.WorkflowStepFields.RemoveRange(fields);
        db.WorkflowSteps.Remove(step);

        var remainingSteps = await db.WorkflowSteps
            .Where(x => x.WorkflowDefinitionId == definitionId && x.Id != id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToListAsync();
        for (var index = 0; index < remainingSteps.Count; index++)
            remainingSteps[index].SortOrder = (index + 1) * 10;

        step.WorkflowDefinition.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }
    public async Task SaveStepFieldAsync(WorkflowStepFieldEditModel model)
    {
        var step = await db.WorkflowSteps.Include(x => x.WorkflowDefinition)
            .FirstOrDefaultAsync(x => x.Id == model.WorkflowStepId)
            ?? throw new InvalidOperationException("مرحله یافت نشد.");
        var code = model.Code.Trim();
        var title = model.Title.Trim();
        var type = NormalizeFieldType(model.FieldType);
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("کد و عنوان فیلد الزامی است.");
        if (code.Length > 100 || title.Length > 200)
            throw new InvalidOperationException("طول کد یا عنوان فیلد بیش از حد مجاز است.");
        if (await db.WorkflowStepFields.AnyAsync(x => x.WorkflowStepId == step.Id &&
            x.Code.Trim().ToUpper() == code.ToUpper() && x.Id != model.Id))
            throw new InvalidOperationException("کد این فیلد در مرحله تکراری است.");
        if (type == "Select" && string.IsNullOrWhiteSpace(model.Options))
            throw new InvalidOperationException("برای فیلد انتخابی، گزینه‌ها را وارد کنید.");
        if (type == "PositionPicker" && !string.IsNullOrWhiteSpace(model.Options))
            throw new InvalidOperationException("فهرست جایگاه‌ها به‌صورت پویا از ساختار سازمانی فعال خوانده می‌شود.");
        if (model.MaxLength is < 1 or > 4000)
            throw new InvalidOperationException("حداکثر طول باید بین ۱ تا ۴۰۰۰ باشد.");

        WorkflowStepField field;
        if (model.Id == 0)
        {
            field = new WorkflowStepField { WorkflowStepId = step.Id };
            db.WorkflowStepFields.Add(field);
        }
        else
        {
            field = await db.WorkflowStepFields.FirstOrDefaultAsync(x => x.Id == model.Id && x.WorkflowStepId == step.Id)
                ?? throw new InvalidOperationException("فیلد مرحله یافت نشد.");
        }

        field.Code = code;
        field.Title = title;
        field.FieldType = type;
        field.Options = type == "Select" ? model.Options?.Trim() : null;
        field.HelpText = model.HelpText?.Trim();
        field.SortOrder = model.SortOrder;
        field.IsRequired = model.IsRequired;
        field.MaxLength = model.MaxLength;
        step.WorkflowDefinition.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task DeleteStepFieldAsync(int id)
    {
        var field = await db.WorkflowStepFields.FindAsync(id);
        if (field is null) return;
        if (await db.WorkflowFieldValues.AnyAsync(x => x.WorkflowStepFieldId == id))
            throw new InvalidOperationException("این فیلد در درخواست‌های ثبت‌شده استفاده شده و برای حفظ سوابق قابل حذف نیست.");
        db.WorkflowStepFields.Remove(field);
        await db.SaveChangesAsync();
    }

    public async Task<List<WorkflowTaskFieldGroup>> GetTaskFieldGroupsAsync(int taskId, int employeeId)
    {
        var task = await GetTaskAsync(taskId, employeeId)
            ?? throw new InvalidOperationException("این وظیفه در دسترس شما نیست.");
        var steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x => x.WorkflowDefinitionId == task.WorkflowInstance.WorkflowDefinitionId)
            .OrderBy(x => x.SortOrder).ToListAsync();
        var fields = await db.WorkflowStepFields.AsNoTracking()
            .Where(x => steps.Select(s => s.Id).Contains(x.WorkflowStepId))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync();
        var values = await db.WorkflowFieldValues.AsNoTracking()
            .Where(x => x.WorkflowInstanceId == task.WorkflowInstanceId)
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
            .ToListAsync();
        var groups = new List<WorkflowTaskFieldGroup>();
        var isReturnedForEdit = task.Action == "ReturnedForEdit";
        var returnSourceStepId = isReturnedForEdit
            ? await db.WorkflowHistory.AsNoTracking()
                .Where(h => h.WorkflowInstanceId == task.WorkflowInstanceId &&
                    h.Action == "Return" && h.WorkflowStepId.HasValue)
                .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
                .Select(h => h.WorkflowStepId)
                .FirstOrDefaultAsync()
            : null;

        foreach (var step in steps)
        {
            var allStepFields = fields.Where(x => x.WorkflowStepId == step.Id).ToList();
            var isCurrent = step.Id == task.WorkflowStepId;
            var isReturnSourceStep = isReturnedForEdit && returnSourceStepId == step.Id;
            // Empty snapshots are written for every field when a task is acted on.
            // Show return-source data only for fields that actually held a value;
            // looking across snapshots also keeps a field visible if it was later cleared.
            var hasSavedValues = allStepFields.Where(f => values.Any(v =>
                v.WorkflowStepFieldId == f.Id && !string.IsNullOrWhiteSpace(v.Value))).ToList();
            var stepFields = isCurrent
                ? allStepFields
                : isReturnedForEdit
                    ? isReturnSourceStep ? hasSavedValues : []
                    : step.SortOrder < task.WorkflowStep.SortOrder ? hasSavedValues : [];
            if (stepFields.Count == 0) continue;
            groups.Add(new WorkflowTaskFieldGroup
            {
                WorkflowStepId = step.Id,
                StepTitle = step.Title,
                IsCurrentStep = isCurrent,
                IsEditable = isCurrent || (!isReturnedForEdit &&
                    task.WorkflowStep.AllowEditPreviousData &&
                    step.SortOrder < task.WorkflowStep.SortOrder),
                Fields = stepFields.Select(f =>
                {
                    var value = values.FirstOrDefault(v => v.WorkflowStepFieldId == f.Id);
                    var fieldType = value?.FieldType ?? f.FieldType;
                    var fieldValue = value?.Value;
                    if (fieldType == "Date")
                        fieldValue = FormatWorkflowDateValue(fieldValue);
                    return new WorkflowTaskFieldItem
                    {
                        FieldDefinitionId = f.Id,
                        Code = f.Code,
                        Title = value?.FieldTitle ?? f.Title,
                        FieldType = fieldType,
                        Options = f.Options,
                        HelpText = f.HelpText,
                        MaxLength = f.MaxLength,
                        IsRequired = f.IsRequired,
                        Value = fieldValue
                    };
                }).ToList()
            });
        }
        return groups;
    }

    private static string NormalizeFieldType(string? type) => type?.Trim() switch
    {
        "Text" => "Text",
        "TextArea" => "TextArea",
        "Number" => "Number",
        "Date" => "Date",
        "Checkbox" => "Checkbox",
        "Select" => "Select",
        "PositionPicker" => "PositionPicker",
        _ => throw new InvalidOperationException("نوع فیلد نامعتبر است.")
    };

    private static string? NormalizeWorkflowDateValue(string? value, string fieldTitle)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;

        if (PersianDateService.TryParse(value, out var jalaliDate))
            return PersianDateService.Format(jalaliDate);

        // Compatibility for dates posted by older browser tabs using input[type=date].
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var legacyGregorianDate))
            return PersianDateService.Format(legacyGregorianDate.ToDateTime(TimeOnly.MinValue));

        throw new InvalidOperationException(
            $"تاریخ فیلد «{fieldTitle}» معتبر نیست. تاریخ را به شمسی و با قالب سال/ماه/روز وارد کنید.");
    }

    private static string? FormatWorkflowDateValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;

        if (PersianDateService.TryParse(value, out var jalaliDate))
            return PersianDateService.Format(jalaliDate);

        // Older snapshots may still contain a Gregorian yyyy-MM-dd value.
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var legacyGregorianDate))
            return PersianDateService.Format(legacyGregorianDate.ToDateTime(TimeOnly.MinValue));

        return value;
    }

    private async Task SavePreviousTaskFieldValuesAsync(
        WorkflowTask task, int actorEmployeeId, IDictionary<string, string?>? submitted,
        CancellationToken cancellationToken)
    {
        if (submitted is null || submitted.Count == 0) return;

        var isReturnedForEdit = task.Action == "ReturnedForEdit";
        if (isReturnedForEdit)
            throw new InvalidOperationException("اطلاعات مرحله‌ای که درخواست را برگشت داده فقط برای مشاهده است؛ فقط اطلاعات مرحله مقصد قابل ویرایش است.");
        if (!task.WorkflowStep.AllowEditPreviousData)
            throw new InvalidOperationException("ویرایش اطلاعات مراحل قبلی برای این مرحله مجاز نیست.");

        var fieldIds = submitted.Keys.Select(k => int.TryParse(k, out var id) ? id : 0).ToList();
        if (fieldIds.Any(id => id <= 0))
            throw new InvalidOperationException("شناسه فیلد مرحله قبلی نامعتبر است.");

        var previousStepIds = await db.WorkflowSteps.AsNoTracking()
            .Where(x => x.WorkflowDefinitionId == task.WorkflowInstance.WorkflowDefinitionId &&
                x.SortOrder < task.WorkflowStep.SortOrder)
            .Select(x => x.Id).ToListAsync(cancellationToken);
        var fieldQuery = db.WorkflowStepFields
            .Where(x => fieldIds.Contains(x.Id) &&
                previousStepIds.Contains(x.WorkflowStepId) &&
                db.WorkflowFieldValues.Any(value =>
                    value.WorkflowInstanceId == task.WorkflowInstanceId &&
                    value.WorkflowStepFieldId == x.Id &&
                    value.WorkflowStepId == x.WorkflowStepId &&
                    !string.IsNullOrWhiteSpace(value.Value)));

        var fields = await fieldQuery.ToListAsync(cancellationToken);
        if (fields.Count != submitted.Count)
            throw new InvalidOperationException("شما فقط مجاز به ویرایش فیلدهای قبلیِ ذخیره‌شده در همین درخواست هستید.");

        foreach (var field in fields)
        {
            submitted.TryGetValue(field.Id.ToString(), out var raw);
            // Prior-stage checkbox controls include a deliberate "بدون تغییر"
            // option. An empty submission must not be interpreted as false.
            if (field.FieldType == "Checkbox" && string.IsNullOrWhiteSpace(raw))
                continue;

            var value = field.FieldType == "Checkbox"
                ? (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) || raw == "on" ? "true" : "false")
                : raw?.Trim();
            if (value is { Length: > 4000 } || (field.MaxLength.HasValue && value?.Length > field.MaxLength.Value))
                throw new InvalidOperationException($"مقدار فیلد «{field.Title}» بیش از حد مجاز است.");
            if (!string.IsNullOrEmpty(value))
            {
                if (field.FieldType == "Number" && !decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
                    throw new InvalidOperationException($"مقدار فیلد «{field.Title}» باید عددی باشد.");
                if (field.FieldType == "Date")
                    value = NormalizeWorkflowDateValue(value, field.Title);
                if (field.FieldType == "Select" && !(field.Options ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(value))
                    throw new InvalidOperationException($"گزینه انتخاب‌شده برای فیلد «{field.Title}» معتبر نیست.");
                if (field.FieldType == "PositionPicker")
                {
                    if (!int.TryParse(value, out var selectedPositionId) ||
                        !await db.OrganizationNodes.AnyAsync(n => n.Id == selectedPositionId && n.IsActive &&
                            n.Revision.IsFinalized && n.Revision.EffectiveDate <= DateTime.Today, cancellationToken))
                        throw new InvalidOperationException($"جایگاه انتخاب‌شده برای فیلد «{field.Title}» معتبر یا فعال نیست.");
                }
            }
            db.WorkflowFieldValues.Add(new WorkflowFieldValue
            {
                WorkflowInstanceId = task.WorkflowInstanceId,
                WorkflowStepId = field.WorkflowStepId,
                WorkflowStepFieldId = field.Id,
                FieldCode = field.Code,
                FieldTitle = field.Title,
                FieldType = field.FieldType,
                Value = value,
                UpdatedByEmployeeId = actorEmployeeId,
                UpdatedAt = DateTime.UtcNow
            });
        }
    }

    private async Task SaveTaskFieldValuesAsync(
        WorkflowTask task, int actorEmployeeId, IDictionary<string, string?>? submitted, bool validateRequired,
        CancellationToken cancellationToken)
    {
        var fields = await db.WorkflowStepFields
            .Where(x => x.WorkflowStepId == task.WorkflowStepId)
            .OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var input = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var fieldsById = fields.ToDictionary(x => x.Id);
        if (submitted is not null)
        {
            foreach (var pair in submitted)
            {
                var key = pair.Key?.Trim() ?? "";
                if (key.Length == 0) continue;

                // New task forms post a stable field identifier. Keep accepting
                // legacy field-code keys while old browser tabs are still open.
                if (key.StartsWith("field_", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(key["field_".Length..], out var fieldId) &&
                    fieldsById.TryGetValue(fieldId, out var definition))
                    key = definition.Code.Trim();

                if (!input.TryAdd(key, pair.Value))
                    throw new InvalidOperationException($"فیلد «{key}» بیش از یک‌بار از فرم ارسال شده است.");
            }
        }

        var allowedCodes = fields.Select(x => x.Code.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unexpectedCodes = input.Keys.Where(k => !allowedCodes.Contains(k)).ToArray();
        if (unexpectedCodes.Length > 0)
            throw new InvalidOperationException(
                $"فیلد ارسالی «{string.Join("، ", unexpectedCodes)}» در مرحله «{task.WorkflowStep.Title}» تعریف نشده است. صفحه را تازه‌سازی کنید و دوباره اقدام کنید.");

        foreach (var field in fields)
        {
            input.TryGetValue(field.Code.Trim(), out var raw);
            var value = field.FieldType == "Checkbox"
                ? (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) || raw == "on" ? "true" : "false")
                : raw?.Trim();
            if (validateRequired && field.IsRequired &&
                (string.IsNullOrWhiteSpace(value) || (field.FieldType == "Checkbox" && value != "true")))
                throw new InvalidOperationException($"تکمیل صحیح فیلد «{field.Title}» الزامی است.");
            if (value is { Length: > 4000 })
                throw new InvalidOperationException($"مقدار فیلد «{field.Title}» بیش از حد مجاز است.");
            if (!string.IsNullOrEmpty(value))
            {
                if (field.MaxLength.HasValue && value.Length > field.MaxLength.Value)
                    throw new InvalidOperationException($"طول مقدار فیلد «{field.Title}» بیش از {field.MaxLength.Value} نویسه است.");
                if (field.FieldType == "Number" && !decimal.TryParse(value, System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
                    throw new InvalidOperationException($"مقدار فیلد «{field.Title}» باید عددی باشد.");
                if (field.FieldType == "Date")
                    value = NormalizeWorkflowDateValue(value, field.Title);
                if (field.FieldType == "Select" &&
                    !(field.Options ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(value))
                    throw new InvalidOperationException($"گزینه انتخاب‌شده برای فیلد «{field.Title}» معتبر نیست.");
            }

            // Append a value snapshot rather than overwrite it. This preserves the
            // data entered before a return/rework cycle for later audit.
            db.WorkflowFieldValues.Add(new WorkflowFieldValue
            {
                WorkflowInstanceId = task.WorkflowInstanceId,
                WorkflowStepId = task.WorkflowStepId,
                WorkflowStepFieldId = field.Id,
                FieldCode = field.Code,
                FieldTitle = field.Title,
                FieldType = field.FieldType,
                Value = value,
                UpdatedByEmployeeId = actorEmployeeId,
                UpdatedAt = DateTime.UtcNow
            });
        }
    }


    public async Task<WorkflowInstance> StartAsync(
        string definitionCode,
        string entityType,
        string entityId,
        int requesterEmployeeId,
        CancellationToken cancellationToken = default,
        int? subjectEmployeeId = null,
        int? definitionId = null)
    {
        var definitionQuery = db.WorkflowDefinitions
            .Include(x => x.Steps.OrderBy(s => s.SortOrder)).ThenInclude(x => x.Fields)
            .Include(x => x.Steps).ThenInclude(x => x.OutgoingTransitions)
            .Where(x => x.IsActive && !x.IsRuntimeInstance);
        definitionQuery = definitionId.HasValue
            ? definitionQuery.Where(x => x.Id == definitionId.Value)
            : definitionQuery.Where(x => x.Code == definitionCode).OrderByDescending(x => x.Version);
        var definition = await definitionQuery.FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("گردش کار فعال با این کد یا نسخه یافت نشد.");

        var requester = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == requesterEmployeeId && x.Status == "فعال", cancellationToken)
            ?? throw new InvalidOperationException("کارمند درخواست‌کننده یافت نشد.");

        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        List<SkippedHierarchyPosition> skippedHierarchyPositions = [];
        if (definition.Steps.Any(x => x.AssignmentType == "Hierarchy"))
        {
            if (!subjectEmployeeId.HasValue)
                throw new InvalidOperationException("برای شروع گردش کار جایگاه‌محور، انتخاب کارمند موضوع درخواست الزامی است.");
            var runtimeResult = await BuildRuntimeDefinitionAsync(definition, subjectEmployeeId.Value, cancellationToken);
            definition = runtimeResult.Definition;
            skippedHierarchyPositions = runtimeResult.SkippedPositions;
        }

        var first = definition.Steps.OrderBy(x => x.SortOrder).FirstOrDefault()
            ?? throw new InvalidOperationException("گردش کار حداقل باید یک مرحله داشته باشد.");

        var instance = new WorkflowInstance
        {
            WorkflowDefinitionId = definition.Id,
            EntityType = entityType.Trim(),
            EntityId = entityId.Trim(),
            RequesterEmployeeId = requester.Id,
            CurrentStepId = first.Id,
            Status = "InProgress"
        };

        db.WorkflowInstances.Add(instance);
        await db.SaveChangesAsync(cancellationToken);

        await CreateTasksAsync(instance, first, cancellationToken);
        db.WorkflowHistory.Add(new WorkflowHistory
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = first.Id,
            FromStatus = "New",
            ToStatus = "InProgress",
            Action = "Submit",
            ActorEmployeeId = requester.Id,
            Comment = "شروع گردش کار"
        });
        foreach (var skippedPosition in skippedHierarchyPositions)
        {
            var substituted = string.Equals(
                skippedPosition.VacancyPolicy, "Substitute", StringComparison.OrdinalIgnoreCase);
            db.WorkflowHistory.Add(new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = skippedPosition.RuntimeStepId ?? first.Id,
                FromStatus = "InProgress",
                ToStatus = "InProgress",
                Action = substituted ? "HierarchyVacancySubstituted" : "HierarchyVacancySkipped",
                ActorEmployeeId = requester.Id,
                Comment = substituted
                    ? $"در زنجیره «{skippedPosition.StageTitle}»، جایگاه «{skippedPosition.Position.Title}» به دلیل نداشتن متصدی فعال، طبق تنظیم همین مرحله به جایگاه جانشین از پیش تعیین‌شده ارجاع شد."
                    : $"در زنجیره «{skippedPosition.StageTitle}»، جایگاه «{skippedPosition.Position.Title}» به دلیل نداشتن متصدی فعال، طبق تنظیم همین مرحله از مسیر ارزیابی عبور داده شد."
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync("شروع گردش کار", nameof(WorkflowInstance), instance.Id.ToString(), definition.Title);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
        return instance;
    }

    private sealed record SkippedHierarchyPosition(
        string StageTitle,
        string VacancyPolicy,
        OrganizationNode Position,
        int? RuntimeStepId);

    private async Task<(WorkflowDefinition Definition, List<SkippedHierarchyPosition> SkippedPositions)> BuildRuntimeDefinitionAsync(
        WorkflowDefinition source, int subjectEmployeeId, CancellationToken cancellationToken)
    {
        // Each hierarchy template is an independent route segment. Build the route
        // from the same request subject using that stage's own stop rank and vacancy
        // policy, then expand it in place in the original workflow order.
        var hierarchyTemplates = source.Steps
            .Where(x => x.AssignmentType == "Hierarchy")
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToList();
        var isContractRenewal = source.Code.StartsWith(
            "__internal_contractrenewal_", StringComparison.Ordinal);

        var hierarchyRoutes = new Dictionary<int, List<OrganizationNode>>();
        var skippedByTemplate = new List<(WorkflowStep Template, OrganizationNode Position)>();
        foreach (var template in hierarchyTemplates)
        {
            var routeResult = await BuildHierarchyRouteAsync(
                subjectEmployeeId,
                template.HierarchyStopRankType,
                template.HierarchyVacancyPolicy,
                template.HierarchySubstitutePositionId,
                cancellationToken,
                contractRenewalEvaluationPath: isContractRenewal);

            if (routeResult.Route.Count == 0 && !isContractRenewal)
                throw new InvalidOperationException(
                    $"برای مرحله زنجیره‌ای «{template.Title}» در مسیر بالادستی کارمند هیچ جایگاه دارای متصدی فعالی پیدا نشد؛ تنظیم رده توقف و انتساب‌های ساختار سازمانی را بررسی کنید.");

            hierarchyRoutes[template.Id] = routeResult.Route;
            skippedByTemplate.AddRange(
                routeResult.SkippedPositions.Select(position => (template, position)));
        }

        var runtime = new WorkflowDefinition
        {
            Code = $"__runtime_{source.Id}_{Guid.NewGuid():N}",
            Title = source.Title,
            FormCode = source.FormCode,
            Description = source.Description,
            IsActive = false,
            IsRuntimeInstance = true,
            SourceDefinitionId = source.Id,
            Version = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.WorkflowDefinitions.Add(runtime);
        await db.SaveChangesAsync(cancellationToken);

        var map = new Dictionary<int, List<WorkflowStep>>();
        var allRuntimeSteps = new List<WorkflowStep>();
        var order = 10;
        foreach (var original in source.Steps.OrderBy(x => x.SortOrder).ThenBy(x => x.Id))
        {
            var clones = new List<WorkflowStep>();
            if (original.AssignmentType == "Hierarchy")
            {
                var route = hierarchyRoutes[original.Id];
                for (var i = 0; i < route.Count; i++)
                {
                    var position = route[i];
                    // A final hierarchy template becomes final only on its last
                    // generated position; intermediate positions must continue.
                    var isFinalClone = original.IsFinalStep && i == route.Count - 1;
                    clones.Add(CloneStep(
                        original, runtime.Id,
                        $"{TrimCode(original.Code, 75)}_H{i + 1}",
                        $"{original.Title} — {position.Title}",
                        order, position.Id, isFinalClone, "Position"));
                    order += 10;
                }
            }
            else
            {
                clones.Add(CloneStep(original, runtime.Id, original.Code, original.Title, order,
                    original.OrganizationNodeId, original.IsFinalStep,
                    original.AssignmentType, original.AssignedEmployeeId));
                order += 10;
            }

            map[original.Id] = clones;
            allRuntimeSteps.AddRange(clones);
        }

        await db.WorkflowSteps.AddRangeAsync(allRuntimeSteps, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var orderedSourceSteps = source.Steps
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList();

        foreach (var original in orderedSourceSteps)
        {
            foreach (var clone in map[original.Id])
            {
                foreach (var field in original.Fields.OrderBy(x => x.SortOrder))
                {
                    db.WorkflowStepFields.Add(new WorkflowStepField
                    {
                        WorkflowStepId = clone.Id,
                        Code = field.Code,
                        Title = field.Title,
                        FieldType = field.FieldType,
                        Options = field.Options,
                        HelpText = field.HelpText,
                        SortOrder = field.SortOrder,
                        IsRequired = field.IsRequired,
                        MaxLength = field.MaxLength
                    });
                }
            }

            foreach (var clone in map[original.Id])
            {
                var isHierarchyClone = original.AssignmentType == "Hierarchy";
                var cloneIndex = map[original.Id].IndexOf(clone);
                foreach (var transition in original.OutgoingTransitions)
                {
                    int? targetId;
                    if (isHierarchyClone &&
                        transition.Action == "Approve" &&
                        cloneIndex < map[original.Id].Count - 1)
                    {
                        // Approval within a chain always advances to the next
                        // position generated from this same hierarchy template.
                        targetId = map[original.Id][cloneIndex + 1].Id;
                    }
                    else
                    {
                        targetId = transition.ToStepId.HasValue
                            ? ResolveFirstRuntimeTargetId(
                                transition.ToStepId.Value, orderedSourceSteps, map)
                            : null;
                    }

                    db.WorkflowTransitions.Add(new WorkflowTransition
                    {
                        WorkflowStepId = clone.Id,
                        ToStepId = targetId,
                        Action = transition.Action,
                        Title = transition.Title,
                        ConditionFieldCode = transition.ConditionFieldCode,
                        ConditionOperator = transition.ConditionOperator,
                        ConditionValue = transition.ConditionValue
                    });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        runtime.Steps = allRuntimeSteps;

        // Preserve stage-specific vacancy policy and attach every skipped-position
        // audit entry to the first generated step of its own hierarchy segment.
        var skippedPositions = skippedByTemplate.Select(item =>
        {
            var runtimeStepId = map[item.Template.Id].FirstOrDefault()?.Id;
            return new SkippedHierarchyPosition(
                item.Template.Title,
                item.Template.HierarchyVacancyPolicy,
                item.Position,
                runtimeStepId);
        }).ToList();

        return (runtime, skippedPositions);
    }

    private static int? ResolveFirstRuntimeTargetId(
        int originalTargetStepId,
        IReadOnlyList<WorkflowStep> orderedSourceSteps,
        IReadOnlyDictionary<int, List<WorkflowStep>> runtimeStepMap)
    {
        var targetIndex = -1;
        for (var i = 0; i < orderedSourceSteps.Count; i++)
        {
            if (orderedSourceSteps[i].Id == originalTargetStepId)
            {
                targetIndex = i;
                break;
            }
        }

        if (targetIndex < 0)
            return null;

        // A hierarchy template can produce no runtime steps when a contract-renewal
        // subject has no eligible supervisory/management ancestor. Continue at the
        // next executable source step (for example, Security) instead of ending
        // the workflow at a null transition target.
        for (var i = targetIndex; i < orderedSourceSteps.Count; i++)
        {
            if (runtimeStepMap.TryGetValue(orderedSourceSteps[i].Id, out var mappedSteps) &&
                mappedSteps.Count > 0)
                return mappedSteps[0].Id;
        }

        return null;
    }

    private static List<int> GetAssignedEmployeeIds(OrganizationNode position) =>
        WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
            position.AssignedEmployeeIdsCsv, position.PositionHolderEmployeeId);

    public async Task ValidateHierarchyRouteAsync(int subjectEmployeeId, string stopRankType = "مدیرعامل", CancellationToken cancellationToken = default)
    {
        await GetHierarchyRoutePreviewAsync(subjectEmployeeId, stopRankType, null, cancellationToken);
    }

    /// <summary>
    /// Repairs in-flight contract-renewal runtime routes created by the old
    /// rank-SortOrder filter. The stage chain remains immutable except for
    /// rerouting the initial evaluation entry to the first supervisor stage.
    /// </summary>
    public async Task<int> RepairInFlightContractRenewalEvaluationRoutesAsync(CancellationToken cancellationToken = default)
    {
        var instanceIds = await db.WorkflowInstances.AsNoTracking()
            .Where(x => x.EntityType == ContractRenewalWorkflowService.WorkflowEntityType &&
                        x.Status == "InProgress")
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var repaired = 0;
        foreach (var instanceId in instanceIds)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable, cancellationToken);

            var instance = await db.WorkflowInstances
                .Include(x => x.WorkflowDefinition).ThenInclude(x => x.Steps).ThenInclude(x => x.OrganizationNode)
                .Include(x => x.Tasks)
                .FirstOrDefaultAsync(x => x.Id == instanceId &&
                    x.EntityType == ContractRenewalWorkflowService.WorkflowEntityType &&
                    x.Status == "InProgress", cancellationToken);
            if (instance is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            var evaluationSteps = instance.WorkflowDefinition.Steps
                .Where(x => x.Code.StartsWith("Evaluation_H", StringComparison.Ordinal))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList();
            if (evaluationSteps.Count < 2)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            var supervisorIndex = evaluationSteps.FindIndex(x => IsSupervisorRankType(x.OrganizationNode?.RankType));
            if (supervisorIndex <= 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            var firstOldStep = evaluationSteps[0];
            var firstSupervisorStep = evaluationSteps[supervisorIndex];
            var evaluationStepIds = evaluationSteps.Select(x => x.Id).ToArray();

            // The initial approval transition must also bypass the outdated
            // lower-rank clone for requests that have not reached evaluation yet.
            var incomingTransitions = await db.WorkflowTransitions
                .Where(x => x.ToStepId == firstOldStep.Id &&
                    !evaluationStepIds.Contains(x.WorkflowStepId))
                .ToListAsync(cancellationToken);
            foreach (var transition in incomingTransitions)
                transition.ToStepId = firstSupervisorStep.Id;

            var currentEvaluationIndex = instance.CurrentStepId.HasValue
                ? evaluationSteps.FindIndex(x => x.Id == instance.CurrentStepId.Value)
                : -1;
            var movedCurrentStage = false;
            if (currentEvaluationIndex >= 0 && currentEvaluationIndex < supervisorIndex)
            {
                var pendingTasks = instance.Tasks
                    .Where(x => x.WorkflowStepId == instance.CurrentStepId && x.Status == "Pending")
                    .ToList();
                if (pendingTasks.Count > 0)
                {
                    var oldStep = evaluationSteps[currentEvaluationIndex];
                    var now = DateTime.UtcNow;
                    foreach (var pendingTask in pendingTasks)
                    {
                        pendingTask.Status = "Superseded";
                        pendingTask.Action = "RouteCorrected";
                        pendingTask.Comment = $"اصلاح خودکار مسیر ارزشیابی؛ مرحله «{oldStep.Title}» به دلیل پایین‌تر بودن از رده سرپرستی از مسیر آغاز حذف شد.";
                        pendingTask.CompletedAt = now;
                    }

                    instance.CurrentStepId = firstSupervisorStep.Id;
                    await CreateTasksAsync(instance, firstSupervisorStep, cancellationToken);
                    movedCurrentStage = true;
                }
            }

            if (incomingTransitions.Count == 0 && !movedCurrentStage)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            var previousStepId = currentEvaluationIndex >= 0
                ? evaluationSteps[currentEvaluationIndex].Id
                : instance.CurrentStepId ?? firstOldStep.Id;
            db.WorkflowHistory.Add(new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = previousStepId,
                FromStatus = "InProgress",
                ToStatus = "InProgress",
                Action = "RouteCorrected",
                Comment = movedCurrentStage
                    ? $"اصلاح خودکار مسیر درخواست #{instance.Id}: مرحله ارزشیابی به نخستین جایگاه سرپرستی «{firstSupervisorStep.OrganizationNode?.Title ?? firstSupervisorStep.Title}» منتقل شد؛ وظایف مرحله قبلی بدون حذف سوابق خاتمه یافتند."
                    : $"اصلاح خودکار مسیر درخواست #{instance.Id}: مسیر ورود ارزشیابی از این پس مستقیماً به نخستین جایگاه سرپرستی «{firstSupervisorStep.OrganizationNode?.Title ?? firstSupervisorStep.Title}» می‌رود."
            });

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            repaired++;
            await audit.WriteAsync(
                "اصلاح خودکار مسیر ارزشیابی تمدید قرارداد",
                nameof(WorkflowInstance),
                instance.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                movedCurrentStage
                    ? $"مرحله جاری به {firstSupervisorStep.OrganizationNode?.Title ?? firstSupervisorStep.Title} منتقل شد؛ وظایف قبلی با حفظ تاریخچه خاتمه یافتند."
                    : $"مسیر ورود درخواست به {firstSupervisorStep.OrganizationNode?.Title ?? firstSupervisorStep.Title} اصلاح شد.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One legacy request with a damaged/deactivated assignment must
                // not prevent the entire HR Portal from starting. The next
                // startup can retry after the assignment issue is corrected.
                db.ChangeTracker.Clear();
                await audit.WriteAsync(
                    "عدم موفقیت اصلاح خودکار مسیر ارزشیابی تمدید قرارداد",
                    nameof(WorkflowInstance),
                    instanceId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ex.Message);
            }
        }

        return repaired;
    }

    private static bool SameRankType(string? left, string? right)
    {
        var normalizedLeft = RoleService.NormalizeRankType(left);
        var normalizedRight = RoleService.NormalizeRankType(right);
        if (string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase))
            return true;

        // Accept the common short/long Persian labels for the supervisor rank.
        return (normalizedLeft is "سرپرست" or "سرپرستی") &&
               (normalizedRight is "سرپرست" or "سرپرستی");
    }

    private static bool IsSupervisorRankType(string? rankType) =>
        SameRankType(rankType, "سرپرستی");

    private static bool IsContractRenewalEvaluationRankType(string? rankType) =>
        SameRankType(rankType, "سرپرستی") ||
        SameRankType(rankType, "ریاست") ||
        SameRankType(rankType, "مدیریت") ||
        SameRankType(rankType, "معاونت");

    public async Task<(List<OrganizationNode> Route, List<OrganizationNode> SkippedPositions)> GetHierarchyRoutePreviewAsync(
        int subjectEmployeeId,
        string stopRankType,
        string? minimumRankType,
        CancellationToken cancellationToken = default,
        bool contractRenewalEvaluationPath = false)
    {
        var result = await BuildHierarchyRouteAsync(
            subjectEmployeeId, stopRankType, "Skip", null, cancellationToken,
            minimumRankType, contractRenewalEvaluationPath);
        if (result.Route.Count == 0 && !contractRenewalEvaluationPath)
            throw new InvalidOperationException("در مسیر بالادستی کارمند، از حداقل رده تعیین‌شده تا پیش از مدیرعامل هیچ جایگاه دارای متصدی فعالی برای ارزیابی پیدا نشد؛ انتساب‌های ساختار سازمانی را بررسی کنید.");
        return result;
    }

    private async Task<(List<OrganizationNode> Route, List<OrganizationNode> SkippedPositions)> BuildHierarchyRouteAsync(
        int subjectEmployeeId, string stopRankType, string vacancyPolicy, int? substitutePositionId, CancellationToken cancellationToken,
        string? minimumRankType = null, bool contractRenewalEvaluationPath = false)
    {
        // Special option means follow the actual parent chain until the CEO node,
        // excluding CEO itself from the evaluation route.
        if (stopRankType == "__BeforeCEO__")
            stopRankType = "مدیرعامل";
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subjectEmployeeId && x.Status == "فعال", cancellationToken)
            ?? throw new InvalidOperationException("کارمند موضوع گردش کار یافت نشد.");

        var revision = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.EffectiveDate <= DateTime.Today)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("نسخه نهایی فعال ساختار سازمانی یافت نشد.");

        var nodes = await db.OrganizationNodes.AsNoTracking()
            .Where(x => x.OrganizationStructureRevisionId == revision.Id && x.IsActive)
            .ToListAsync(cancellationToken);
        var byId = nodes.ToDictionary(x => x.Id);

        // Explicit position assignments in the final structure take precedence over
        // legacy employee department/section fields. These assignments can be changed
        // by an authorized user without creating a structural draft.
        var explicitPositions = nodes
            .Where(x => GetAssignedEmployeeIds(x).Contains(subjectEmployeeId))
            .ToList();
        if (explicitPositions.Count > 1)
            throw new InvalidOperationException("کارمند در بیش از یک جایگاه نسخه نهایی منتسب شده است.");

        OrganizationNode current;
        if (explicitPositions.Count == 1)
        {
            current = explicitPositions[0];
        }
        else
        {
            var assignedPositionId = employee.OrganizationPositionId
                ?? employee.OrganizationSectionId
                ?? employee.OrganizationDepartmentId
                ?? employee.OrganizationUnitId;
            if (!assignedPositionId.HasValue)
                throw new InvalidOperationException("برای کارمند انتخاب‌شده جایگاه سازمانی ثبت نشده است.");

            var oldPosition = await db.OrganizationNodes.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == assignedPositionId.Value, cancellationToken)
                ?? throw new InvalidOperationException("جایگاه فعلی کارمند یافت نشد.");

            var matchingPositions = nodes
                .Where(x => x.Code == oldPosition.Code && x.RankType == oldPosition.RankType).ToList();
            if (matchingPositions.Count != 1)
                throw new InvalidOperationException("جایگاه کارمند باید با کد و رده یکتا در نسخه فعال ساختار سازمانی قابل شناسایی باشد.");
            current = matchingPositions[0];
        }
        if (!current.ParentId.HasValue)
            throw new InvalidOperationException("جایگاه کارمند والد سازمانی ندارد؛ مسیر بالادستی ساخته نشد.");

        // Walk the actual parent chain, not a hard-coded list of ranks. This intentionally
        // includes every intermediate node (for example سرپرستی before ریاست, or معاونت
        // between مدیریت and مدیرعامل). A node is included once the request starts, so later
        // organization edits cannot silently reroute an in-flight renewal.
        var route = new List<OrganizationNode>();
        var visited = new HashSet<int> { current.Id };
        var stopFound = false;

        // Employees who belong to a department often share its node with its president.
        // If that node has a different designated holder, the holder is the direct reviewer
        // and must be included. If the subject is the holder, skip their own position.
        var currentAssignedEmployeeIds = GetAssignedEmployeeIds(current);
        if (!(stopRankType == "مدیرعامل" && current.RankType == "مدیرعامل") &&
            currentAssignedEmployeeIds.Count > 0 &&
            !currentAssignedEmployeeIds.Contains(subjectEmployeeId))
        {
            route.Add(current);
        }

        current = byId.GetValueOrDefault(current.ParentId.Value);
        while (current is not null)
        {
            if (!visited.Add(current.Id))
                throw new InvalidOperationException("در ساختار سازمانی حلقه والد/فرزند شناسایی شد؛ مسیر تمدید قرارداد قابل ایجاد نیست.");

            // The CEO makes the final decision, not an evaluation score. Include all
            // ancestors below CEO regardless of RankType, then stop before the CEO node.
            if (stopRankType == "مدیرعامل" && current.RankType == "مدیرعامل")
            {
                stopFound = true;
                break;
            }

            route.Add(current);
            if (stopRankType != "مدیرعامل" && current.RankType == stopRankType)
            {
                stopFound = true;
                break;
            }

            if (!current.ParentId.HasValue)
            {
                current = null;
                break;
            }

            if (!byId.TryGetValue(current.ParentId.Value, out var parent))
                throw new InvalidOperationException($"والد جایگاه «{current.Title}» در نسخه فعال ساختار سازمانی وجود ندارد؛ ابتدا ساختار را اصلاح کنید.");
            current = parent;
        }

        if (!stopFound)
            throw new InvalidOperationException($"در زنجیره بالادستی کارمند، رده توقف «{stopRankType}» پیدا نشد؛ ساختار سازمانی یا تنظیم مرحله را بررسی کنید.");

        if (contractRenewalEvaluationPath)
        {
            // Contract renewal evaluates only these organizational ranks, in their
            // actual ancestor order. Supervisor is included when present, but is
            // not a mandatory starting point; other rank types are always excluded.
            route = route
                .Where(position => IsContractRenewalEvaluationRankType(position.RankType))
                .ToList();
        }
        else if (!string.IsNullOrWhiteSpace(minimumRankType))
        {
            var rankDefinitions = await db.OrganizationRankDefinitions.AsNoTracking().ToListAsync(cancellationToken);
            if (!rankDefinitions.Any(x => SameRankType(x.Title, minimumRankType)))
                throw new InvalidOperationException($"رده حداقل «{minimumRankType}» در اطلاعات پایه رده‌های سازمانی تعریف نشده است.");

            var firstMinimumRankIndex = route.FindIndex(position =>
                SameRankType(position.RankType, minimumRankType));
            if (firstMinimumRankIndex < 0)
                throw new InvalidOperationException($"در زنجیره بالادستی کارمند، هیچ جایگاه با رده «{minimumRankType}» پیدا نشد؛ ابتدا ساختار سازمانی یا تنظیم مرحله را بررسی کنید.");

            route = route.Skip(firstMinimumRankIndex).ToList();
        }

        if (route.Count == 0 && !contractRenewalEvaluationPath)
            throw new InvalidOperationException($"برای این کارمند، در مسیر سازمانی از رده «{minimumRankType ?? "حداقل تعیین‌شده"}» تا پیش از مدیرعامل هیچ جایگاه ارزیابی وجود ندارد؛ ابتدا ساختار سازمانی را اصلاح کنید.");

        // Vacancy handling is configured per hierarchy stage. Only explicitly assigned
        // active holders are valid; department peers are never an implicit fallback.
        var skippedPositions = new List<OrganizationNode>();
        var occupiedRoute = new List<OrganizationNode>();
        OrganizationNode? substitutePosition = null;
        if (vacancyPolicy == "Substitute")
        {
            if (!substitutePositionId.HasValue)
                throw new InvalidOperationException("سیاست جانشین برای این مرحله انتخاب شده اما جایگاه جانشین تعیین نشده است.");
            substitutePosition = nodes.FirstOrDefault(x => x.Id == substitutePositionId.Value && x.IsActive);
            if (substitutePosition is null)
                throw new InvalidOperationException("جایگاه جانشین در نسخه نهایی و مؤثر ساختار سازمانی فعال وجود ندارد.");
            var substituteHolders = GetAssignedEmployeeIds(substitutePosition);
            if (substituteHolders.Count == 0 || !await db.Employees.AnyAsync(x => substituteHolders.Contains(x.Id) && x.Status == "فعال", cancellationToken))
                throw new InvalidOperationException($"جایگاه جانشین «{substitutePosition.Title}» متصدی فعال ندارد.");
        }
        foreach (var position in route)
        {
            var assignedEmployeeIds = GetAssignedEmployeeIds(position);
            var hasActiveAssignee = assignedEmployeeIds.Count > 0 &&
                await db.Employees.AnyAsync(x => assignedEmployeeIds.Contains(x.Id) && x.Status == "فعال", cancellationToken);
            if (hasActiveAssignee)
            {
                if (occupiedRoute.All(x => x.Id != position.Id)) occupiedRoute.Add(position);
                continue;
            }
            if (vacancyPolicy == "Stop")
                throw new InvalidOperationException($"جایگاه «{position.Title}» در مسیر ارزیابی متصدی فعال ندارد؛ طبق تنظیم مرحله، گردش کار متوقف شد.");
            skippedPositions.Add(position);
            if (vacancyPolicy == "Substitute" && substitutePosition is not null && occupiedRoute.All(x => x.Id != substitutePosition.Id))
                occupiedRoute.Add(substitutePosition);
        }
        return (occupiedRoute, skippedPositions);
    }

    private static WorkflowStep CloneStep(
        WorkflowStep source, int runtimeDefinitionId, string code, string title,
        int sortOrder, int? organizationNodeId, bool isFinalStep, string assignmentType = "Position", int? assignedEmployeeId = null) => new()
    {
        WorkflowDefinitionId = runtimeDefinitionId,
        Code = code.Length > 100 ? code[..100] : code,
        Title = title.Length > 200 ? title[..200] : title,
        SortOrder = sortOrder,
        AssignmentType = assignmentType,
        HierarchyStopRankType = source.HierarchyStopRankType,
        HierarchyVacancyPolicy = source.HierarchyVacancyPolicy,
        HierarchySubstitutePositionId = source.HierarchySubstitutePositionId,
        OrganizationNodeId = organizationNodeId,
        AssignedEmployeeId = assignedEmployeeId,
        AssignmentMode = source.AssignmentMode,
        AssignmentFieldCode = source.AssignmentFieldCode,
        AllowApprove = source.AllowApprove,
        AllowReject = source.AllowReject,
        AllowReturn = source.AllowReturn,
        RequireCommentOnReject = source.RequireCommentOnReject,
        RequireCommentOnReturn = source.RequireCommentOnReturn,
        IsFinalStep = isFinalStep,
        AllowEditPreviousData = source.AllowEditPreviousData,
        RequireNotes = source.RequireNotes
    };

    private static string TrimCode(string code, int maxLength) =>
        code.Length <= maxLength ? code : code[..maxLength];

    public async Task<List<WorkflowInboxRow>> GetInboxAsync(int employeeId, string? status = null)
    {
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == employeeId && x.Status == "فعال");
        if (employee is null) return [];

        var tasks = await db.WorkflowTasks.AsNoTracking()
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.WorkflowDefinition)
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.RequesterEmployee)
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.CurrentStep)
            .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
            .Include(x => x.AssignedPosition)
            // Direct returns are person-owned tasks even when the reused first
            // stage normally has a position configured. Their assigned employee
            // is the immutable original form starter on the workflow instance.
            .Where(x => x.Status == "Pending" &&
                        (x.Action == "ReturnedForEdit" &&
                         x.AssignedEmployeeId == x.WorkflowInstance.RequesterEmployeeId &&
                         x.AssignedEmployeeId == employeeId ||
                         x.AssignedPositionId.HasValue ||
                         x.WorkflowStep.OrganizationNodeId.HasValue ||
                         x.AssignedEmployeeId == employeeId))
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        var authorizedTasks = new List<WorkflowTask>();
        foreach (var task in tasks)
        {
            var isDirectRequesterReturn = task.Action == "ReturnedForEdit" &&
                task.AssignedEmployeeId == task.WorkflowInstance.RequesterEmployeeId;
            if (isDirectRequesterReturn)
            {
                if (WorkflowPositionAssignmentResolver.IsExplicitEmployeeAssignee(
                        employeeId, task.AssignedEmployeeId, isActiveEmployee: true))
                    authorizedTasks.Add(task);
            }
            else if (task.AssignedPositionId.HasValue || task.WorkflowStep.OrganizationNodeId.HasValue)
            {
                if (await IsCurrentPositionAssigneeAsync(employeeId, task))
                    authorizedTasks.Add(task);
            }
            else if (WorkflowPositionAssignmentResolver.IsExplicitEmployeeAssignee(
                         employeeId, task.AssignedEmployeeId, isActiveEmployee: true))
            {
                authorizedTasks.Add(task);
            }
        }

        var rows = authorizedTasks.Select(x => new WorkflowInboxRow
        {
            TaskId = x.Id,
            WorkflowInstanceId = x.WorkflowInstanceId,
            WorkflowStepId = x.WorkflowStepId,
            StepSortOrder = x.WorkflowStep.SortOrder,
            IsUpcomingPreview = false,
            CanAct = true,
            WorkflowTitle = x.WorkflowInstance.WorkflowDefinition.Title,
            EntityType = x.WorkflowInstance.EntityType,
            EntityId = x.WorkflowInstance.EntityId,
            RequesterName = x.WorkflowInstance.RequesterEmployee.FirstName + " " + x.WorkflowInstance.RequesterEmployee.LastName,
            RequesterPersonnelNumber = x.WorkflowInstance.RequesterEmployee.PersonnelNumber,
            StepTitle = x.WorkflowStep.Title,
            PositionTitle = x.AssignedPosition?.Title ?? x.WorkflowStep.OrganizationNode?.Title ?? "",
            CurrentStepTitle = x.WorkflowInstance.CurrentStep?.Title ?? "پایان گردش",
            Status = x.Status,
            CreatedAt = x.CreatedAt,
            Comment = x.Comment,
            Action = x.Action ?? ""
        }).ToList();

        // Upcoming steps are previews only. No WorkflowTask is created and no
        // action endpoint is exposed until the workflow engine actually advances
        // to that step and creates the real pending assignment.
        if (string.IsNullOrWhiteSpace(status) || status == "Upcoming")
        {
            var activeInstances = await db.WorkflowInstances.AsNoTracking()
                .Include(x => x.WorkflowDefinition)
                .Include(x => x.RequesterEmployee)
                .Include(x => x.CurrentStep)
                .Where(x => x.Status == "InProgress" && x.CurrentStepId.HasValue)
                .OrderByDescending(x => x.StartedAt)
                .ToListAsync();

            foreach (var instance in activeInstances)
            {
                var upcomingSteps = await GetReachableFutureStepsAsync(instance);
                foreach (var step in upcomingSteps)
                {
                    var potentialPosition = await ResolvePotentialPositionAsync(instance, step);
                    if (step.AssignmentType is not ("Employee" or "Requester") && potentialPosition is null)
                        continue;

                    var isPotentialAssignee = await IsPotentialFutureAssigneeAsync(
                        employeeId, instance, step, potentialPosition);
                    if (!isPotentialAssignee)
                        continue;

                    rows.Add(new WorkflowInboxRow
                    {
                        TaskId = 0,
                        WorkflowInstanceId = instance.Id,
                        WorkflowStepId = step.Id,
                        StepSortOrder = step.SortOrder,
                        IsUpcomingPreview = true,
                        CanAct = false,
                        WorkflowTitle = instance.WorkflowDefinition.Title,
                        EntityType = instance.EntityType,
                        EntityId = instance.EntityId,
                        RequesterName = instance.RequesterEmployee.FirstName + " " + instance.RequesterEmployee.LastName,
                        RequesterPersonnelNumber = instance.RequesterEmployee.PersonnelNumber,
                        StepTitle = step.Title,
                        PositionTitle = potentialPosition?.Title ?? "",
                        CurrentStepTitle = instance.CurrentStep?.Title ?? "پایان گردش",
                        Status = "Upcoming",
                        CreatedAt = instance.StartedAt,
                        Comment = "این مرحله هنوز به نوبت شما نرسیده است. اطلاعات درخواست فقط برای مشاهده است و امکان ثبت اقدام تا فعال‌شدن مرحله وجود ندارد.",
                        Action = "UpcomingPreview"
                    });
                }
            }
        }

        var relevantInstanceIds = rows.Select(x => x.WorkflowInstanceId).Distinct().ToArray();
        var currentAssignees = await GetCurrentStepAssigneeNamesAsync(relevantInstanceIds);
        foreach (var row in rows)
            row.CurrentAssigneeName = currentAssignees.GetValueOrDefault(row.WorkflowInstanceId, "تعیین نشده");

        if (!string.IsNullOrWhiteSpace(status))
            rows = rows.Where(x => x.Status == status).ToList();

        await ApplyContractRenewalWorkflowTitlesAsync(rows);

        return rows
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.IsUpcomingPreview)
            .ThenBy(x => x.StepSortOrder)
            .ToList();
    }

    /// <summary>
    /// Counts distinct workflows currently represented in the employee's inbox.
    /// A workflow is excluded when the employee has already performed a workflow
    /// action on it; the separate action-history list is never counted as inbox work.
    /// Multiple upcoming/current rows for the same workflow count only once.
    /// </summary>
    public async Task<int> GetInboxWorkflowCountAsync(int employeeId)
    {
        var inboxRows = await GetInboxAsync(employeeId);
        var workflowIds = inboxRows
            .Select(x => x.WorkflowInstanceId)
            .Where(id => id != 0)
            .Distinct()
            .ToArray();

        var standardInboxCount = 0;
        if (workflowIds.Length > 0)
        {
            var actedWorkflowIds = await db.WorkflowHistory.AsNoTracking()
                .Where(x => x.ActorEmployeeId == employeeId &&
                            x.WorkflowInstanceId != 0 &&
                            workflowIds.Contains(x.WorkflowInstanceId) &&
                            x.WorkflowStepId.HasValue &&
                            x.Action != "Created" &&
                            x.Action != "Submitted" &&
                            x.Action != "Submit" &&
                            x.Action != "SaveDraft")
                .Select(x => x.WorkflowInstanceId)
                .Distinct()
                .ToListAsync();

            var acted = actedWorkflowIds.ToHashSet();
            standardInboxCount = workflowIds.Count(id => !acted.Contains(id));
        }

        // Quality-audit tasks are shown in the shared inbox but do not have a
        // WorkflowInstanceId. Count them independently, even when there are no
        // standard workflow rows for this employee.
        var qualityAuditTaskCount = await db.QualityAuditTasks.CountAsync(x =>
            x.AssignedEmployeeId == employeeId && x.Status == "Pending");

        return standardInboxCount + qualityAuditTaskCount;
    }

    private async Task<Dictionary<int, string>> GetCurrentStepAssigneeNamesAsync(int[] instanceIds)
    {
        var result = new Dictionary<int, string>();
        if (instanceIds.Length == 0) return result;

        var pending = await db.WorkflowTasks.AsNoTracking()
            .Include(x => x.AssignedPosition)
            .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
            .Where(x => instanceIds.Contains(x.WorkflowInstanceId) &&
                        x.Status == "Pending" &&
                        x.WorkflowStepId == x.WorkflowInstance.CurrentStepId)
            .ToListAsync();
        if (pending.Count == 0) return result;

        var revisions = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.EffectiveDate <= DateTime.Today)
            .Select(x => new { x.Id, x.EffectiveDate, x.IsFinalized })
            .ToListAsync();
        var revisionId = WorkflowPositionAssignmentResolver.SelectCurrentRevisionId(
            revisions.Select(x => (x.Id, x.EffectiveDate, x.IsFinalized)), DateTime.Today);
        var currentPositions = revisionId.HasValue
            ? await db.OrganizationNodes.AsNoTracking()
                .Where(x => x.OrganizationStructureRevisionId == revisionId.Value && x.IsActive)
                .OrderByDescending(x => x.Id).ToListAsync()
            : new List<OrganizationNode>();

        var employeeIdsByInstance = new Dictionary<int, HashSet<int>>();
        foreach (var task in pending)
        {
            if (!employeeIdsByInstance.TryGetValue(task.WorkflowInstanceId, out var ids))
                employeeIdsByInstance[task.WorkflowInstanceId] = ids = [];

            var sourcePosition = task.AssignedPosition ?? task.WorkflowStep.OrganizationNode;
            var isDirectEmployeeAssignment = task.WorkflowStep.AssignmentType is "Employee" or "Requester" ||
                sourcePosition is null;
            if (isDirectEmployeeAssignment)
            {
                if (task.AssignedEmployeeId.HasValue)
                    ids.Add(task.AssignedEmployeeId.Value);
                continue;
            }

            if (sourcePosition is not null && !string.IsNullOrWhiteSpace(sourcePosition.Code))
            {
                var currentPosition = WorkflowPositionAssignmentResolver.FindByStableCode(
                    currentPositions, sourcePosition.Code, x => x.Code);
                if (currentPosition is not null)
                {
                    var currentHolderIds = WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(
                        currentPosition.AssignedEmployeeIdsCsv, currentPosition.PositionHolderEmployeeId);
                    if (task.AssignedEmployeeId.HasValue && currentHolderIds.Contains(task.AssignedEmployeeId.Value))
                        ids.Add(task.AssignedEmployeeId.Value);
                    else
                        foreach (var holderId in currentHolderIds)
                            ids.Add(holderId);
                }
            }
        }

        var allIds = employeeIdsByInstance.Values.SelectMany(x => x).Distinct().ToArray();
        if (allIds.Length == 0) return result;
        var names = await db.Employees.AsNoTracking()
            .Where(x => allIds.Contains(x.Id) && x.Status == "فعال")
            .Select(x => new { x.Id, Name = x.FirstName + " " + x.LastName })
            .ToDictionaryAsync(x => x.Id, x => x.Name);

        foreach (var pair in employeeIdsByInstance)
        {
            var holders = pair.Value.Where(names.ContainsKey).Select(id => names[id]).Distinct().OrderBy(x => x).ToList();
            if (holders.Count > 0) result[pair.Key] = string.Join("، ", holders);
        }
        return result;
    }

    /// <summary>
    /// Returns every forward step that may be reached from the current step.
    /// Conditional branches are treated as possible until their field values
    /// are known; backward return routes are intentionally excluded.
    /// </summary>
    private async Task<List<WorkflowStep>> GetReachableFutureStepsAsync(WorkflowInstance instance)
    {
        if (!instance.CurrentStepId.HasValue)
            return [];

        var steps = await db.WorkflowSteps.AsNoTracking()
            .Include(x => x.OrganizationNode)
            .Where(x => x.WorkflowDefinitionId == instance.WorkflowDefinitionId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToListAsync();
        var byId = steps.ToDictionary(x => x.Id);
        if (!byId.TryGetValue(instance.CurrentStepId.Value, out var current))
            return [];

        var stepIds = steps.Select(x => x.Id).ToArray();
        var transitions = await db.WorkflowTransitions.AsNoTracking()
            .Where(x => stepIds.Contains(x.WorkflowStepId))
            .OrderBy(x => x.Id)
            .ToListAsync();

        var visited = new HashSet<int> { current.Id };
        var queue = new Queue<WorkflowStep>();
        queue.Enqueue(current);
        while (queue.Count > 0)
        {
            var source = queue.Dequeue();
            if (source.IsFinalStep)
                continue;

            var outgoing = transitions
                .Where(x => x.WorkflowStepId == source.Id &&
                            (x.Action == "Approve" || x.Action == "Reject"))
                .ToList();

            var targetIds = outgoing
                .Where(x => x.ToStepId.HasValue && byId.ContainsKey(x.ToStepId.Value))
                .Select(x => x.ToStepId!.Value)
                .Where(x => x != source.Id)
                .ToHashSet();

            // ResolveTransitionAsync falls back to the next SortOrder step when
            // no conditionless Approve transition matches, including definitions
            // that contain only conditional Approve branches.
            var hasDefaultApprove = outgoing.Any(x =>
                x.Action == "Approve" && string.IsNullOrWhiteSpace(x.ConditionFieldCode));
            if (!hasDefaultApprove)
            {
                var implicitNext = steps.FirstOrDefault(x => x.SortOrder > source.SortOrder);
                if (implicitNext is not null)
                    targetIds.Add(implicitNext.Id);
            }

            foreach (var targetId in targetIds)
            {
                if (!visited.Add(targetId))
                    continue;
                if (byId.TryGetValue(targetId, out var target))
                    queue.Enqueue(target);
            }
        }

        return visited
            .Where(x => x != current.Id && byId.ContainsKey(x))
            .Select(x => byId[x])
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .ToList();
    }

    private async Task<OrganizationNode?> ResolvePotentialPositionAsync(
        WorkflowInstance instance, WorkflowStep step)
    {
        int? positionId = step.OrganizationNodeId;
        if (step.AssignmentType == "FieldPosition")
        {
            if (string.IsNullOrWhiteSpace(step.AssignmentFieldCode))
                return null;

            var selectedValue = await db.WorkflowFieldValues.AsNoTracking()
                .Where(x => x.WorkflowInstanceId == instance.Id &&
                            x.FieldCode == step.AssignmentFieldCode &&
                            x.WorkflowStepField.FieldType == "PositionPicker")
                .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
                .Select(x => x.Value)
                .FirstOrDefaultAsync();
            if (!int.TryParse(selectedValue, out var selectedPositionId))
                return null;
            positionId = selectedPositionId;
        }

        if (!positionId.HasValue)
            return null;

        return await db.OrganizationNodes.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == positionId.Value && x.IsActive);
    }

    private async Task<bool> IsPotentialFutureAssigneeAsync(
        int employeeId, WorkflowInstance instance, WorkflowStep step, OrganizationNode? potentialPosition)
    {
        if (!await db.Employees.AnyAsync(x =>
                x.Id == employeeId && x.Status == "فعال" && x.IsSystemUser))
            return false;

        if (step.AssignmentType == "Requester")
            return instance.RequesterEmployeeId == employeeId;

        if (step.AssignmentType == "Employee")
            return step.AssignedEmployeeId == employeeId &&
                   await db.Employees.AnyAsync(x => x.Id == employeeId && x.Status == "فعال");

        if (potentialPosition is null)
            return false;

        // Reuse the same current-position resolver as real pending tasks so
        // previews follow the effective organization revision and never leak
        // a position to subordinate unit members.
        var previewTask = new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = step.Id,
            WorkflowStep = step,
            WorkflowInstance = instance,
            AssignedPosition = potentialPosition,
            Status = "Pending"
        };
        return await IsCurrentPositionAssigneeAsync(employeeId, previewTask);
    }

    public async Task<List<WorkflowInboxRow>> GetMyActionHistoryAsync(int employeeId)
    {
        return await db.WorkflowHistory
            .AsNoTracking()
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.WorkflowDefinition)
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.RequesterEmployee)
            .Include(x => x.WorkflowStep).ThenInclude(x => x!.OrganizationNode)
            .Where(x => x.ActorEmployeeId == employeeId &&
                        x.Action != "SaveDraft" &&
                        x.WorkflowStepId != null)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new WorkflowInboxRow
            {
                TaskId = db.WorkflowTasks
                    .Where(t => t.WorkflowInstanceId == x.WorkflowInstanceId && t.WorkflowStepId == x.WorkflowStepId && t.Status != "Pending" && t.Action == x.Action)
                    .OrderByDescending(t => t.Id).Select(t => t.Id).FirstOrDefault(),
                WorkflowInstanceId = x.WorkflowInstanceId,
                WorkflowTitle = x.WorkflowInstance.WorkflowDefinition.Title,
                EntityType = x.WorkflowInstance.EntityType,
                EntityId = x.WorkflowInstance.EntityId,
                RequesterName = x.WorkflowInstance.RequesterEmployee.FirstName + " " + x.WorkflowInstance.RequesterEmployee.LastName,
                RequesterPersonnelNumber = x.WorkflowInstance.RequesterEmployee.PersonnelNumber,
                StepTitle = x.WorkflowStep!.Title,
                PositionTitle = x.ActorPosition == null ? "" : x.ActorPosition.Title,
                CurrentStepTitle = x.WorkflowInstance.CurrentStep == null ? "پایان گردش" : x.WorkflowInstance.CurrentStep.Title,
                LatestWorkflowStatus = x.WorkflowInstance.Status,
                Status = x.ToStatus,
                CreatedAt = x.CreatedAt,
                Comment = x.Comment,
                Action = x.Action
            })
            .ToListAsync();
    }

    public async Task<List<WorkflowInboxRow>> GetAllRequestsAsync()
    {
        var rows = await BuildRequestsQuery(null).ToListAsync();
        await ApplyContractRenewalWorkflowTitlesAsync(rows);
        return rows;
    }

    public async Task<List<WorkflowInboxRow>> GetActiveRequestsForSkipAsync()
    {
        var rows = await BuildRequestsQuery(null)
            .Where(x => x.Status == "InProgress")
            .ToListAsync();
        await ApplyContractRenewalWorkflowTitlesAsync(rows);
        return rows;
    }

    private IQueryable<WorkflowInboxRow> BuildRequestsQuery(int? requesterEmployeeId)
    {
        var query = db.WorkflowInstances
            .AsNoTracking()
            .Include(x => x.WorkflowDefinition)
            .Include(x => x.RequesterEmployee)
            .Include(x => x.CurrentStep).ThenInclude(x => x!.OrganizationNode)
            .AsQueryable();
        if (requesterEmployeeId.HasValue)
            query = query.Where(x => x.RequesterEmployeeId == requesterEmployeeId.Value);

        return query.OrderByDescending(x => x.StartedAt)
            .Select(x => new WorkflowInboxRow
            {
                WorkflowInstanceId = x.Id,
                WorkflowTitle = x.WorkflowDefinition.Title,
                EntityType = x.EntityType,
                EntityId = x.EntityId,
                RequesterName = x.RequesterEmployee.FirstName + " " + x.RequesterEmployee.LastName,
                RequesterPersonnelNumber = x.RequesterEmployee.PersonnelNumber,
                StepTitle = x.CurrentStep == null ? "پایان گردش" : x.CurrentStep.Title,
                PositionTitle = x.CurrentStep == null || x.CurrentStep.OrganizationNode == null ? "" : x.CurrentStep.OrganizationNode.Title,
                // A cancelled workflow can mean either a user-requested stop or a
                // soft deletion. Keep those outcomes distinct for dashboard and
                // management tables instead of letting the UI classify them as active.
                Status = x.Status == "Cancelled" &&
                    db.WorkflowHistory.Any(h => h.WorkflowInstanceId == x.Id && h.Action == "Stop")
                        ? "Stopped"
                        : x.Status == "Cancelled" &&
                          db.WorkflowHistory.Any(h => h.WorkflowInstanceId == x.Id && h.Action == "Delete")
                            ? "Deleted"
                            : x.Status,
                CreatedAt = x.StartedAt,
                CanDelete = db.WorkflowTasks.Any(t => t.WorkflowInstanceId == x.Id) &&
                    !db.WorkflowTasks.Any(t => t.WorkflowInstanceId == x.Id &&
                        (t.Status != "Pending" || t.ClaimedAt != null)) &&
                    !db.WorkflowHistory.Any(h => h.WorkflowInstanceId == x.Id &&
                        h.ActorEmployeeId != null && h.ActorEmployeeId != x.RequesterEmployeeId &&
                        h.Action != "Created" && h.Action != "Submitted" && h.Action != "Submit")
            });
    }

    private async Task ApplyContractRenewalWorkflowTitlesAsync(List<WorkflowInboxRow> rows)
    {
        var requestIds = rows
            .Where(row => row.EntityType == "ContractRenewalRequest")
            .Select(row => int.TryParse(row.EntityId, out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToArray();
        if (requestIds.Length == 0)
            return;

        var requests = await db.ContractRenewalRequests.AsNoTracking()
            .Where(request => requestIds.Contains(request.Id))
            .Select(request => new
            {
                request.Id,
                request.EmployeeNameSnapshot,
                request.PersonnelNumberSnapshot,
                request.RequestCode
            })
            .ToListAsync();
        var byId = requests.ToDictionary(request => request.Id);

        foreach (var row in rows)
        {
            if (row.EntityType != "ContractRenewalRequest" ||
                !int.TryParse(row.EntityId, out var requestId) ||
                !byId.TryGetValue(requestId, out var request))
                continue;

            row.WorkflowTitle =
                $"ارزشیابی عملکرد و تمدید قرارداد - {request.EmployeeNameSnapshot} ({request.PersonnelNumberSnapshot}) - {request.RequestCode}";
        }
    }

    public async Task DeleteRequestAsync(int instanceId, int actorEmployeeId, bool isAdmin)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var instance = await db.WorkflowInstances
            .FirstOrDefaultAsync(x => x.Id == instanceId);
        if (instance is null)
            throw new InvalidOperationException("درخواست موردنظر یافت نشد.");

        if (!isAdmin)
        {
            if (instance.RequesterEmployeeId != actorEmployeeId)
                throw new InvalidOperationException("فقط ایجادکننده درخواست می‌تواند آن را حذف کند.");
            var tasks = await db.WorkflowTasks
                .Where(x => x.WorkflowInstanceId == instanceId)
                .Select(x => new { x.Status, x.ClaimedAt })
                .ToListAsync();
            var hasBeenSeenOrActed = tasks.Any(x =>
                x.Status != "Pending" || x.ClaimedAt.HasValue);
            var hasOtherActorHistory = await db.WorkflowHistory.AnyAsync(x =>
                x.WorkflowInstanceId == instanceId &&
                x.ActorEmployeeId.HasValue &&
                x.ActorEmployeeId.Value != actorEmployeeId &&
                x.Action != "Created" && x.Action != "Submitted" && x.Action != "Submit");
            if (tasks.Count == 0 || hasBeenSeenOrActed || hasOtherActorHistory)
                throw new InvalidOperationException("پس از مشاهده یا اقدام جایگاه بعدی، حذف درخواست مجاز نیست.");
        }

        var requestIds = await db.ContractRenewalRequests
            .Where(x => x.WorkflowInstanceId == instanceId)
            .Select(x => x.Id).ToListAsync();
        if (requestIds.Count > 0)
        {
            await db.ContractRenewalRequestRevisions
                .Where(x => requestIds.Contains(x.ContractRenewalRequestId))
                .ExecuteDeleteAsync();
            await db.ContractRenewalRequests
                .Where(x => requestIds.Contains(x.Id))
                .ExecuteDeleteAsync();
        }

        await db.EmployeePerformanceEvaluationScores
            .Where(x => x.WorkflowInstanceId == instanceId)
            .ExecuteDeleteAsync();
        await db.WorkflowHistory
            .Where(x => x.WorkflowInstanceId == instanceId)
            .ExecuteDeleteAsync();
        await db.WorkflowTasks
            .Where(x => x.WorkflowInstanceId == instanceId)
            .ExecuteDeleteAsync();
        await db.WorkflowFieldValues
            .Where(x => x.WorkflowInstanceId == instanceId)
            .ExecuteDeleteAsync();
        await db.WorkflowInstances
            .Where(x => x.Id == instanceId)
            .ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }

    public async Task<List<WorkflowInboxRow>> GetMyRequestsAsync(int employeeId)
    {
        var rows = await BuildRequestsQuery(employeeId).ToListAsync();
        await ApplyContractRenewalWorkflowTitlesAsync(rows);
        return rows;
    }

    public async Task<WorkflowInstance?> GetInstanceAsync(int id, int employeeId, bool allowUpcomingPreview = false)
    {
        var instance = await db.WorkflowInstances
            .AsNoTracking()
            .Include(x => x.WorkflowDefinition)
            .Include(x => x.RequesterEmployee)
            .Include(x => x.CurrentStep).ThenInclude(x => x.OrganizationNode)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (instance is null) return null;
        var isRequester = instance.RequesterEmployeeId == employeeId;

        var hasActed = !isRequester && await db.WorkflowHistory.AsNoTracking().AnyAsync(x =>
            x.WorkflowInstanceId == id && x.ActorEmployeeId == employeeId &&
            x.Action != "Created" && x.Action != "Submitted" && x.Action != "Submit");

        var hasCurrentPendingAssignment = false;
        if (!isRequester && !hasActed)
        {
            var pendingTasks = await db.WorkflowTasks.AsNoTracking()
                .Include(x => x.AssignedPosition)
                .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
                .Where(x => x.WorkflowInstanceId == id && x.Status == "Pending")
                .ToListAsync();
            foreach (var task in pendingTasks)
            {
                if (task.AssignedPositionId.HasValue || task.WorkflowStep.OrganizationNodeId.HasValue)
                {
                    if (await IsCurrentPositionAssigneeAsync(employeeId, task))
                    {
                        hasCurrentPendingAssignment = true;
                        break;
                    }
                }
                else if (await db.Employees.AnyAsync(x => x.Id == employeeId && x.Status == "فعال") &&
                         WorkflowPositionAssignmentResolver.IsExplicitEmployeeAssignee(
                             employeeId, task.AssignedEmployeeId, isActiveEmployee: true))
                {
                    hasCurrentPendingAssignment = true;
                    break;
                }
            }

            // A future assignee may inspect the request in read-only mode before
            // their stage becomes current. They do not receive a task ID and the
            // action endpoints still require a real, currently-pending task.
            if (!hasCurrentPendingAssignment && allowUpcomingPreview && instance.Status == "InProgress")
            {
                var upcomingSteps = await GetReachableFutureStepsAsync(instance);
                foreach (var step in upcomingSteps)
                {
                    var potentialPosition = await ResolvePotentialPositionAsync(instance, step);
                    if (step.AssignmentType is not ("Employee" or "Requester") && potentialPosition is null)
                        continue;

                    if (await IsPotentialFutureAssigneeAsync(
                            employeeId, instance, step, potentialPosition))
                    {
                        hasCurrentPendingAssignment = true;
                        break;
                    }
                }
            }
        }

        return WorkflowPositionAssignmentResolver.CanViewInstance(
            isRequester, hasActed, hasCurrentPendingAssignment) ? instance : null;
    }

    public async Task<int?> GetUpcomingViewBoundarySortOrderAsync(int id, int employeeId)
    {
        var instance = await db.WorkflowInstances.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (instance is null)
            return null;

        // Keep the participant's visibility boundary even after the workflow is
        // finalized. A completed instance has no current step, but its history
        // still identifies the earliest stage the participant personally handled.
        var actedStepSortOrder = await db.WorkflowHistory.AsNoTracking()
            .Where(x => x.WorkflowInstanceId == id && x.ActorEmployeeId == employeeId &&
                        x.WorkflowStepId != null &&
                        x.Action != "Created" && x.Action != "Submitted" && x.Action != "Submit")
            .Select(x => (int?)x.WorkflowStep!.SortOrder)
            .MinAsync();
        if (actedStepSortOrder.HasValue)
            return actedStepSortOrder;

        if (instance.Status != "InProgress" || !instance.CurrentStepId.HasValue)
            return null;

        var pendingTasks = await db.WorkflowTasks.AsNoTracking()
            .Include(x => x.AssignedPosition)
            .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
            .Where(x => x.WorkflowInstanceId == id && x.Status == "Pending")
            .ToListAsync();

        foreach (var task in pendingTasks)
        {
            if (task.AssignedPositionId.HasValue || task.WorkflowStep.OrganizationNodeId.HasValue)
            {
                if (await IsCurrentPositionAssigneeAsync(employeeId, task))
                    return task.WorkflowStep.SortOrder;
            }
            else if (await db.Employees.AnyAsync(x => x.Id == employeeId && x.Status == "فعال") &&
                     WorkflowPositionAssignmentResolver.IsExplicitEmployeeAssignee(
                         employeeId, task.AssignedEmployeeId, isActiveEmployee: true))
            {
                return task.WorkflowStep.SortOrder;
            }
        }

        var upcomingSteps = await GetReachableFutureStepsAsync(instance);
        foreach (var step in upcomingSteps.OrderBy(x => x.SortOrder).ThenBy(x => x.Id))
        {
            var potentialPosition = await ResolvePotentialPositionAsync(instance, step);
            if (step.AssignmentType is not ("Employee" or "Requester") && potentialPosition is null)
                continue;
            if (await IsPotentialFutureAssigneeAsync(employeeId, instance, step, potentialPosition))
                return step.SortOrder;
        }

        return null;
    }

    private async Task<bool> IsCurrentPositionAssigneeAsync(int employeeId, WorkflowTask task)
    {
        if (!await db.Employees.AnyAsync(x => x.Id == employeeId && x.Status == "فعال"))
            return false;

        var sourcePosition = task.AssignedPosition ?? task.WorkflowStep.OrganizationNode;
        if (sourcePosition is null || string.IsNullOrWhiteSpace(sourcePosition.Code))
            return false;

        var revisions = await db.OrganizationStructureRevisions.AsNoTracking()
            .Where(x => x.IsFinalized && x.EffectiveDate <= DateTime.Today)
            .Select(x => new { x.Id, x.EffectiveDate, x.IsFinalized })
            .ToListAsync();
        var revisionId = WorkflowPositionAssignmentResolver.SelectCurrentRevisionId(
            revisions.Select(x => (x.Id, x.EffectiveDate, x.IsFinalized)), DateTime.Today);
        if (!revisionId.HasValue) return false;

        var currentPositions = await db.OrganizationNodes.AsNoTracking()
            .Where(x => x.OrganizationStructureRevisionId == revisionId.Value && x.IsActive)
            .OrderByDescending(x => x.Id)
            .ToListAsync();
        var currentPosition = WorkflowPositionAssignmentResolver.FindByStableCode(
            currentPositions, sourcePosition.Code, x => x.Code);
        if (currentPosition is null) return false;

        var assignedIds = GetAssignedEmployeeIds(currentPosition);
        if (task.WorkflowStep.AssignmentMode == "All")
        {
            // Tasks created before a position received its occupants have no
            // per-employee task rows. Resolve those rows dynamically for all current
            // occupants, while preserving person-specific rows when an employee is set.
            if (assignedIds.Count > 0)
            {
                // Keep per-person task rows exclusive while their designated holder
                // remains assigned; if that holder changed after task creation, route
                // the still-pending task to the current occupant instead.
                if (task.AssignedEmployeeId.HasValue &&
                    assignedIds.Contains(task.AssignedEmployeeId.Value))
                    return task.AssignedEmployeeId.Value == employeeId;

                return assignedIds.Contains(employeeId);
            }

            // No explicit holder means the task remains unassigned; organizational
            // membership in a parent unit must never make a subordinate its assignee.
            return false;
        }

        if (assignedIds.Count > 0)
            return WorkflowPositionAssignmentResolver.IsPositionAssignee(
                employeeId, isActiveEmployee: true,
                currentPosition.AssignedEmployeeIdsCsv, currentPosition.PositionHolderEmployeeId);

        // A position without an explicit active holder is an unassigned task,
        // not a task for every employee belonging to that organizational unit.
        return false;
    }

    public async Task<WorkflowInstance?> GetInstanceForAdminAsync(int id) =>
        await db.WorkflowInstances
            .Include(x => x.WorkflowDefinition)
            .Include(x => x.RequesterEmployee)
            .Include(x => x.CurrentStep).ThenInclude(x => x!.OrganizationNode)
            .FirstOrDefaultAsync(x => x.Id == id);

    public async Task<List<WorkflowHistory>> GetHistoryAsync(int instanceId) =>
        await db.WorkflowHistory
            .AsNoTracking()
            .Include(x => x.WorkflowStep)
            .Include(x => x.ActorEmployee)
            .Include(x => x.ActorPosition)
            .Where(x => x.WorkflowInstanceId == instanceId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();

    public async Task<WorkflowTask?> GetTaskAsync(int id, int employeeId)
    {
        var task = await db.WorkflowTasks
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.WorkflowDefinition)
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.RequesterEmployee)
            .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
            .Include(x => x.AssignedPosition)
            .FirstOrDefaultAsync(x => x.Id == id && x.Status == "Pending" &&
                (x.Action == "ReturnedForEdit" &&
                 x.AssignedEmployeeId == x.WorkflowInstance.RequesterEmployeeId &&
                 x.AssignedEmployeeId == employeeId ||
                 x.AssignedPositionId.HasValue ||
                 x.WorkflowStep.OrganizationNodeId.HasValue ||
                 x.AssignedEmployeeId == employeeId));
        var isDirectRequesterReturn = task is not null &&
            task.Action == "ReturnedForEdit" &&
            task.AssignedEmployeeId == task.WorkflowInstance.RequesterEmployeeId;
        if (task is not null && !isDirectRequesterReturn &&
            (task.AssignedPositionId.HasValue || task.WorkflowStep.OrganizationNodeId.HasValue) &&
            !await IsCurrentPositionAssigneeAsync(employeeId, task))
            return null;
        if (task is not null && (isDirectRequesterReturn ||
            (!task.AssignedPositionId.HasValue && !task.WorkflowStep.OrganizationNodeId.HasValue)) &&
            !await db.Employees.AnyAsync(e => e.Id == employeeId && e.Status == "فعال"))
            return null;
        if (task is not null && (isDirectRequesterReturn ||
            (!task.AssignedPositionId.HasValue && !task.WorkflowStep.OrganizationNodeId.HasValue)) &&
            !WorkflowPositionAssignmentResolver.IsExplicitEmployeeAssignee(
                employeeId, task.AssignedEmployeeId, isActiveEmployee: true))
            return null;
        if (task is not null && !task.ClaimedAt.HasValue)
        {
            task.ClaimedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        return task;
    }

    public async Task<WorkflowTask?> GetTaskForHistoryAsync(int id, int employeeId) =>
        await db.WorkflowTasks
            .AsNoTracking()
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.WorkflowDefinition)
            .Include(x => x.WorkflowInstance).ThenInclude(x => x.RequesterEmployee)
            .Include(x => x.WorkflowStep).ThenInclude(x => x.OrganizationNode)
            .Include(x => x.AssignedPosition)
            .FirstOrDefaultAsync(x => x.Id == id && x.Status != "Pending" &&
                db.WorkflowHistory.Any(h => h.WorkflowInstanceId == x.WorkflowInstanceId &&
                    h.WorkflowStepId == x.WorkflowStepId && h.ActorEmployeeId == employeeId));

    public async Task CompleteTaskAsync(int taskId, int actorEmployeeId, string action, string? comment, IDictionary<string, string?>? values = null, IDictionary<string, string?>? previousValues = null)
    {
        action = NormalizeAction(action);
        var task = await GetTaskAsync(taskId, actorEmployeeId)
            ?? throw new InvalidOperationException("این کارتابل به شما اختصاص ندارد یا قبلاً تعیین تکلیف شده است.");

        var isRequesterCorrectionTask = task.AssignedEmployeeId == task.WorkflowInstance.RequesterEmployeeId &&
            (task.WorkflowStep.AssignmentType == "Requester" || task.Action == "ReturnedForEdit");
        if (isRequesterCorrectionTask && action is not ("Approve" or "SaveDraft"))
            throw new InvalidOperationException("درخواست برگشتی به شروع‌کننده فقط امکان ذخیره پیش‌نویس یا ثبت مجدد دارد.");
        if ((action == "Approve" && !task.WorkflowStep.AllowApprove && !isRequesterCorrectionTask) ||
            (action == "Reject" && !task.WorkflowStep.AllowReject) ||
            (action == "Return" && !task.WorkflowStep.AllowReturn))
            throw new InvalidOperationException("این عملیات برای مرحله جاری مجاز نیست.");

        if (action != "SaveDraft" && task.WorkflowStep.RequireNotes && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException("ثبت ملاحظات برای این مرحله الزامی است.");
        if (action == "Reject" && task.WorkflowStep.RequireCommentOnReject && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException("ثبت توضیح برای رد درخواست الزامی است.");
        if (action == "Return" && task.WorkflowStep.RequireCommentOnReturn && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException("ثبت توضیح برای برگشت الزامی است.");

        var instance = await db.WorkflowInstances
            .Include(x => x.Tasks)
            .Include(x => x.WorkflowDefinition).ThenInclude(x => x.Steps)
            .FirstAsync(x => x.Id == task.WorkflowInstanceId);

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Atomically reserve the still-pending task inside the transaction. This prevents
        // two current assignees from completing the same Any-mode task (or saving a draft
        // after another actor has already completed it). A failed request rolls the
        // reservation back with the rest of the workflow transition.
        var reserved = db.Database.IsRelational()
            ? await db.WorkflowTasks
                .Where(x => x.Id == task.Id && x.Status == "Pending")
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    x => x.Status, action == "SaveDraft" ? "Pending" : "Processing"))
            : await db.WorkflowTasks.AnyAsync(x => x.Id == task.Id && x.Status == "Pending")
                ? 1
                : 0;
        if (reserved != 1)
            throw new InvalidOperationException("این وظیفه هم‌زمان توسط کاربر دیگری تعیین تکلیف شده است؛ کارتابل را تازه‌سازی کنید.");
        task.Status = action == "SaveDraft" ? "Pending" : "Processing";

        if (action == "SaveDraft")
        {
            await SaveTaskFieldValuesAsync(task, actorEmployeeId, values, false, CancellationToken.None);
            await SavePreviousTaskFieldValuesAsync(task, actorEmployeeId, previousValues, CancellationToken.None);
            db.WorkflowHistory.Add(new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = task.WorkflowStepId,
                FromStatus = instance.Status,
                ToStatus = instance.Status,
                Action = "SaveDraft",
                ActorEmployeeId = actorEmployeeId,
                ActorPositionId = ResolveEmployeePosition(actorEmployeeId, task.AssignedPositionId),
                Comment = comment?.Trim()
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            await audit.WriteAsync("ذخیره پیش‌نویس فرم گردش کار", nameof(WorkflowTask), task.Id.ToString(), "SaveDraft");
            return;
        }
        await SaveTaskFieldValuesAsync(task, actorEmployeeId, values, action == "Approve", CancellationToken.None);
        await SavePreviousTaskFieldValuesAsync(task, actorEmployeeId, previousValues, CancellationToken.None);
        // Persist submitted stage values inside the transaction before evaluating
        // conditional transitions or resolving a field-selected position assignment.
        await db.SaveChangesAsync();
        var previousStatus = instance.Status;
        task.Status = "Completed";
        task.Action = action;
        task.Comment = comment?.Trim();
        task.CompletedAt = DateTime.UtcNow;

        var actorPositionId = ResolveEmployeePosition(actorEmployeeId, task.AssignedPositionId);
        db.WorkflowHistory.Add(new WorkflowHistory
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = task.WorkflowStepId,
            FromStatus = previousStatus,
            ToStatus = action,
            Action = action,
            ActorEmployeeId = actorEmployeeId,
            ActorPositionId = actorPositionId,
            Comment = comment?.Trim()
        });

        var pendingSiblings = instance.Tasks
            .Where(x => x.WorkflowStepId == task.WorkflowStepId && x.Id != task.Id && x.Status == "Pending")
            .ToList();

        // In All mode, each approver must complete their own task. A rejection/return
        // resolves the stage immediately; otherwise only the last approval advances it.
        if (task.WorkflowStep.AssignmentMode == "All" && action == "Approve" && pendingSiblings.Count > 0)
        {
            instance.Status = "InProgress";
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            await audit.WriteAsync("اقدام مرحله گردش کار", nameof(WorkflowTask), task.Id.ToString(), action);
            return;
        }

        foreach (var sibling in pendingSiblings)
        {
            sibling.Status = "Superseded";
            sibling.CompletedAt = DateTime.UtcNow;
            sibling.Action = action;
        }

        if (action == "Approve")
        {
            var resolution = await ResolveTransitionAsync(task.WorkflowStepId, "Approve", instance.Id, instance.WorkflowDefinition.Steps);
            var next = resolution.NextStep;
            if (next is null || task.WorkflowStep.IsFinalStep)
            {
                instance.Status = "Approved";
                instance.CurrentStepId = null;
                instance.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                instance.CurrentStepId = next.Id;
                instance.Status = "InProgress";
                await CreateTasksAsync(instance, next, CancellationToken.None);
            }
        }
        else if (action == "Reject")
        {
            var resolution = await ResolveTransitionAsync(task.WorkflowStepId, "Reject", instance.Id, instance.WorkflowDefinition.Steps);
            var next = resolution.NextStep;
            if (next is null)
            {
                instance.Status = "Rejected";
                instance.CurrentStepId = null;
                instance.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                instance.CurrentStepId = next.Id;
                instance.Status = "InProgress";
                await CreateTasksAsync(instance, next, CancellationToken.None);
            }
        }
        else
        {
            var resolution = await ResolveTransitionAsync(task.WorkflowStepId, "Return", instance.Id, instance.WorkflowDefinition.Steps);
            if (resolution.ReturnToRequester)
            {
                var starterStep = instance.WorkflowDefinition.Steps
                    .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).FirstOrDefault()
                    ?? throw new InvalidOperationException("برای بازگشت به شروع‌کننده، مرحله آغازین گردش کار پیدا نشد.");
                instance.CurrentStepId = starterStep.Id;
                instance.Status = "InProgress";
                instance.CompletedAt = null;
                await CreateTasksAsync(instance, starterStep, CancellationToken.None,
                    "ReturnedForEdit", instance.RequesterEmployeeId);
            }
            else if (resolution.NextStep is null)
            {
                instance.Status = "Returned";
                instance.CurrentStepId = null;
                instance.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                instance.CurrentStepId = resolution.NextStep.Id;
                instance.Status = "InProgress";
                instance.CompletedAt = null;
                await CreateTasksAsync(instance, resolution.NextStep, CancellationToken.None, "ReturnedForEdit");
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await audit.WriteAsync("اقدام در گردش کار", nameof(WorkflowTask), task.Id.ToString(), action);
    }

    public async Task SkipCurrentStepAsync(
        int workflowInstanceId, int? actorEmployeeId, string? reason, string? actorName = null,
        CancellationToken cancellationToken = default)
    {
        var note = reason?.Trim();
        if (string.IsNullOrWhiteSpace(note))
            throw new InvalidOperationException("برای عبور از مرحله جاری، ثبت علت الزامی است.");
        if (note.Length > 1000)
            throw new InvalidOperationException("علت عبور از مرحله حداکثر می‌تواند ۱۰۰۰ نویسه باشد.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        var instance = await db.WorkflowInstances
            .Include(x => x.WorkflowDefinition).ThenInclude(x => x.Steps)
            .FirstOrDefaultAsync(x => x.Id == workflowInstanceId, cancellationToken)
            ?? throw new InvalidOperationException("گردش کار موردنظر یافت نشد.");

        if (instance.Status != "InProgress" || !instance.CurrentStepId.HasValue)
            throw new InvalidOperationException("فقط گردش کارهای در حال اجرا و دارای مرحله جاری قابل عبور هستند.");

        var currentStep = instance.WorkflowDefinition.Steps
            .FirstOrDefault(x => x.Id == instance.CurrentStepId.Value)
            ?? throw new InvalidOperationException("مرحله جاری گردش کار پیدا نشد.");

        var pendingTasks = await db.WorkflowTasks
            .Where(x => x.WorkflowInstanceId == instance.Id &&
                        x.WorkflowStepId == currentStep.Id &&
                        x.Status == "Pending")
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);
        if (pendingTasks.Count == 0)
            throw new InvalidOperationException("برای مرحله جاری وظیفه در انتظار وجود ندارد؛ احتمالاً درخواست هم‌زمان توسط کاربر دیگری تعیین تکلیف شده است.");

        // Atomically reserve every pending assignment for this stage. A stage
        // is skipped as a whole, including all pending siblings in AssignmentMode=All.
        var reserved = db.Database.IsRelational()
            ? await db.WorkflowTasks
                .Where(x => x.WorkflowInstanceId == instance.Id &&
                            x.WorkflowStepId == currentStep.Id &&
                            x.Status == "Pending")
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, "Processing"), cancellationToken)
            : pendingTasks.Count;
        if (reserved != pendingTasks.Count)
            throw new InvalidOperationException("مرحله جاری هم‌زمان توسط کاربر دیگری تغییر کرده است؛ صفحه را تازه‌سازی و دوباره بررسی کنید.");

        var previousStatus = instance.Status;
        var now = DateTime.UtcNow;
        foreach (var task in pendingTasks)
        {
            task.Status = "Superseded";
            task.Action = "SkipStep";
            task.Comment = note;
            task.CompletedAt = now;
        }

        var resolution = await ResolveTransitionAsync(
            currentStep.Id, "Approve", instance.Id, instance.WorkflowDefinition.Steps);
        var next = resolution.NextStep;
        if (next is null || currentStep.IsFinalStep)
        {
            instance.Status = "CompletedBySkip";
            instance.CurrentStepId = null;
            instance.CompletedAt = now;
        }
        else
        {
            instance.CurrentStepId = next.Id;
            instance.Status = "InProgress";
            instance.CompletedAt = null;
            await CreateTasksAsync(instance, next, cancellationToken);
        }

        var actorPositionId = actorEmployeeId.HasValue
            ? ResolveEmployeePosition(actorEmployeeId.Value, pendingTasks[0].AssignedPositionId)
            : null;
        var actorLabel = string.IsNullOrWhiteSpace(actorName) ? "کاربر دارای مجوز" : actorName.Trim();
        var destination = next is null || currentStep.IsFinalStep
            ? "پایان گردش کار"
            : next.Title;
        var historyComment = $"عبور از مرحله «{currentStep.Title}» توسط {actorLabel}. مقصد: {destination}. علت: {note}";
        db.WorkflowHistory.Add(new WorkflowHistory
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = currentStep.Id,
            FromStatus = previousStatus,
            ToStatus = instance.Status,
            Action = "SkipStep",
            ActorEmployeeId = actorEmployeeId,
            ActorPositionId = actorPositionId,
            Comment = historyComment
        });

        await UpdateContractRenewalStatusAfterSkipAsync(instance, currentStep, next, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await audit.WriteAsync(
            "عبور از مرحله جاری گردش کار",
            nameof(WorkflowInstance),
            instance.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            historyComment,
            actorEmployeeId);
    }

    public async Task<int> AutoAdvanceExpiredContractRenewalEvaluationStepsAsync(CancellationToken cancellationToken = default)
    {
        var allowedDays = await db.ContractRenewalWorkflowSettings.AsNoTracking()
            .Where(x => x.Id == 1)
            .Select(x => (int?)x.EvaluationAutoAdvanceAfterDays)
            .FirstOrDefaultAsync(cancellationToken) ?? 2;
        allowedDays = allowedDays is >= 1 and <= 365 ? allowedDays : 2;

        var instanceIds = await db.WorkflowInstances.AsNoTracking()
            .Where(x => x.EntityType == ContractRenewalWorkflowService.WorkflowEntityType &&
                        x.Status == "InProgress" && x.CurrentStepId.HasValue)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var advanced = 0;
        foreach (var instanceId in instanceIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var transaction = await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);

            var instance = await db.WorkflowInstances
                .Include(x => x.WorkflowDefinition).ThenInclude(x => x.Steps)
                    .ThenInclude(x => x.OrganizationNode)
                .Include(x => x.Tasks)
                .FirstOrDefaultAsync(x => x.Id == instanceId &&
                    x.EntityType == ContractRenewalWorkflowService.WorkflowEntityType &&
                    x.Status == "InProgress" && x.CurrentStepId.HasValue, cancellationToken);
            if (instance is null)
                continue;

            var currentStep = instance.WorkflowDefinition.Steps
                .FirstOrDefault(x => x.Id == instance.CurrentStepId!.Value);
            // Automatic timeout is limited to dynamic supervisor evaluation stages.
            // Fixed workflow stages (intake approval, requester correction, Security,
            // HR and CEO) are never eligible, and management/deputy/presidency ranks
            // must always remain in their assigned cartables regardless of elapsed time.
            if (currentStep is null ||
                !currentStep.Code.StartsWith("Evaluation_H", StringComparison.Ordinal) ||
                currentStep.AssignmentType != "Position" ||
                currentStep.OrganizationNode is null ||
                !IsSupervisorRankType(currentStep.OrganizationNode.RankType))
                continue;

            // The evaluation clock starts only after the first fixed stage
            // (IntakeApproval / administrative affairs approval) is approved.
            // When a request was returned for correction and re-approved, use the
            // latest successful approval that led back into the evaluation chain.
            var intakeApprovalStepId = instance.WorkflowDefinition.Steps
                .Where(x => string.Equals(x.Code, "IntakeApproval", StringComparison.Ordinal))
                .Select(x => (int?)x.Id)
                .FirstOrDefault();
            if (!intakeApprovalStepId.HasValue)
                continue;

            var intakeApprovalCompletedAt = await db.WorkflowTasks.AsNoTracking()
                .Where(x => x.WorkflowInstanceId == instance.Id &&
                            x.WorkflowStepId == intakeApprovalStepId.Value &&
                            x.Status == "Completed" &&
                            x.Action == "Approve" &&
                            x.CompletedAt.HasValue)
                .OrderByDescending(x => x.CompletedAt)
                .Select(x => x.CompletedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (!intakeApprovalCompletedAt.HasValue)
                continue;

            var approvalCompletedAtUtc = DateTime.SpecifyKind(
                intakeApprovalCompletedAt.Value, DateTimeKind.Utc);
            if (DateTime.UtcNow < approvalCompletedAtUtc.AddDays(allowedDays))
                continue;

            // A stage with any saved score is never auto-advanced, even if the
            // configured period since the latest administrative approval has elapsed.
            var hasSavedScore = await db.EmployeePerformanceEvaluationScores.AsNoTracking()
                .AnyAsync(x => x.WorkflowInstanceId == instance.Id &&
                    x.WorkflowStepId == currentStep.Id && x.Score.HasValue, cancellationToken);
            if (hasSavedScore)
                continue;

            var pendingTasks = instance.Tasks
                .Where(x => x.WorkflowStepId == currentStep.Id && x.Status == "Pending")
                .OrderBy(x => x.Id)
                .ToList();
            if (pendingTasks.Count == 0)
                continue;

            var reserved = db.Database.IsRelational()
                ? await db.WorkflowTasks
                    .Where(x => x.WorkflowInstanceId == instance.Id &&
                                x.WorkflowStepId == currentStep.Id &&
                                x.Status == "Pending")
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, "Processing"), cancellationToken)
                : pendingTasks.Count;
            if (reserved != pendingTasks.Count)
                continue;

            var previousStatus = instance.Status;
            var now = DateTime.UtcNow;
            var comment = $"مرحله «{currentStep.Title}» به علت ثبت‌نشدن امتیاز تا {allowedDays} روز پس از تأیید درخواست توسط رئیس امور اداری، به‌صورت خودکار و بدون امتیازدهی خاتمه یافت.";
            foreach (var task in pendingTasks)
            {
                task.Status = "Superseded";
                task.Action = "UnevaluatedTimeout";
                task.Comment = comment;
                task.CompletedAt = now;
            }

            var resolution = await ResolveTransitionAsync(
                currentStep.Id, "Approve", instance.Id, instance.WorkflowDefinition.Steps);
            var next = resolution.NextStep;
            if (next is null || currentStep.IsFinalStep)
            {
                instance.Status = "CompletedBySkip";
                instance.CurrentStepId = null;
                instance.CompletedAt = now;
            }
            else
            {
                instance.CurrentStepId = next.Id;
                instance.Status = "InProgress";
                instance.CompletedAt = null;
                await CreateTasksAsync(instance, next, cancellationToken);
            }

            db.WorkflowHistory.Add(new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = currentStep.Id,
                FromStatus = previousStatus,
                ToStatus = instance.Status,
                Action = "UnevaluatedTimeout",
                ActorEmployeeId = null,
                ActorPositionId = null,
                Comment = comment
            });

            await UpdateContractRenewalStatusAfterSkipAsync(instance, currentStep, next, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await audit.WriteAsync(
                "عبور خودکار مرحله ارزشیابی تمدید قرارداد",
                nameof(WorkflowInstance),
                instance.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                comment);
            advanced++;
            db.ChangeTracker.Clear();
        }

        return advanced;
    }

    private async Task UpdateContractRenewalStatusAfterSkipAsync(
        WorkflowInstance instance, WorkflowStep skippedStep, WorkflowStep? nextStep,
        CancellationToken cancellationToken)
    {
        if (instance.EntityType != ContractRenewalWorkflowService.WorkflowEntityType ||
            !int.TryParse(instance.EntityId, out var requestId))
            return;

        var request = await db.ContractRenewalRequests
            .FirstOrDefaultAsync(x => x.Id == requestId && x.WorkflowInstanceId == instance.Id, cancellationToken);
        if (request is null) return;

        if (nextStep is null || skippedStep.IsFinalStep)
        {
            // A bypassed final decision must not be represented as a formally
            // approved contract extension or unlock the normal final report.
            request.Status = "خاتمه با عبور از مرحله نهایی";
            request.CompletedAt = DateTime.UtcNow;
            return;
        }

        if (nextStep.Code.StartsWith("Evaluation_H", StringComparison.Ordinal))
        {
            request.Status = "در حال ارزیابی سازمانی";
            return;
        }

        switch (nextStep.Code)
        {
            case "Security":
                var latestCompletedEvaluationStep = await db.WorkflowTasks.AsNoTracking()
                    .Where(x => x.WorkflowInstanceId == instance.Id &&
                                x.Status == "Completed" &&
                                x.Action == "Approve" &&
                                x.WorkflowStep.Code.StartsWith("Evaluation_H"))
                    .OrderByDescending(x => x.WorkflowStep.SortOrder)
                    .Select(x => (int?)x.WorkflowStepId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (latestCompletedEvaluationStep.HasValue)
                {
                    var latestScore = await db.EmployeePerformanceEvaluationScores.AsNoTracking()
                        .Where(x => x.WorkflowInstanceId == instance.Id &&
                                    x.WorkflowStepId == latestCompletedEvaluationStep.Value)
                        .SumAsync(x => x.Score ?? 0m, cancellationToken);
                    request.OriginalEvaluationScore = latestScore;
                    request.FinalEvaluationScore = latestScore;
                }
                request.HrDisciplinaryDeductionPercent = 0m;
                request.Status = "در انتظار اظهارنظر حراست";
                break;

            case "HumanResources":
                request.Status = "در انتظار مدیر منابع انسانی و خدمات پشتیبانی";
                break;

            case "CEO":
                request.Status = "در انتظار تأیید نهایی مدیرعامل";
                break;
        }
    }

    private async Task CreateTasksAsync(WorkflowInstance instance, WorkflowStep step, CancellationToken cancellationToken,
        string? taskAction = null, int? assignedEmployeeIdOverride = null)
    {
        if (assignedEmployeeIdOverride.HasValue)
        {
            if (assignedEmployeeIdOverride.Value != instance.RequesterEmployeeId ||
                !await db.Employees.AnyAsync(x => x.Id == assignedEmployeeIdOverride.Value && x.Status == "فعال", cancellationToken))
                throw new InvalidOperationException("شروع‌کننده فرم برای دریافت درخواست برگشتی فعال یا معتبر نیست.");
            db.WorkflowTasks.Add(new WorkflowTask
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = step.Id,
                AssignedEmployeeId = assignedEmployeeIdOverride.Value,
                Action = taskAction
            });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (step.AssignmentType == "Requester")
        {
            if (!await db.Employees.AnyAsync(x => x.Id == instance.RequesterEmployeeId && x.Status == "فعال", cancellationToken))
                throw new InvalidOperationException("کارمند درخواست‌کننده برای تخصیص مرحله بازگشت فعال نیست.");
            db.WorkflowTasks.Add(new WorkflowTask
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = step.Id,
                AssignedEmployeeId = instance.RequesterEmployeeId,
                Action = taskAction
            });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (step.AssignmentType == "Employee")
        {
            if (!step.AssignedEmployeeId.HasValue ||
                !await db.Employees.AnyAsync(x => x.Id == step.AssignedEmployeeId.Value && x.Status == "فعال", cancellationToken))
                throw new InvalidOperationException($"برای مرحله «{step.Title}» کارمند فعال تعیین نشده است.");

            db.WorkflowTasks.Add(new WorkflowTask
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = step.Id,
                AssignedEmployeeId = step.AssignedEmployeeId,
                Action = taskAction
            });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        int? targetPositionId = step.OrganizationNodeId;
        if (step.AssignmentType == "FieldPosition")
        {
            if (string.IsNullOrWhiteSpace(step.AssignmentFieldCode))
                throw new InvalidOperationException($"فیلد تعیین جایگاه برای مرحله «{step.Title}» تنظیم نشده است.");
            var selectedValue = await db.WorkflowFieldValues.AsNoTracking()
                .Where(x => x.WorkflowInstanceId == instance.Id && x.FieldCode == step.AssignmentFieldCode &&
                    x.WorkflowStepField.FieldType == "PositionPicker")
                .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
                .Select(x => x.Value).FirstOrDefaultAsync(cancellationToken);
            if (!int.TryParse(selectedValue, out var selectedPositionId))
                throw new InvalidOperationException($"در مرحله «{step.Title}» باید یک جایگاه سازمانی معتبر انتخاب شود.");
            targetPositionId = selectedPositionId;
        }
        if (!targetPositionId.HasValue)
            throw new InvalidOperationException($"برای مرحله «{step.Title}» جایگاه سازمانی تعیین نشده است.");

        var configuredPosition = await db.OrganizationNodes
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == targetPositionId.Value && x.IsActive, cancellationToken)
            ?? throw new InvalidOperationException($"جایگاه انتخاب‌شده برای مرحله «{step.Title}» یافت نشد یا فعال نیست.");

        var isRuntimeDefinition = await db.WorkflowDefinitions.AsNoTracking()
            .Where(x => x.Id == instance.WorkflowDefinitionId)
            .Select(x => x.IsRuntimeInstance)
            .SingleAsync(cancellationToken);

        OrganizationNode position;
        if (isRuntimeDefinition)
        {
            // Runtime definitions are created for one request and must keep the exact
            // node, designated holder, and reporting-line snapshot chosen when the request
            // started. Never remap these stages to a newer organization revision in flight.
            position = configuredPosition;
            if (!position.IsActive)
                throw new InvalidOperationException($"جایگاه ثبت‌شده در مسیر درخواست «{position.Title}» فعال نیست؛ برای ادامه باید مسئول مربوطه مسیر را بررسی کند.");
        }
        else
        {
            var currentRevision = await db.OrganizationStructureRevisions
                .AsNoTracking()
                .Where(x => x.IsFinalized && x.EffectiveDate <= DateTime.Today)
                .OrderByDescending(x => x.EffectiveDate)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("نسخه نهایی فعال ساختار سازمانی یافت نشد.");

            position = await db.OrganizationNodes
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrganizationStructureRevisionId == currentRevision.Id &&
                                           x.Code == configuredPosition.Code &&
                                           x.IsActive, cancellationToken)
                ?? throw new InvalidOperationException($"جایگاه «{configuredPosition.Title}» در نسخه فعال ساختار سازمانی یافت نشد.");
        }

        var positionId = position.Id;
        var assignedEmployeeIds = GetAssignedEmployeeIds(position);
        if (assignedEmployeeIds.Count > 0)
        {
            var activeAssigneeIds = await db.Employees.AsNoTracking()
                .Where(e => assignedEmployeeIds.Contains(e.Id) && e.Status == "فعال")
                .Select(e => e.Id)
                .ToListAsync(cancellationToken);
            if (activeAssigneeIds.Count != assignedEmployeeIds.Count)
                throw new InvalidOperationException(
                    $"فهرست متصدیان جایگاه «{position.Title}» شامل کارمند نامعتبر یا غیرفعال است؛ ابتدا انتساب‌های جایگاه را اصلاح کنید.");

            // Explicit assignments (CSV) are authoritative over the legacy position
            // holder and employee organization fields, even when exactly one employee
            // is listed. Any mode shares one position-owned task; All mode creates one
            // task per assignee and binds each task to its designated employee.
            if (step.AssignmentMode == "All")
            {
                foreach (var assigneeId in activeAssigneeIds)
                    db.WorkflowTasks.Add(new WorkflowTask
                    {
                        WorkflowInstanceId = instance.Id,
                        WorkflowStepId = step.Id,
                        AssignedPositionId = positionId,
                        AssignedEmployeeId = assigneeId,
                        Action = taskAction
                    });
            }
            else
            {
                db.WorkflowTasks.Add(new WorkflowTask
                {
                    WorkflowInstanceId = instance.Id,
                    WorkflowStepId = step.Id,
                    AssignedPositionId = positionId,
                    AssignedEmployeeId = activeAssigneeIds.Count == 1 ? activeAssigneeIds[0] : null,
                    Action = taskAction
                });
            }
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        // A fixed organizational-node assignment belongs only to the explicit
        // holder(s) of that exact node. Employee department/unit fields describe
        // organizational membership, not node ownership; using them here can leak
        // a manager's task to one or more subordinate employees.
        db.WorkflowTasks.Add(new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = step.Id,
            AssignedPositionId = positionId,
            AssignedEmployeeId = step.AssignmentMode == "Any" && assignedEmployeeIds.Count == 1
                ? assignedEmployeeIds[0]
                : null,
            Action = taskAction
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private sealed record WorkflowTransitionResolution(WorkflowStep? NextStep, bool ReturnToRequester);

    private async Task<WorkflowTransitionResolution> ResolveTransitionAsync(
        int stepId, string action, int instanceId, ICollection<WorkflowStep> steps)
    {
        var transitions = await db.WorkflowTransitions.AsNoTracking()
            .Where(x => x.WorkflowStepId == stepId && x.Action == action)
            .OrderBy(x => x.Id).ToListAsync();

        // Conditional routes are evaluated first; the conditionless route is a fallback.
        WorkflowTransition? fallback = null;
        foreach (var transition in transitions)
        {
            if (string.IsNullOrWhiteSpace(transition.ConditionFieldCode))
            {
                fallback ??= transition;
                continue;
            }

            var actual = await db.WorkflowFieldValues.AsNoTracking()
                .Where(x => x.WorkflowInstanceId == instanceId && x.WorkflowStepId == stepId &&
                    x.FieldCode == transition.ConditionFieldCode)
                .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
                .Select(x => x.Value).FirstOrDefaultAsync();

            if (MatchesTransitionCondition(actual, transition.ConditionOperator, transition.ConditionValue))
                return ResolveSelectedTransition(transition, action, steps);
        }

        if (fallback is not null)
            return ResolveSelectedTransition(fallback, action, steps);

        if (action == "Approve")
        {
            var current = steps.FirstOrDefault(x => x.Id == stepId);
            var next = current is null
                ? null
                : steps.OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                    .FirstOrDefault(x => x.SortOrder > current.SortOrder);
            return new WorkflowTransitionResolution(next, false);
        }

        return new WorkflowTransitionResolution(null, false);
    }

    private static WorkflowTransitionResolution ResolveSelectedTransition(
        WorkflowTransition transition, string action, ICollection<WorkflowStep> steps)
    {
        var returnToRequester = action == "Return" &&
            string.Equals(transition.Title, ReturnToRequesterTransitionTitle, StringComparison.Ordinal);
        var nextStep = transition.ToStepId is int targetId
            ? steps.FirstOrDefault(x => x.Id == targetId)
            : null;
        return new WorkflowTransitionResolution(nextStep, returnToRequester);
    }

    private static bool MatchesTransitionCondition(string? actual, string conditionOperator, string? expected)
    {
        var value = actual?.Trim() ?? "";
        var target = expected?.Trim() ?? "";
        return conditionOperator switch
        {
            "NotEquals" => !string.Equals(value, target, StringComparison.OrdinalIgnoreCase),
            "Contains" => value.Contains(target, StringComparison.OrdinalIgnoreCase),
            "IsEmpty" => string.IsNullOrWhiteSpace(value),
            "NotEmpty" => !string.IsNullOrWhiteSpace(value),
            _ => string.Equals(value, target, StringComparison.OrdinalIgnoreCase)
        };
    }

    private int? ResolveEmployeePosition(int employeeId, int? preferredPositionId)
    {
        if (preferredPositionId.HasValue) return preferredPositionId;
        return null;
    }

    private static string NormalizeAction(string action) => action.Trim().ToLowerInvariant() switch
    {
        "approve" or "تایید" or "تأیید" => "Approve",
        "reject" or "رد" => "Reject",
        "return" or "برگشت" => "Return",
        "savedraft" or "ذخیره پیش‌نویس" or "ذخیره پیش نویس" => "SaveDraft",
        _ => throw new InvalidOperationException("عملیات گردش کار نامعتبر است.")
    };

    public static string ActionTitle(string action) => NormalizeAction(action) switch
    {
        "Approve" => "تأیید",
        "Reject" => "رد",
        "Return" => "برگشت",
        "SaveDraft" => "ذخیره پیش‌نویس",
        _ => action
    };
}
