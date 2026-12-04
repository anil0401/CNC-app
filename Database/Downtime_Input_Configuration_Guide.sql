/*
    PLC Downtime Input Configuration
    ---------------------------------
    Run Upgrade_DowntimeMonitoring_v35.sql first.
    Five reason rows are pre-created for each machine with PlcAddress = NULL.
    Do not enter guessed addresses: replace the NULL value only after the actual
    Mitsubishi M-bit address has been confirmed for that machine/reason.
*/

USE AndonDB;
GO

-- 1) Review all machine/reason rows and their current PLC mapping.
SELECT
    m.MachineNo,
    i.DowntimeInputId,
    i.DowntimeReason,
    i.PlcAddress,
    i.Priority,
    i.IsActive
FROM dbo.MachineDowntimeInput i
INNER JOIN dbo.Machines m ON m.MachineId = i.MachineId
ORDER BY m.DisplayOrder, m.MachineNo, i.Priority;
GO

/*
-- 2) Example update template (replace the placeholders with confirmed values):
UPDATE i
SET i.PlcAddress = N'<CONFIRMED_M_BIT_ADDRESS>'
FROM dbo.MachineDowntimeInput i
INNER JOIN dbo.Machines m ON m.MachineId = i.MachineId
WHERE m.MachineNo = N'<MACHINE_NUMBER>'
  AND i.DowntimeReason = N'<DOWNTIME_REASON>';
GO

-- 3) Priority controls which reason is displayed if multiple M bits are ON.
-- Lower number = higher display priority. Update only if you want a different rule.
UPDATE dbo.MachineDowntimeInput
SET Priority = <PRIORITY_NUMBER>
WHERE MachineId = <MACHINE_ID>
  AND DowntimeReason = N'<DOWNTIME_REASON>';
GO
*/

-- 4) Review current/ongoing and historical downtime events.
SELECT
    m.MachineNo,
    l.DowntimeReason,
    l.StartTime,
    l.EndTime,
    CASE WHEN l.EndTime IS NULL
         THEN DATEDIFF_BIG(SECOND, l.StartTime, SYSDATETIME())
         ELSE l.DurationSeconds END AS DurationSeconds,
    CASE WHEN l.EndTime IS NULL THEN N'Ongoing' ELSE N'Closed' END AS EventStatus
FROM dbo.MachineDowntimeLog l
INNER JOIN dbo.Machines m ON m.MachineId = l.MachineId
ORDER BY l.StartTime DESC;
GO
