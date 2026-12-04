using System;
using System.IO;
using AnilAndonV2.Data;
using Microsoft.Data.SqlClient;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    public sealed class LocalDbFixture : IDisposable
    {
        public const string TestDbName = "AndonDB_Test";
        public string ConnectionString { get; } =
            $"Server=(localdb)\\MSSQLLocalDB;Database={TestDbName};Trusted_Connection=True;TrustServerCertificate=True;";

        private string? _originalConnString;

        public LocalDbFixture()
        {
            _originalConnString = DatabaseHelper.ConnString;
            RecreateDatabase();
            CreateSchemaAndSeed();
            DatabaseHelper.ConnString = ConnectionString;
        }

        private static void RecreateDatabase()
        {
            using var con = new SqlConnection(
                "Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            con.Open();
            using var cmd = new SqlCommand($@"
                IF DB_ID('{TestDbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{TestDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{TestDbName}];
                END
                CREATE DATABASE [{TestDbName}];", con);
            cmd.ExecuteNonQuery();
        }

        private void CreateSchemaAndSeed()
        {
            using var con = new SqlConnection(ConnectionString);
            con.Open();

            string ddl = @"
                CREATE TABLE dbo.Users (
                    UserId INT IDENTITY(1,1) PRIMARY KEY,
                    Username NVARCHAR(50) NOT NULL UNIQUE,
                    PasswordHash NVARCHAR(200) NOT NULL,
                    Role NVARCHAR(20) NOT NULL DEFAULT ('Operator'),
                    IsActive BIT NOT NULL DEFAULT (1),
                    CreatedDate DATETIME NOT NULL DEFAULT (GETDATE())
                );

                CREATE TABLE dbo.ShiftMaster (
                    ShiftCode CHAR(2) NOT NULL PRIMARY KEY,
                    ShiftName NVARCHAR(50) NOT NULL,
                    StartTime TIME NOT NULL,
                    EndTime TIME NOT NULL
                );
                INSERT INTO dbo.ShiftMaster VALUES
                    ('S1', 'S1 (06:00 AM - 06:00 PM)', '06:00', '18:00'),
                    ('S2', 'S2 (06:00 PM - 06:00 AM)', '18:00', '06:00');

                CREATE TABLE dbo.Machines (
                    MachineId INT IDENTITY(1,1) PRIMARY KEY,
                    MachineNo NVARCHAR(50) NOT NULL UNIQUE,
                    PartName NVARCHAR(100) NULL,
                    S1Register NVARCHAR(10) NOT NULL,
                    S2Register NVARCHAR(10) NOT NULL,
                    TargetPerShift INT NOT NULL DEFAULT (128),
                    IsActive BIT NOT NULL DEFAULT (1),
                    DisplayOrder INT NOT NULL DEFAULT (0)
                );

                INSERT INTO dbo.Machines (MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive, DisplayOrder) VALUES
                    ('RJWL-21', 'PART-A', 'D1500', 'D2000', 720, 1, 1),
                    ('VMC-048', 'PART-B', 'D1560', 'D2060', 480, 1, 2),
                    ('LTM-028', 'PART-C', 'D1580', 'D2080', 360, 1, 3);

                CREATE TABLE dbo.MachineShiftStatus (
                    MachineId INT NOT NULL,
                    LogDate DATE NOT NULL,
                    ShiftCode CHAR(2) NOT NULL,
                    CurrentCount INT NOT NULL DEFAULT (0),
                    BaselineCount INT NOT NULL DEFAULT (0),
                    LastChangeTime DATETIME NOT NULL DEFAULT (GETDATE()),
                    IdleSeconds INT NOT NULL DEFAULT (0),
                    Status NVARCHAR(50) NOT NULL DEFAULT ('NO PLAN'),
                    LastPolled DATETIME NOT NULL DEFAULT (GETDATE()),
                    CONSTRAINT PK_MachineShiftStatus PRIMARY KEY (MachineId, LogDate, ShiftCode),
                    CONSTRAINT FK_MachineShiftStatus_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
                );

                CREATE TABLE dbo.ProductionLog (
                    LogId BIGINT IDENTITY(1,1) PRIMARY KEY,
                    MachineId INT NOT NULL,
                    LogDate DATE NOT NULL,
                    ShiftCode CHAR(2) NOT NULL,
                    LogTime DATETIME NOT NULL DEFAULT (GETDATE()),
                    CountValue INT NOT NULL,
                    Status NVARCHAR(50) NOT NULL,
                    CONSTRAINT FK_ProductionLog_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
                );

                CREATE TABLE dbo.AlarmLog (
                    AlarmId BIGINT IDENTITY(1,1) PRIMARY KEY,
                    MachineId INT NOT NULL,
                    AlarmText NVARCHAR(200) NOT NULL,
                    StartTime DATETIME NOT NULL DEFAULT (GETDATE()),
                    EndTime DATETIME NULL,
                    CONSTRAINT FK_AlarmLog_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
                );

                CREATE TABLE dbo.AppSettings (
                    SettingKey NVARCHAR(50) NOT NULL PRIMARY KEY,
                    SettingValue NVARCHAR(200) NOT NULL
                );
                INSERT INTO dbo.AppSettings VALUES
                    ('IdleThresholdMinutes', '5'),
                    ('BehindTargetRatioPct', '85'),
                    ('PollIntervalSeconds', '5');

                CREATE TABLE dbo.AutoReportLog (
                    LogDate DATE NOT NULL PRIMARY KEY,
                    GeneratedAt DATETIME NOT NULL DEFAULT (GETDATE()),
                    FilePath NVARCHAR(300) NULL
                );

                CREATE TABLE dbo.HourlyProduction (
                    MachineId INT NOT NULL,
                    LogDate DATE NOT NULL,
                    HourSlot INT NOT NULL,
                    ShiftCode CHAR(2) NOT NULL,
                    CumulativeCount INT NOT NULL,
                    HourlyCount INT NOT NULL,
                    CapturedAt DATETIME NOT NULL DEFAULT (GETDATE()),
                    CONSTRAINT PK_HourlyProduction PRIMARY KEY (MachineId, LogDate, HourSlot),
                    CONSTRAINT FK_HourlyProduction_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
                );

                CREATE TABLE dbo.MachineDowntimeInput (
                    DowntimeInputId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    MachineId INT NOT NULL,
                    DowntimeReason NVARCHAR(50) NOT NULL,
                    PlcAddress NVARCHAR(20) NULL,
                    Priority INT NOT NULL DEFAULT (100),
                    IsActive BIT NOT NULL DEFAULT (1),
                    CreatedAt DATETIME2(0) NOT NULL DEFAULT (SYSDATETIME()),
                    CONSTRAINT FK_MachineDowntimeInput_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId),
                    CONSTRAINT UQ_MachineDowntimeInput_Machine_Reason UNIQUE (MachineId, DowntimeReason)
                );

                INSERT INTO dbo.MachineDowntimeInput (MachineId, DowntimeReason, PlcAddress, Priority, IsActive)
                SELECT MachineId, N'Breakdown', N'M100', 1, 1 FROM dbo.Machines;

                CREATE TABLE dbo.MachineDowntimeLog (
                    DowntimeLogId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    DowntimeInputId INT NOT NULL,
                    MachineId INT NOT NULL,
                    DowntimeReason NVARCHAR(50) NOT NULL,
                    StartTime DATETIME2(0) NOT NULL,
                    EndTime DATETIME2(0) NULL,
                    DurationSeconds BIGINT NULL,
                    CONSTRAINT FK_MachineDowntimeLog_Input FOREIGN KEY (DowntimeInputId) REFERENCES dbo.MachineDowntimeInput(DowntimeInputId),
                    CONSTRAINT FK_MachineDowntimeLog_Machine FOREIGN KEY (MachineId) REFERENCES dbo.Machines(MachineId)
                );";

            using var cmd = new SqlCommand(ddl, con);
            cmd.ExecuteNonQuery();
        }

        public void Dispose()
        {
            DatabaseHelper.ConnString = _originalConnString!;
            try
            {
                using var con = new SqlConnection(
                    "Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
                con.Open();
                using var cmd = new SqlCommand($@"
                    IF DB_ID('{TestDbName}') IS NOT NULL
                    BEGIN
                        ALTER DATABASE [{TestDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                        DROP DATABASE [{TestDbName}];
                    END", con);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Ignore cleanup errors on teardown
            }
        }
    }

    [CollectionDefinition("LocalDb")]
    public class LocalDbCollection : ICollectionFixture<LocalDbFixture>
    {
    }
}
