/*
    Production Monitoring System v35
    CORRECTED actual PLC downtime M-bit mapping.

    MachineNo values below are copied from the user's AndonDB query result.
    39 machines x 5 reasons = 195 unique inputs, M100 through M294.
    M bit ON = downtime starts; M bit OFF = downtime ends.

    Run only after Upgrade_DowntimeMonitoring_v35.sql.
*/
USE AndonDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @Mapping TABLE
(
    MachineNo NVARCHAR(50) NOT NULL,
    DowntimeReason NVARCHAR(50) NOT NULL,
    PlcAddress NVARCHAR(20) NOT NULL,
    Priority INT NOT NULL,
    PRIMARY KEY (MachineNo, DowntimeReason),
    UNIQUE (PlcAddress)
);

INSERT INTO @Mapping (MachineNo, DowntimeReason, PlcAddress, Priority)
VALUES
        (N'Doosan(19-21)', N'Breakdown', N'M100', 1),
        (N'Doosan(19-21)', N'Quality Issue', N'M101', 2),
        (N'Doosan(19-21)', N'Material Shortage', N'M102', 3),
        (N'Doosan(19-21)', N'Setup', N'M103', 4),
        (N'Doosan(19-21)', N'Operator Unavailable', N'M104', 5),
        (N'Doosan(20-22)', N'Breakdown', N'M105', 1),
        (N'Doosan(20-22)', N'Quality Issue', N'M106', 2),
        (N'Doosan(20-22)', N'Material Shortage', N'M107', 3),
        (N'Doosan(20-22)', N'Setup', N'M108', 4),
        (N'Doosan(20-22)', N'Operator Unavailable', N'M109', 5),
        (N'Doosan(25-45)', N'Breakdown', N'M110', 1),
        (N'Doosan(25-45)', N'Quality Issue', N'M111', 2),
        (N'Doosan(25-45)', N'Material Shortage', N'M112', 3),
        (N'Doosan(25-45)', N'Setup', N'M113', 4),
        (N'Doosan(25-45)', N'Operator Unavailable', N'M114', 5),
        (N'Doosan(24-47)', N'Breakdown', N'M115', 1),
        (N'Doosan(24-47)', N'Quality Issue', N'M116', 2),
        (N'Doosan(24-47)', N'Material Shortage', N'M117', 3),
        (N'Doosan(24-47)', N'Setup', N'M118', 4),
        (N'Doosan(24-47)', N'Operator Unavailable', N'M119', 5),
        (N'Doosan(23-49)', N'Breakdown', N'M120', 1),
        (N'Doosan(23-49)', N'Quality Issue', N'M121', 2),
        (N'Doosan(23-49)', N'Material Shortage', N'M122', 3),
        (N'Doosan(23-49)', N'Setup', N'M123', 4),
        (N'Doosan(23-49)', N'Operator Unavailable', N'M124', 5),
        (N'Doosan(26-46)', N'Breakdown', N'M125', 1),
        (N'Doosan(26-46)', N'Quality Issue', N'M126', 2),
        (N'Doosan(26-46)', N'Material Shortage', N'M127', 3),
        (N'Doosan(26-46)', N'Setup', N'M128', 4),
        (N'Doosan(26-46)', N'Operator Unavailable', N'M129', 5),
        (N'RIFA(64-65)', N'Breakdown', N'M130', 1),
        (N'RIFA(64-65)', N'Quality Issue', N'M131', 2),
        (N'RIFA(64-65)', N'Material Shortage', N'M132', 3),
        (N'RIFA(64-65)', N'Setup', N'M133', 4),
        (N'RIFA(64-65)', N'Operator Unavailable', N'M134', 5),
        (N'RIFA(66-67)', N'Breakdown', N'M135', 1),
        (N'RIFA(66-67)', N'Quality Issue', N'M136', 2),
        (N'RIFA(66-67)', N'Material Shortage', N'M137', 3),
        (N'RIFA(66-67)', N'Setup', N'M138', 4),
        (N'RIFA(66-67)', N'Operator Unavailable', N'M139', 5),
        (N'HYUNDAI(134-135)', N'Breakdown', N'M140', 1),
        (N'HYUNDAI(134-135)', N'Quality Issue', N'M141', 2),
        (N'HYUNDAI(134-135)', N'Material Shortage', N'M142', 3),
        (N'HYUNDAI(134-135)', N'Setup', N'M143', 4),
        (N'HYUNDAI(134-135)', N'Operator Unavailable', N'M144', 5),
        (N'HYUNDAI(136-137)', N'Breakdown', N'M145', 1),
        (N'HYUNDAI(136-137)', N'Quality Issue', N'M146', 2),
        (N'HYUNDAI(136-137)', N'Material Shortage', N'M147', 3),
        (N'HYUNDAI(136-137)', N'Setup', N'M148', 4),
        (N'HYUNDAI(136-137)', N'Operator Unavailable', N'M149', 5),
        (N'M-01', N'Breakdown', N'M150', 1),
        (N'M-01', N'Quality Issue', N'M151', 2),
        (N'M-01', N'Material Shortage', N'M152', 3),
        (N'M-01', N'Setup', N'M153', 4),
        (N'M-01', N'Operator Unavailable', N'M154', 5),
        (N'M-02', N'Breakdown', N'M155', 1),
        (N'M-02', N'Quality Issue', N'M156', 2),
        (N'M-02', N'Material Shortage', N'M157', 3),
        (N'M-02', N'Setup', N'M158', 4),
        (N'M-02', N'Operator Unavailable', N'M159', 5),
        (N'M-03', N'Breakdown', N'M160', 1),
        (N'M-03', N'Quality Issue', N'M161', 2),
        (N'M-03', N'Material Shortage', N'M162', 3),
        (N'M-03', N'Setup', N'M163', 4),
        (N'M-03', N'Operator Unavailable', N'M164', 5),
        (N'M-04', N'Breakdown', N'M165', 1),
        (N'M-04', N'Quality Issue', N'M166', 2),
        (N'M-04', N'Material Shortage', N'M167', 3),
        (N'M-04', N'Setup', N'M168', 4),
        (N'M-04', N'Operator Unavailable', N'M169', 5),
        (N'ACE-1', N'Breakdown', N'M170', 1),
        (N'ACE-1', N'Quality Issue', N'M171', 2),
        (N'ACE-1', N'Material Shortage', N'M172', 3),
        (N'ACE-1', N'Setup', N'M173', 4),
        (N'ACE-1', N'Operator Unavailable', N'M174', 5),
        (N'ACE-2', N'Breakdown', N'M175', 1),
        (N'ACE-2', N'Quality Issue', N'M176', 2),
        (N'ACE-2', N'Material Shortage', N'M177', 3),
        (N'ACE-2', N'Setup', N'M178', 4),
        (N'ACE-2', N'Operator Unavailable', N'M179', 5),
        (N'ACE-3', N'Breakdown', N'M180', 1),
        (N'ACE-3', N'Quality Issue', N'M181', 2),
        (N'ACE-3', N'Material Shortage', N'M182', 3),
        (N'ACE-3', N'Setup', N'M183', 4),
        (N'ACE-3', N'Operator Unavailable', N'M184', 5),
        (N'ACE-4', N'Breakdown', N'M185', 1),
        (N'ACE-4', N'Quality Issue', N'M186', 2),
        (N'ACE-4', N'Material Shortage', N'M187', 3),
        (N'ACE-4', N'Setup', N'M188', 4),
        (N'ACE-4', N'Operator Unavailable', N'M189', 5),
        (N'RICO-1', N'Breakdown', N'M190', 1),
        (N'RICO-1', N'Quality Issue', N'M191', 2),
        (N'RICO-1', N'Material Shortage', N'M192', 3),
        (N'RICO-1', N'Setup', N'M193', 4),
        (N'RICO-1', N'Operator Unavailable', N'M194', 5),
        (N'RICO-2', N'Breakdown', N'M195', 1),
        (N'RICO-2', N'Quality Issue', N'M196', 2),
        (N'RICO-2', N'Material Shortage', N'M197', 3),
        (N'RICO-2', N'Setup', N'M198', 4),
        (N'RICO-2', N'Operator Unavailable', N'M199', 5),
        (N'RICO-3', N'Breakdown', N'M200', 1),
        (N'RICO-3', N'Quality Issue', N'M201', 2),
        (N'RICO-3', N'Material Shortage', N'M202', 3),
        (N'RICO-3', N'Setup', N'M203', 4),
        (N'RICO-3', N'Operator Unavailable', N'M204', 5),
        (N'PUMA P226', N'Breakdown', N'M205', 1),
        (N'PUMA P226', N'Quality Issue', N'M206', 2),
        (N'PUMA P226', N'Material Shortage', N'M207', 3),
        (N'PUMA P226', N'Setup', N'M208', 4),
        (N'PUMA P226', N'Operator Unavailable', N'M209', 5),
        (N'HYUNDAI SKT-2 P229', N'Breakdown', N'M210', 1),
        (N'HYUNDAI SKT-2 P229', N'Quality Issue', N'M211', 2),
        (N'HYUNDAI SKT-2 P229', N'Material Shortage', N'M212', 3),
        (N'HYUNDAI SKT-2 P229', N'Setup', N'M213', 4),
        (N'HYUNDAI SKT-2 P229', N'Operator Unavailable', N'M214', 5),
        (N'HYUNDAI SKT-4 P230', N'Breakdown', N'M215', 1),
        (N'HYUNDAI SKT-4 P230', N'Quality Issue', N'M216', 2),
        (N'HYUNDAI SKT-4 P230', N'Material Shortage', N'M217', 3),
        (N'HYUNDAI SKT-4 P230', N'Setup', N'M218', 4),
        (N'HYUNDAI SKT-4 P230', N'Operator Unavailable', N'M219', 5),
        (N'HYUNDAI SKT-5 P233', N'Breakdown', N'M220', 1),
        (N'HYUNDAI SKT-5 P233', N'Quality Issue', N'M221', 2),
        (N'HYUNDAI SKT-5 P233', N'Material Shortage', N'M222', 3),
        (N'HYUNDAI SKT-5 P233', N'Setup', N'M223', 4),
        (N'HYUNDAI SKT-5 P233', N'Operator Unavailable', N'M224', 5),
        (N'VMC-048', N'Breakdown', N'M225', 1),
        (N'VMC-048', N'Quality Issue', N'M226', 2),
        (N'VMC-048', N'Material Shortage', N'M227', 3),
        (N'VMC-048', N'Setup', N'M228', 4),
        (N'VMC-048', N'Operator Unavailable', N'M229', 5),
        (N'VMC-163', N'Breakdown', N'M230', 1),
        (N'VMC-163', N'Quality Issue', N'M231', 2),
        (N'VMC-163', N'Material Shortage', N'M232', 3),
        (N'VMC-163', N'Setup', N'M233', 4),
        (N'VMC-163', N'Operator Unavailable', N'M234', 5),
        (N'VMC-190', N'Breakdown', N'M235', 1),
        (N'VMC-190', N'Quality Issue', N'M236', 2),
        (N'VMC-190', N'Material Shortage', N'M237', 3),
        (N'VMC-190', N'Setup', N'M238', 4),
        (N'VMC-190', N'Operator Unavailable', N'M239', 5),
        (N'VMC-101', N'Breakdown', N'M240', 1),
        (N'VMC-101', N'Quality Issue', N'M241', 2),
        (N'VMC-101', N'Material Shortage', N'M242', 3),
        (N'VMC-101', N'Setup', N'M243', 4),
        (N'VMC-101', N'Operator Unavailable', N'M244', 5),
        (N'VMC-102', N'Breakdown', N'M245', 1),
        (N'VMC-102', N'Quality Issue', N'M246', 2),
        (N'VMC-102', N'Material Shortage', N'M247', 3),
        (N'VMC-102', N'Setup', N'M248', 4),
        (N'VMC-102', N'Operator Unavailable', N'M249', 5),
        (N'VMC-103', N'Breakdown', N'M250', 1),
        (N'VMC-103', N'Quality Issue', N'M251', 2),
        (N'VMC-103', N'Material Shortage', N'M252', 3),
        (N'VMC-103', N'Setup', N'M253', 4),
        (N'VMC-103', N'Operator Unavailable', N'M254', 5),
        (N'LTM-028', N'Breakdown', N'M255', 1),
        (N'LTM-028', N'Quality Issue', N'M256', 2),
        (N'LTM-028', N'Material Shortage', N'M257', 3),
        (N'LTM-028', N'Setup', N'M258', 4),
        (N'LTM-028', N'Operator Unavailable', N'M259', 5),
        (N'LTM-029', N'Breakdown', N'M260', 1),
        (N'LTM-029', N'Quality Issue', N'M261', 2),
        (N'LTM-029', N'Material Shortage', N'M262', 3),
        (N'LTM-029', N'Setup', N'M263', 4),
        (N'LTM-029', N'Operator Unavailable', N'M264', 5),
        (N'LTM-163', N'Breakdown', N'M265', 1),
        (N'LTM-163', N'Quality Issue', N'M266', 2),
        (N'LTM-163', N'Material Shortage', N'M267', 3),
        (N'LTM-163', N'Setup', N'M268', 4),
        (N'LTM-163', N'Operator Unavailable', N'M269', 5),
        (N'LTM-200', N'Breakdown', N'M270', 1),
        (N'LTM-200', N'Quality Issue', N'M271', 2),
        (N'LTM-200', N'Material Shortage', N'M272', 3),
        (N'LTM-200', N'Setup', N'M273', 4),
        (N'LTM-200', N'Operator Unavailable', N'M274', 5),
        (N'LTM-212', N'Breakdown', N'M275', 1),
        (N'LTM-212', N'Quality Issue', N'M276', 2),
        (N'LTM-212', N'Material Shortage', N'M277', 3),
        (N'LTM-212', N'Setup', N'M278', 4),
        (N'LTM-212', N'Operator Unavailable', N'M279', 5),
        (N'LTM-240', N'Breakdown', N'M280', 1),
        (N'LTM-240', N'Quality Issue', N'M281', 2),
        (N'LTM-240', N'Material Shortage', N'M282', 3),
        (N'LTM-240', N'Setup', N'M283', 4),
        (N'LTM-240', N'Operator Unavailable', N'M284', 5),
        (N'LTM-241', N'Breakdown', N'M285', 1),
        (N'LTM-241', N'Quality Issue', N'M286', 2),
        (N'LTM-241', N'Material Shortage', N'M287', 3),
        (N'LTM-241', N'Setup', N'M288', 4),
        (N'LTM-241', N'Operator Unavailable', N'M289', 5),
        (N'LTM-243', N'Breakdown', N'M290', 1),
        (N'LTM-243', N'Quality Issue', N'M291', 2),
        (N'LTM-243', N'Material Shortage', N'M292', 3),
        (N'LTM-243', N'Setup', N'M293', 4),
        (N'LTM-243', N'Operator Unavailable', N'M294', 5);

-- Validate the complete mapping before changing any database rows.
IF (SELECT COUNT(*) FROM @Mapping) <> 195
    THROW 51000, 'Expected exactly 195 PLC downtime mappings.', 1;

IF EXISTS
(
    SELECT 1
    FROM @Mapping x
    LEFT JOIN dbo.Machines m ON m.MachineNo = x.MachineNo
    WHERE m.MachineId IS NULL
)
    THROW 51001, 'A MachineNo in the mapping does not exist in dbo.Machines.', 1;

IF EXISTS
(
    SELECT 1
    FROM @Mapping x
    INNER JOIN dbo.Machines m ON m.MachineNo = x.MachineNo
    LEFT JOIN dbo.MachineDowntimeInput i
      ON i.MachineId = m.MachineId
     AND i.DowntimeReason = x.DowntimeReason
    WHERE i.DowntimeInputId IS NULL
)
    THROW 51002, 'Run Upgrade_DowntimeMonitoring_v35.sql first; required reason rows are missing.', 1;

-- Prevent overwriting an address assigned to a different machine/reason.
IF EXISTS
(
    SELECT 1
    FROM @Mapping x
    INNER JOIN dbo.Machines m ON m.MachineNo = x.MachineNo
    INNER JOIN dbo.MachineDowntimeInput i
      ON i.PlcAddress = x.PlcAddress
     AND NOT (i.MachineId = m.MachineId AND i.DowntimeReason = x.DowntimeReason)
)
    THROW 51004, 'One or more M bits are already assigned to a different downtime input.', 1;

UPDATE target
SET target.PlcAddress = source.PlcAddress,
    target.Priority = source.Priority,
    target.IsActive = 1
FROM dbo.MachineDowntimeInput target
INNER JOIN dbo.Machines machine ON machine.MachineId = target.MachineId
INNER JOIN @Mapping source
    ON source.MachineNo = machine.MachineNo
   AND source.DowntimeReason = target.DowntimeReason;

IF @@ROWCOUNT <> 195
    THROW 51003, 'Not all 195 PLC downtime input rows were updated.', 1;

COMMIT TRANSACTION;
GO

-- Verification: expected 195 rows, 195 unique M bits, and zero unassigned.
SELECT
    m.MachineId,
    m.MachineNo,
    i.DowntimeReason,
    i.PlcAddress,
    i.Priority,
    i.IsActive
FROM dbo.MachineDowntimeInput i
INNER JOIN dbo.Machines m ON m.MachineId = i.MachineId
ORDER BY m.MachineId, i.Priority;

SELECT
    COUNT(*) AS ConfiguredInputCount,
    COUNT(DISTINCT PlcAddress) AS UniqueMBitCount,
    MIN(PlcAddress) AS FirstMBit,
    MAX(PlcAddress) AS LastMBit,
    SUM(CASE WHEN PlcAddress IS NULL THEN 1 ELSE 0 END) AS UnassignedInputCount
FROM dbo.MachineDowntimeInput
WHERE IsActive = 1;
GO
