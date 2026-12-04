-- PartMaster table for Part No. & Cycle Time wise target dropdowns
IF OBJECT_ID('dbo.PartMaster', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PartMaster (
        PartId INT IDENTITY(1,1) PRIMARY KEY,
        PartName NVARCHAR(100) NOT NULL UNIQUE,
        CycleTimeSeconds INT NOT NULL DEFAULT 60,
        TargetPerShift INT NOT NULL DEFAULT 720
    );

    INSERT INTO dbo.PartMaster (PartName, CycleTimeSeconds, TargetPerShift)
    SELECT DISTINCT
           LTRIM(RTRIM(PartName)),
           CASE WHEN MAX(TargetPerShift) > 0
                THEN CASE WHEN 43200 / MAX(TargetPerShift) > 0 THEN 43200 / MAX(TargetPerShift) ELSE 1 END
                ELSE 60 END,
           CASE WHEN MAX(TargetPerShift) > 0 THEN MAX(TargetPerShift) ELSE 720 END
    FROM dbo.Machines
    WHERE NULLIF(LTRIM(RTRIM(PartName)), '') IS NOT NULL
    GROUP BY LTRIM(RTRIM(PartName));
END
GO
