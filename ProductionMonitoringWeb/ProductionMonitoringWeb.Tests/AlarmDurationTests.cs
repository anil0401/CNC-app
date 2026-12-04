using System;
using AnilAndonV2.Reporting;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    public class AlarmDurationTests
    {
        [Theory]
        [InlineData(86399, "23:59:59")]
        [InlineData(86400, "24:00:00")]
        [InlineData(93600, "26:00:00")]
        [InlineData(180005, "50:00:05")]
        public void FormatDuration_Exceeding24Hours_DoesNotWrap(long seconds, string expected)
        {
            Assert.Equal(expected, AlarmHistoryHelper.FormatDuration(TimeSpan.FromSeconds(seconds)));
        }

        [Fact]
        public void ParseDurationSeconds_Over24Hours_ParsesCorrectly()
        {
            Assert.Equal(93600, AlarmHistoryHelper.ParseDurationSeconds("26:00:00"));
        }
    }
}
