/* Run this script against AndonDB before launching the updated application. */
USE AndonDB;
GO

/* =====================================================================
   PLC Downtime Monitoring (v35 enhancement)
   M-bit addresses are intentionally NULL until the real machine mapping
   is supplied. ON starts an event; OFF closes it.
   ===================================================================== */
IF OBJECT_ID('dbo.MachineDowntimeInput', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MachineDowntimeInput
    (
        DowntimeInputId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MachineId       INT NOT NULL,
        DowntimeReason  NVARCHAR(50) NOT NULL,
        PlcAddress      NVARCHAR(20) NULL,
        Priority        INT NOT NULL DEFAULT (100),
        IsActive        BIT NOT NULL DEFAULT (1),
        CreatedAt       DATETIME2(0) NOT NULL DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_MachineDowntimeInput_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId),
        CONSTRAINT UQ_MachineDowntimeInput_Machine_Reason UNIQUE (MachineId, DowntimeReason)
    );
END
GO

/* Seed the five agreed downtime reasons for every machine. Addresses remain NULL. */
MERGE dbo.MachineDowntimeInput AS tgt
USING
(
    SELECT m.MachineId, r.DowntimeReason, r.Priority
    FROM dbo.Machines m
    CROSS JOIN (VALUES
        (N'Breakdown', 1),
        (N'Quality Issue', 2),
        (N'Material Shortage', 3),
        (N'Setup', 4),
        (N'Operator Unavailable', 5)
    ) r(DowntimeReason, Priority)
) AS src
ON tgt.MachineId = src.MachineId AND tgt.DowntimeReason = src.DowntimeReason
WHEN NOT MATCHED THEN
    INSERT (MachineId, DowntimeReason, PlcAddress, Priority, IsActive)
    VALUES (src.MachineId, src.DowntimeReason, NULL, src.Priority, 1);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_MachineDowntimeInput_Machine_Address' AND object_id = OBJECT_ID('dbo.MachineDowntimeInput'))
    CREATE UNIQUE INDEX UX_MachineDowntimeInput_Machine_Address
        ON dbo.MachineDowntimeInput (MachineId, PlcAddress)
        WHERE PlcAddress IS NOT NULL;
GO

IF OBJECT_ID('dbo.MachineDowntimeLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MachineDowntimeLog
    (
        DowntimeLogId    BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        DowntimeInputId  INT NOT NULL,
        MachineId        INT NOT NULL,
        DowntimeReason   NVARCHAR(50) NOT NULL,
        StartTime        DATETIME2(0) NOT NULL,
        EndTime          DATETIME2(0) NULL,
        DurationSeconds  BIGINT NULL,
        CONSTRAINT FK_MachineDowntimeLog_Input FOREIGN KEY (DowntimeInputId) REFERENCES dbo.MachineDowntimeInput(DowntimeInputId),
        CONSTRAINT FK_MachineDowntimeLog_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
    );
    CREATE INDEX IX_MachineDowntimeLog_Machine_Start ON dbo.MachineDowntimeLog (MachineId, StartTime DESC);
    CREATE INDEX IX_MachineDowntimeLog_Open ON dbo.MachineDowntimeLog (MachineId, DowntimeInputId) WHERE EndTime IS NULL;
END
GO

/* Status text must hold the full configured downtime reason. */
ALTER TABLE dbo.MachineShiftStatus ALTER COLUMN Status NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.ProductionLog ALTER COLUMN Status NVARCHAR(50) NOT NULL;
GO

PRINT 'Downtime monitoring upgrade completed. M-bit addresses are unassigned (NULL).';
GO
