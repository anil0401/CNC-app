using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Xunit;

namespace ProductionMonitoringWeb.Tests
{
    [Collection("LocalDb")]
    public class WebAppIntegrationTests : IAsyncLifetime
    {
        private readonly LocalDbFixture _fixture;
        private Process? _serverProcess;
        private string _baseUrl = "";

        public WebAppIntegrationTests(LocalDbFixture fixture)
        {
            _fixture = fixture;
        }

        public async Task InitializeAsync()
        {
            AnilAndonV2.Data.DatabaseHelper.ConnString = _fixture.ConnectionString;
            AnilAndonV2.Data.DatabaseHelper.EnsureUserSessionVersionColumn();
            if (!AnilAndonV2.Data.DatabaseHelper.UsernameExists("admin"))
                AnilAndonV2.Data.DatabaseHelper.InsertUser("admin", "TestAdmin@123", "Admin");

            int port = GetFreePort();
            _baseUrl = $"http://127.0.0.1:{port}";

            string appDll = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..",
                "bin", "Debug", "net8.0", "ProductionMonitoringWeb.dll"));

            var psi = new ProcessStartInfo("dotnet", $"\"{appDll}\" --urls {_baseUrl}")
            {
                WorkingDirectory = Path.GetDirectoryName(appDll)!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.Environment["ANDONDB_CONNECTION"] = _fixture.ConnectionString;
            psi.Environment["ANDON_ADMIN_PASSWORD"] = "TestAdmin@123";
            psi.Environment["PlcPolling__Enabled"] = "false";
            psi.Environment["PlcCommunication__Enabled"] = "false";
            psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

            _serverProcess = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start test web host.");

            using var probe = new HttpClient();
            for (int i = 0; i < 40; i++)
            {
                try
                {
                    var resp = await probe.GetAsync(_baseUrl + "/login");
                    if (resp.StatusCode == HttpStatusCode.OK)
                        return;
                }
                catch
                {
                    // Wait for Kestrel to start listening
                }
                await Task.Delay(250);
            }

            throw new TimeoutException($"Test web server did not respond at {_baseUrl} in time.");
        }

        public Task DisposeAsync()
        {
            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill(entireProcessTree: true);
                    _serverProcess.WaitForExit(3000);
                }
            }
            catch { }
            finally
            {
                _serverProcess?.Dispose();
            }
            return Task.CompletedTask;
        }

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        [Fact]
        public async Task Dashboards_RenderExpectedSectionsAndDowntimeColumns()
        {
            using var client = new HttpClient { BaseAddress = new Uri(_baseUrl) };

            string homeHtml = await client.GetStringAsync("/");
            Assert.Contains("Live Production Dashboard", homeHtml);
            Assert.Contains("S1 Down", homeHtml);
            Assert.Contains("S2 Down", homeHtml);

            string vmcHtml = await client.GetStringAsync("/vmc-dashboard");
            Assert.Contains("VMC Dashboard", vmcHtml);
            Assert.Contains("Downtime", vmcHtml);

            string ltmHtml = await client.GetStringAsync("/ltm-dashboard");
            Assert.Contains("LTM Dashboard", ltmHtml);
            Assert.Contains("Downtime", ltmHtml);
        }

        private async Task<HttpResponseMessage> PostLoginWithAntiforgeryAsync(
            HttpClient client, string username, string password, string returnUrl = "/")
        {
            string loginHtml = await client.GetStringAsync("/login");
            var match = System.Text.RegularExpressions.Regex.Match(
                loginHtml,
                @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
            Assert.True(match.Success, "Antiforgery token input must be present on /login form.");

            return await client.PostAsync("/account/login", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("__RequestVerificationToken", match.Groups[1].Value),
                new KeyValuePair<string, string>("username", username),
                new KeyValuePair<string, string>("password", password),
                new KeyValuePair<string, string>("returnUrl", returnUrl)
            }));
        }

        [Fact]
        public async Task MachinePlanning_RequiresAdminAuth_AndLoadsAfterLogin()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = true,
                CookieContainer = new CookieContainer()
            };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(_baseUrl) };

            var unauthResp = await client.GetAsync("/machine-planning");
            Assert.Equal(HttpStatusCode.Redirect, unauthResp.StatusCode);
            Assert.Contains("/login", unauthResp.Headers.Location?.ToString() ?? "");

            var loginResp = await PostLoginWithAntiforgeryAsync(client, "admin", "TestAdmin@123", "/machine-planning");
            Assert.Equal(HttpStatusCode.Redirect, loginResp.StatusCode);

            var authResp = await client.GetAsync("/machine-planning");
            Assert.Equal(HttpStatusCode.OK, authResp.StatusCode);
            string html = await authResp.Content.ReadAsStringAsync();
            Assert.Contains("Machine Planning", html);
            Assert.Contains("Part No. Wise Target", html);
            Assert.Contains("Target / Shift (Manual Override", html);
            Assert.Contains("Add Part", html);
            Assert.Contains("Auto Target / Shift", html);
            Assert.DoesNotContain("Cycle Time Wise Target", html);
        }

        [Fact]
        public async Task Settings_OnlyShowsMachineHardwareConfig_WithoutPlanFields()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = true,
                CookieContainer = new CookieContainer()
            };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(_baseUrl) };

            await PostLoginWithAntiforgeryAsync(client, "admin", "TestAdmin@123", "/settings");

            var resp = await client.GetAsync("/settings");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            string html = await resp.Content.ReadAsStringAsync();
            Assert.Contains("Machine No.", html);
            Assert.Contains("S1 PLC Register", html);
            Assert.DoesNotContain("Target/Shift", html);
            Assert.DoesNotContain("Part Name", html);
        }

        [Fact]
        public async Task Login_RejectsProtocolRelativeReturnUrl_And_RequiresAntiforgery()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = true,
                CookieContainer = new CookieContainer()
            };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(_baseUrl) };

            string loginPage = await client.GetStringAsync("/login");
            Assert.DoesNotContain("admin123", loginPage);

            // Posting without antiforgery token must be rejected
            var noTokenResp = await client.PostAsync("/account/login", new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("username", "admin"),
                new KeyValuePair<string, string>("password", "TestAdmin@123")
            }));
            Assert.Equal(HttpStatusCode.BadRequest, noTokenResp.StatusCode);

            var resp = await PostLoginWithAntiforgeryAsync(client, "admin", "TestAdmin@123", "//evil.example/phish");
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            Assert.Equal("/", resp.Headers.Location?.ToString());

            // Logout without antiforgery token must also be rejected
            var logoutNoToken = await client.PostAsync("/account/logout", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
            Assert.Equal(HttpStatusCode.BadRequest, logoutNoToken.StatusCode);
        }
    }
}
