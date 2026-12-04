using System;
using AnilAndonV2.Communication;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    public class ShiftHelperTests
    {
        [Theory]
        [InlineData(2026, 11, 30, 6, 0, 0, "S1")]
        [InlineData(2026, 11, 30, 12, 30, 0, "S1")]
        [InlineData(2026, 11, 30, 17, 59, 59, "S1")]
        [InlineData(2026, 11, 30, 18, 0, 0, "S2")]
        [InlineData(2026, 11, 30, 23, 59, 59, "S2")]
        [InlineData(2026, 12, 1, 0, 0, 0, "S2")]
        [InlineData(2026, 12, 1, 5, 59, 59, "S2")]
        public void GetCurrentShiftCode_ReturnsExpectedShift(
            int year, int month, int day, int hour, int min, int sec, string expected)
        {
            var dt = new DateTime(year, month, day, hour, min, sec);
            Assert.Equal(expected, ShiftHelper.GetCurrentShiftCode(dt));
        }

        [Fact]
        public void GetCurrentProductionDate_Before0600_ReturnsPreviousDay()
        {
            var dt = new DateTime(2026, 12, 1, 5, 59, 59);
            Assert.Equal(new DateTime(2026, 11, 30), ShiftHelper.GetCurrentProductionDate(dt));
        }

        [Fact]
        public void GetCurrentProductionDate_At0600_ReturnsSameDay()
        {
            var dt = new DateTime(2026, 12, 1, 6, 0, 0);
            Assert.Equal(new DateTime(2026, 12, 1), ShiftHelper.GetCurrentProductionDate(dt));
        }

        [Fact]
        public void GetShiftStart_S1AndS2AcrossMidnight_ReturnsExpectedStart()
        {
            var s1Time = new DateTime(2026, 11, 30, 14, 15, 0);
            Assert.Equal(new DateTime(2026, 11, 30, 6, 0, 0), ShiftHelper.GetShiftStart(s1Time, "S1"));

            var s2BeforeMidnight = new DateTime(2026, 11, 30, 22, 0, 0);
            Assert.Equal(new DateTime(2026, 11, 30, 18, 0, 0), ShiftHelper.GetShiftStart(s2BeforeMidnight, "S2"));

            var s2AfterMidnight = new DateTime(2026, 12, 1, 3, 30, 0);
            Assert.Equal(new DateTime(2026, 11, 30, 18, 0, 0), ShiftHelper.GetShiftStart(s2AfterMidnight, "S2"));
        }

        [Fact]
        public void ShiftDurationMinutes_Is720()
        {
            Assert.Equal(720, ShiftHelper.ShiftDurationMinutes());
        }

        [Theory]
        [InlineData("Breakdown", true)]
        [InlineData("Setup", true)]
        [InlineData("Operator Unavailable", true)]
        [InlineData("Material Shortage", true)]
        [InlineData("Quality Issue", true)]
        [InlineData("RUNNING", false)]
        [InlineData("IDLE", false)]
        [InlineData("BEHIND", false)]
        [InlineData("NO PLAN", false)]
        [InlineData("", false)]
        public void IsDowntimeReason_ClassifiesCorrectly(string status, bool expected)
        {
            Assert.Equal(expected, ShiftHelper.IsDowntimeReason(status));
        }

        [Theory]
        [InlineData("Breakdown", "DOWNTIME")]
        [InlineData("IDLE", "IDLE")]
        [InlineData("BEHIND", "BEHIND")]
        [InlineData("NO PLAN", "NO PLAN")]
        [InlineData("RUNNING", "RUNNING")]
        [InlineData("", "RUNNING")]
        public void CategorizeStatus_ReturnsExpectedCategory(string status, string expected)
        {
            Assert.Equal(expected, ShiftHelper.CategorizeStatus(status));
        }
    }
}
