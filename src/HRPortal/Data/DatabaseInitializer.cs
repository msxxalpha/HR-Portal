using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(HRPortalDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await EnsureSchemaAsync(db);
        await EnsureAuditLogSchemaAsync(db);
        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.Employees', N'EducationLevel') IS NULL
    ALTER TABLE [dbo].[Employees] ADD [EducationLevel] nvarchar(100) NULL;

IF OBJECT_ID(N'dbo.SystemSettings', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.SystemSettings', N'PayrollMinimumYear') IS NULL
    ALTER TABLE [dbo].[SystemSettings] ADD [PayrollMinimumYear] int NOT NULL
        CONSTRAINT [DF_SystemSettings_PayrollMinimumYear] DEFAULT (1400) WITH VALUES;

IF OBJECT_ID(N'dbo.SystemSettings', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.SystemSettings', N'EnableHrDisciplinaryScoreDeduction') IS NULL
    ALTER TABLE [dbo].[SystemSettings] ADD [EnableHrDisciplinaryScoreDeduction] bit NOT NULL
        CONSTRAINT [DF_SystemSettings_EnableHrDisciplinaryScoreDeduction] DEFAULT (1) WITH VALUES;");

        await EnsureAdminTableAsync(db);
        await EnsureAdminColumnsAsync(db);
        await EnsureRoleTablesAsync(db);
        await EnsureEmployeePermissionsSchemaAsync(db);
        await EnsureReportAndAnnouncementSchemaAsync(db);
        await WorkflowSchemaInitializer.InitializeAsync(db);
        await ContractManagementSchemaInitializer.InitializeAsync(db);
        await ContractRenewalRequestRevisionSchemaInitializer.InitializeAsync(db);
        await ContractRenewalFinalContractSchemaInitializer.InitializeAsync(db);
        await OrganizationRankSchemaInitializer.InitializeAsync(db);
        await OrganizationPositionSchemaInitializer.InitializeAsync(db);
        await EmployeePositionAssignmentHistorySchemaInitializer.InitializeAsync(db);
        await MonthlyPerformanceSchemaInitializer.InitializeAsync(db);
        await SuggestionSchemaInitializer.InitializeAsync(db);
        await OutsourcedServiceSchemaInitializer.InitializeAsync(db);
        await EngineeringDocumentSchemaInitializer.InitializeAsync(db);
        await ProductWarrantySchemaInitializer.InitializeAsync(db);
        await ProductWarrantySeedData.SeedAsync(db);
        await QualityAuditSchemaInitializer.InitializeAsync(db);
        await QualityAuditSeedData.SeedAsync(db);
        await OrganizationalAttitudeSchemaInitializer.InitializeAsync(db);
        await SeedLegacyOrganizationPositionsAsync(db);
        await HRPortal.Services.EmployeePositionAssignmentHistoryService.BackfillMissingRevisionsAsync(db);

        if (!await db.ContractRenewalWorkflowSettings.AnyAsync())
            db.ContractRenewalWorkflowSettings.Add(new ContractRenewalWorkflowSettings { Id = 1 });

        if (!await db.SystemSettings.AnyAsync())
            db.SystemSettings.Add(new SystemSettings { OrganizationName = "شرکت کمک فنرسازی ایندامین سایپا", ApplicationName = "پورتال جامع منابع انسانی" });

        if (!await db.OtpSettings.AnyAsync())
            db.OtpSettings.Add(new OtpSettings { Length = 5, ValiditySeconds = 120, MaxAttempts = 5, Enabled = true });

        if (!await db.SmsSettings.AnyAsync())
            db.SmsSettings.Add(new SmsSettings());

        if (!await db.PayrollReportSettings.AnyAsync())
            db.PayrollReportSettings.Add(new PayrollReportSettings());

        if (!await db.PersonnelOrderReportSettings.AnyAsync())
            db.PersonnelOrderReportSettings.Add(new PersonnelOrderReportSettings());

        if (!await db.AnnouncementCategories.AnyAsync())
            db.AnnouncementCategories.Add(new AnnouncementCategory
            {
                Title = "عمومی",
                Description = "اطلاعیه‌های عمومی سامانه",
                SortOrder = 10,
                IsActive = true
            });

        if (!await db.OrganizationStructureRevisions.AnyAsync())
            db.OrganizationStructureRevisions.Add(new OrganizationStructureRevision
            {
                RevisionCode = "ORG-001",
                Title = "نسخه اولیه ساختار سازمانی",
                EffectiveDate = DateTime.Today,
                IsFinalized = true,
                FinalizedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();
        var adminService = new global::HRPortal.Services.AdminService(db);
        await adminService.SeedAsync();

        var roleService = new global::HRPortal.Services.RoleService(db);
        await roleService.SeedAsync();
    }

    private static async Task SeedLegacyOrganizationPositionsAsync(HRPortalDbContext db)
    {
        var knownTitles = (await db.OrganizationPositionDefinitions.AsNoTracking()
            .Select(x => x.Title).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownCodes = (await db.OrganizationPositionDefinitions.AsNoTracking()
            .Select(x => x.Code).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var legacyTitles = await db.Employees.AsNoTracking()
            .Where(x => x.PositionTitle != null && x.PositionTitle != "")
            .Select(x => x.PositionTitle!)
            .ToListAsync();

        var nextNumber = 1;
        var inserted = false;
        foreach (var rawTitle in legacyTitles)
        {
            var title = rawTitle.Trim();
            if (title.Length == 0 || title.Length > 150 || knownTitles.Contains(title)) continue;

            string code;
            do { code = $"LEGACY-{nextNumber++:000000}"; } while (knownCodes.Contains(code));
            db.OrganizationPositionDefinitions.Add(new OrganizationPositionDefinition
            {
                Code = code,
                Title = title.Length > 150 ? title[..150] : title,
                JobFamily = "انتقال از اطلاعات قبلی",
                Description = "این پست در زمان راه‌اندازی فهرست پست‌های سازمانی از سمت‌های موجود کارکنان منتقل شده است.",
                SortOrder = 1000,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            knownTitles.Add(title);
            knownCodes.Add(code);
            inserted = true;
        }
        if (inserted) await db.SaveChangesAsync();
    }

    private static async Task EnsureReportAndAnnouncementSchemaAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'dbo.PayrollReportSettings', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.PayrollReportSettings', N'AllowPrint') IS NULL
        ALTER TABLE [dbo].[PayrollReportSettings] ADD [AllowPrint] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_AllowPrint] DEFAULT 1;
    IF COL_LENGTH(N'dbo.PayrollReportSettings', N'AllowDownload') IS NULL
        ALTER TABLE [dbo].[PayrollReportSettings] ADD [AllowDownload] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_AllowDownload] DEFAULT 1;
END;

IF OBJECT_ID(N'dbo.PersonnelOrderReportSettings', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'AllowPrint') IS NULL
        ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [AllowPrint] bit NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_AllowPrint] DEFAULT 1;
    IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'AllowDownload') IS NULL
        ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [AllowDownload] bit NOT NULL CONSTRAINT [DF_PersonnelOrderSettings_AllowDownload] DEFAULT 1;
END;

IF OBJECT_ID(N'dbo.AnnouncementCategories', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AnnouncementCategories](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AnnouncementCategories] PRIMARY KEY,
        [Title] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NOT NULL CONSTRAINT [DF_AnnouncementCategories_Description] DEFAULT N'',
        [SortOrder] int NOT NULL CONSTRAINT [DF_AnnouncementCategories_SortOrder] DEFAULT 0,
        [IsActive] bit NOT NULL CONSTRAINT [DF_AnnouncementCategories_IsActive] DEFAULT 1,
        [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_AnnouncementCategories_CreatedAt] DEFAULT SYSUTCDATETIME(),
        [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_AnnouncementCategories_UpdatedAt] DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.Announcements', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Announcements](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Announcements] PRIMARY KEY,
        [Title] nvarchar(250) NOT NULL,
        [Summary] nvarchar(700) NOT NULL CONSTRAINT [DF_Announcements_Summary] DEFAULT N'',
        [Body] nvarchar(max) NOT NULL,
        [CategoryId] int NOT NULL,
        [StartAtUtc] datetime2 NOT NULL,
        [EndAtUtc] datetime2 NOT NULL,
        [Priority] nvarchar(20) NOT NULL CONSTRAINT [DF_Announcements_Priority] DEFAULT N'normal',
        [IsPinned] bit NOT NULL CONSTRAINT [DF_Announcements_IsPinned] DEFAULT 0,
        [IsActive] bit NOT NULL CONSTRAINT [DF_Announcements_IsActive] DEFAULT 1,
        [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_Announcements_CreatedAt] DEFAULT SYSUTCDATETIME(),
        [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_Announcements_UpdatedAt] DEFAULT SYSUTCDATETIME()
    );
END;

IF NOT EXISTS(
    SELECT 1 FROM sys.indexes
    WHERE name=N'IX_AnnouncementCategories_Title'
      AND object_id=OBJECT_ID(N'dbo.AnnouncementCategories'))
    CREATE UNIQUE INDEX [IX_AnnouncementCategories_Title] ON [dbo].[AnnouncementCategories]([Title]);

IF NOT EXISTS(
    SELECT 1 FROM sys.indexes
    WHERE name=N'IX_Announcements_ActiveDates'
      AND object_id=OBJECT_ID(N'dbo.Announcements'))
    CREATE INDEX [IX_Announcements_ActiveDates]
        ON [dbo].[Announcements]([IsActive],[StartAtUtc],[EndAtUtc]);

IF OBJECT_ID(N'dbo.Announcements', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.AnnouncementCategories', N'U') IS NOT NULL
AND NOT EXISTS(
    SELECT 1 FROM sys.foreign_keys
    WHERE name=N'FK_Announcements_AnnouncementCategories_CategoryId'
      AND parent_object_id=OBJECT_ID(N'dbo.Announcements'))
BEGIN
    ALTER TABLE [dbo].[Announcements]
    ADD CONSTRAINT [FK_Announcements_AnnouncementCategories_CategoryId]
    FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[AnnouncementCategories]([Id]);
END;
";
        await db.Database.ExecuteSqlRawAsync(sql);
    }


    private static async Task EnsureEmployeePermissionsSchemaAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'dbo.EmployeePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeePermissions(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmployeePermissions PRIMARY KEY,
        EmployeeId int NOT NULL,
        PermissionId int NOT NULL,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_EmployeePermissions_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_EmployeePermissions_Employees FOREIGN KEY(EmployeeId) REFERENCES dbo.Employees(Id) ON DELETE CASCADE,
        CONSTRAINT FK_EmployeePermissions_Permissions FOREIGN KEY(PermissionId) REFERENCES dbo.Permissions(Id) ON DELETE CASCADE
    );
END;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_EmployeePermissions_Employee_Permission' AND object_id=OBJECT_ID(N'dbo.EmployeePermissions'))
    CREATE UNIQUE INDEX UX_EmployeePermissions_Employee_Permission ON dbo.EmployeePermissions(EmployeeId,PermissionId);";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureAuditLogSchemaAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs(
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        EmployeeId int NULL,
        Action nvarchar(100) NOT NULL,
        EntityName nvarchar(100) NOT NULL,
        EntityId nvarchar(200) NULL,
        Description nvarchar(2000) NULL,
        IpAddress nvarchar(64) NULL,
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT SYSUTCDATETIME()
    );
END;

IF COL_LENGTH(N'dbo.AuditLogs', N'AdminUserId') IS NULL ALTER TABLE dbo.AuditLogs ADD AdminUserId int NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'UserName') IS NULL ALTER TABLE dbo.AuditLogs ADD UserName nvarchar(200) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'UserType') IS NULL ALTER TABLE dbo.AuditLogs ADD UserType nvarchar(30) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'HttpMethod') IS NULL ALTER TABLE dbo.AuditLogs ADD HttpMethod nvarchar(10) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'RequestPath') IS NULL ALTER TABLE dbo.AuditLogs ADD RequestPath nvarchar(500) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'Controller') IS NULL ALTER TABLE dbo.AuditLogs ADD Controller nvarchar(100) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'ActionName') IS NULL ALTER TABLE dbo.AuditLogs ADD ActionName nvarchar(100) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'StatusCode') IS NULL ALTER TABLE dbo.AuditLogs ADD StatusCode int NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'DurationMs') IS NULL ALTER TABLE dbo.AuditLogs ADD DurationMs bigint NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'Category') IS NULL ALTER TABLE dbo.AuditLogs ADD Category nvarchar(50) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'CorrelationId') IS NULL ALTER TABLE dbo.AuditLogs ADD CorrelationId nvarchar(100) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'UserAgent') IS NULL ALTER TABLE dbo.AuditLogs ADD UserAgent nvarchar(500) NULL;
IF COL_LENGTH(N'dbo.AuditLogs', N'IsSuccess') IS NULL ALTER TABLE dbo.AuditLogs ADD IsSuccess bit NULL;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AuditLogs_CreatedAt' AND object_id=OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs(CreatedAt);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AuditLogs_Employee_CreatedAt' AND object_id=OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_Employee_CreatedAt ON dbo.AuditLogs(EmployeeId, CreatedAt);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AuditLogs_UserName_CreatedAt' AND object_id=OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_UserName_CreatedAt ON dbo.AuditLogs(UserName, CreatedAt);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AuditLogs_Category_CreatedAt' AND object_id=OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_Category_CreatedAt ON dbo.AuditLogs(Category, CreatedAt);
";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureAdminTableAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'[AdminUsers]', N'U') IS NULL
BEGIN
    CREATE TABLE [AdminUsers](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AdminUsers] PRIMARY KEY,
        [Username] nvarchar(100) NOT NULL,
        [PasswordHash] nvarchar(1000) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL CONSTRAINT [DF_AdminUsers_DisplayName] DEFAULT N'مدیر سامانه',
        [IsActive] bit NOT NULL CONSTRAINT [DF_AdminUsers_IsActive] DEFAULT 1,
        [MustChangePassword] bit NOT NULL CONSTRAINT [DF_AdminUsers_MustChangePassword] DEFAULT 1,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [LastLoginAt] datetime2 NULL
    );
END;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AdminUsers_Username')
    CREATE UNIQUE INDEX [IX_AdminUsers_Username] ON [AdminUsers]([Username]);
";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureAdminColumnsAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF COL_LENGTH(N'dbo.AdminUsers', N'Username') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [Username] nvarchar(100) NOT NULL CONSTRAINT [DF_AdminUsers_Username] DEFAULT N'';
IF COL_LENGTH(N'dbo.AdminUsers', N'PasswordHash') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [PasswordHash] nvarchar(1000) NOT NULL CONSTRAINT [DF_AdminUsers_PasswordHash] DEFAULT N'';
IF COL_LENGTH(N'dbo.AdminUsers', N'DisplayName') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [DisplayName] nvarchar(200) NOT NULL CONSTRAINT [DF_AdminUsers_DisplayName] DEFAULT N'مدیر سامانه';
IF COL_LENGTH(N'dbo.AdminUsers', N'IsActive') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_AdminUsers_IsActive] DEFAULT 1;
IF COL_LENGTH(N'dbo.AdminUsers', N'MustChangePassword') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [MustChangePassword] bit NOT NULL CONSTRAINT [DF_AdminUsers_MustChangePassword] DEFAULT 1;
IF COL_LENGTH(N'dbo.AdminUsers', N'CreatedAt') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_AdminUsers_CreatedAt] DEFAULT SYSUTCDATETIME();
IF COL_LENGTH(N'dbo.AdminUsers', N'UpdatedAt') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_AdminUsers_UpdatedAt] DEFAULT SYSUTCDATETIME();
IF COL_LENGTH(N'dbo.AdminUsers', N'LastLoginAt') IS NULL
    ALTER TABLE [dbo].[AdminUsers] ADD [LastLoginAt] datetime2 NULL;";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureRoleTablesAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Roles](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Roles] PRIMARY KEY,
        [Code] nvarchar(100) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_Roles_IsActive] DEFAULT 1,
        [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_Roles_CreatedAt] DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Permissions](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Permissions] PRIMARY KEY,
        [Code] nvarchar(100) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Module] nvarchar(100) NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[RolePermissions](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_RolePermissions] PRIMARY KEY,
        [RoleId] int NOT NULL,
        [PermissionId] int NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.EmployeeRoles', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[EmployeeRoles](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_EmployeeRoles] PRIMARY KEY,
        [EmployeeId] int NOT NULL,
        [RoleId] int NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.RoleOrganizationRanks', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[RoleOrganizationRanks](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_RoleOrganizationRanks] PRIMARY KEY,
        [RoleId] int NOT NULL,
        [RankType] nvarchar(100) NOT NULL
    );
END;";
        await db.Database.ExecuteSqlRawAsync(sql);

        const string indexes = @"
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Roles_Code' AND object_id=OBJECT_ID(N'dbo.Roles'))
    CREATE UNIQUE INDEX [IX_Roles_Code] ON [dbo].[Roles]([Code]);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Permissions_Code' AND object_id=OBJECT_ID(N'dbo.Permissions'))
    CREATE UNIQUE INDEX [IX_Permissions_Code] ON [dbo].[Permissions]([Code]);

IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NOT NULL
BEGIN
    ;WITH duplicates AS
    (
        SELECT [Id], ROW_NUMBER() OVER(PARTITION BY [RoleId],[PermissionId] ORDER BY [Id]) AS rn
        FROM [dbo].[RolePermissions]
    )
    DELETE FROM duplicates WHERE rn > 1;
END;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_RolePermissions_RoleId_PermissionId' AND object_id=OBJECT_ID(N'dbo.RolePermissions'))
    CREATE UNIQUE INDEX [IX_RolePermissions_RoleId_PermissionId] ON [dbo].[RolePermissions]([RoleId],[PermissionId]);

IF OBJECT_ID(N'dbo.EmployeeRoles', N'U') IS NOT NULL
BEGIN
    ;WITH duplicates AS
    (
        SELECT [Id], ROW_NUMBER() OVER(PARTITION BY [EmployeeId],[RoleId] ORDER BY [Id]) AS rn
        FROM [dbo].[EmployeeRoles]
    )
    DELETE FROM duplicates WHERE rn > 1;
END;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_EmployeeRoles_EmployeeId_RoleId' AND object_id=OBJECT_ID(N'dbo.EmployeeRoles'))
    CREATE UNIQUE INDEX [IX_EmployeeRoles_EmployeeId_RoleId] ON [dbo].[EmployeeRoles]([EmployeeId],[RoleId]);
IF OBJECT_ID(N'dbo.RoleOrganizationRanks', N'U') IS NOT NULL
BEGIN
    ;WITH duplicates AS
    (
        SELECT [Id], ROW_NUMBER() OVER(PARTITION BY [RoleId],[RankType] ORDER BY [Id]) AS rn
        FROM [dbo].[RoleOrganizationRanks]
    )
    DELETE FROM duplicates WHERE rn > 1;
END;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_RoleOrganizationRanks_RoleId_RankType' AND object_id=OBJECT_ID(N'dbo.RoleOrganizationRanks'))
    CREATE UNIQUE INDEX [IX_RoleOrganizationRanks_RoleId_RankType] ON [dbo].[RoleOrganizationRanks]([RoleId],[RankType]);";
        await db.Database.ExecuteSqlRawAsync(indexes);

        const string relationships = @"
IF OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Permissions', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.RolePermissions', N'U') IS NOT NULL
BEGIN
    DELETE rp
    FROM [dbo].[RolePermissions] rp
    LEFT JOIN [dbo].[Roles] r ON r.[Id] = rp.[RoleId]
    LEFT JOIN [dbo].[Permissions] p ON p.[Id] = rp.[PermissionId]
    WHERE r.[Id] IS NULL OR p.[Id] IS NULL;

    IF NOT EXISTS(
        SELECT 1 FROM sys.foreign_keys
        WHERE name=N'FK_RolePermissions_Roles_RoleId'
          AND parent_object_id=OBJECT_ID(N'dbo.RolePermissions'))
        ALTER TABLE [dbo].[RolePermissions]
        ADD CONSTRAINT [FK_RolePermissions_Roles_RoleId]
        FOREIGN KEY ([RoleId]) REFERENCES [dbo].[Roles]([Id]) ON DELETE CASCADE;

    IF NOT EXISTS(
        SELECT 1 FROM sys.foreign_keys
        WHERE name=N'FK_RolePermissions_Permissions_PermissionId'
          AND parent_object_id=OBJECT_ID(N'dbo.RolePermissions'))
        ALTER TABLE [dbo].[RolePermissions]
        ADD CONSTRAINT [FK_RolePermissions_Permissions_PermissionId]
        FOREIGN KEY ([PermissionId]) REFERENCES [dbo].[Permissions]([Id]) ON DELETE CASCADE;
END;

IF OBJECT_ID(N'dbo.EmployeeRoles', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
BEGIN
    DELETE er
    FROM [dbo].[EmployeeRoles] er
    LEFT JOIN [dbo].[Employees] e ON e.[Id] = er.[EmployeeId]
    LEFT JOIN [dbo].[Roles] r ON r.[Id] = er.[RoleId]
    WHERE e.[Id] IS NULL OR r.[Id] IS NULL;

    IF NOT EXISTS(
        SELECT 1 FROM sys.foreign_keys
        WHERE name=N'FK_EmployeeRoles_Employees_EmployeeId'
          AND parent_object_id=OBJECT_ID(N'dbo.EmployeeRoles'))
        ALTER TABLE [dbo].[EmployeeRoles]
        ADD CONSTRAINT [FK_EmployeeRoles_Employees_EmployeeId]
        FOREIGN KEY ([EmployeeId]) REFERENCES [dbo].[Employees]([Id]) ON DELETE CASCADE;

    IF NOT EXISTS(
        SELECT 1 FROM sys.foreign_keys
        WHERE name=N'FK_EmployeeRoles_Roles_RoleId'
          AND parent_object_id=OBJECT_ID(N'dbo.EmployeeRoles'))
        ALTER TABLE [dbo].[EmployeeRoles]
        ADD CONSTRAINT [FK_EmployeeRoles_Roles_RoleId]
        FOREIGN KEY ([RoleId]) REFERENCES [dbo].[Roles]([Id]) ON DELETE CASCADE;
END;";
        await db.Database.ExecuteSqlRawAsync(relationships);
        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'dbo.RoleOrganizationRanks', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
BEGIN
    DELETE rr FROM [dbo].[RoleOrganizationRanks] rr
    LEFT JOIN [dbo].[Roles] r ON r.[Id] = rr.[RoleId]
    WHERE r.[Id] IS NULL;
    IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_RoleOrganizationRanks_Roles_RoleId' AND parent_object_id=OBJECT_ID(N'dbo.RoleOrganizationRanks'))
        ALTER TABLE [dbo].[RoleOrganizationRanks] ADD CONSTRAINT [FK_RoleOrganizationRanks_Roles_RoleId]
        FOREIGN KEY ([RoleId]) REFERENCES [dbo].[Roles]([Id]) ON DELETE CASCADE;
END;");
    }

    private static async Task EnsureSchemaAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF OBJECT_ID(N'[SystemSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [SystemSettings](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_SystemSettings] PRIMARY KEY,
        [ApplicationName] nvarchar(200) NOT NULL CONSTRAINT [DF_SystemSettings_ApplicationName] DEFAULT N'پورتال جامع منابع انسانی',
        [OrganizationName] nvarchar(300) NOT NULL CONSTRAINT [DF_SystemSettings_OrganizationName] DEFAULT N'',
        [ShortName] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_ShortName] DEFAULT N'HR',
        [Slogan] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_Slogan] DEFAULT N'',
        [FooterText] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_FooterText] DEFAULT N'',
        [Website] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_Website] DEFAULT N'',
        [Phone] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_Phone] DEFAULT N'',
        [Email] nvarchar(200) NOT NULL CONSTRAINT [DF_SystemSettings_Email] DEFAULT N'',
        [EconomicCode] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_EconomicCode] DEFAULT N'',
        [NationalId] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_NationalId] DEFAULT N'',
        [DefaultLanguage] nvarchar(50) NOT NULL CONSTRAINT [DF_SystemSettings_DefaultLanguage] DEFAULT N'fa-IR',
        [Calendar] nvarchar(50) NOT NULL CONSTRAINT [DF_SystemSettings_Calendar] DEFAULT N'Persian',
        [TimeZone] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_TimeZone] DEFAULT N'Asia/Tehran',
        [Theme] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_Theme] DEFAULT N'Indamin',
        [PrimaryColor] nvarchar(20) NOT NULL CONSTRAINT [DF_SystemSettings_PrimaryColor] DEFAULT N'#17324D',
        [SecondaryColor] nvarchar(20) NOT NULL CONSTRAINT [DF_SystemSettings_SecondaryColor] DEFAULT N'#6C757D',
        [LogoUrl] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_LogoUrl] DEFAULT N'/images/logo.png',
        [FaviconUrl] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_FaviconUrl] DEFAULT N'',
        [ItemsPerPage] int NOT NULL CONSTRAINT [DF_SystemSettings_ItemsPerPage] DEFAULT 20,
        [EnableAuditLog] bit NOT NULL CONSTRAINT [DF_SystemSettings_EnableAuditLog] DEFAULT 1,
        [MaintenanceMode] bit NOT NULL CONSTRAINT [DF_SystemSettings_MaintenanceMode] DEFAULT 0,
        [MaintenanceMessage] nvarchar(1000) NOT NULL CONSTRAINT [DF_SystemSettings_MaintenanceMessage] DEFAULT N'سامانه در حال بروزرسانی است.',
        [AllowUserSelfService] bit NOT NULL CONSTRAINT [DF_SystemSettings_AllowUserSelfService] DEFAULT 1,
        [UpdatedAt] datetime2 NOT NULL
    );
END;

IF OBJECT_ID(N'[OtpSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [OtpSettings](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OtpSettings] PRIMARY KEY,
        [Length] int NOT NULL CONSTRAINT [DF_OtpSettings_Length] DEFAULT 5,
        [ValiditySeconds] int NOT NULL CONSTRAINT [DF_OtpSettings_ValiditySeconds] DEFAULT 120,
        [MaxAttempts] int NOT NULL CONSTRAINT [DF_OtpSettings_MaxAttempts] DEFAULT 5,
        [Enabled] bit NOT NULL CONSTRAINT [DF_OtpSettings_Enabled] DEFAULT 1
    );
END;

IF OBJECT_ID(N'[SmsSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [SmsSettings](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_SmsSettings] PRIMARY KEY,
        [Enabled] bit NOT NULL CONSTRAINT [DF_SmsSettings_Enabled] DEFAULT 0,
        [Endpoint] nvarchar(2000) NOT NULL CONSTRAINT [DF_SmsSettings_Endpoint] DEFAULT N'',
        [Method] nvarchar(20) NOT NULL CONSTRAINT [DF_SmsSettings_Method] DEFAULT N'POST',
        [Format] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_Format] DEFAULT N'json',
        [AuthMode] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_AuthMode] DEFAULT N'header',
        [ApiKeyName] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_ApiKeyName] DEFAULT N'Api-Key',
        [ApiKey] nvarchar(1000) NOT NULL CONSTRAINT [DF_SmsSettings_ApiKey] DEFAULT N'',
        [SenderField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_SenderField] DEFAULT N'sender',
        [Sender] nvarchar(200) NOT NULL CONSTRAINT [DF_SmsSettings_Sender] DEFAULT N'',
        [RecipientField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_RecipientField] DEFAULT N'recipient',
        [RecipientMode] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_RecipientMode] DEFAULT N'scalar',
        [MessageField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_MessageField] DEFAULT N'message',
        [CodeField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_CodeField] DEFAULT N'code',
        [OtpParameterField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_OtpParameterField] DEFAULT N'code',
        [PatternCode] nvarchar(500) NOT NULL CONSTRAINT [DF_SmsSettings_PatternCode] DEFAULT N'',
        [NumberFormatField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_NumberFormatField] DEFAULT N'',
        [NumberFormat] nvarchar(200) NOT NULL CONSTRAINT [DF_SmsSettings_NumberFormat] DEFAULT N'',
        [StaticParams] nvarchar(max) NOT NULL CONSTRAINT [DF_SmsSettings_StaticParams] DEFAULT N'',
        [SuccessCodes] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_SuccessCodes] DEFAULT N'200-299',
        [Template] nvarchar(2000) NOT NULL CONSTRAINT [DF_SmsSettings_Template] DEFAULT (N'کاربر محترم، کد ورود شما: ' + NCHAR(123) + N'code' + NCHAR(125)),
        [TestRecipient] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_TestRecipient] DEFAULT N''
    );
END;

IF OBJECT_ID(N'[PayrollReportSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [PayrollReportSettings](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_PayrollReportSettings] PRIMARY KEY,
        [Enabled] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_Enabled] DEFAULT 1,
        [ReportUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUrl] DEFAULT N'',
        [ReportServerUrl] nvarchar(1000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportServerUrl] DEFAULT N'',
        [ReportPath] nvarchar(1000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPath] DEFAULT N'',
        [YearParameter] nvarchar(100) NOT NULL CONSTRAINT [DF_PayrollReportSettings_YearParameter] DEFAULT N'YearMonth',
        [PersonnelParameter] nvarchar(100) NOT NULL CONSTRAINT [DF_PayrollReportSettings_PersonnelParameter] DEFAULT N'PersonnelNo',
        [ReportFormat] nvarchar(50) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportFormat] DEFAULT N'PDF',
        [ReportAuthentication] nvarchar(30) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportAuthentication] DEFAULT N'forms',
        [ReportUsername] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUsername] DEFAULT N'',
        [ReportDomain] nvarchar(200) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportDomain] DEFAULT N'',
        [ReportLoginUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportLoginUrl] DEFAULT N'',
        [ReportUsernameField] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUsernameField] DEFAULT N'',
        [ReportPasswordField] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPasswordField] DEFAULT N'',
        [ReportPasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPasswordProtected] DEFAULT N'',
        [UseIntegratedSecurity] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_UseIntegratedSecurity] DEFAULT 0
    );
END;

IF COL_LENGTH(N'SystemSettings', N'ApplicationName') IS NULL ALTER TABLE [SystemSettings] ADD [ApplicationName] nvarchar(200) NOT NULL CONSTRAINT [DF_SystemSettings_ApplicationName] DEFAULT N'پورتال جامع منابع انسانی';
IF COL_LENGTH(N'SystemSettings', N'OrganizationName') IS NULL ALTER TABLE [SystemSettings] ADD [OrganizationName] nvarchar(300) NOT NULL CONSTRAINT [DF_SystemSettings_OrganizationName] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'ShortName') IS NULL ALTER TABLE [SystemSettings] ADD [ShortName] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_ShortName] DEFAULT N'HR';
IF COL_LENGTH(N'SystemSettings', N'Slogan') IS NULL ALTER TABLE [SystemSettings] ADD [Slogan] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_Slogan] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'FooterText') IS NULL ALTER TABLE [SystemSettings] ADD [FooterText] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_FooterText] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'Website') IS NULL ALTER TABLE [SystemSettings] ADD [Website] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_Website] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'Phone') IS NULL ALTER TABLE [SystemSettings] ADD [Phone] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_Phone] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'Email') IS NULL ALTER TABLE [SystemSettings] ADD [Email] nvarchar(200) NOT NULL CONSTRAINT [DF_SystemSettings_Email] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'EconomicCode') IS NULL ALTER TABLE [SystemSettings] ADD [EconomicCode] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_EconomicCode] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'NationalId') IS NULL ALTER TABLE [SystemSettings] ADD [NationalId] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_NationalId] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'DefaultLanguage') IS NULL ALTER TABLE [SystemSettings] ADD [DefaultLanguage] nvarchar(50) NOT NULL CONSTRAINT [DF_SystemSettings_DefaultLanguage] DEFAULT N'fa-IR';
IF COL_LENGTH(N'SystemSettings', N'Calendar') IS NULL ALTER TABLE [SystemSettings] ADD [Calendar] nvarchar(50) NOT NULL CONSTRAINT [DF_SystemSettings_Calendar] DEFAULT N'Persian';
IF COL_LENGTH(N'SystemSettings', N'TimeZone') IS NULL ALTER TABLE [SystemSettings] ADD [TimeZone] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_TimeZone] DEFAULT N'Asia/Tehran';
IF COL_LENGTH(N'SystemSettings', N'Theme') IS NULL ALTER TABLE [SystemSettings] ADD [Theme] nvarchar(100) NOT NULL CONSTRAINT [DF_SystemSettings_Theme] DEFAULT N'Indamin';
IF COL_LENGTH(N'SystemSettings', N'PrimaryColor') IS NULL ALTER TABLE [SystemSettings] ADD [PrimaryColor] nvarchar(20) NOT NULL CONSTRAINT [DF_SystemSettings_PrimaryColor] DEFAULT N'#17324D';
IF COL_LENGTH(N'SystemSettings', N'SecondaryColor') IS NULL ALTER TABLE [SystemSettings] ADD [SecondaryColor] nvarchar(20) NOT NULL CONSTRAINT [DF_SystemSettings_SecondaryColor] DEFAULT N'#6C757D';
IF COL_LENGTH(N'SystemSettings', N'LogoUrl') IS NULL ALTER TABLE [SystemSettings] ADD [LogoUrl] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_LogoUrl] DEFAULT N'/images/logo.png';
IF COL_LENGTH(N'SystemSettings', N'FaviconUrl') IS NULL ALTER TABLE [SystemSettings] ADD [FaviconUrl] nvarchar(500) NOT NULL CONSTRAINT [DF_SystemSettings_FaviconUrl] DEFAULT N'';
IF COL_LENGTH(N'SystemSettings', N'ItemsPerPage') IS NULL ALTER TABLE [SystemSettings] ADD [ItemsPerPage] int NOT NULL CONSTRAINT [DF_SystemSettings_ItemsPerPage] DEFAULT 20;
IF COL_LENGTH(N'SystemSettings', N'EnableAuditLog') IS NULL ALTER TABLE [SystemSettings] ADD [EnableAuditLog] bit NOT NULL CONSTRAINT [DF_SystemSettings_EnableAuditLog] DEFAULT 1;
IF COL_LENGTH(N'SystemSettings', N'MaintenanceMode') IS NULL ALTER TABLE [SystemSettings] ADD [MaintenanceMode] bit NOT NULL CONSTRAINT [DF_SystemSettings_MaintenanceMode] DEFAULT 0;
IF COL_LENGTH(N'SystemSettings', N'MaintenanceMessage') IS NULL ALTER TABLE [SystemSettings] ADD [MaintenanceMessage] nvarchar(1000) NOT NULL CONSTRAINT [DF_SystemSettings_MaintenanceMessage] DEFAULT N'سامانه در حال بروزرسانی است.';
IF COL_LENGTH(N'SystemSettings', N'AllowUserSelfService') IS NULL ALTER TABLE [SystemSettings] ADD [AllowUserSelfService] bit NOT NULL CONSTRAINT [DF_SystemSettings_AllowUserSelfService] DEFAULT 1;
IF COL_LENGTH(N'SystemSettings', N'UpdatedAt') IS NULL ALTER TABLE [SystemSettings] ADD [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_SystemSettings_UpdatedAt] DEFAULT SYSUTCDATETIME();

IF COL_LENGTH(N'OtpSettings', N'Length') IS NULL ALTER TABLE [OtpSettings] ADD [Length] int NOT NULL CONSTRAINT [DF_OtpSettings_Length] DEFAULT 5;
IF COL_LENGTH(N'OtpSettings', N'ValiditySeconds') IS NULL ALTER TABLE [OtpSettings] ADD [ValiditySeconds] int NOT NULL CONSTRAINT [DF_OtpSettings_ValiditySeconds] DEFAULT 120;
IF COL_LENGTH(N'OtpSettings', N'MaxAttempts') IS NULL ALTER TABLE [OtpSettings] ADD [MaxAttempts] int NOT NULL CONSTRAINT [DF_OtpSettings_MaxAttempts] DEFAULT 5;
IF COL_LENGTH(N'OtpSettings', N'Enabled') IS NULL ALTER TABLE [OtpSettings] ADD [Enabled] bit NOT NULL CONSTRAINT [DF_OtpSettings_Enabled] DEFAULT 1;

IF COL_LENGTH(N'dbo.SmsSettings', N'Enabled') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Enabled] bit NOT NULL CONSTRAINT [DF_SmsSettings_Enabled] DEFAULT 0;
IF COL_LENGTH(N'dbo.SmsSettings', N'Endpoint') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Endpoint] nvarchar(2000) NOT NULL CONSTRAINT [DF_SmsSettings_Endpoint] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'Method') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Method] nvarchar(20) NOT NULL CONSTRAINT [DF_SmsSettings_Method] DEFAULT N'POST';
IF COL_LENGTH(N'dbo.SmsSettings', N'Format') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Format] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_Format] DEFAULT N'json';
IF COL_LENGTH(N'dbo.SmsSettings', N'AuthMode') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [AuthMode] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_AuthMode] DEFAULT N'header';
IF COL_LENGTH(N'dbo.SmsSettings', N'ApiKeyName') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [ApiKeyName] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_ApiKeyName] DEFAULT N'Api-Key';
IF COL_LENGTH(N'dbo.SmsSettings', N'ApiKey') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [ApiKey] nvarchar(1000) NOT NULL CONSTRAINT [DF_SmsSettings_ApiKey] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'SenderField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [SenderField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_SenderField] DEFAULT N'sender';
IF COL_LENGTH(N'dbo.SmsSettings', N'Sender') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Sender] nvarchar(200) NOT NULL CONSTRAINT [DF_SmsSettings_Sender] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'RecipientField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [RecipientField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_RecipientField] DEFAULT N'recipient';
IF COL_LENGTH(N'dbo.SmsSettings', N'RecipientMode') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [RecipientMode] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_RecipientMode] DEFAULT N'scalar';
IF COL_LENGTH(N'dbo.SmsSettings', N'MessageField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [MessageField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_MessageField] DEFAULT N'message';
IF COL_LENGTH(N'dbo.SmsSettings', N'CodeField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [CodeField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_CodeField] DEFAULT N'code';
IF COL_LENGTH(N'dbo.SmsSettings', N'OtpParameterField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [OtpParameterField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_OtpParameterField] DEFAULT N'code';
IF COL_LENGTH(N'dbo.SmsSettings', N'PatternCode') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [PatternCode] nvarchar(500) NOT NULL CONSTRAINT [DF_SmsSettings_PatternCode] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'NumberFormatField') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [NumberFormatField] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_NumberFormatField] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'NumberFormat') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [NumberFormat] nvarchar(200) NOT NULL CONSTRAINT [DF_SmsSettings_NumberFormat] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'StaticParams') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [StaticParams] nvarchar(max) NOT NULL CONSTRAINT [DF_SmsSettings_StaticParams] DEFAULT N'';
IF COL_LENGTH(N'dbo.SmsSettings', N'SuccessCodes') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [SuccessCodes] nvarchar(100) NOT NULL CONSTRAINT [DF_SmsSettings_SuccessCodes] DEFAULT N'200-299';
IF COL_LENGTH(N'dbo.SmsSettings', N'Template') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [Template] nvarchar(2000) NOT NULL CONSTRAINT [DF_SmsSettings_Template] DEFAULT (N'کاربر محترم، کد ورود شما: ' + NCHAR(123) + N'code' + NCHAR(125));
IF COL_LENGTH(N'dbo.SmsSettings', N'TestRecipient') IS NULL ALTER TABLE [dbo].[SmsSettings] ADD [TestRecipient] nvarchar(30) NOT NULL CONSTRAINT [DF_SmsSettings_TestRecipient] DEFAULT N'';

IF COL_LENGTH(N'dbo.Employees', N'Identifier') IS NULL ALTER TABLE [dbo].[Employees] ADD [Identifier] nvarchar(100) NOT NULL CONSTRAINT [DF_Employees_Identifier] DEFAULT N'';
IF COL_LENGTH(N'dbo.Employees', N'PersonalPasswordHash') IS NULL ALTER TABLE [dbo].[Employees] ADD [PersonalPasswordHash] nvarchar(1000) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'ContractEndDate') IS NULL ALTER TABLE [dbo].[Employees] ADD [ContractEndDate] date NULL CONSTRAINT [DF_Employees_ContractEndDate] DEFAULT ('2027-03-20');
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'OrganizationPositionId') IS NULL ALTER TABLE [dbo].[Employees] ADD [OrganizationPositionId] int NULL;
-- Additive, nullable employee profile columns. Existing production records are left untouched.
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'HireDate') IS NULL ALTER TABLE [dbo].[Employees] ADD [HireDate] date NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'BirthDate') IS NULL ALTER TABLE [dbo].[Employees] ADD [BirthDate] date NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'BirthCertificateNumber') IS NULL ALTER TABLE [dbo].[Employees] ADD [BirthCertificateNumber] nvarchar(30) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'BirthCertificateIssuePlace') IS NULL ALTER TABLE [dbo].[Employees] ADD [BirthCertificateIssuePlace] nvarchar(150) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'Address') IS NULL ALTER TABLE [dbo].[Employees] ADD [Address] nvarchar(1000) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'MilitaryServiceStatus') IS NULL ALTER TABLE [dbo].[Employees] ADD [MilitaryServiceStatus] nvarchar(30) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'MaritalStatus') IS NULL ALTER TABLE [dbo].[Employees] ADD [MaritalStatus] nvarchar(20) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'ChildrenCount') IS NULL ALTER TABLE [dbo].[Employees] ADD [ChildrenCount] int NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'InsuranceNumber') IS NULL ALTER TABLE [dbo].[Employees] ADD [InsuranceNumber] nvarchar(50) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'Skill') IS NULL ALTER TABLE [dbo].[Employees] ADD [Skill] nvarchar(1000) NULL;
IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Employees', N'JobType') IS NULL ALTER TABLE [dbo].[Employees] ADD [JobType] nvarchar(100) NULL;

IF COL_LENGTH(N'PayrollReportSettings', N'Enabled') IS NULL ALTER TABLE [PayrollReportSettings] ADD [Enabled] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_Enabled] DEFAULT 1;
IF COL_LENGTH(N'PayrollReportSettings', N'ReportUrl') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUrl] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportServerUrl') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportServerUrl] nvarchar(1000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportServerUrl] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportPath') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportPath] nvarchar(1000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPath] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'YearParameter') IS NULL ALTER TABLE [PayrollReportSettings] ADD [YearParameter] nvarchar(100) NOT NULL CONSTRAINT [DF_PayrollReportSettings_YearParameter] DEFAULT N'YearMonth';
IF COL_LENGTH(N'PayrollReportSettings', N'PersonnelParameter') IS NULL ALTER TABLE [PayrollReportSettings] ADD [PersonnelParameter] nvarchar(100) NOT NULL CONSTRAINT [DF_PayrollReportSettings_PersonnelParameter] DEFAULT N'PersonnelNo';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportFormat') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportFormat] nvarchar(50) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportFormat] DEFAULT N'PDF';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportAuthentication') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportAuthentication] nvarchar(30) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportAuthentication] DEFAULT N'forms';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportUsername') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportUsername] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUsername] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportDomain') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportDomain] nvarchar(200) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportDomain] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportLoginUrl') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportLoginUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportLoginUrl] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportUsernameField') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportUsernameField] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportUsernameField] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportPasswordField') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportPasswordField] nvarchar(300) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPasswordField] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'ReportPasswordProtected') IS NULL ALTER TABLE [PayrollReportSettings] ADD [ReportPasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_PayrollReportSettings_ReportPasswordProtected] DEFAULT N'';
IF COL_LENGTH(N'PayrollReportSettings', N'UseIntegratedSecurity') IS NULL ALTER TABLE [PayrollReportSettings] ADD [UseIntegratedSecurity] bit NOT NULL CONSTRAINT [DF_PayrollReportSettings_UseIntegratedSecurity] DEFAULT 0;

IF OBJECT_ID(N'[PersonnelOrderReportSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [PersonnelOrderReportSettings](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_PersonnelOrderReportSettings] PRIMARY KEY,
        [Enabled] bit NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_Enabled] DEFAULT 1,
        [ReportUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUrl] DEFAULT N'',
        [ReportServerUrl] nvarchar(1000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportServerUrl] DEFAULT N'',
        [ReportPath] nvarchar(1000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPath] DEFAULT N'',
        [OrderIdParameter] nvarchar(200) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_OrderIdParameter] DEFAULT N'PersonnelOrderId',
        [ReportFormat] nvarchar(50) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportFormat] DEFAULT N'PDF',
        [ReportAuthentication] nvarchar(30) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportAuthentication] DEFAULT N'windows',
        [ReportUsername] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUsername] DEFAULT N'',
        [ReportDomain] nvarchar(200) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportDomain] DEFAULT N'',
        [ReportLoginUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportLoginUrl] DEFAULT N'',
        [ReportUsernameField] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUsernameField] DEFAULT N'',
        [ReportPasswordField] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPasswordField] DEFAULT N'',
        [ReportPasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPasswordProtected] DEFAULT N'',
        [UseIntegratedSecurity] bit NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_UseIntegratedSecurity] DEFAULT 1
    );
END;

IF OBJECT_ID(N'[InputQueries]', N'U') IS NULL
BEGIN
    CREATE TABLE [InputQueries](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_InputQueries] PRIMARY KEY,
        [Title] nvarchar(200) NOT NULL,
        [SqlText] nvarchar(max) NOT NULL,
        [ServerInstance] nvarchar(300) NOT NULL,
        [DatabaseName] nvarchar(200) NOT NULL,
        [AuthenticationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_InputQueries_AuthenticationMode] DEFAULT N'sql',
        [Username] nvarchar(300) NOT NULL CONSTRAINT [DF_InputQueries_Username] DEFAULT N'',
        [PasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_InputQueries_PasswordProtected] DEFAULT N'',
        [Encrypt] bit NOT NULL CONSTRAINT [DF_InputQueries_Encrypt] DEFAULT 0,
        [TrustServerCertificate] bit NOT NULL CONSTRAINT [DF_InputQueries_TrustServerCertificate] DEFAULT 1,
        [Enabled] bit NOT NULL CONSTRAINT [DF_InputQueries_Enabled] DEFAULT 1,
        [CommandTimeoutSeconds] int NOT NULL CONSTRAINT [DF_InputQueries_CommandTimeoutSeconds] DEFAULT 30,
        [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InputQueries_CreatedAt] DEFAULT SYSUTCDATETIME(),
        [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_InputQueries_UpdatedAt] DEFAULT SYSUTCDATETIME()
    );
END;

IF COL_LENGTH(N'dbo.InputQueries', N'Title') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [Title] nvarchar(200) NOT NULL CONSTRAINT [DF_InputQueries_Title] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'SqlText') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [SqlText] nvarchar(max) NOT NULL CONSTRAINT [DF_InputQueries_SqlText] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'ServerInstance') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [ServerInstance] nvarchar(300) NOT NULL CONSTRAINT [DF_InputQueries_ServerInstance] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'DatabaseName') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [DatabaseName] nvarchar(200) NOT NULL CONSTRAINT [DF_InputQueries_DatabaseName] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'AuthenticationMode') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [AuthenticationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_InputQueries_AuthenticationMode] DEFAULT N'sql';
IF COL_LENGTH(N'dbo.InputQueries', N'Username') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [Username] nvarchar(300) NOT NULL CONSTRAINT [DF_InputQueries_Username] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'PasswordProtected') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [PasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_InputQueries_PasswordProtected] DEFAULT N'';
IF COL_LENGTH(N'dbo.InputQueries', N'Encrypt') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [Encrypt] bit NOT NULL CONSTRAINT [DF_InputQueries_Encrypt] DEFAULT 0;
IF COL_LENGTH(N'dbo.InputQueries', N'TrustServerCertificate') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [TrustServerCertificate] bit NOT NULL CONSTRAINT [DF_InputQueries_TrustServerCertificate] DEFAULT 1;
IF COL_LENGTH(N'dbo.InputQueries', N'Enabled') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [Enabled] bit NOT NULL CONSTRAINT [DF_InputQueries_Enabled] DEFAULT 1;
IF COL_LENGTH(N'dbo.InputQueries', N'CommandTimeoutSeconds') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [CommandTimeoutSeconds] int NOT NULL CONSTRAINT [DF_InputQueries_CommandTimeoutSeconds] DEFAULT 30;
IF COL_LENGTH(N'dbo.InputQueries', N'CreatedAt') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InputQueries_CreatedAt] DEFAULT SYSUTCDATETIME();
IF COL_LENGTH(N'dbo.InputQueries', N'UpdatedAt') IS NULL ALTER TABLE [dbo].[InputQueries] ADD [UpdatedAt] datetime2 NOT NULL CONSTRAINT [DF_InputQueries_UpdatedAt] DEFAULT SYSUTCDATETIME();

IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'Enabled') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [Enabled] bit NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_Enabled] DEFAULT 1;
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportUrl') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUrl] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportServerUrl') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportServerUrl] nvarchar(1000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportServerUrl] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportPath') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportPath] nvarchar(1000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPath] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'OrderIdParameter') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [OrderIdParameter] nvarchar(200) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_OrderIdParameter] DEFAULT N'PersonnelOrderId';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportFormat') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportFormat] nvarchar(50) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportFormat] DEFAULT N'PDF';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportAuthentication') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportAuthentication] nvarchar(30) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportAuthentication] DEFAULT N'windows';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportUsername') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportUsername] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUsername] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportDomain') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportDomain] nvarchar(200) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportDomain] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportLoginUrl') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportLoginUrl] nvarchar(2000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportLoginUrl] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportUsernameField') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportUsernameField] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportUsernameField] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportPasswordField') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportPasswordField] nvarchar(300) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPasswordField] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'ReportPasswordProtected') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [ReportPasswordProtected] nvarchar(4000) NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_ReportPasswordProtected] DEFAULT N'';
IF COL_LENGTH(N'dbo.PersonnelOrderReportSettings', N'UseIntegratedSecurity') IS NULL ALTER TABLE [dbo].[PersonnelOrderReportSettings] ADD [UseIntegratedSecurity] bit NOT NULL CONSTRAINT [DF_PersonnelOrderReportSettings_UseIntegratedSecurity] DEFAULT 1;

IF OBJECT_ID(N'[Employees]', N'U') IS NULL
BEGIN
    CREATE TABLE [Employees](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Employees] PRIMARY KEY,
        [PersonnelNumber] nvarchar(50) NOT NULL,
        [NationalId] nvarchar(20) NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(150) NOT NULL,
        [Mobile] nvarchar(30) NOT NULL,
        [Gender] nvarchar(20) NOT NULL,
        [Identifier] nvarchar(100) NOT NULL CONSTRAINT [DF_Employees_Identifier] DEFAULT N'',
        [OrganizationUnitId] int NULL,
        [OrganizationDepartmentId] int NULL,
        [OrganizationSectionId] int NULL,
        [OrganizationPositionId] int NULL,
        [PositionTitle] nvarchar(300) NULL,
        [EmploymentType] nvarchar(100) NULL,
        [ContractEndDate] date NULL CONSTRAINT [DF_Employees_ContractEndDate] DEFAULT ('2027-03-20'),
        [HireDate] date NULL,
        [BirthDate] date NULL,
        [BirthCertificateNumber] nvarchar(30) NULL,
        [BirthCertificateIssuePlace] nvarchar(150) NULL,
        [Address] nvarchar(1000) NULL,
        [MilitaryServiceStatus] nvarchar(30) NULL,
        [MaritalStatus] nvarchar(20) NULL,
        [ChildrenCount] int NULL,
        [InsuranceNumber] nvarchar(50) NULL,
        [Skill] nvarchar(1000) NULL,
        [JobType] nvarchar(100) NULL,
        [Email] nvarchar(200) NULL,
        [FatherName] nvarchar(100) NULL,
        [Status] nvarchar(50) NOT NULL CONSTRAINT [DF_Employees_Status] DEFAULT N'فعال',
        [IsSystemUser] bit NOT NULL CONSTRAINT [DF_Employees_IsSystemUser] DEFAULT 1,
        [PersonalPasswordHash] nvarchar(1000) NULL,
        [IsSystemAdministrator] bit NOT NULL CONSTRAINT [DF_Employees_IsSystemAdministrator] DEFAULT 0,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL
    );
END;

IF OBJECT_ID(N'[OrganizationStructureRevisions]', N'U') IS NULL
BEGIN
    CREATE TABLE [OrganizationStructureRevisions](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OrganizationStructureRevisions] PRIMARY KEY,
        [RevisionCode] nvarchar(100) NOT NULL,
        [EffectiveDate] date NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Notes] nvarchar(max) NULL,
        [IsFinalized] bit NOT NULL,
        [FinalizedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL
    );
END;

IF OBJECT_ID(N'[OrganizationNodes]', N'U') IS NULL
BEGIN
    CREATE TABLE [OrganizationNodes](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OrganizationNodes] PRIMARY KEY,
        [OrganizationStructureRevisionId] int NOT NULL,
        [ParentId] int NULL,
        [Code] nvarchar(100) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [RankType] nvarchar(50) NOT NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_OrganizationNodes_SortOrder] DEFAULT 0,
        [IsActive] bit NOT NULL CONSTRAINT [DF_OrganizationNodes_IsActive] DEFAULT 1,
        [Notes] nvarchar(max) NULL
    );
END;

IF OBJECT_ID(N'[OrganizationChanges]', N'U') IS NULL
BEGIN
    CREATE TABLE [OrganizationChanges](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OrganizationChanges] PRIMARY KEY,
        [OrganizationStructureRevisionId] int NOT NULL,
        [ChangeType] nvarchar(100) NOT NULL,
        [EntityCode] nvarchar(100) NOT NULL,
        [Description] nvarchar(1000) NOT NULL,
        [ChangedAt] datetime2 NOT NULL
    );
END;

IF OBJECT_ID(N'[OtpChallenges]', N'U') IS NULL
BEGIN
    CREATE TABLE [OtpChallenges](
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OtpChallenges] PRIMARY KEY,
        [EmployeeId] int NULL,
        [PersonnelNumber] nvarchar(50) NOT NULL,
        [Mobile] nvarchar(30) NOT NULL,
        [CodeHash] nvarchar(1000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [AttemptCount] int NOT NULL,
        [IsConsumed] bit NOT NULL,
        [SmsSent] bit NOT NULL,
        [SmsResponse] nvarchar(2000) NULL
    );
END;

IF OBJECT_ID(N'[AuditLogs]', N'U') IS NULL
BEGIN
    CREATE TABLE [AuditLogs](
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AuditLogs] PRIMARY KEY,
        [EmployeeId] int NULL,
        [Action] nvarchar(200) NOT NULL,
        [EntityName] nvarchar(200) NOT NULL,
        [EntityId] nvarchar(100) NULL,
        [Description] nvarchar(max) NULL,
        [IpAddress] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL
    );
END;

IF COL_LENGTH(N'dbo.Employees', N'PasswordLoginFailedAttempts') IS NULL
    ALTER TABLE [dbo].[Employees] ADD [PasswordLoginFailedAttempts] int NOT NULL CONSTRAINT [DF_Employees_PasswordLoginFailedAttempts] DEFAULT 0;
IF COL_LENGTH(N'dbo.Employees', N'PasswordLoginLockedUntilUtc') IS NULL
    ALTER TABLE [dbo].[Employees] ADD [PasswordLoginLockedUntilUtc] datetime2 NULL;
IF COL_LENGTH(N'dbo.Employees', N'PasswordLoginLastFailedAtUtc') IS NULL
    ALTER TABLE [dbo].[Employees] ADD [PasswordLoginLastFailedAtUtc] datetime2 NULL;

";
        // DDL is intentionally separated from data migration. SQL Server compiles a full batch
        // before execution; a later UPDATE referencing a newly-added column can otherwise fail
        // with "Invalid column name" and prevent the ALTER TABLE from running.
        await db.Database.ExecuteSqlRawAsync(sql);
        await MigrateLegacySmsAsync(db);
        await MigrateSmsProviderDefaultsAsync(db);
        await EnsureIndexesAsync(db);
    }

    private static async Task MigrateLegacySmsAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF COL_LENGTH(N'dbo.SmsSettings', N'ServiceUrl') IS NOT NULL
   AND COL_LENGTH(N'dbo.SmsSettings', N'Endpoint') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'UPDATE [dbo].[SmsSettings]
        SET [Endpoint]=[ServiceUrl]
        WHERE ISNULL([Endpoint],N'''')=N'''' AND ISNULL([ServiceUrl],N'''')<>N'''';';
END;

IF COL_LENGTH(N'dbo.SmsSettings', N'SenderNumber') IS NOT NULL
   AND COL_LENGTH(N'dbo.SmsSettings', N'Sender') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'UPDATE [dbo].[SmsSettings]
        SET [Sender]=[SenderNumber]
        WHERE ISNULL([Sender],N'''')=N'''' AND ISNULL([SenderNumber],N'''')<>N'''';';
END;

IF COL_LENGTH(N'dbo.SmsSettings', N'OtpTemplate') IS NOT NULL
   AND COL_LENGTH(N'dbo.SmsSettings', N'Template') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'UPDATE [dbo].[SmsSettings]
        SET [Template]=[OtpTemplate]
        WHERE ISNULL([Template],N'''')=N'''' AND ISNULL([OtpTemplate],N'''')<>N'''';';
END;";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task MigrateSmsProviderDefaultsAsync(HRPortalDbContext db)
    {
        const string sql = @"
-- IPPanel Edge pattern defaults
IF EXISTS(
    SELECT 1 FROM [dbo].[SmsSettings]
    WHERE LOWER(ISNULL([Endpoint],N'')) LIKE N'%ippanel%'
      AND LOWER(REPLACE(ISNULL([StaticParams],N''),N' ',N'')) LIKE N'%""sending_type"":""pattern""%'
)
BEGIN
    UPDATE [dbo].[SmsSettings]
    SET [RecipientField]=N'recipients'
    WHERE ISNULL([RecipientField],N'') IN (N'',N'recipient');

    UPDATE [dbo].[SmsSettings]
    SET [RecipientMode]=N'array'
    WHERE ISNULL([RecipientMode],N'') IN (N'',N'scalar');

    UPDATE [dbo].[SmsSettings]
    SET [SenderField]=N'from_number'
    WHERE ISNULL([SenderField],N'') IN (N'',N'sender');

    UPDATE [dbo].[SmsSettings]
    SET [ApiKeyName]=N'Authorization'
    WHERE ISNULL([ApiKeyName],N'') IN (N'',N'Api-Key');
END;

-- Faraz SMS pattern defaults
IF EXISTS(
    SELECT 1 FROM [dbo].[SmsSettings]
    WHERE LOWER(ISNULL([Endpoint],N'')) LIKE N'%api.iranpayamak.com%'
      AND LOWER(ISNULL([Endpoint],N'')) LIKE N'%/ws/v1/sms/pattern%'
)
BEGIN
    UPDATE [dbo].[SmsSettings]
    SET [RecipientField]=N'recipient'
    WHERE ISNULL([RecipientField],N'') IN (N'',N'recipients');

    UPDATE [dbo].[SmsSettings]
    SET [RecipientMode]=N'scalar'
    WHERE ISNULL([RecipientMode],N'') IN (N'',N'array');

    UPDATE [dbo].[SmsSettings]
    SET [SenderField]=N'line_number'
    WHERE ISNULL([SenderField],N'') IN (N'',N'sender',N'from_number');

    UPDATE [dbo].[SmsSettings]
    SET [ApiKeyName]=N'Api-Key'
    WHERE ISNULL([ApiKeyName],N'') IN (N'',N'Authorization');

    UPDATE [dbo].[SmsSettings]
    SET [NumberFormatField]=N'number_format'
    WHERE ISNULL([NumberFormatField],N'')=N'';

    UPDATE [dbo].[SmsSettings]
    SET [NumberFormat]=N'english'
    WHERE ISNULL([NumberFormat],N'') IN (N'',N'en');

    UPDATE [dbo].[SmsSettings]
    SET [CodeField]=N'code'
    WHERE ISNULL([CodeField],N'')=N'';

    UPDATE [dbo].[SmsSettings]
    SET [OtpParameterField]=N'code'
    WHERE ISNULL([OtpParameterField],N'')=N'';
END;";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task MigratePayrollReportDefaultsAsync(HRPortalDbContext db)
    {
        // Migrate only legacy/default values. Never overwrite credentials or
        // explicit administrator configuration already stored in the database.
        const string sql = @"
IF OBJECT_ID(N'dbo.PayrollReportSettings', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[PayrollReportSettings]
    SET [ReportFormat] = N'PDF'
    WHERE ISNULL([ReportFormat],N'') = N'';

    UPDATE [dbo].[PayrollReportSettings]
    SET [ReportAuthentication] = N'none'
    WHERE LOWER(ISNULL([ReportAuthentication],N'')) IN (N'',N'forms')
      AND ISNULL([ReportLoginUrl],N'') = N''
      AND ISNULL([ReportUsername],N'') = N''
      AND ISNULL([ReportPasswordProtected],N'') = N'';

    UPDATE [dbo].[PayrollReportSettings]
    SET [YearParameter] = N'IssueYearMonth'
    WHERE ISNULL([YearParameter],N'') IN (N'',N'YearMonth');

    UPDATE [dbo].[PayrollReportSettings]
    SET [PersonnelParameter] = N'EmployeeID'
    WHERE ISNULL([PersonnelParameter],N'') IN (N'',N'PersonnelNo');
END;";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureIndexesAsync(HRPortalDbContext db)
    {
        const string sql = @"
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_InputQueries_Title' AND object_id=OBJECT_ID(N'dbo.InputQueries'))
    CREATE UNIQUE INDEX [IX_InputQueries_Title] ON [dbo].[InputQueries]([Title]);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Employees_PersonnelNumber' AND object_id=OBJECT_ID(N'dbo.Employees'))
    CREATE UNIQUE INDEX [IX_Employees_PersonnelNumber] ON [dbo].[Employees]([PersonnelNumber]);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Employees_NationalId' AND object_id=OBJECT_ID(N'dbo.Employees'))
    CREATE UNIQUE INDEX [IX_Employees_NationalId] ON [dbo].[Employees]([NationalId]);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Employees_Identifier' AND object_id=OBJECT_ID(N'dbo.Employees'))
    CREATE UNIQUE INDEX [IX_Employees_Identifier] ON [dbo].[Employees]([Identifier]) WHERE [Identifier] <> N'';
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_OrganizationStructureRevisions_RevisionCode' AND object_id=OBJECT_ID(N'dbo.OrganizationStructureRevisions'))
    CREATE UNIQUE INDEX [IX_OrganizationStructureRevisions_RevisionCode] ON [dbo].[OrganizationStructureRevisions]([RevisionCode]);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_OrganizationNodes_Revision_Code' AND object_id=OBJECT_ID(N'dbo.OrganizationNodes'))
    CREATE UNIQUE INDEX [IX_OrganizationNodes_Revision_Code] ON [dbo].[OrganizationNodes]([OrganizationStructureRevisionId],[Code]);
IF OBJECT_ID(N'dbo.OrganizationNodes', N'U') IS NOT NULL
AND NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_OrganizationNodes_OneCEOPerRevision' AND object_id=OBJECT_ID(N'dbo.OrganizationNodes'))
    CREATE UNIQUE INDEX [UX_OrganizationNodes_OneCEOPerRevision] ON [dbo].[OrganizationNodes]([OrganizationStructureRevisionId]) WHERE [RankType] = N'مدیرعامل';

IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.OrganizationNodes', N'U') IS NOT NULL
AND NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_Employees_OrganizationPosition')
    ALTER TABLE [dbo].[Employees] ADD CONSTRAINT [FK_Employees_OrganizationPosition]
    FOREIGN KEY([OrganizationPositionId]) REFERENCES [dbo].[OrganizationNodes]([Id]) ON DELETE NO ACTION;

IF OBJECT_ID(N'dbo.Employees', N'U') IS NOT NULL
AND NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_Employees_OrganizationPositionId' AND object_id=OBJECT_ID(N'dbo.Employees'))
    CREATE INDEX [IX_Employees_OrganizationPositionId] ON [dbo].[Employees]([OrganizationPositionId]);


IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_AuditLogs_CreatedAt' AND object_id=OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX [IX_AuditLogs_CreatedAt] ON [dbo].[AuditLogs]([CreatedAt]);";
        await db.Database.ExecuteSqlRawAsync(sql);
        await db.Database.ExecuteSqlRawAsync(@"
EXEC(N'CREATE OR ALTER TRIGGER [dbo].[TR_Employees_OnlyOneActiveCEO]
ON [dbo].[Employees]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF (
        SELECT COUNT_BIG(*)
        FROM [dbo].[Employees] e
        INNER JOIN [dbo].[OrganizationNodes] n ON n.[Id] = e.[OrganizationPositionId]
        WHERE e.[Status] = N''فعال'' AND n.[RankType] = N''مدیرعامل''
    ) > 1
    BEGIN
        THROW 51001, N''در میان کارکنان فعال، فقط یک نفر می‌تواند رده مدیرعامل داشته باشد.'', 1;
    END
END;');");
    }
}