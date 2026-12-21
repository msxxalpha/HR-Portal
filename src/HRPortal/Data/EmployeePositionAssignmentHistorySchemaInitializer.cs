using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class EmployeePositionAssignmentHistorySchemaInitializer
{
    public static async Task InitializeAsync(HRPortalDbContext db)
    {
        // Keep DDL statements in separate batches. SQL Server compiles each batch
        // before executing it and may otherwise resolve SnapshotBatchId too early.
        const string createTableSql = @"
IF OBJECT_ID(N'dbo.EmployeePositionAssignmentSnapshots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeePositionAssignmentSnapshots(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmployeePositionAssignmentSnapshots PRIMARY KEY,
        RevisionId int NOT NULL,
        SnapshotBatchId uniqueidentifier NOT NULL,
        RevisionCodeSnapshot nvarchar(100) NOT NULL,
        RevisionTitleSnapshot nvarchar(250) NOT NULL,
        EffectiveDate date NOT NULL,
        FinalizedAtSnapshot datetime2 NULL,
        EmployeeId int NULL,
        PersonnelNumberSnapshot nvarchar(50) NOT NULL,
        EmployeeNameSnapshot nvarchar(250) NOT NULL,
        PositionCode nvarchar(50) NOT NULL,
        PositionTitle nvarchar(150) NOT NULL,
        RankType nvarchar(100) NOT NULL,
        CapturedAtUtc datetime2 NOT NULL CONSTRAINT DF_EmployeePositionAssignmentSnapshots_CapturedAtUtc DEFAULT SYSUTCDATETIME()
    );
END;";
        await db.Database.ExecuteSqlRawAsync(createTableSql);

        const string addColumnSql = @"
IF COL_LENGTH(N'dbo.EmployeePositionAssignmentSnapshots', N'SnapshotBatchId') IS NULL
    ALTER TABLE dbo.EmployeePositionAssignmentSnapshots ADD SnapshotBatchId uniqueidentifier NULL;";
        await db.Database.ExecuteSqlRawAsync(addColumnSql);

        // One legacy batch per revision; preserve all existing snapshot rows.
        const string backfillSql = @"
;WITH Batches AS
(
    SELECT RevisionId, NEWID() AS BatchId
    FROM dbo.EmployeePositionAssignmentSnapshots
    WHERE SnapshotBatchId IS NULL
    GROUP BY RevisionId
)
UPDATE s
SET SnapshotBatchId = b.BatchId
FROM dbo.EmployeePositionAssignmentSnapshots s
INNER JOIN Batches b ON b.RevisionId = s.RevisionId
WHERE s.SnapshotBatchId IS NULL;";
        await db.Database.ExecuteSqlRawAsync(backfillSql);

        const string enforceColumnSql = @"
IF EXISTS (
    SELECT 1 FROM dbo.EmployeePositionAssignmentSnapshots
    WHERE SnapshotBatchId IS NULL
)
    THROW 51000, 'SnapshotBatchId backfill was incomplete.', 1;

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.EmployeePositionAssignmentSnapshots')
      AND name = N'SnapshotBatchId'
      AND is_nullable = 1
)
    ALTER TABLE dbo.EmployeePositionAssignmentSnapshots
        ALTER COLUMN SnapshotBatchId uniqueidentifier NOT NULL;";
        await db.Database.ExecuteSqlRawAsync(enforceColumnSql);

        const string indexesSql = @"
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_EmployeePositionAssignmentSnapshots_Revision_Employee_Position'
      AND object_id = OBJECT_ID(N'dbo.EmployeePositionAssignmentSnapshots')
)
    DROP INDEX UX_EmployeePositionAssignmentSnapshots_Revision_Employee_Position
        ON dbo.EmployeePositionAssignmentSnapshots;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_EmployeePositionAssignmentSnapshots_Batch_Employee_Position'
      AND object_id = OBJECT_ID(N'dbo.EmployeePositionAssignmentSnapshots')
)
    CREATE UNIQUE INDEX UX_EmployeePositionAssignmentSnapshots_Batch_Employee_Position
        ON dbo.EmployeePositionAssignmentSnapshots(SnapshotBatchId, EmployeeId, PositionCode);

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_EmployeePositionAssignmentSnapshots_Employee_EffectiveDate'
      AND object_id = OBJECT_ID(N'dbo.EmployeePositionAssignmentSnapshots')
)
    CREATE INDEX IX_EmployeePositionAssignmentSnapshots_Employee_EffectiveDate
        ON dbo.EmployeePositionAssignmentSnapshots(EmployeeId, EffectiveDate);";
        await db.Database.ExecuteSqlRawAsync(indexesSql);
        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'dbo.EmployeePositionAssignmentEvents',N'U') IS NULL
CREATE TABLE dbo.EmployeePositionAssignmentEvents(
 Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmployeePositionAssignmentEvents PRIMARY KEY,
 RevisionId int NOT NULL, RevisionCodeSnapshot nvarchar(100) NOT NULL, RevisionTitleSnapshot nvarchar(250) NOT NULL,
 EffectiveDate date NOT NULL, OccurredAtUtc datetime2 NOT NULL, EmployeeId int NOT NULL,
 PersonnelNumberSnapshot nvarchar(50) NOT NULL, EmployeeNameSnapshot nvarchar(250) NOT NULL,
 EventType nvarchar(20) NOT NULL, FromPositionCode nvarchar(100) NOT NULL, FromPositionTitle nvarchar(300) NOT NULL,
 ToPositionCode nvarchar(100) NOT NULL, ToPositionTitle nvarchar(300) NOT NULL, RankTypeSnapshot nvarchar(100) NOT NULL,
 ActorUserName nvarchar(200) NOT NULL, IsReconstructed bit NOT NULL CONSTRAINT DF_EmployeePositionAssignmentEvents_IsReconstructed DEFAULT 0);");
        await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_EmployeePositionAssignmentEvents_Revision_Employee')
 CREATE INDEX IX_EmployeePositionAssignmentEvents_Revision_Employee ON dbo.EmployeePositionAssignmentEvents(RevisionId,EmployeeId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_EmployeePositionAssignmentEvents_Employee_OccurredAt')
 CREATE INDEX IX_EmployeePositionAssignmentEvents_Employee_OccurredAt ON dbo.EmployeePositionAssignmentEvents(EmployeeId,OccurredAtUtc);");
    }
}
