using System;
using System.Data;
using System.Linq;
using AnilAndonV2.Data;
using Microsoft.Data.SqlClient;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    [Collection("LocalDb")]
    public class DatabaseIntegrationTests
    {
        private readonly LocalDbFixture _fixture;

        public DatabaseIntegrationTests(LocalDbFixture fixture)
        {
            _fixture = fixture;
            DatabaseHelper.ConnString = _fixture.ConnectionString;
        }

        [Fact]
        public void FreezeShiftTotal_PreservesCompletedShiftTotal_AndMarksFrozen()
        {
            var prodDate = new DateTime(2026, 11, 20);
            var s1 = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S1", out _);
            s1.CurrentCount = 500;
            DatabaseHelper.SaveShiftStatus(s1);

            var s2 = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _);
            s2.CurrentCount = 300;
            DatabaseHelper.SaveShiftStatus(s2);

            DatabaseHelper.FreezeShiftTotal(1, prodDate, "S2", 300);

            Assert.True(DatabaseHelper.IsShiftFrozen(1, prodDate, "S2"));

            DataTable dash = DatabaseHelper.GetDashboardTable(prodDate);
            DataRow row = dash.AsEnumerable().First(r => Convert.ToInt32(r["MachineId"]) == 1);
            Assert.Equal(500, Convert.ToInt32(row["S1Actual"]));
            Assert.Equal(300, Convert.ToInt32(row["S2Actual"]));
        }

        [Fact]
        public void CaptureHourlySnapshot_IsolatesS1AndS2Baselines()
        {
            var prodDate = new DateTime(2026, 11, 21);

            int h16 = DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 16, "S1", 400);
            int h17 = DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 17, "S1", 500);
            // S2 starts fresh from its own counter (1), must NOT subtract S1's 500
            int h18 = DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 18, "S2", 1);
            int h19 = DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 19, "S2", 45);

            Assert.Equal(400, h16);
            Assert.Equal(100, h17);
            Assert.Equal(1, h18);
            Assert.Equal(44, h19);
        }

        [Fact]
        public void CloseOpenAlarm_ClosesAllOpenAlarmsForMachine()
        {
            DatabaseHelper.OpenAlarm(2, "Machine Idle (no count change for 5+ min)");
            DatabaseHelper.OpenAlarm(2, "Machine Downtime: Breakdown");

            DatabaseHelper.CloseOpenAlarm(2);

            using var con = DatabaseHelper.GetConnection();
            con.Open();
            using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.AlarmLog WHERE MachineId = 2 AND EndTime IS NULL", con);
            int openCount = (int)cmd.ExecuteScalar();
            Assert.Equal(0, openCount);
        }

        [Fact]
        public void GetMachineDowntimeByDate_TracksOpenAndClosedDowntimePerShift()
        {
            var prodDate = DateTime.Today;
            DateTime s1Start = prodDate.AddHours(8);
            DateTime s1End = prodDate.AddHours(8).AddMinutes(15); // 900 seconds

            int inputId;
            using (var con = DatabaseHelper.GetConnection())
            {
                con.Open();
                using var getCmd = new SqlCommand(
                    "SELECT TOP 1 DowntimeInputId FROM dbo.MachineDowntimeInput WHERE MachineId = 1", con);
                inputId = (int)getCmd.ExecuteScalar();
            }

            var input = new DowntimeInputConfig
            {
                DowntimeInputId = inputId,
                MachineId = 1,
                MachineNo = "RJWL-21",
                DowntimeReason = "Breakdown",
                PlcAddress = "M100",
                Priority = 1
            };

            DatabaseHelper.OpenDowntimeEvent(input, s1Start);
            var openMap = DatabaseHelper.GetMachineDowntimeByDate(prodDate);
            Assert.True(openMap.ContainsKey(1));
            Assert.Equal("Breakdown", openMap[1].ActiveReason);
            Assert.NotNull(openMap[1].ActiveStartTime);

            DatabaseHelper.CloseDowntimeEvent(inputId, s1End);
            var closedMap = DatabaseHelper.GetMachineDowntimeByDate(prodDate);
            Assert.Equal(900, closedMap[1].S1DowntimeSeconds);
            Assert.Null(closedMap[1].ActiveStartTime);
        }

        [Fact]
        public void MachinePlanningAndPartMaster_SavePartAndUpdatePlan_WorksEndToEnd()
        {
            DatabaseHelper.SavePart(0, "PART-CYCLE-60", 60, 720);
            var parts = DatabaseHelper.GetAllParts();
            var saved = parts.FirstOrDefault(p => p.PartName == "PART-CYCLE-60");
            Assert.NotNull(saved);
            Assert.Equal(60, saved!.CycleTimeSeconds);
            Assert.Equal(720, saved.TargetPerShift);

            DatabaseHelper.UpdateMachinePlan(3, "PART-CYCLE-60", 720, false);
            var activeMachines = DatabaseHelper.GetActiveMachines();
            Assert.DoesNotContain(activeMachines, m => m.MachineId == 3);

            DatabaseHelper.UpdateMachinePlan(3, "PART-CYCLE-60", 720, true);
            activeMachines = DatabaseHelper.GetActiveMachines();
            var m3 = activeMachines.FirstOrDefault(m => m.MachineId == 3);
            Assert.NotNull(m3);
            Assert.Equal("PART-CYCLE-60", m3!.PartName);
            Assert.Equal(720, m3.TargetPerShift);

            DatabaseHelper.DeletePart(saved.PartId);
            Assert.DoesNotContain(DatabaseHelper.GetAllParts(), p => p.PartId == saved.PartId);
        }

        [Fact]
        public void SaveShiftStatus_CannotOverwriteFrozenShiftRow()
        {
            var prodDate = new DateTime(2026, 11, 22);
            var s2 = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _);
            s2.CurrentCount = 300;
            DatabaseHelper.SaveShiftStatus(s2);

            DatabaseHelper.FreezeShiftTotal(1, prodDate, "S2", 300);

            // Attempt to overwrite with a stale/post-reset row
            s2.CurrentCount = 0;
            s2.BaselineCount = 0;
            s2.Status = "RUNNING";
            bool selfHealed = DatabaseHelper.SaveShiftStatus(s2);

            Assert.False(selfHealed);
            var reloaded = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S2", out _);
            Assert.Equal(300, reloaded.CurrentCount);
            Assert.Equal("SHIFT ENDED", reloaded.Status);
        }

        [Fact]
        public void CaptureHourlySnapshot_OutOfOrderWrite_UsesChronologicalPredecessor()
        {
            var prodDate = new DateTime(2026, 11, 23);

            // Write hour 22 first, then hour 20 out of order, then hour 00 (next calendar morning in S2)
            DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 22, "S2", 200);
            DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 20, "S2", 120);
            int h00 = DatabaseHelper.CaptureHourlySnapshot(1, prodDate, 0, "S2", 250);

            // Hour 00 must use hour 22 (200) as chronological predecessor, not hour 20 (120)
            Assert.Equal(50, h00);

            // GetHourBaselineTotal must also return chronological latest (hour 00 = 250), not last written
            int baseline = DatabaseHelper.GetHourBaselineTotal(prodDate, "S2");
            Assert.True(baseline >= 250);
        }

        [Fact]
        public void PollCheckpoint_PersistsAcrossReload_And_ResetPasswordIncrementsSessionVersion()
        {
            var cp = new MachinePollCheckpointRow
            {
                MachineId = 2,
                LastShift = "S1",
                LastProductionDate = new DateTime(2026, 11, 24),
                LastHour = 17,
                LastGoodCount = 450,
                LastSuccessTime = new DateTime(2026, 11, 24, 17, 59, 55)
            };
            DatabaseHelper.UpsertPollCheckpoint(cp);

            var loaded = DatabaseHelper.LoadAllPollCheckpoints();
            Assert.True(loaded.ContainsKey(2));
            Assert.Equal("S1", loaded[2].LastShift);
            Assert.Equal(17, loaded[2].LastHour);
            Assert.Equal(450, loaded[2].LastGoodCount);

            DatabaseHelper.EnsureUserSessionVersionColumn();
            if (!DatabaseHelper.UsernameExists("sv_test_user"))
                DatabaseHelper.InsertUser("sv_test_user", "Pass1!", "Operator");

            var before = DatabaseHelper.ValidateLogin("sv_test_user", "Pass1!");
            Assert.NotNull(before);
            DatabaseHelper.ResetPassword(before!.UserId, "Pass2!");
            var after = DatabaseHelper.ValidateLogin("sv_test_user", "Pass2!");
            Assert.NotNull(after);
            Assert.Equal(before.SessionVersion + 1, after!.SessionVersion);
        }

        [Fact]
        public void EnsureShiftFinalisationColumns_BackfillsLegacyShiftEndedRows()
        {
            var prodDate = new DateTime(2026, 11, 25);
            var row = DatabaseHelper.GetOrCreateShiftStatus(1, prodDate, "S1", out _);
            row.CurrentCount = 420;
            DatabaseHelper.SaveShiftStatus(row);

            using (var con = DatabaseHelper.GetConnection())
            {
                con.Open();
                using var cmd = new SqlCommand(
                    @"UPDATE dbo.MachineShiftStatus
                      SET Status = N'SHIFT ENDED', IsFinal = 0, FinalCount = NULL
                      WHERE MachineId = 1 AND LogDate = @D AND ShiftCode = 'S1'", con);
                cmd.Parameters.AddWithValue("@D", prodDate.Date);
                cmd.ExecuteNonQuery();
            }

            DatabaseHelper.EnsureShiftFinalisationColumns();
            Assert.True(DatabaseHelper.IsShiftFrozen(1, prodDate, "S1"));

            DatabaseHelper.UnfreezeShiftTotal(1, prodDate, "S1");
            Assert.False(DatabaseHelper.IsShiftFrozen(1, prodDate, "S1"));
        }

        [Fact]
        public void OpenAlarm_DuplicateOpenAlarm_DoesNotCreateSecondRow()
        {
            DatabaseHelper.CloseOpenAlarm(3);
            DatabaseHelper.OpenAlarm(3, "Machine Downtime: Breakdown");
            DatabaseHelper.OpenAlarm(3, "Machine Downtime: Breakdown");

            using var con = DatabaseHelper.GetConnection();
            con.Open();
            using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.AlarmLog WHERE MachineId = 3 AND EndTime IS NULL", con);
            int openCount = (int)cmd.ExecuteScalar();
            Assert.Equal(1, openCount);
            DatabaseHelper.CloseOpenAlarm(3);
        }
    }
}
