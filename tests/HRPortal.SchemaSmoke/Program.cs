using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// SQL Server integration smoke test for a real legacy/partially upgraded HRPortal
// database. Uses a local ephemeral CI SQL Server; no production connection strings.
var password = Environment.GetEnvironmentVariable("HRPORTAL_SCHEMA_TEST_PASSWORD")
    ?? throw new InvalidOperationException("Set HRPORTAL_SCHEMA_TEST_PASSWORD for the isolated SQL Server test container.");
var masterString = new SqlConnectionStringBuilder
{
    DataSource = "127.0.0.1,1433",
    InitialCatalog = "master",
    UserID = "sa",
    Password = password,
    Encrypt = true,
    TrustServerCertificate = true,
    ConnectTimeout = 3
}.ConnectionString;

await using var master = new SqlConnection(masterString);
Exception? lastConnectionError = null;
for (var attempt = 0; attempt < 45; attempt++)
{
    try { await master.OpenAsync(); break; }
    catch (SqlException ex) { lastConnectionError = ex; await Task.Delay(2000); }
}
if (master.State != System.Data.ConnectionState.Open)
    throw new InvalidOperationException("The SQL Server integration test container did not become ready.", lastConnectionError);

foreach (var fixture in new[] { "HRPortal_SchemaLegacy_Test", "HRPortal_SchemaPartial_Test" })
{
    try
    {
        await Execute(master, $"IF DB_ID(N'{fixture}') IS NOT NULL BEGIN ALTER DATABASE [{fixture}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{fixture}]; END");
        await Execute(master, $"CREATE DATABASE [{fixture}]");
        var builder = new SqlConnectionStringBuilder(masterString) { InitialCatalog = fixture };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await CreateLegacyFixture(connection);

        if (fixture.Contains("Partial"))
            await CreatePartiallyUpgradedFixture(connection);

        var options = new DbContextOptionsBuilder<HRPortalDbContext>()
            .UseSqlServer(builder.ConnectionString).Options;
        await using (var db = new HRPortalDbContext(options))
        {
            // Run twice to check both a legacy upgrade and repeatable startup.
            await MonthlyPerformanceSchemaInitializer.InitializeAsync(db);
            await MonthlyPerformanceSchemaInitializer.InitializeAsync(db);
            await OutsourcedServiceSchemaInitializer.InitializeAsync(db);
            await OutsourcedServiceSchemaInitializer.InitializeAsync(db);
            // The engineering-document archive schema must also upgrade old databases
            // and remain safe to execute on every subsequent application startup.
            await EngineeringDocumentSchemaInitializer.InitializeAsync(db);
            // Exercise the organizational-attitude schema on both legacy and partial
            // databases, including repeatable startup and the generated-data provenance columns.
            await OrganizationalAttitudeSchemaInitializer.InitializeAsync(db);
            await OrganizationalAttitudeSchemaInitializer.InitializeAsync(db);
            await VerifyOrganizationalAttitudeSchemaAsync(db);

            // Insert a document using the legacy publication shape after columns have
            // been added but before the repeatable migration/backfill pass.
            var legacyNode = new EngineeringDocumentNode { Title = "گره مستندات قدیمی", SortOrder = 10 };
            db.EngineeringDocumentNodes.Add(legacyNode);
            var legacyDocument = new EngineeringDocument
            {
                Node = legacyNode,
                TypeId = await db.EngineeringDocumentTypes.Where(x => x.Title == "نقشه مهندسی")
                    .Select(x => x.Id).FirstAsync(),
                Title = "سند قدیمی منتشرشده",
                DocumentNumber = "DWG-OLD-001",
                RevisionLabel = "A",
                PublishDate = new DateTime(2026, 11, 25),
                IsActive = true,
                Keywords = "مهاجرت",
                Description = "سند قدیمی برای آزمون backfill انتشار",
                CreatedByName = "آزمون CI",
                CreatedByPersonnelNumber = "TEST-OLD"
            };
            db.EngineeringDocuments.Add(legacyDocument);
            await db.SaveChangesAsync();
            db.EngineeringDocumentVersions.Add(new EngineeringDocumentVersion
            {
                EngineeringDocumentId = legacyDocument.Id,
                VersionNumber = 1,
                PdfContent = "%PDF-1.4\\n% legacy document\\n"u8.ToArray(),
                Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("%PDF-1.4\\n% legacy document\\n"u8.ToArray())),
                OriginalFileName = "legacy.pdf",
                ContentType = "application/pdf",
                FileSize = 256,
                IsCurrent = true,
                UploadedByName = "آزمون CI",
                UploadedByPersonnelNumber = "TEST-OLD",
                ChangeNote = "نسخه قدیمی"
            });
            await db.SaveChangesAsync();

            await EngineeringDocumentSchemaInitializer.InitializeAsync(db);
            await VerifyEngineeringDocumentArchiveAsync(db);
            var periods = await db.MonthlyPerformancePeriods.AsNoTracking().ToListAsync();
            Check(periods.Count == 1 && periods[0].Title == "شهریور ۱۴۰۵",
                "Legacy evaluation period was not preserved.");
            Check(!periods[0].IsDeleted, "New IsDeleted flag must default to false.");
            Check(await db.MonthlyPerformanceRanks.AsNoTracking().AnyAsync(x => x.Title == "کارشناس"),
                "Existing organization ranks were not seeded.");
            if (fixture.Contains("Partial"))
            {
                var eval = await db.MonthlyPerformanceEvaluations.AsNoTracking().SingleAsync();
                Check(eval.RowVersion.Length == 8, "Migrated evaluation must receive an 8-byte rowversion.");
                Check(await db.MonthlyPerformanceRankQuestions.AsNoTracking()
                    .AnyAsync(x => x.SortOrder == 1 && x.MaxScore == 100),
                    "Legacy rank/question mapping was not preserved or backfilled.");
                var question = await db.MonthlyPerformanceQuestions.AsNoTracking().SingleAsync();
                Check(question.Text == null && question.Description == null,
                    "Added question fields must preserve prior question text/data.");
            }
        }

        await Execute(connection, @"
IF COL_LENGTH(N'dbo.OutsourcedServiceRequests', N'IsDeleted') IS NULL
   OR COL_LENGTH(N'dbo.OutsourcedServiceRequests', N'DeletedAtUtc') IS NULL
   OR COL_LENGTH(N'dbo.OutsourcedServiceRequests', N'DeletedByEmployeeId') IS NULL
    THROW 51100, N'Outsourced request archival columns were not added.', 1;
IF OBJECT_ID(N'dbo.OutsourcedServiceRequestRevisions', N'U') IS NULL
    THROW 51101, N'Outsourced request revision table was not created.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.OutsourcedServiceRequests
    WHERE RequestNumber=N'OS-LEGACY' AND IsDeleted=0)
    THROW 51102, N'Legacy outsourced request was not preserved during schema upgrade.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID(N'dbo.OutsourcedServiceRequestRevisions')
      AND name=N'IX_OutsourcedServiceRequestRevisions_Request_Created')
    THROW 51103, N'Outsourced request revision index is missing.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID(N'dbo.MonthlyPerformancePeriods')
      AND name=N'UX_MPPeriods_ActiveYearMonth' AND has_filter=1)
    THROW 51098, N'Active Jalali period filtered index is missing.', 1;
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.MonthlyPerformancePeriods')
    AND name=N'UQ_MonthlyPerformancePeriods_YearMonth')
    THROW 51099, N'Legacy unfiltered month constraint was not migrated.', 1;
UPDATE dbo.MonthlyPerformancePeriods SET IsDeleted=1, IsEnabled=0 WHERE Code=N'PER-LEGACY';
INSERT INTO dbo.MonthlyPerformancePeriods
    (Code,Title,[Year],[Month],StartAt,EndAt,IsEnabled,IsDeleted,CreatedAt)
VALUES
    (N'PER-NEW',N'دوره جایگزین',1405,6,'2026-09-12','2026-09-17',1,0,SYSUTCDATETIME());
");
        await using (var db = new HRPortalDbContext(options))
        {
            await MonthlyPerformanceSchemaInitializer.InitializeAsync(db);
            var periods = await db.MonthlyPerformancePeriods.AsNoTracking().ToListAsync();
            Check(periods.Count == 2 && periods.Count(x => x.IsDeleted) == 1,
                "Filtered index did not permit replacing an archived period.");
        }
        // Actual EF Core query integration (not just pure resolver tests):
        // one evaluator must see both child-node staff, a third employee whose
        // department FK belongs to the prior finalized revision, and no sibling
        // manager or sibling manager's subordinates.
        await CreateHierarchyFixture(connection);
        await using (var db = new HRPortalDbContext(options))
        {
            var resolver = new MonthlyPerformanceService(db);
            var actual = (await resolver.ScopeAsync(100))
                .Select(x => x.EmployeeId).OrderBy(id => id).ToArray();
            Check(actual.SequenceEqual(new[] { 101, 102, 103 }),
                $"Real SQL Server evaluator roster mismatch: [{string.Join(",", actual)}]");
            Check(await resolver.CanEvaluateAsync(100, 103),
                "Previous-revision department member cannot be evaluated.");
            Check(!await resolver.CanEvaluateAsync(100, 200) &&
                  !await resolver.CanEvaluateAsync(100, 201),
                "Cross-branch evaluator access must be forbidden.");
        }
        Console.WriteLine($"PASS: {fixture}, including repeated upgrade, data preservation, rowversion, filtered index.");
    }
    finally
    {
        await Execute(master, $"IF DB_ID(N'{fixture}') IS NOT NULL BEGIN ALTER DATABASE [{fixture}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{fixture}]; END");
    }
}
Console.WriteLine("Monthly performance schema integration tests passed.");

static async Task VerifyEngineeringDocumentArchiveAsync(HRPortalDbContext db)
{
    var types = await db.EngineeringDocumentTypes.AsNoTracking()
        .OrderBy(x => x.SortOrder).ToListAsync();
    Check(types.Count == 6 && types.Any(x => x.Title == "نقشه مهندسی"),
        "Engineering-document types were not seeded or the initializer was not repeatable.");

    var legacy = await db.EngineeringDocuments.AsNoTracking()
        .Include(x => x.Versions)
        .SingleAsync(x => x.Title == "سند قدیمی منتشرشده");
    Check(legacy.IsPublished && legacy.HasBeenPublished && legacy.PublishDate == new DateTime(2026, 11, 25) &&
          legacy.Versions.Count == 1 && legacy.Versions.Single().IsCurrent &&
          legacy.Versions.Single().PdfContent.Length > 8,
        "Legacy published documents and their database PDF files must remain published after schema upgrade.");

    var root = new EngineeringDocumentNode { Title = "آزمون آرشیو", SortOrder = 20 };
    var leaf = new EngineeringDocumentNode { Title = "نقشه‌های مونتاژ", Parent = root, SortOrder = 10 };
    db.EngineeringDocumentNodes.AddRange(root, leaf);
    await db.SaveChangesAsync();

    var document = new EngineeringDocument
    {
        NodeId = leaf.Id,
        TypeId = types.First(x => x.Title == "نقشه مهندسی").Id,
        Title = "نقشه تستی مجموعه",
        DocumentNumber = "DWG-TEST-001",
        RevisionLabel = "A",
        PublishDate = null,
        IsActive = true,
        IsPublished = false,
        HasBeenPublished = false,
        EffectiveDate = new DateTime(2026, 11, 26),
        Keywords = "آزمون، مجموعه",
        Description = "مستند آزمایشی برای اعتبارسنجی ساختار پایگاه داده",
        CreatedByName = "آزمون CI",
        CreatedByPersonnelNumber = "TEST-001"
    };
    db.EngineeringDocuments.Add(document);
    await db.SaveChangesAsync();

    db.EngineeringDocumentVersions.Add(new EngineeringDocumentVersion
    {
        EngineeringDocumentId = document.Id,
        VersionNumber = 1,
        PdfContent = "%PDF-1.4\\n% test document\\n"u8.ToArray(),
        Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("%PDF-1.4\\n% test document\\n"u8.ToArray())),
        OriginalFileName = "assembly-a.pdf",
        ContentType = "application/pdf",
        FileSize = 1024,
        IsCurrent = true,
        UploadedByName = "آزمون CI",
        UploadedByPersonnelNumber = "TEST-001",
        ChangeNote = "نسخه اولیه"
    });
    await db.EngineeringDocumentVersions.AddAsync(new EngineeringDocumentVersion
    {
        EngineeringDocumentId = document.Id,
        VersionNumber = 2,
        PdfContent = "%PDF-1.4\\n% revised test document\\n"u8.ToArray(),
        Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("%PDF-1.4\\n% revised test document\\n"u8.ToArray())),
        OriginalFileName = "assembly-b.pdf",
        ContentType = "application/pdf",
        FileSize = 2048,
        IsCurrent = false,
        UploadedByName = "آزمون CI",
        UploadedByPersonnelNumber = "TEST-001",
        ChangeNote = "اصلاح ابعاد"
    });
    await db.SaveChangesAsync();

    var previousVersion = await db.EngineeringDocumentVersions
        .SingleAsync(x => x.EngineeringDocumentId == document.Id && x.VersionNumber == 1);
    previousVersion.IsCurrent = false;
    await db.SaveChangesAsync();
    var currentVersion = await db.EngineeringDocumentVersions
        .SingleAsync(x => x.EngineeringDocumentId == document.Id && x.VersionNumber == 2);
    currentVersion.IsCurrent = true;
    await db.SaveChangesAsync();

    var publishedFilter = db.EngineeringDocuments.AsNoTracking()
        .Where(x => x.Id == document.Id && x.IsActive && x.IsPublished && x.PublishDate.HasValue &&
            x.Node.IsActive && !x.Node.Children.Any() && x.Versions.Any(v => v.IsCurrent));
    Check(!await publishedFilter.AnyAsync(),
        "An uploaded document must remain hidden from the public engineering-document list until published.");

    document.IsPublished = true;
    document.HasBeenPublished = true;
    document.PublishDate = new DateTime(2026, 11, 25);
    await db.SaveChangesAsync();
    Check(await publishedFilter.AnyAsync(),
        "A published document with one current version must be available in the public list.");

    currentVersion.IsCurrent = false;
    document.IsPublished = false;
    document.PublishDate = null;
    await db.SaveChangesAsync();
    db.EngineeringDocumentVersions.Add(new EngineeringDocumentVersion
    {
        EngineeringDocumentId = document.Id,
        VersionNumber = 3,
        PdfContent = "%PDF-1.4\\n% version three\\n"u8.ToArray(),
        Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("%PDF-1.4\\n% version three\\n"u8.ToArray())),
        OriginalFileName = "assembly-c.pdf",
        ContentType = "application/pdf",
        FileSize = 3072,
        IsCurrent = true,
        UploadedByName = "آزمون CI",
        UploadedByPersonnelNumber = "TEST-001",
        ChangeNote = "نسخه جدید؛ در انتظار انتشار"
    });
    await db.SaveChangesAsync();

    Check(document.HasBeenPublished && !document.IsPublished && document.PublishDate is null,
        "Uploading a new version must retain the historical publication lock while returning the document to unpublished state.");
    Check(!await publishedFilter.AnyAsync(),
        "A document with a newly uploaded unpublished version must disappear from the public list.");

    var versions = await db.EngineeringDocumentVersions.AsNoTracking()
        .Where(x => x.EngineeringDocumentId == document.Id)
        .OrderBy(x => x.VersionNumber).ToListAsync();
    Check(versions.Count == 3 && versions[0].VersionNumber == 1 && !versions[0].IsCurrent &&
          versions[1].VersionNumber == 2 && !versions[1].IsCurrent &&
          versions[2].VersionNumber == 3 && versions[2].IsCurrent,
        "Uploading a new version must automatically deactivate the previous version.");
    Check(versions.All(x => x.PdfContent.Length > 8 && x.Sha256.Length == 64),
        "PDF BLOB content and SHA-256 hashes must persist for every version.");
    Check(versions.Count(x => x.IsCurrent) == 1,
        "Exactly one current engineering-document version must be retained.");
}


static async Task VerifyOrganizationalAttitudeSchemaAsync(HRPortalDbContext db)
{
    var questionCount = await db.OrganizationalAttitudeQuestions.CountAsync();
    Check(questionCount == OrganizationalAttitudeSeedData.SeedQuestionCount,
        "Organizational-attitude question bank was not seeded or repeatable.");

    var question = await db.OrganizationalAttitudeQuestions.AsNoTracking()
        .OrderBy(x => x.Id).FirstAsync();
    var start = new DateTime(2026, 1, 1);
    var period = new OrganizationalAttitudePeriod
    {
        Code = "OAS-SCHEMA-SMOKE",
        Title = "آزمون ارتقای نگرش‌سنجی",
        PeriodStartDate = start,
        PeriodEndDate = start.AddDays(10),
        ResponseStartDate = start,
        ResponseEndDate = start.AddDays(10),
        SampleSize = 1,
        SampleSizeCalculated = 1m,
        IsEnabled = true
    };
    db.OrganizationalAttitudePeriods.Add(period);
    await db.SaveChangesAsync();

    var sampleRow = new OrganizationalAttitudeSampleSizeRow
    {
        PeriodId = period.Id,
        OrganizationNodeId = 910,
        OrganizationNodeCodeSnapshot = "OAS-SMOKE-UNIT",
        OrganizationNodeTitleSnapshot = "واحد آزمون",
        SortOrder = 1,
        P = 0.5m,
        Q = 0.5m,
        PopulationN = 1,
        D = 0.1m,
        Z = 1.96m,
        Numerator = 96.04m,
        Denominator = 96.04m,
        CalculatedSampleSize = 1m,
        RequiredParticipants = 1
    };
    db.OrganizationalAttitudeSampleSizeRows.Add(sampleRow);
    await db.SaveChangesAsync();

    var batchId = Guid.NewGuid();
    var response = new OrganizationalAttitudeResponse
    {
        PeriodId = period.Id,
        EmployeeId = 1,
        SampleSizeRowId = sampleRow.Id,
        SampleGroupNodeId = sampleRow.OrganizationNodeId,
        SampleGroupTitleSnapshot = sampleRow.OrganizationNodeTitleSnapshot,
        PersonnelNumberSnapshot = "SCHEMA-001",
        FullNameSnapshot = "آزمون دیتابیس",
        GenderSnapshot = "مرد",
        EducationLevelSnapshot = "دیپلم",
        PositionTitleSnapshot = "کارشناس",
        PositionRankTitleSnapshot = "کارشناس",
        AgeAtPeriodStart = 30,
        ServiceYearsAtPeriodStart = 5m,
        AgeGroupCode = 2,
        EducationGroupCode = 2,
        ServiceYearsGroupCode = 2,
        PositionGroupCode = 5,
        GenderGroupCode = 1,
        OrganizationUnitSnapshot = "واحد آزمون",
        TotalScore = 3,
        IsGenerated = true,
        GenerationBatchId = batchId,
        SubmittedAtUtc = DateTime.UtcNow,
        Answers =
        [
            new OrganizationalAttitudeAnswer
            {
                QuestionId = question.Id,
                QuestionCodeSnapshot = question.Code,
                QuestionTitleSnapshot = question.Title,
                QuestionTypeSnapshot = question.Type,
                SortOrderSnapshot = question.SortOrder,
                Score = 3
            }
        ]
    };
    db.OrganizationalAttitudeResponses.Add(response);
    await db.SaveChangesAsync();

    var stored = await db.OrganizationalAttitudeResponses.AsNoTracking()
        .Where(x => x.Id == response.Id)
        .Select(x => new { x.IsGenerated, x.GenerationBatchId })
        .SingleAsync();
    var answerCount = await db.OrganizationalAttitudeAnswers.AsNoTracking()
        .CountAsync(x => x.ResponseId == response.Id);
    Check(stored.IsGenerated && stored.GenerationBatchId == batchId && answerCount == 1,
        "Generated response provenance and linked answer did not persist.");

    db.OrganizationalAttitudePeriodExtensions.Add(new OrganizationalAttitudePeriodExtension
    {
        PeriodId = period.Id,
        PreviousResponseEndDate = start.AddDays(5),
        NewResponseEndDate = start.AddDays(10),
        Reason = "آزمون حذف قطعی دوره",
        CreatedAtUtc = DateTime.UtcNow
    });
    period.IsDeleted = true;
    period.IsEnabled = false;
    await db.SaveChangesAsync();

    var purgeService = new OrganizationalAttitudePeriodPurgeService(db);
    var purge = await purgeService.DeleteArchivedPeriodAsync(period.Id);
    Check(purge is not null && purge.ResponseCount == 1 &&
          purge.SampleRowCount == 1 && purge.ExtensionCount == 1,
        "Archived period purge did not report all dependent records.");
    Check(!await db.OrganizationalAttitudePeriods.AnyAsync(x => x.Id == period.Id) &&
          !await db.OrganizationalAttitudeResponses.AnyAsync(x => x.PeriodId == period.Id) &&
          !await db.OrganizationalAttitudeAnswers.AnyAsync(x => x.ResponseId == response.Id) &&
          !await db.OrganizationalAttitudeSampleSizeRows.AnyAsync(x => x.PeriodId == period.Id) &&
          !await db.OrganizationalAttitudePeriodExtensions.AnyAsync(x => x.PeriodId == period.Id),
        "Archived period purge left dependent data behind.");

    var activePeriod = new OrganizationalAttitudePeriod
    {
        Code = "OAS-ACTIVE-PURGE-GUARD",
        Title = "دوره فعال برای آزمون ممنوعیت حذف",
        PeriodStartDate = start,
        PeriodEndDate = start.AddDays(10),
        ResponseStartDate = start,
        ResponseEndDate = start.AddDays(10),
        SampleSize = 1,
        IsEnabled = true,
        IsDeleted = false
    };
    db.OrganizationalAttitudePeriods.Add(activePeriod);
    await db.SaveChangesAsync();

    var blocked = false;
    try
    {
        await purgeService.DeleteArchivedPeriodAsync(activePeriod.Id);
    }
    catch (InvalidOperationException)
    {
        blocked = true;
    }
    Check(blocked && await db.OrganizationalAttitudePeriods.AnyAsync(x => x.Id == activePeriod.Id),
        "Hard delete must reject non-archived survey periods.");
}

static async Task CreateLegacyFixture(SqlConnection connection)
{
    await Execute(connection, @"
CREATE TABLE dbo.Employees(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Status nvarchar(30) NOT NULL DEFAULT N'فعال',
    OrganizationPositionId int NULL,
    OrganizationSectionId int NULL,
    OrganizationDepartmentId int NULL,
    OrganizationUnitId int NULL,
    PositionTitle nvarchar(300) NULL);
CREATE TABLE dbo.OrganizationRankDefinitions(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Title nvarchar(100) NOT NULL);
CREATE TABLE dbo.OrganizationPositionDefinitions(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Title nvarchar(150) NOT NULL, Grade nvarchar(50) NULL);
CREATE TABLE dbo.MonthlyPerformancePeriods(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code nvarchar(100) NOT NULL,
    Title nvarchar(150) NOT NULL,
    [Year] int NOT NULL, [Month] int NOT NULL,
    StartAt datetime2 NOT NULL, EndAt datetime2 NOT NULL,
    IsEnabled bit NOT NULL, Description nvarchar(1000) NULL,
    CreatedAt datetime2 NOT NULL,
    CONSTRAINT UQ_MonthlyPerformancePeriods_YearMonth UNIQUE([Year],[Month]),
    CONSTRAINT UQ_MonthlyPerformancePeriods_Code UNIQUE(Code));
CREATE TABLE dbo.OutsourcedServiceRequests(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RequestNumber nvarchar(30) NOT NULL,
    ServiceDescription nvarchar(3000) NOT NULL,
    UnitOfMeasure nvarchar(40) NOT NULL,
    Quantity decimal(18,3) NOT NULL,
    NeedByDate date NOT NULL,
    Priority nvarchar(20) NOT NULL,
    Status nvarchar(30) NOT NULL,
    RequesterEmployeeId int NOT NULL,
    CreatedAtUtc datetime2 NOT NULL,
    UpdatedAtUtc datetime2 NOT NULL,
    CONSTRAINT FK_OutsourcedServiceRequests_Employees
        FOREIGN KEY(RequesterEmployeeId) REFERENCES dbo.Employees(Id));
CREATE UNIQUE INDEX UX_OutsourcedServiceRequests_Number
    ON dbo.OutsourcedServiceRequests(RequestNumber);

-- Legacy engineering-document schema: publication was implicit and PublishDate
-- was mandatory; version files were referenced by a disk filename.
CREATE TABLE dbo.EngineeringDocumentNodes(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ParentId int NULL,
    Title nvarchar(200) NOT NULL,
    SortOrder int NOT NULL DEFAULT(0),
    IsActive bit NOT NULL DEFAULT(1),
    CreatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
CREATE TABLE dbo.EngineeringDocumentTypes(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Title nvarchar(150) NOT NULL,
    Description nvarchar(500) NOT NULL DEFAULT N'',
    SortOrder int NOT NULL DEFAULT(0),
    IsActive bit NOT NULL DEFAULT(1),
    CreatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
CREATE TABLE dbo.EngineeringDocuments(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    NodeId int NOT NULL,
    TypeId int NOT NULL,
    Title nvarchar(250) NOT NULL,
    DocumentNumber nvarchar(100) NOT NULL DEFAULT N'',
    RevisionLabel nvarchar(50) NOT NULL DEFAULT N'',
    PublishDate date NOT NULL,
    EffectiveDate date NULL,
    Keywords nvarchar(500) NOT NULL DEFAULT N'',
    Description nvarchar(2000) NOT NULL DEFAULT N'',
    IsActive bit NOT NULL DEFAULT(1),
    CreatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedByName nvarchar(200) NOT NULL DEFAULT N'',
    CreatedByPersonnelNumber nvarchar(50) NOT NULL DEFAULT N'');
CREATE TABLE dbo.EngineeringDocumentVersions(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    EngineeringDocumentId int NOT NULL,
    VersionNumber int NOT NULL,
    StoredFileName nvarchar(260) NOT NULL,
    OriginalFileName nvarchar(260) NOT NULL,
    ContentType nvarchar(100) NOT NULL DEFAULT N'application/pdf',
    FileSize bigint NOT NULL,
    IsCurrent bit NOT NULL DEFAULT(0),
    UploadedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UploadedByName nvarchar(200) NOT NULL DEFAULT N'',
    UploadedByPersonnelNumber nvarchar(50) NOT NULL DEFAULT N'',
    ChangeNote nvarchar(500) NOT NULL DEFAULT N'',
    CONSTRAINT CK_LegacyEngineeringDocumentVersions_VersionNumber CHECK(VersionNumber > 0));
" );
    await Execute(connection, @"INSERT INTO dbo.Employees DEFAULT VALUES;
INSERT INTO dbo.OrganizationRankDefinitions(Title) VALUES(N'کارشناس');
INSERT INTO dbo.OrganizationPositionDefinitions(Title,Grade) VALUES(N'کارشناس منابع انسانی',N'کارشناس');
INSERT INTO dbo.MonthlyPerformancePeriods(
    Code,Title,[Year],[Month],StartAt,EndAt,IsEnabled,CreatedAt)
VALUES(N'PER-LEGACY',N'شهریور ۱۴۰۵',1405,6,'2026-09-12','2026-09-17',1,SYSUTCDATETIME());
INSERT INTO dbo.OutsourcedServiceRequests(
    RequestNumber,ServiceDescription,UnitOfMeasure,Quantity,NeedByDate,Priority,Status,
    RequesterEmployeeId,CreatedAtUtc,UpdatedAtUtc)
VALUES(N'OS-LEGACY',N'خدمت قدیمی',N'ساعت',2,'2026-11-20',N'Normal',N'Submitted',
    1,SYSUTCDATETIME(),SYSUTCDATETIME());");
}

static async Task CreatePartiallyUpgradedFixture(SqlConnection connection)
{
    await Execute(connection, @"
ALTER TABLE dbo.MonthlyPerformancePeriods ADD IsDeleted bit NOT NULL DEFAULT(0) WITH VALUES;
ALTER TABLE dbo.MonthlyPerformancePeriods ADD DeletedAt datetime2 NULL;
CREATE TABLE dbo.MonthlyPerformanceDomains(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code nvarchar(50) NOT NULL, Title nvarchar(200) NOT NULL,
    IsActive bit NOT NULL, SortOrder int NOT NULL);
CREATE TABLE dbo.MonthlyPerformanceRanks(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code nvarchar(50) NOT NULL, Title nvarchar(100) NOT NULL,
    IsActive bit NOT NULL);
CREATE TABLE dbo.MonthlyPerformanceQuestions(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code nvarchar(50) NOT NULL, Title nvarchar(500) NOT NULL,
    DomainId int NOT NULL, IsActive bit NOT NULL, SortOrder int NOT NULL);
CREATE TABLE dbo.MonthlyPerformanceRankQuestions(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RankId int NOT NULL, QuestionId int NOT NULL,
    MaxScore decimal(12,2) NOT NULL, IsActive bit NOT NULL);
CREATE TABLE dbo.MonthlyPerformanceEvaluations(
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    PeriodId int NOT NULL, EmployeeId int NOT NULL,
    OriginalEvaluatorId int NOT NULL, LastEvaluatorId int NOT NULL,
    RankTitleSnapshot nvarchar(100) NOT NULL,
    MaxScore decimal(12,2) NOT NULL, TotalScore decimal(12,2) NOT NULL,
    CreatedAt datetime2 NOT NULL, UpdatedAt datetime2 NOT NULL);
" );
    await Execute(connection, @"INSERT INTO dbo.MonthlyPerformanceDomains(Code,Title,IsActive,SortOrder)
    VALUES(N'D-1',N'کیفیت',1,1);
INSERT INTO dbo.MonthlyPerformanceRanks(Code,Title,IsActive)
    VALUES(N'R-010',N'کارشناس',1);
INSERT INTO dbo.MonthlyPerformanceQuestions(Code,Title,DomainId,IsActive,SortOrder)
    VALUES(N'Q-1',N'دقت و کیفیت',1,1,1);
INSERT INTO dbo.MonthlyPerformanceRankQuestions(RankId,QuestionId,MaxScore,IsActive)
    VALUES(1,1,100,1);
INSERT INTO dbo.MonthlyPerformanceEvaluations(
    PeriodId,EmployeeId,OriginalEvaluatorId,LastEvaluatorId,RankTitleSnapshot,
    MaxScore,TotalScore,CreatedAt,UpdatedAt)
VALUES(1,1,1,1,N'کارشناس',100,100,SYSUTCDATETIME(),SYSUTCDATETIME());");
}

static async Task CreateHierarchyFixture(SqlConnection connection)
{
    await Execute(connection, @"
CREATE TABLE dbo.OrganizationStructureRevisions(
    Id int NOT NULL PRIMARY KEY,
    IsFinalized bit NOT NULL,
    EffectiveDate date NOT NULL,
    FinalizedAt datetime2 NULL,
    CreatedAt datetime2 NOT NULL);
CREATE TABLE dbo.OrganizationNodes(
    Id int NOT NULL PRIMARY KEY,
    OrganizationStructureRevisionId int NOT NULL,
    ParentId int NULL, Code nvarchar(100) NOT NULL,
    RankType nvarchar(50) NOT NULL, IsActive bit NOT NULL,
    PositionHolderEmployeeId int NULL,
    AssignedEmployeeIdsCsv nvarchar(max) NULL);
");
    await Execute(connection, @"
INSERT INTO dbo.OrganizationStructureRevisions(Id,IsFinalized,EffectiveDate,FinalizedAt,CreatedAt)
VALUES
 (1,1,'2024-01-01','2024-01-01','2024-01-01'),
 (2,1,'2025-01-01','2025-01-01','2025-01-01');
INSERT INTO dbo.OrganizationNodes(
    Id,OrganizationStructureRevisionId,ParentId,Code,RankType,IsActive,
    PositionHolderEmployeeId,AssignedEmployeeIdsCsv)
VALUES
 (910,1,NULL,N'M10',N'مدیریت',1,NULL,NULL),
 (1,2,NULL,N'CEO',N'مدیرعامل',1,1,N'1'),
 (10,2,1,N'M10',N'مدیریت',1,100,N'100'),
 (11,2,10,N'S11',N'کارشناس',1,NULL,N'101,102'),
 (20,2,1,N'M20',N'مدیریت',1,200,N'200'),
 (21,2,20,N'S21',N'کارشناس',1,NULL,N'201');
SET IDENTITY_INSERT dbo.Employees ON;
INSERT INTO dbo.Employees(Id,Status,OrganizationDepartmentId,PositionTitle,IsPerformanceEvaluator)
VALUES
 (100,N'فعال',910,N'مدیر',1),
 (101,N'فعال',910,N'کارشناس',0),
 (102,N'فعال',NULL,N'کارشناس',0),
 (103,N'فعال',910,N'کارشناس',0),
 (200,N'فعال',NULL,N'مدیر',1),
 (201,N'فعال',NULL,N'کارشناس',0);
SET IDENTITY_INSERT dbo.Employees OFF;
");
}

static async Task Execute(SqlConnection connection, string sql)
{
    await using var command = new SqlCommand(sql, connection) { CommandTimeout = 90 };
    await command.ExecuteNonQueryAsync();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
