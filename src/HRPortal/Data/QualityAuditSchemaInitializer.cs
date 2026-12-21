using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class QualityAuditSchemaInitializer
{
    public static async Task InitializeAsync(HRPortalDbContext db)
    {
        // Create core quality-audit tables.
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
IF OBJECT_ID(N'dbo.QualityAuditProcesses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditProcesses(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditProcesses PRIMARY KEY,
        ParentProcessId int NULL,
        Title nvarchar(200) NOT NULL,
        ProcessType nvarchar(100) NOT NULL,
        Description nvarchar(2000) NOT NULL CONSTRAINT DF_QualityAuditProcesses_Description DEFAULT N'',
        Level int NOT NULL,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditProcesses_SortOrder DEFAULT 0,
        IsActive bit NOT NULL CONSTRAINT DF_QualityAuditProcesses_IsActive DEFAULT 1,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditProcesses_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_QualityAuditProcesses_Level CHECK(Level BETWEEN 0 AND 4),
        CONSTRAINT FK_QualityAuditProcesses_Parent FOREIGN KEY(ParentProcessId) REFERENCES dbo.QualityAuditProcesses(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditTypes(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditTypes PRIMARY KEY,
        Code nvarchar(50) NOT NULL,
        Title nvarchar(150) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_QualityAuditTypes_IsActive DEFAULT 1,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditTypes_SortOrder DEFAULT 0
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditPeriods', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditPeriods(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditPeriods PRIMARY KEY,
        Title nvarchar(250) NOT NULL,
        AuditTypeId int NOT NULL,
        StartDate date NOT NULL,
        EndDate date NOT NULL,
        Status nvarchar(30) NOT NULL CONSTRAINT DF_QualityAuditPeriods_Status DEFAULT N'Draft',
        CreatedByEmployeeId int NULL,
        CreatedByName nvarchar(200) NOT NULL CONSTRAINT DF_QualityAuditPeriods_CreatedByName DEFAULT N'',
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditPeriods_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        ActivatedAtUtc datetime2 NULL,
        CONSTRAINT CK_QualityAuditPeriods_Dates CHECK(EndDate >= StartDate),
        CONSTRAINT FK_QualityAuditPeriods_Type FOREIGN KEY(AuditTypeId) REFERENCES dbo.QualityAuditTypes(Id),
        CONSTRAINT FK_QualityAuditPeriods_Creator FOREIGN KEY(CreatedByEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditPeriods', N'U') IS NOT NULL
AND EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id=OBJECT_ID(N'dbo.QualityAuditPeriods')
      AND name=N'CreatedByEmployeeId' AND is_nullable=0
)
    ALTER TABLE dbo.QualityAuditPeriods ALTER COLUMN CreatedByEmployeeId int NULL;

IF OBJECT_ID(N'dbo.QualityAuditPeriodMembers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditPeriodMembers(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditPeriodMembers PRIMARY KEY,
        PeriodId int NOT NULL,
        EmployeeId int NULL,
        ExternalFirstName nvarchar(100) NOT NULL CONSTRAINT DF_QualityAuditPeriodMembers_First DEFAULT N'',
        ExternalLastName nvarchar(150) NOT NULL CONSTRAINT DF_QualityAuditPeriodMembers_Last DEFAULT N'',
        IsLeadAuditor bit NOT NULL CONSTRAINT DF_QualityAuditPeriodMembers_Lead DEFAULT 0,
        AddedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditPeriodMembers_Added DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_QualityAuditPeriodMembers_Source CHECK(
            (EmployeeId IS NOT NULL AND ExternalFirstName=N'' AND ExternalLastName=N'') OR
            (EmployeeId IS NULL AND ExternalFirstName<>N'' AND ExternalLastName<>N'')),
        CONSTRAINT FK_QualityAuditPeriodMembers_Period FOREIGN KEY(PeriodId) REFERENCES dbo.QualityAuditPeriods(Id),
        CONSTRAINT FK_QualityAuditPeriodMembers_Employee FOREIGN KEY(EmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditProcessAssignments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditProcessAssignments(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditProcessAssignments PRIMARY KEY,
        PeriodId int NOT NULL,
        ProcessId int NOT NULL,
        StartDate date NOT NULL,
        EndDate date NOT NULL,
        CONSTRAINT CK_QualityAuditProcessAssignments_Dates CHECK(EndDate >= StartDate),
        CONSTRAINT FK_QualityAuditProcessAssignments_Period FOREIGN KEY(PeriodId) REFERENCES dbo.QualityAuditPeriods(Id),
        CONSTRAINT FK_QualityAuditProcessAssignments_Process FOREIGN KEY(ProcessId) REFERENCES dbo.QualityAuditProcesses(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditProcessAuditors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditProcessAuditors(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditProcessAuditors PRIMARY KEY,
        ProcessAssignmentId int NOT NULL,
        PeriodMemberId int NOT NULL,
        CONSTRAINT FK_QualityAuditProcessAuditors_Assignment FOREIGN KEY(ProcessAssignmentId) REFERENCES dbo.QualityAuditProcessAssignments(Id),
        CONSTRAINT FK_QualityAuditProcessAuditors_Member FOREIGN KEY(PeriodMemberId) REFERENCES dbo.QualityAuditPeriodMembers(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditReferences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditReferences(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditReferences PRIMARY KEY,
        Code nvarchar(50) NOT NULL,
        Title nvarchar(200) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_QualityAuditReferences_IsActive DEFAULT 1,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditReferences_SortOrder DEFAULT 0
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditClauses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditClauses(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditClauses PRIMARY KEY,
        ReferenceId int NOT NULL,
        ClauseCode nvarchar(30) NOT NULL,
        Title nvarchar(300) NOT NULL CONSTRAINT DF_QualityAuditClauses_Title DEFAULT N'',
        IsActive bit NOT NULL CONSTRAINT DF_QualityAuditClauses_IsActive DEFAULT 1,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditClauses_SortOrder DEFAULT 0,
        CONSTRAINT FK_QualityAuditClauses_Reference FOREIGN KEY(ReferenceId) REFERENCES dbo.QualityAuditReferences(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditNonconformities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditNonconformities(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditNonconformities PRIMARY KEY,
        NonconformityCode nvarchar(40) NOT NULL,
        PeriodId int NOT NULL,
        ProcessId int NOT NULL,
        OrganizationNodeId int NOT NULL,
        ReferenceId int NULL,
        ClauseId int NULL,
        RequirementSource nvarchar(30) NOT NULL,
        ExternalRequirementReference nvarchar(100) NOT NULL CONSTRAINT DF_QualityAuditNC_ExternalRef DEFAULT N'',
        Severity nvarchar(20) NOT NULL,
        Description nvarchar(4000) NOT NULL,
        IsNew bit NOT NULL CONSTRAINT DF_QualityAuditNC_IsNew DEFAULT 0,
        IsRepeat bit NOT NULL CONSTRAINT DF_QualityAuditNC_IsRepeat DEFAULT 0,
        PotentialOtherProducts bit NOT NULL CONSTRAINT DF_QualityAuditNC_OtherProducts DEFAULT 0,
        PotentialOtherProcesses bit NOT NULL CONSTRAINT DF_QualityAuditNC_OtherProcesses DEFAULT 0,
        ResponsibleEmployeeId int NOT NULL,
        SubmittedByEmployeeId int NOT NULL,
        DelegatedToEmployeeId int NULL,
        Status nvarchar(40) NOT NULL CONSTRAINT DF_QualityAuditNC_Status DEFAULT N'Draft',
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditNC_CreatedAt DEFAULT SYSUTCDATETIME(),
        SubmittedAtUtc datetime2 NULL,
        DelegatedAtUtc datetime2 NULL,
        PlanSubmittedAtUtc datetime2 NULL,
        CONSTRAINT FK_QualityAuditNC_Period FOREIGN KEY(PeriodId) REFERENCES dbo.QualityAuditPeriods(Id),
        CONSTRAINT FK_QualityAuditNC_Process FOREIGN KEY(ProcessId) REFERENCES dbo.QualityAuditProcesses(Id),
        CONSTRAINT FK_QualityAuditNC_OrgNode FOREIGN KEY(OrganizationNodeId) REFERENCES dbo.OrganizationNodes(Id),
        CONSTRAINT FK_QualityAuditNC_Reference FOREIGN KEY(ReferenceId) REFERENCES dbo.QualityAuditReferences(Id),
        CONSTRAINT FK_QualityAuditNC_Clause FOREIGN KEY(ClauseId) REFERENCES dbo.QualityAuditClauses(Id),
        CONSTRAINT FK_QualityAuditNC_Responsible FOREIGN KEY(ResponsibleEmployeeId) REFERENCES dbo.Employees(Id),
        CONSTRAINT FK_QualityAuditNC_Submitter FOREIGN KEY(SubmittedByEmployeeId) REFERENCES dbo.Employees(Id),
        CONSTRAINT FK_QualityAuditNC_Delegate FOREIGN KEY(DelegatedToEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditTasks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditTasks(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditTasks PRIMARY KEY,
        NonconformityId int NOT NULL,
        AssignedEmployeeId int NOT NULL,
        AssignedByEmployeeId int NOT NULL,
        TaskType nvarchar(40) NOT NULL,
        Status nvarchar(20) NOT NULL CONSTRAINT DF_QualityAuditTasks_Status DEFAULT N'Pending',
        Comment nvarchar(1000) NULL,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditTasks_CreatedAt DEFAULT SYSUTCDATETIME(),
        CompletedAtUtc datetime2 NULL,
        CONSTRAINT FK_QualityAuditTasks_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditTasks_Assignee FOREIGN KEY(AssignedEmployeeId) REFERENCES dbo.Employees(Id),
        CONSTRAINT FK_QualityAuditTasks_AssignedBy FOREIGN KEY(AssignedByEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditCauseNodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditCauseNodes(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditCauseNodes PRIMARY KEY,
        NonconformityId int NOT NULL,
        ParentId int NULL,
        RootKey nvarchar(30) NOT NULL,
        Title nvarchar(300) NOT NULL,
        Description nvarchar(2000) NOT NULL CONSTRAINT DF_QualityAuditCauseNodes_Description DEFAULT N'',
        IsSystemRoot bit NOT NULL CONSTRAINT DF_QualityAuditCauseNodes_IsRoot DEFAULT 0,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditCauseNodes_Sort DEFAULT 0,
        CONSTRAINT FK_QualityAuditCauseNodes_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditCauseNodes_Parent FOREIGN KEY(ParentId) REFERENCES dbo.QualityAuditCauseNodes(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditWhys', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditWhys(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditWhys PRIMARY KEY,
        NonconformityId int NOT NULL,
        WhyNumber int NOT NULL,
        Explanation nvarchar(2000) NOT NULL,
        CONSTRAINT CK_QualityAuditWhys_Number CHECK(WhyNumber BETWEEN 1 AND 5),
        CONSTRAINT FK_QualityAuditWhys_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditActions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditActions(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditActions PRIMARY KEY,
        NonconformityId int NOT NULL,
        ActionType nvarchar(20) NOT NULL,
        Title nvarchar(300) NOT NULL,
        Description nvarchar(2000) NOT NULL CONSTRAINT DF_QualityAuditActions_Description DEFAULT N'',
        StartDate date NOT NULL,
        EndDate date NOT NULL,
        AssignedEmployeeId int NOT NULL,
        Status nvarchar(20) NOT NULL CONSTRAINT DF_QualityAuditActions_Status DEFAULT N'Planned',
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditActions_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_QualityAuditActions_Dates CHECK(EndDate >= StartDate),
        CONSTRAINT FK_QualityAuditActions_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditActions_Assignee FOREIGN KEY(AssignedEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;
""");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Create core quality-audit tables.", ex);
        }

        // Add quality-audit review and soft-delete columns; create history and rejection-reason tables.
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ReviewStatus') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ReviewStatus nvarchar(20) NOT NULL CONSTRAINT DF_QualityAuditActions_ReviewStatus DEFAULT N'Pending';
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ReviewComment') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ReviewComment nvarchar(2000) NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ReviewedByEmployeeId') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ReviewedByEmployeeId int NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ReviewedAtUtc') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ReviewedAtUtc datetime2 NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ExtensionUsed') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ExtensionUsed bit NOT NULL CONSTRAINT DF_QualityAuditActions_ExtensionUsed DEFAULT 0;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ExtendedEndDate') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD ExtendedEndDate date NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'IsDeleted') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD IsDeleted bit NOT NULL CONSTRAINT DF_QualityAuditActions_IsDeleted DEFAULT 0;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'DeletedAtUtc') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD DeletedAtUtc datetime2 NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'DeletedByEmployeeId') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD DeletedByEmployeeId int NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'DeletionReason') IS NULL
    ALTER TABLE dbo.QualityAuditActions ADD DeletionReason nvarchar(1000) NULL;

IF COL_LENGTH(N'dbo.QualityAuditNonconformities', N'IsDeleted') IS NULL
    ALTER TABLE dbo.QualityAuditNonconformities ADD IsDeleted bit NOT NULL CONSTRAINT DF_QualityAuditNonconformities_IsDeleted DEFAULT 0;
IF COL_LENGTH(N'dbo.QualityAuditNonconformities', N'DeletedAtUtc') IS NULL
    ALTER TABLE dbo.QualityAuditNonconformities ADD DeletedAtUtc datetime2 NULL;
IF COL_LENGTH(N'dbo.QualityAuditNonconformities', N'DeletedByEmployeeId') IS NULL
    ALTER TABLE dbo.QualityAuditNonconformities ADD DeletedByEmployeeId int NULL;
IF COL_LENGTH(N'dbo.QualityAuditNonconformities', N'DeletionReason') IS NULL
    ALTER TABLE dbo.QualityAuditNonconformities ADD DeletionReason nvarchar(1000) NULL;
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ReviewedByEmployeeId') IS NOT NULL
AND NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_QualityAuditActions_Reviewer')
    EXEC(N'ALTER TABLE dbo.QualityAuditActions ADD CONSTRAINT FK_QualityAuditActions_Reviewer
        FOREIGN KEY(ReviewedByEmployeeId) REFERENCES dbo.Employees(Id);');
IF COL_LENGTH(N'dbo.QualityAuditActions', N'ExtendedEndDate') IS NOT NULL
AND NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name=N'CK_QualityAuditActions_ExtendedEndDate')
    EXEC(N'ALTER TABLE dbo.QualityAuditActions ADD CONSTRAINT CK_QualityAuditActions_ExtendedEndDate
        CHECK(ExtendedEndDate IS NULL OR ExtendedEndDate >= EndDate);');

IF OBJECT_ID(N'dbo.QualityAuditHistories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditHistories(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditHistories PRIMARY KEY,
        NonconformityId int NOT NULL,
        ActorEmployeeId int NULL,
        Action nvarchar(50) NOT NULL,
        FromStatus nvarchar(100) NOT NULL CONSTRAINT DF_QualityAuditHistories_From DEFAULT N'',
        ToStatus nvarchar(100) NOT NULL CONSTRAINT DF_QualityAuditHistories_To DEFAULT N'',
        Comment nvarchar(2000) NULL,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditHistories_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_QualityAuditHistories_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditHistories_Actor FOREIGN KEY(ActorEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditExampleCatalog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditExampleCatalog(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditExampleCatalog PRIMARY KEY,
        Title nvarchar(300) NOT NULL,
        NormalizedTitle nvarchar(300) NOT NULL,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditExampleCatalog_CreatedAt DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditNonconformityExamples', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditNonconformityExamples(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditNonconformityExamples PRIMARY KEY,
        NonconformityId int NOT NULL,
        ExampleCatalogId int NOT NULL,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditNonconformityExamples_SortOrder DEFAULT 0,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditNonconformityExamples_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_QualityAuditNonconformityExamples_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditNonconformityExamples_Example FOREIGN KEY(ExampleCatalogId) REFERENCES dbo.QualityAuditExampleCatalog(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditAttachments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditAttachments(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditAttachments PRIMARY KEY,
        NonconformityId int NOT NULL,
        OriginalFileName nvarchar(255) NOT NULL,
        ContentType nvarchar(150) NOT NULL CONSTRAINT DF_QualityAuditAttachments_ContentType DEFAULT N'application/octet-stream',
        FileSize bigint NOT NULL,
        FileContent varbinary(max) NOT NULL,
        UploadedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditAttachments_UploadedAt DEFAULT SYSUTCDATETIME(),
        UploadedByEmployeeId int NULL,
        CONSTRAINT FK_QualityAuditAttachments_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditAttachments_Uploader FOREIGN KEY(UploadedByEmployeeId) REFERENCES dbo.Employees(Id)
    );
END;

IF OBJECT_ID(N'dbo.QualityAuditReviewReasons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditReviewReasons(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditReviewReasons PRIMARY KEY,
        Title nvarchar(200) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_QualityAuditReviewReasons_IsActive DEFAULT 1,
        SortOrder int NOT NULL CONSTRAINT DF_QualityAuditReviewReasons_SortOrder DEFAULT 0
    );
END;

IF NOT EXISTS(SELECT 1 FROM dbo.QualityAuditReviewReasons WHERE Title=N'عدم کفایت ریشه‌یابی')
    INSERT INTO dbo.QualityAuditReviewReasons(Title, SortOrder) VALUES(N'عدم کفایت ریشه‌یابی', 10);
IF NOT EXISTS(SELECT 1 FROM dbo.QualityAuditReviewReasons WHERE Title=N'عدم کفایت اقدامات واکنشی')
    INSERT INTO dbo.QualityAuditReviewReasons(Title, SortOrder) VALUES(N'عدم کفایت اقدامات واکنشی', 20);
IF NOT EXISTS(SELECT 1 FROM dbo.QualityAuditReviewReasons WHERE Title=N'عدم کفایت اقدامات اصلاحی')
    INSERT INTO dbo.QualityAuditReviewReasons(Title, SortOrder) VALUES(N'عدم کفایت اقدامات اصلاحی', 30);
IF NOT EXISTS(SELECT 1 FROM dbo.QualityAuditReviewReasons WHERE Title=N'زمان‌بندی نامناسب')
    INSERT INTO dbo.QualityAuditReviewReasons(Title, SortOrder) VALUES(N'زمان‌بندی نامناسب', 40);
""");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Add quality-audit review and soft-delete columns; create history and rejection-reason tables.", ex);
        }

        // Create lead-auditor review-round table after its referenced reason table exists.
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
IF OBJECT_ID(N'dbo.QualityAuditReviewRounds', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityAuditReviewRounds(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_QualityAuditReviewRounds PRIMARY KEY,
        NonconformityId int NOT NULL,
        RoundNumber int NOT NULL,
        SubmittedByEmployeeId int NOT NULL,
        SubmittedAtUtc datetime2 NOT NULL CONSTRAINT DF_QualityAuditReviewRounds_SubmittedAt DEFAULT SYSUTCDATETIME(),
        ReviewedByEmployeeId int NULL,
        ReviewedAtUtc datetime2 NULL,
        Status nvarchar(20) NOT NULL CONSTRAINT DF_QualityAuditReviewRounds_Status DEFAULT N'Pending',
        ReasonId int NULL,
        ReasonTitleSnapshot nvarchar(200) NOT NULL CONSTRAINT DF_QualityAuditReviewRounds_ReasonTitle DEFAULT N'',
        SubmissionComment nvarchar(2000) NULL,
        ReviewerComment nvarchar(2000) NULL,
        SnapshotJson nvarchar(max) NOT NULL CONSTRAINT DF_QualityAuditReviewRounds_Snapshot DEFAULT N'{{}}',
        CONSTRAINT FK_QualityAuditReviewRounds_NC FOREIGN KEY(NonconformityId) REFERENCES dbo.QualityAuditNonconformities(Id),
        CONSTRAINT FK_QualityAuditReviewRounds_Submitter FOREIGN KEY(SubmittedByEmployeeId) REFERENCES dbo.Employees(Id),
        CONSTRAINT FK_QualityAuditReviewRounds_Reviewer FOREIGN KEY(ReviewedByEmployeeId) REFERENCES dbo.Employees(Id),
        CONSTRAINT FK_QualityAuditReviewRounds_Reason FOREIGN KEY(ReasonId) REFERENCES dbo.QualityAuditReviewReasons(Id)
    );
END;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditReviewRounds_NC_Round' AND object_id=OBJECT_ID(N'dbo.QualityAuditReviewRounds'))
    CREATE UNIQUE INDEX UX_QualityAuditReviewRounds_NC_Round ON dbo.QualityAuditReviewRounds(NonconformityId,RoundNumber);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditReviewRounds_Status_Submitted' AND object_id=OBJECT_ID(N'dbo.QualityAuditReviewRounds'))
    CREATE INDEX IX_QualityAuditReviewRounds_Status_Submitted ON dbo.QualityAuditReviewRounds(Status,SubmittedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditReviewReasons_Active_Order' AND object_id=OBJECT_ID(N'dbo.QualityAuditReviewReasons'))
    CREATE INDEX IX_QualityAuditReviewReasons_Active_Order ON dbo.QualityAuditReviewReasons(IsActive,SortOrder);
""");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Create lead-auditor review-round table after its referenced reason table exists.", ex);
        }

        // Create quality-audit indexes after all referenced tables and columns exist.
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditProcesses_Level_Active' AND object_id=OBJECT_ID(N'dbo.QualityAuditProcesses'))
    CREATE INDEX IX_QualityAuditProcesses_Level_Active ON dbo.QualityAuditProcesses(Level,IsActive,SortOrder);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditTypes_Code' AND object_id=OBJECT_ID(N'dbo.QualityAuditTypes'))
    CREATE UNIQUE INDEX UX_QualityAuditTypes_Code ON dbo.QualityAuditTypes(Code);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditPeriods_Status_Dates' AND object_id=OBJECT_ID(N'dbo.QualityAuditPeriods'))
    CREATE INDEX IX_QualityAuditPeriods_Status_Dates ON dbo.QualityAuditPeriods(Status,StartDate,EndDate);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditPeriodMembers_Period_Employee' AND object_id=OBJECT_ID(N'dbo.QualityAuditPeriodMembers'))
    CREATE INDEX IX_QualityAuditPeriodMembers_Period_Employee ON dbo.QualityAuditPeriodMembers(PeriodId,EmployeeId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditProcessAssignments_Period_Process' AND object_id=OBJECT_ID(N'dbo.QualityAuditProcessAssignments'))
    CREATE UNIQUE INDEX UX_QualityAuditProcessAssignments_Period_Process ON dbo.QualityAuditProcessAssignments(PeriodId,ProcessId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditProcessAuditors_Assignment_Member' AND object_id=OBJECT_ID(N'dbo.QualityAuditProcessAuditors'))
    CREATE UNIQUE INDEX UX_QualityAuditProcessAuditors_Assignment_Member ON dbo.QualityAuditProcessAuditors(ProcessAssignmentId,PeriodMemberId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditReferences_Code' AND object_id=OBJECT_ID(N'dbo.QualityAuditReferences'))
    CREATE UNIQUE INDEX UX_QualityAuditReferences_Code ON dbo.QualityAuditReferences(Code);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditClauses_Reference_Code' AND object_id=OBJECT_ID(N'dbo.QualityAuditClauses'))
    CREATE UNIQUE INDEX UX_QualityAuditClauses_Reference_Code ON dbo.QualityAuditClauses(ReferenceId,ClauseCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditNonconformities_Code' AND object_id=OBJECT_ID(N'dbo.QualityAuditNonconformities'))
    CREATE UNIQUE INDEX UX_QualityAuditNonconformities_Code ON dbo.QualityAuditNonconformities(NonconformityCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditNonconformities_Period_Status' AND object_id=OBJECT_ID(N'dbo.QualityAuditNonconformities'))
    CREATE INDEX IX_QualityAuditNonconformities_Period_Status ON dbo.QualityAuditNonconformities(PeriodId,Status,CreatedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditExampleCatalog_NormalizedTitle' AND object_id=OBJECT_ID(N'dbo.QualityAuditExampleCatalog'))
    CREATE UNIQUE INDEX UX_QualityAuditExampleCatalog_NormalizedTitle ON dbo.QualityAuditExampleCatalog(NormalizedTitle);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditNonconformityExamples_NC_Example' AND object_id=OBJECT_ID(N'dbo.QualityAuditNonconformityExamples'))
    CREATE UNIQUE INDEX UX_QualityAuditNonconformityExamples_NC_Example ON dbo.QualityAuditNonconformityExamples(NonconformityId,ExampleCatalogId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditAttachments_NC_Uploaded' AND object_id=OBJECT_ID(N'dbo.QualityAuditAttachments'))
    CREATE INDEX IX_QualityAuditAttachments_NC_Uploaded ON dbo.QualityAuditAttachments(NonconformityId,UploadedAtUtc);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditTasks_Assignee_Status' AND object_id=OBJECT_ID(N'dbo.QualityAuditTasks'))
    CREATE INDEX IX_QualityAuditTasks_Assignee_Status ON dbo.QualityAuditTasks(AssignedEmployeeId,Status,CreatedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditCauseNodes_NC_Parent' AND object_id=OBJECT_ID(N'dbo.QualityAuditCauseNodes'))
    CREATE INDEX IX_QualityAuditCauseNodes_NC_Parent ON dbo.QualityAuditCauseNodes(NonconformityId,ParentId,SortOrder);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_QualityAuditWhys_NC_Number' AND object_id=OBJECT_ID(N'dbo.QualityAuditWhys'))
    CREATE UNIQUE INDEX UX_QualityAuditWhys_NC_Number ON dbo.QualityAuditWhys(NonconformityId,WhyNumber);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditActions_NC_Type_Date' AND object_id=OBJECT_ID(N'dbo.QualityAuditActions'))
    CREATE INDEX IX_QualityAuditActions_NC_Type_Date ON dbo.QualityAuditActions(NonconformityId,ActionType,StartDate);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_QualityAuditHistories_NC_Created' AND object_id=OBJECT_ID(N'dbo.QualityAuditHistories'))
    CREATE INDEX IX_QualityAuditHistories_NC_Created ON dbo.QualityAuditHistories(NonconformityId,CreatedAtUtc);
""");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Create quality-audit indexes after all referenced tables and columns exist.", ex);
        }

    }
}
