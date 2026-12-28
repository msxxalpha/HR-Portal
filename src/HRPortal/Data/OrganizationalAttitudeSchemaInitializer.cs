using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class OrganizationalAttitudeSchemaInitializer
{
    public static async Task InitializeAsync(HRPortalDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'HRPortal.OrganizationalAttitude.SchemaUpgrade',
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 30000;
IF @lockResult < 0
    THROW 51120, N'Unable to acquire the organizational attitude schema upgrade lock.', 1;");

        var steps = new[]
        {
            @"IF COL_LENGTH(N'dbo.Employees', N'EducationLevel') IS NULL
    ALTER TABLE dbo.Employees ADD EducationLevel nvarchar(100) NULL;",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudePeriods',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudePeriods(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudePeriods PRIMARY KEY,
    Code nvarchar(100) NOT NULL,
    Title nvarchar(200) NOT NULL,
    PeriodStartDate date NOT NULL,
    PeriodEndDate date NOT NULL,
    ResponseStartDate date NOT NULL,
    ResponseEndDate date NOT NULL,
    SampleSize int NOT NULL,
    SampleSizeCalculated decimal(18,8) NOT NULL CONSTRAINT DF_OA_Periods_SampleSizeCalculated DEFAULT(0),
    Description nvarchar(2000) NULL,
    IsEnabled bit NOT NULL CONSTRAINT DF_OA_Periods_IsEnabled DEFAULT(1),
    IsDeleted bit NOT NULL CONSTRAINT DF_OA_Periods_IsDeleted DEFAULT(0),
    ClosedReason nvarchar(80) NULL,
    ClosedAtUtc datetime2 NULL,
    CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Periods_Created DEFAULT(SYSUTCDATETIME()),
    UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Periods_Updated DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT UQ_OA_Periods_Code UNIQUE(Code),
    CONSTRAINT CK_OA_Periods_PeriodDates CHECK(PeriodStartDate <= PeriodEndDate),
    CONSTRAINT CK_OA_Periods_ResponseDates CHECK(ResponseStartDate <= ResponseEndDate),
    CONSTRAINT CK_OA_Periods_SampleSize CHECK(SampleSize > 0)
);",
            @"IF COL_LENGTH(N'dbo.OrganizationalAttitudePeriods', N'SampleSizeCalculated') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudePeriods ADD SampleSizeCalculated decimal(18,8) NOT NULL CONSTRAINT DF_OA_Periods_SampleSizeCalculated_Migration DEFAULT(0);",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudeSampleSizeRows',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudeSampleSizeRows(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudeSampleSizeRows PRIMARY KEY,
    PeriodId int NOT NULL,
    OrganizationNodeId int NOT NULL,
    OrganizationNodeCodeSnapshot nvarchar(100) NOT NULL,
    OrganizationNodeTitleSnapshot nvarchar(300) NOT NULL,
    SortOrder int NOT NULL,
    P decimal(18,10) NOT NULL,
    Q decimal(18,10) NOT NULL,
    IsQOverridden bit NOT NULL CONSTRAINT DF_OA_SampleRows_QOverride DEFAULT(0),
    PopulationN int NOT NULL,
    D decimal(18,10) NOT NULL,
    Z decimal(18,10) NOT NULL,
    Numerator decimal(18,10) NOT NULL,
    IsNumeratorOverridden bit NOT NULL CONSTRAINT DF_OA_SampleRows_NumeratorOverride DEFAULT(0),
    Denominator decimal(18,10) NOT NULL,
    CalculatedSampleSize decimal(18,8) NOT NULL,
    RequiredParticipants int NOT NULL,
    CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_SampleRows_Created DEFAULT(SYSUTCDATETIME()),
    UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_SampleRows_Updated DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT FK_OA_SampleRows_Period FOREIGN KEY(PeriodId) REFERENCES dbo.OrganizationalAttitudePeriods(Id) ON DELETE CASCADE,
    CONSTRAINT UQ_OA_SampleRows_PeriodNode UNIQUE(PeriodId,OrganizationNodeId),
    CONSTRAINT CK_OA_SampleRows_Population CHECK(PopulationN >= 0),
    CONSTRAINT CK_OA_SampleRows_Target CHECK(RequiredParticipants >= 0)
);",
            @"IF COL_LENGTH(N'dbo.OrganizationalAttitudeSampleSizeRows', N'IsQOverridden') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeSampleSizeRows ADD IsQOverridden bit NOT NULL CONSTRAINT DF_OA_SampleRows_QOverride_Migration DEFAULT(0);
IF COL_LENGTH(N'dbo.OrganizationalAttitudeSampleSizeRows', N'IsNumeratorOverridden') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeSampleSizeRows ADD IsNumeratorOverridden bit NOT NULL CONSTRAINT DF_OA_SampleRows_NumeratorOverride_Migration DEFAULT(0);",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudeQuestions',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudeQuestions(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudeQuestions PRIMARY KEY,
    Code nvarchar(50) NOT NULL,
    Title nvarchar(1000) NOT NULL,
    [Type] nvarchar(200) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_OA_Questions_IsActive DEFAULT(1),
    Description nvarchar(1000) NULL,
    SortOrder int NOT NULL CONSTRAINT DF_OA_Questions_SortOrder DEFAULT(0),
    CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Questions_Created DEFAULT(SYSUTCDATETIME()),
    UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Questions_Updated DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT UQ_OA_Questions_Code UNIQUE(Code)
);",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudeResponses',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudeResponses(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudeResponses PRIMARY KEY,
    PeriodId int NOT NULL,
    EmployeeId int NOT NULL,
    SampleSizeRowId int NULL,
    SampleGroupNodeId int NULL,
    SampleGroupTitleSnapshot nvarchar(500) NOT NULL CONSTRAINT DF_OA_Responses_SampleGroupTitle DEFAULT(N''),
    PersonnelNumberSnapshot nvarchar(50) NOT NULL,
    FullNameSnapshot nvarchar(250) NOT NULL,
    GenderSnapshot nvarchar(20) NOT NULL,
    EducationLevelSnapshot nvarchar(100) NULL,
    PositionTitleSnapshot nvarchar(300) NOT NULL CONSTRAINT DF_OA_Responses_PositionTitle DEFAULT(N''),
    PositionRankTitleSnapshot nvarchar(100) NOT NULL CONSTRAINT DF_OA_Responses_PositionRankTitle DEFAULT(N''),
    AgeAtPeriodStart int NULL,
    ServiceYearsAtPeriodStart decimal(9,2) NULL,
    AgeGroupCode int NULL,
    EducationGroupCode int NULL,
    ServiceYearsGroupCode int NULL,
    PositionGroupCode int NULL,
    GenderGroupCode int NULL,
    OrganizationUnitSnapshot nvarchar(500) NOT NULL,
    TotalScore int NOT NULL,
    IsGenerated bit NOT NULL CONSTRAINT DF_OA_Responses_IsGenerated DEFAULT(0),
    GenerationBatchId uniqueidentifier NULL,
    SubmittedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Responses_Submitted DEFAULT(SYSUTCDATETIME()),
    RowVersion rowversion NOT NULL,
    CONSTRAINT UQ_OA_Responses_PeriodEmployee UNIQUE(PeriodId,EmployeeId),
    CONSTRAINT FK_OA_Responses_Period FOREIGN KEY(PeriodId) REFERENCES dbo.OrganizationalAttitudePeriods(Id),
    CONSTRAINT FK_OA_Responses_SampleSizeRow FOREIGN KEY(SampleSizeRowId) REFERENCES dbo.OrganizationalAttitudeSampleSizeRows(Id) ON DELETE SET NULL,
    CONSTRAINT FK_OA_Responses_Employee FOREIGN KEY(EmployeeId) REFERENCES dbo.Employees(Id),
    CONSTRAINT CK_OA_Responses_TotalScore CHECK(TotalScore >= 0)
);",
            @"IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'SampleSizeRowId') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD SampleSizeRowId int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'SampleGroupNodeId') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD SampleGroupNodeId int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'SampleGroupTitleSnapshot') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD SampleGroupTitleSnapshot nvarchar(500) NOT NULL CONSTRAINT DF_OA_Responses_SampleGroupTitle_Migration DEFAULT(N'');
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionTitleSnapshot') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD PositionTitleSnapshot nvarchar(300) NOT NULL CONSTRAINT DF_OA_Responses_PositionTitle_Migration DEFAULT(N'');
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionRankTitleSnapshot') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD PositionRankTitleSnapshot nvarchar(100) NOT NULL CONSTRAINT DF_OA_Responses_PositionRankTitle_Migration DEFAULT(N'');
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'AgeGroupCode') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD AgeGroupCode int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'EducationGroupCode') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD EducationGroupCode int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'ServiceYearsGroupCode') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD ServiceYearsGroupCode int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionGroupCode') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD PositionGroupCode int NULL;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'GenderGroupCode') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD GenderGroupCode int NULL;
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_OA_Responses_SampleSizeRow')
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD CONSTRAINT FK_OA_Responses_SampleSizeRow FOREIGN KEY(SampleSizeRowId) REFERENCES dbo.OrganizationalAttitudeSampleSizeRows(Id) ON DELETE SET NULL;",
            @"IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'IsGenerated') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD IsGenerated bit NOT NULL CONSTRAINT DF_OA_Responses_IsGenerated_Migration DEFAULT(0) WITH VALUES;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'GenerationBatchId') IS NULL
    ALTER TABLE dbo.OrganizationalAttitudeResponses ADD GenerationBatchId uniqueidentifier NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_Generated')
    CREATE INDEX IX_OA_Responses_Period_Generated ON dbo.OrganizationalAttitudeResponses(PeriodId,IsGenerated);",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudeAnswers',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudeAnswers(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudeAnswers PRIMARY KEY,
    ResponseId int NOT NULL,
    QuestionId int NOT NULL,
    QuestionCodeSnapshot nvarchar(50) NOT NULL,
    QuestionTitleSnapshot nvarchar(1000) NOT NULL,
    QuestionTypeSnapshot nvarchar(200) NOT NULL,
    SortOrderSnapshot int NOT NULL,
    Score int NOT NULL,
    CONSTRAINT UQ_OA_Answers_ResponseQuestion UNIQUE(ResponseId,QuestionId),
    CONSTRAINT FK_OA_Answers_Response FOREIGN KEY(ResponseId) REFERENCES dbo.OrganizationalAttitudeResponses(Id) ON DELETE CASCADE,
    CONSTRAINT FK_OA_Answers_Question FOREIGN KEY(QuestionId) REFERENCES dbo.OrganizationalAttitudeQuestions(Id),
    CONSTRAINT CK_OA_Answers_Score CHECK(Score BETWEEN 1 AND 5)
);",
            @"IF OBJECT_ID(N'dbo.OrganizationalAttitudePeriodExtensions',N'U') IS NULL
CREATE TABLE dbo.OrganizationalAttitudePeriodExtensions(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrganizationalAttitudePeriodExtensions PRIMARY KEY,
    PeriodId int NOT NULL,
    PreviousResponseEndDate date NOT NULL,
    NewResponseEndDate date NOT NULL,
    Reason nvarchar(500) NOT NULL,
    ExtendedByEmployeeId int NULL,
    CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_OA_Extensions_Created DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT FK_OA_Extensions_Period FOREIGN KEY(PeriodId) REFERENCES dbo.OrganizationalAttitudePeriods(Id),
    CONSTRAINT CK_OA_Extensions_Dates CHECK(NewResponseEndDate > PreviousResponseEndDate)
);",
            @"IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_Submitted')
    CREATE INDEX IX_OA_Responses_Period_Submitted ON dbo.OrganizationalAttitudeResponses(PeriodId,SubmittedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_SampleRow')
    CREATE INDEX IX_OA_Responses_Period_SampleRow ON dbo.OrganizationalAttitudeResponses(PeriodId,SampleSizeRowId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeAnswers') AND name=N'IX_OA_Answers_Question')
    CREATE INDEX IX_OA_Answers_Question ON dbo.OrganizationalAttitudeAnswers(QuestionId,ResponseId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeQuestions') AND name=N'IX_OA_Questions_Type_Order')
    CREATE INDEX IX_OA_Questions_Type_Order ON dbo.OrganizationalAttitudeQuestions([Type],IsActive,SortOrder);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_AgeGroup')
    CREATE INDEX IX_OA_Responses_Period_AgeGroup ON dbo.OrganizationalAttitudeResponses(PeriodId,AgeGroupCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_EducationGroup')
    CREATE INDEX IX_OA_Responses_Period_EducationGroup ON dbo.OrganizationalAttitudeResponses(PeriodId,EducationGroupCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_ServiceGroup')
    CREATE INDEX IX_OA_Responses_Period_ServiceGroup ON dbo.OrganizationalAttitudeResponses(PeriodId,ServiceYearsGroupCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_PositionGroup')
    CREATE INDEX IX_OA_Responses_Period_PositionGroup ON dbo.OrganizationalAttitudeResponses(PeriodId,PositionGroupCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.OrganizationalAttitudeResponses') AND name=N'IX_OA_Responses_Period_GenderGroup')
    CREATE INDEX IX_OA_Responses_Period_GenderGroup ON dbo.OrganizationalAttitudeResponses(PeriodId,GenderGroupCode);"
        };

        for (var index = 0; index < steps.Length; index++)
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync(steps[index]);
            }
            catch (Microsoft.Data.SqlClient.SqlException error)
            {
                throw new InvalidOperationException(
                    $"Organizational attitude schema upgrade failed at step {index + 1}/{steps.Length}. " +
                    "The upgrade transaction was rolled back. SQL Server: " + error.Message, error);
            }
        }

        await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH(N'dbo.Employees', N'EducationLevel') IS NULL
    THROW 51121, N'Employees.EducationLevel is missing after the schema upgrade.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudePeriods',N'U') IS NULL
    THROW 51122, N'OrganizationalAttitudePeriods table is missing.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudeQuestions',N'U') IS NULL
    THROW 51123, N'OrganizationalAttitudeQuestions table is missing.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudeResponses',N'U') IS NULL
    THROW 51124, N'OrganizationalAttitudeResponses table is missing.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudeSampleSizeRows',N'U') IS NULL
    THROW 51127, N'OrganizationalAttitudeSampleSizeRows table is missing.', 1;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'SampleSizeRowId') IS NULL
    THROW 51128, N'OrganizationalAttitudeResponses.SampleSizeRowId is missing.', 1;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'AgeGroupCode') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'EducationGroupCode') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'ServiceYearsGroupCode') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionGroupCode') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'GenderGroupCode') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionTitleSnapshot') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'PositionRankTitleSnapshot') IS NULL
    THROW 51129, N'OrganizationalAttitudeResponses demographic classification columns are missing.', 1;
IF COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'IsGenerated') IS NULL OR
   COL_LENGTH(N'dbo.OrganizationalAttitudeResponses', N'GenerationBatchId') IS NULL
    THROW 51130, N'OrganizationalAttitudeResponses generated-data columns are missing.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudeAnswers',N'U') IS NULL
    THROW 51125, N'OrganizationalAttitudeAnswers table is missing.', 1;
IF OBJECT_ID(N'dbo.OrganizationalAttitudePeriodExtensions',N'U') IS NULL
    THROW 51126, N'OrganizationalAttitudePeriodExtensions table is missing.', 1;");

        await OrganizationalAttitudeSeedData.SeedAsync(db);
        await transaction.CommitAsync();
    }
}