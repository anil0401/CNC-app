-- Run this once against your EXISTING AndonDB database if you set it up before
-- these indexes were added to AndonDB_Schema.sql. Safe to run more than once.
USE AndonDB;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AlarmLog_Machine_EndTime' AND object_id = OBJECT_ID('dbo.AlarmLog'))
BEGIN
    CREATE INDEX IX_AlarmLog_Machine_EndTime ON dbo.AlarmLog (MachineId, EndTime) INCLUDE (StartTime, AlarmText);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AlarmLog_StartTime' AND object_id = OBJECT_ID('dbo.AlarmLog'))
BEGIN
    CREATE INDEX IX_AlarmLog_StartTime ON dbo.AlarmLog (StartTime);
END
GO
