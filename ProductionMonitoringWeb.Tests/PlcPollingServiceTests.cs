using System;
using System.Collections.Generic;
using System.Data;
using AnilAndonV2.Communication;
using AnilAndonV2.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    internal sealed class FakePlcClient : IPlcClient
    {
        public Dictionary<string, (bool Ok, int Value)> Registers { get; } = new();
        public bool IsConnected { get; set; } = true;
        public string LastError { get; set; } = string.Empty;

        public bool Connect() => IsConnected;
        public bool CheckConnection() => IsConnected;
        public void ClosePLC() { }
        public void Dispose() { }

        public bool TryReadDevice(string deviceName, out int value)
        {
            if (Registers.TryGetValue(deviceName, out var entry))
            {
                value = entry.Value;
                LastError = entry.Ok ? string.Empty : "Simulated PLC read failure";
                return entry.Ok;
            }
            value = 0;
            LastError = "Register not mocked: " + deviceName;
            return false;
        }
    }

    [Collection("LocalDb")]
    public class PlcPollingServiceTests
    {
        private readonly LocalDbFixture _fixture;

        public PlcPollingServiceTests(LocalDbFixture fixture)
        {
            _fixture = fixture;
            DatabaseHelper.ConnString = _fixture.ConnectionString;
        }

        private static PlcPollingService CreateService(FakePlcClient plc)
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["PlcCommunication:IpAddress"] = "127.0.0.1",
                    ["PlcCommunication:Port"] = "5000",
                    ["PlcCommunication:TimeoutMs"] = "500"
                })
                .Build();
            var svc = new PlcPollingService(config, plc);
            svc.RefreshMachineList();
            return svc;
        }

        private static void ResetCheckpoints()
        {
            DatabaseHelper.EnsurePollCheckpointTable();
            using var con = DatabaseHelper.GetConnection();
            con.Open();
            using var cmd = new SqlCommand("DELETE FROM dbo.MachinePollCheckpoint", con);
            cmd.ExecuteNonQuery();
        }

        [Fact]
        public void PollOnce_MidShiftRollback_DoesNotFreezeShift_AndAcceptsNewCount()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D1500"] = (true, 200);
            plc.Registers["D1560"] = (true, 100);
            plc.Registers["D1580"] = (true, 50);
            plc.Registers["M100"] = (true, 0);

            using var svc = CreateService(plc);
            var t1 = new DateTime(2026, 10, 1, 14, 0, 0);
            svc.PollOnce(t1);

            // Mid-shift PLC restart / counter clear at 14:00:05
            plc.Registers["D1500"] = (true, 5);
            svc.PollOnce(t1.AddSeconds(5));

            Assert.False(DatabaseHelper.IsShiftFrozen(1, t1.Date, "S1"));
            var row = DatabaseHelper.GetOrCreateShiftStatus(1, t1.Date, "S1", out _);
            Assert.Equal(5, row.CurrentCount);

            // Subsequent production must continue updating
            plc.Registers["D1500"] = (true, 12);
            svc.PollOnce(t1.AddSeconds(10));
            row = DatabaseHelper.GetOrCreateShiftStatus(1, t1.Date, "S1", out _);
            Assert.Equal(12, row.CurrentCount);

            // Mid-shift rollback must log an instantaneous (closed) Counter Rollback Detected alarm
            using var con = DatabaseHelper.GetConnection();
            con.Open();
            using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.AlarmLog WHERE MachineId = 1 AND AlarmText LIKE 'Counter Rollback Detected%' AND EndTime IS NOT NULL", con);
            Assert.True((int)cmd.ExecuteScalar() >= 1);
        }

        [Fact]
        public void PollOnce_S1At0602_DoesNotFreezeOnLowReads()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D1500"] = (true, 100);
            plc.Registers["D1560"] = (true, 50);
            plc.Registers["D1580"] = (true, 25);
            plc.Registers["M100"] = (true, 0);

            using var svc = CreateService(plc);
            var prodDate = new DateTime(2026, 10, 7);
            svc.PollOnce(new DateTime(2026, 10, 7, 6, 1, 0));

            // Two low reads in S1 inside 06:00-06:05 must NOT freeze S1
            plc.Registers["D1500"] = (true, 0);
            svc.PollOnce(new DateTime(2026, 10, 7, 6, 2, 0));
            svc.PollOnce(new DateTime(2026, 10, 7, 6, 2, 5));

            Assert.False(DatabaseHelper.IsShiftFrozen(1, prodDate, "S1"));
        }

        [Fact]
        public void PollOnce_DailyResetIn0559Window_RequiresTwoPolls_AndKeepsLastSuccessTimeFresh()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D2000"] = (true, 300);
            plc.Registers["D2060"] = (true, 150);
            plc.Registers["D2080"] = (true, 90);
            plc.Registers["M100"] = (true, 0);

            using var svc = CreateService(plc);
            var prodDate = new DateTime(2026, 10, 2);
            // 05:58:55 next morning belongs to prodDate 2026-10-02 S2
            svc.PollOnce(new DateTime(2026, 10, 3, 5, 58, 55));

            // Poll 1 after 05:59 reset: pending confirmation, saved count 300 preserved
            plc.Registers["D2000"] = (true, 0);
            svc.PollOnce(new DateTime(2026, 10, 3, 5, 59, 10));
            Assert.False(DatabaseHelper.IsShiftFrozen(1, prodDate, "S2"));
            Assert.Equal(300, DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _).CurrentCount);

            // Poll 2 confirms reset: durably frozen at 300
            svc.PollOnce(new DateTime(2026, 10, 3, 5, 59, 15));
            Assert.True(DatabaseHelper.IsShiftFrozen(1, prodDate, "S2"));
            var frozenRow = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _);
            Assert.Equal(300, frozenRow.CurrentCount);
            Assert.Equal("SHIFT ENDED", frozenRow.Status);

            // Poll 3 while frozen must STILL update LastSuccessTime so dashboard doesn't show COMM LOST
            var tFresh = new DateTime(2026, 10, 3, 5, 59, 50);
            svc.PollOnce(tFresh);
            var cps = DatabaseHelper.LoadAllPollCheckpoints();
            Assert.Equal(tFresh, cps[1].LastSuccessTime);
        }

        [Fact]
        public void PollOnce_SameShiftHourChange_UsesPreUpdateCount_NotCurrentCount()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D1500"] = (true, 100);
            plc.Registers["D1560"] = (true, 50);
            plc.Registers["D1580"] = (true, 25);
            plc.Registers["M100"] = (true, 0);

            using var svc = CreateService(plc);
            var prodDate = new DateTime(2026, 10, 4);
            svc.PollOnce(new DateTime(2026, 10, 4, 9, 59, 55));

            // At 10:00:05 count is 105; Hour 9 must finalize with 100, Hour 10 gets 5
            plc.Registers["D1500"] = (true, 105);
            svc.PollOnce(new DateTime(2026, 10, 4, 10, 0, 5));

            DataTable hourly = DatabaseHelper.GetHourlyProductionRaw(prodDate, "S1", 1);
            int h9 = Convert.ToInt32(hourly.Select("HourSlot = 9")[0]["HourlyCount"]);
            int h10 = Convert.ToInt32(hourly.Select("HourSlot = 10")[0]["HourlyCount"]);
            Assert.Equal(100, h9);
            Assert.Equal(5, h10);
        }

        [Fact]
        public void PollOnce_ShiftBoundary1800_FreezesAllThreeMachinesS1_AndIsolatesS2()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D1500"] = (true, 500);
            plc.Registers["D1560"] = (true, 300);
            plc.Registers["D1580"] = (true, 200);
            plc.Registers["D2000"] = (true, 1);
            plc.Registers["D2060"] = (true, 2);
            plc.Registers["D2080"] = (true, 3);
            plc.Registers["M100"] = (true, 0);

            using var svc = CreateService(plc);
            var prodDate = new DateTime(2026, 10, 5);
            svc.PollOnce(new DateTime(2026, 10, 5, 17, 59, 55));
            svc.PollOnce(new DateTime(2026, 10, 5, 18, 0, 5));

            Assert.True(DatabaseHelper.IsShiftFrozen(1, prodDate, "S1"));
            Assert.True(DatabaseHelper.IsShiftFrozen(2, prodDate, "S1"));
            Assert.True(DatabaseHelper.IsShiftFrozen(3, prodDate, "S1"));

            Assert.Equal(500, DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S1", out _).CurrentCount);
            Assert.Equal(1, DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _).CurrentCount);
            Assert.Equal(2, DatabaseHelper.GetOrCreateShiftStatus(2, prodDate, "S2", out _).CurrentCount);
            Assert.Equal(3, DatabaseHelper.GetOrCreateShiftStatus(3, prodDate, "S2", out _).CurrentCount);
        }

        [Fact]
        public void PollOnce_FailedReadAtHourBoundary_MarksPartialConnection_AndRecoversAfterRestart()
        {
            ResetCheckpoints();
            var plc = new FakePlcClient();
            plc.Registers["D1500"] = (true, 120);
            plc.Registers["D1560"] = (true, 60);
            plc.Registers["D1580"] = (true, 30);
            plc.Registers["M100"] = (true, 0);

            var prodDate = new DateTime(2026, 10, 6);
            using (var svc1 = CreateService(plc))
            {
                svc1.PollOnce(new DateTime(2026, 10, 6, 9, 59, 55));
                Assert.True(svc1.GetIsPlcConnected(new DateTime(2026, 10, 6, 9, 59, 55)));

                // Machine 1 fails at 10:00:00 while Machine 2 & 3 succeed
                plc.Registers["D1500"] = (false, 0);
                var tFail = new DateTime(2026, 10, 6, 10, 0, 0);
                svc1.PollOnce(tFail);
                // 30s later, Machine 1 is stale => global IsPlcConnected must be false
                Assert.False(svc1.GetIsPlcConnected(tFail.AddSeconds(30)));
            }

            // Simulate app restart with a brand new PlcPollingService instance at 10:00:35
            plc.Registers["D1500"] = (true, 130);
            using (var svc2 = CreateService(plc))
            {
                svc2.PollOnce(new DateTime(2026, 10, 6, 10, 0, 35));
                Assert.True(svc2.GetIsPlcConnected(new DateTime(2026, 10, 6, 10, 0, 35)));

                DataTable hourly = DatabaseHelper.GetHourlyProductionRaw(prodDate, "S1", 1);
                int h9 = Convert.ToInt32(hourly.Select("HourSlot = 9")[0]["HourlyCount"]);
                int h10 = Convert.ToInt32(hourly.Select("HourSlot = 10")[0]["HourlyCount"]);
                Assert.Equal(120, h9);
                Assert.Equal(10, h10);
            }
        }
    }
}
