using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class ProductWarrantySchemaInitializer
{
    public static async Task InitializeAsync(HRPortalDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync("""
IF OBJECT_ID(N'dbo.ProductWarrantyCustomers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyCustomers(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyCustomers PRIMARY KEY,
        CustomerCode nvarchar(40) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_CustomerCode DEFAULT N'',
        Name nvarchar(200) NOT NULL,
        ContactPerson nvarchar(100) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_ContactPerson DEFAULT N'',
        Phone nvarchar(40) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_Phone DEFAULT N'',
        Email nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_Email DEFAULT N'',
        Address nvarchar(1000) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_Address DEFAULT N'',
        Notes nvarchar(1000) NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_Notes DEFAULT N'',
        IsActive bit NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_IsActive DEFAULT 1,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyCustomers_UpdatedAtUtc DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyProducts(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyProducts PRIMARY KEY,
        Code nvarchar(2) NOT NULL,
        Title nvarchar(250) NOT NULL,
        WarrantyDurationDays int NULL,
        Description nvarchar(1000) NOT NULL CONSTRAINT DF_ProductWarrantyProducts_Description DEFAULT N'',
        IsActive bit NOT NULL CONSTRAINT DF_ProductWarrantyProducts_IsActive DEFAULT 1,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyProducts_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyProducts_UpdatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_ProductWarrantyProducts_Duration CHECK (WarrantyDurationDays IS NULL OR WarrantyDurationDays > 0)
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyDateCodeMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyDateCodeMappings(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyDateCodeMappings PRIMARY KEY,
        CodeType nvarchar(20) NOT NULL,
        EncodedCode nvarchar(10) NOT NULL,
        DecodedValue int NOT NULL,
        Title nvarchar(100) NOT NULL CONSTRAINT DF_ProductWarrantyDateCodeMappings_Title DEFAULT N'',
        IsActive bit NOT NULL CONSTRAINT DF_ProductWarrantyDateCodeMappings_IsActive DEFAULT 1,
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyDateCodeMappings_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_ProductWarrantyDateCodeMappings_Type CHECK (CodeType IN (N'Year',N'Month',N'Day'))
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyShipments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyShipments(
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyShipments PRIMARY KEY,
        ShipmentNumber nvarchar(40) NOT NULL,
        CustomerId int NOT NULL,
        DeclaredQuantity int NOT NULL,
        ShipmentDate date NOT NULL,
        WarehouseVoucherNumber nvarchar(100) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_Voucher DEFAULT N'',
        Description nvarchar(2000) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_Description DEFAULT N'',
        Status nvarchar(20) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_Status DEFAULT N'Draft',
        CreatedByEmployeeId int NULL,
        CreatedByName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_CreatedByName DEFAULT N'',
        CreatedByUserName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_CreatedByUserName DEFAULT N'',
        CreatedByPersonnelNumber nvarchar(50) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_CreatedByPersonnelNumber DEFAULT N'',
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyShipments_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        ConfirmedByEmployeeId int NULL,
        ConfirmedByName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyShipments_ConfirmedByName DEFAULT N'',
        ConfirmedAtUtc datetime2 NULL,
        CONSTRAINT CK_ProductWarrantyShipments_Quantity CHECK (DeclaredQuantity > 0),
        CONSTRAINT FK_ProductWarrantyShipments_Customer FOREIGN KEY(CustomerId)
            REFERENCES dbo.ProductWarrantyCustomers(Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyRegistrations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyRegistrations(
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyRegistrations PRIMARY KEY,
        ShipmentId int NOT NULL,
        ProductId int NOT NULL,
        QrHash nvarchar(64) NOT NULL,
        QrProtected nvarchar(max) NOT NULL,
        ProductCodeSnapshot nvarchar(2) NOT NULL,
        ProductTitleSnapshot nvarchar(250) NOT NULL,
        PackageDate date NOT NULL,
        WarrantyStartDate date NOT NULL,
        ScannedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyRegistrations_ScannedAtUtc DEFAULT SYSUTCDATETIME(),
        ScannedByEmployeeId int NULL,
        ScannedByName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyRegistrations_ScannedByName DEFAULT N'',
        ScannedByUserName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyRegistrations_ScannedByUserName DEFAULT N'',
        ScannedByPersonnelNumber nvarchar(50) NOT NULL CONSTRAINT DF_ProductWarrantyRegistrations_ScannedByPersonnelNumber DEFAULT N'',
        CONSTRAINT FK_ProductWarrantyRegistrations_Shipment FOREIGN KEY(ShipmentId)
            REFERENCES dbo.ProductWarrantyShipments(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_ProductWarrantyRegistrations_Product FOREIGN KEY(ProductId)
            REFERENCES dbo.ProductWarrantyProducts(Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyScanAttempts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyScanAttempts(
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyScanAttempts PRIMARY KEY,
        ShipmentId int NOT NULL,
        RegistrationId bigint NULL,
        QrHash nvarchar(64) NOT NULL,
        QrProtected nvarchar(max) NOT NULL,
        ResultCode nvarchar(20) NOT NULL,
        Message nvarchar(500) NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_Message DEFAULT N'',
        ProductCode nvarchar(2) NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_ProductCode DEFAULT N'',
        ScannedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_ScannedAtUtc DEFAULT SYSUTCDATETIME(),
        ScannedByEmployeeId int NULL,
        ScannedByName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_ScannedByName DEFAULT N'',
        ScannedByUserName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_ScannedByUserName DEFAULT N'',
        ScannedByPersonnelNumber nvarchar(50) NOT NULL CONSTRAINT DF_ProductWarrantyScanAttempts_ScannedByPersonnelNumber DEFAULT N'',
        CONSTRAINT FK_ProductWarrantyScanAttempts_Shipment FOREIGN KEY(ShipmentId)
            REFERENCES dbo.ProductWarrantyShipments(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_ProductWarrantyScanAttempts_Registration FOREIGN KEY(RegistrationId)
            REFERENCES dbo.ProductWarrantyRegistrations(Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ProductWarrantyInquiryLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductWarrantyInquiryLogs(
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductWarrantyInquiryLogs PRIMARY KEY,
        RegistrationId bigint NULL,
        CustomerId int NULL,
        QrHash nvarchar(64) NOT NULL,
        QrProtected nvarchar(max) NOT NULL,
        ReturnReference nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_ReturnReference DEFAULT N'',
        ResultCode nvarchar(20) NOT NULL,
        QueryDate date NOT NULL,
        QueriedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_QueriedAtUtc DEFAULT SYSUTCDATETIME(),
        ElapsedDays int NULL,
        DaysRemaining int NULL,
        IsWithinWarranty bit NULL,
        Message nvarchar(500) NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_Message DEFAULT N'',
        QueriedByEmployeeId int NULL,
        QueriedByName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_QueriedByName DEFAULT N'',
        QueriedByUserName nvarchar(200) NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_QueriedByUserName DEFAULT N'',
        QueriedByPersonnelNumber nvarchar(50) NOT NULL CONSTRAINT DF_ProductWarrantyInquiryLogs_QueriedByPersonnelNumber DEFAULT N'',
        CONSTRAINT FK_ProductWarrantyInquiryLogs_Registration FOREIGN KEY(RegistrationId)
            REFERENCES dbo.ProductWarrantyRegistrations(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_ProductWarrantyInquiryLogs_Customer FOREIGN KEY(CustomerId)
            REFERENCES dbo.ProductWarrantyCustomers(Id) ON DELETE NO ACTION
    );
END;

-- Upgrade existing protected QR payload columns without losing stored values.
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id=OBJECT_ID(N'dbo.ProductWarrantyRegistrations')
      AND name=N'QrProtected' AND max_length <> -1
)
    ALTER TABLE dbo.ProductWarrantyRegistrations ALTER COLUMN QrProtected nvarchar(max) NOT NULL;

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id=OBJECT_ID(N'dbo.ProductWarrantyScanAttempts')
      AND name=N'QrProtected' AND max_length <> -1
)
    ALTER TABLE dbo.ProductWarrantyScanAttempts ALTER COLUMN QrProtected nvarchar(max) NOT NULL;

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id=OBJECT_ID(N'dbo.ProductWarrantyInquiryLogs')
      AND name=N'QrProtected' AND max_length <> -1
)
    ALTER TABLE dbo.ProductWarrantyInquiryLogs ALTER COLUMN QrProtected nvarchar(max) NOT NULL;

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name=N'CK_ProductWarrantyDateCodeMappings_Type'
      AND (definition NOT LIKE N'%DayCharacter%' OR definition NOT LIKE N'%DayKey%')
)
    ALTER TABLE dbo.ProductWarrantyDateCodeMappings DROP CONSTRAINT CK_ProductWarrantyDateCodeMappings_Type;
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name=N'CK_ProductWarrantyDateCodeMappings_Type'
)
    ALTER TABLE dbo.ProductWarrantyDateCodeMappings
    ADD CONSTRAINT CK_ProductWarrantyDateCodeMappings_Type
    CHECK (CodeType IN (N'Year',N'Month',N'Day',N'DayCharacter',N'DayKey'));

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_ProductWarrantyCustomers_Code' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyCustomers'))
    CREATE UNIQUE INDEX UX_ProductWarrantyCustomers_Code ON dbo.ProductWarrantyCustomers(CustomerCode) WHERE CustomerCode <> N'';
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyCustomers_Name' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyCustomers'))
    CREATE INDEX IX_ProductWarrantyCustomers_Name ON dbo.ProductWarrantyCustomers(Name,IsActive);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_ProductWarrantyProducts_Code' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyProducts'))
    CREATE UNIQUE INDEX UX_ProductWarrantyProducts_Code ON dbo.ProductWarrantyProducts(Code);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_ProductWarrantyDateCodeMappings_Type_Code' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyDateCodeMappings'))
    CREATE UNIQUE INDEX UX_ProductWarrantyDateCodeMappings_Type_Code ON dbo.ProductWarrantyDateCodeMappings(CodeType,EncodedCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_ProductWarrantyShipments_Number' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyShipments'))
    CREATE UNIQUE INDEX UX_ProductWarrantyShipments_Number ON dbo.ProductWarrantyShipments(ShipmentNumber);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyShipments_Customer_Date' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyShipments'))
    CREATE INDEX IX_ProductWarrantyShipments_Customer_Date ON dbo.ProductWarrantyShipments(CustomerId,ShipmentDate,Status);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyShipments_Status_Created' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyShipments'))
    CREATE INDEX IX_ProductWarrantyShipments_Status_Created ON dbo.ProductWarrantyShipments(Status,CreatedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_ProductWarrantyRegistrations_QrHash' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyRegistrations'))
    CREATE UNIQUE INDEX UX_ProductWarrantyRegistrations_QrHash ON dbo.ProductWarrantyRegistrations(QrHash);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyRegistrations_StartDate' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyRegistrations'))
    CREATE INDEX IX_ProductWarrantyRegistrations_StartDate ON dbo.ProductWarrantyRegistrations(WarrantyStartDate,ProductId);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyRegistrations_Shipment' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyRegistrations'))
    CREATE INDEX IX_ProductWarrantyRegistrations_Shipment ON dbo.ProductWarrantyRegistrations(ShipmentId,ScannedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyScanAttempts_Shipment_Date' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyScanAttempts'))
    CREATE INDEX IX_ProductWarrantyScanAttempts_Shipment_Date ON dbo.ProductWarrantyScanAttempts(ShipmentId,ScannedAtUtc);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyInquiryLogs_Date_Result' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyInquiryLogs'))
    CREATE INDEX IX_ProductWarrantyInquiryLogs_Date_Result ON dbo.ProductWarrantyInquiryLogs(QueryDate,ResultCode);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_ProductWarrantyInquiryLogs_QrHash' AND object_id=OBJECT_ID(N'dbo.ProductWarrantyInquiryLogs'))
    CREATE INDEX IX_ProductWarrantyInquiryLogs_QrHash ON dbo.ProductWarrantyInquiryLogs(QrHash);
""");
    }
}
