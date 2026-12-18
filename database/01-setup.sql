-- Run in SSMS on a development SQL Server instance. Synthetic data only.
-- Safe to rerun: creates MediClaimDB and missing objects; seeds once.
IF DB_ID(N'MediClaimDB') IS NULL
    CREATE DATABASE MediClaimDB;
GO
USE MediClaimDB;
GO
IF OBJECT_ID('dbo.Members','U') IS NULL
CREATE TABLE dbo.Members (
    Id int IDENTITY PRIMARY KEY,
    MemberNumber nvarchar(30) NOT NULL UNIQUE,
    FullName nvarchar(100) NOT NULL
);
IF OBJECT_ID('dbo.Hospitals','U') IS NULL
CREATE TABLE dbo.Hospitals (
    Id int IDENTITY PRIMARY KEY,
    Name nvarchar(120) NOT NULL UNIQUE
);
IF OBJECT_ID('dbo.Policies','U') IS NULL
CREATE TABLE dbo.Policies (
    Id int IDENTITY PRIMARY KEY,
    MemberId int NOT NULL REFERENCES dbo.Members(Id),
    PolicyNumber nvarchar(30) NOT NULL UNIQUE,
    ValidFrom date NOT NULL, ValidTo date NOT NULL,
    MaxClaimAmount decimal(18,2) NOT NULL CHECK (MaxClaimAmount > 0),
    CONSTRAINT CK_PolicyDates CHECK (ValidTo >= ValidFrom)
);
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users (
    Id int IDENTITY PRIMARY KEY,
    UserName nvarchar(80) NOT NULL UNIQUE,
    PasswordHash nvarchar(512) NOT NULL,
    Role nvarchar(30) NOT NULL
);
IF OBJECT_ID('dbo.Claims','U') IS NULL
BEGIN
    CREATE TABLE dbo.Claims (
        Id int IDENTITY PRIMARY KEY,
        Reference nvarchar(40) NOT NULL UNIQUE,
        MemberId int NOT NULL REFERENCES dbo.Members(Id),
        HospitalId int NOT NULL REFERENCES dbo.Hospitals(Id),
        PolicyId int NOT NULL REFERENCES dbo.Policies(Id),
        ServiceDate date NOT NULL,
        Amount decimal(18,2) NOT NULL CHECK (Amount > 0),
        Description nvarchar(300) NOT NULL,
        Status nvarchar(20) NOT NULL CHECK (Status IN ('Pending','Approved','Rejected')),
        RejectionReason nvarchar(250) NULL,
        IsDeleted bit NOT NULL DEFAULT 0,
        CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        RowVersion rowversion NOT NULL
    );
    CREATE INDEX IX_Claims_Status_CreatedAt ON dbo.Claims(Status, CreatedAt DESC)
        INCLUDE (Amount, MemberId) WHERE IsDeleted = 0;
END;
IF OBJECT_ID('dbo.ClaimAuditLogs','U') IS NULL
CREATE TABLE dbo.ClaimAuditLogs (
    Id int IDENTITY PRIMARY KEY,
    ClaimId int NOT NULL REFERENCES dbo.Claims(Id),
    Action nvarchar(30) NOT NULL,
    Actor nvarchar(80) NOT NULL,
    CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
GO
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.Members WHERE MemberNumber=N'MEM-1001')
BEGIN
    INSERT dbo.Members(MemberNumber,FullName) VALUES
    (N'MEM-1001',N'Aisha Demo'),(N'MEM-1002',N'Omar Demo'),(N'MEM-1003',N'Maya Demo');
    INSERT dbo.Hospitals(Name) VALUES
    (N'Harbour Demo Hospital'),(N'Oasis Demo Clinic'),(N'Palm Demo Medical Centre');
    INSERT dbo.Policies(MemberId,PolicyNumber,ValidFrom,ValidTo,MaxClaimAmount)
    SELECT Id,CONCAT(N'POL-',MemberNumber), '2020-01-01','2099-12-31',25000
    FROM dbo.Members WHERE MemberNumber IN ('MEM-1001','MEM-1002','MEM-1003');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.Claims WHERE Reference=N'DEMO-1001')
BEGIN
    DECLARE @m int=(SELECT Id FROM dbo.Members WHERE MemberNumber='MEM-1001'),
            @h int=(SELECT Id FROM dbo.Hospitals WHERE Name='Harbour Demo Hospital'),
            @p int=(SELECT Id FROM dbo.Policies WHERE PolicyNumber='POL-MEM-1001');
    INSERT dbo.Claims(Reference,MemberId,HospitalId,PolicyId,ServiceDate,Amount,Description,Status,RejectionReason)
    VALUES ('DEMO-1001',@m,@h,@p,CONVERT(date,GETUTCDATE()),1250,'Consultation and diagnostic tests','Pending',NULL),
           ('DEMO-1002',@m,@h,@p,CONVERT(date,GETUTCDATE()),3850,'Outpatient procedure','Approved',NULL),
           ('DEMO-1003',@m,@h,@p,CONVERT(date,GETUTCDATE()),790,'Physiotherapy review','Rejected','Demo: supporting documentation missing');
    INSERT dbo.ClaimAuditLogs(ClaimId,Action,Actor)
    SELECT Id,CONCAT('Seed ',Status),'demo-seed' FROM dbo.Claims WHERE Reference IN ('DEMO-1001','DEMO-1002','DEMO-1003');
END;
COMMIT;
GO
CREATE OR ALTER VIEW dbo.vw_ClaimSummary
AS
SELECT c.Id,c.Reference,m.FullName AS MemberName,h.Name AS HospitalName,
       c.Amount,c.Status,c.ServiceDate,c.CreatedAt
FROM dbo.Claims c
JOIN dbo.Members m ON m.Id=c.MemberId
JOIN dbo.Hospitals h ON h.Id=c.HospitalId
WHERE c.IsDeleted=0;
GO
CREATE OR ALTER PROCEDURE dbo.usp_GetClaimStatus @ClaimId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id,Reference,Status,Amount,RejectionReason
    FROM dbo.Claims WHERE Id=@ClaimId AND IsDeleted=0;
END;
GO
SELECT * FROM dbo.vw_ClaimSummary ORDER BY Id;
