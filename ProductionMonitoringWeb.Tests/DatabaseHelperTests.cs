using System;
using System.Collections.Generic;
using AnilAndonV2.Communication;
using AnilAndonV2.Data;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    public class DatabaseHelperTests
    {
        [Fact]
        public void GetConnection_WhenConnStringNotConfigured_ThrowsInvalidOperationException()
        {
            string? original = DatabaseHelper.ConnString;
            try
            {
                DatabaseHelper.ConnString = string.Empty;
                Assert.Throws<InvalidOperationException>(() => DatabaseHelper.GetConnection());
            }
            finally
            {
                DatabaseHelper.ConnString = original!;
            }
        }

        [Fact]
        public void PlcPollingService_DoubleDispose_DoesNotThrowObjectDisposedException()
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>())
                .Build();

            var service = new PlcPollingService(config);
            service.Dispose();
            service.Dispose();
        }
    }
}
