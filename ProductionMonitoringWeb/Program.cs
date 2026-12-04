using System.Data;
using System.Security.Claims;
using AnilAndonV2.Communication;
using AnilAndonV2.Data;
using AnilAndonV2.Reporting;
using AnilAndonV2.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMonitoringWeb.Components;

var builder = WebApplication.CreateBuilder(args);

// Global safety traps to log and prevent unobserved background exceptions or JIT debug popups
AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
{
    try
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_crash.log");
        File.AppendAllText(logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} CRASH: {e.ExceptionObject}\n");
    }
    catch { }
};

TaskScheduler.UnobservedTaskException += (sender, e) =>
{
    try
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_crash.log");
        File.AppendAllText(logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} UNOBSERVED TASK EXCEPTION: {e.Exception}\n");
    }
    catch { }
    e.SetObserved();
};

// ---------------- Configuration ----------------
// Replaces the old App.config / ConfigurationManager lookup used by the
// WinForms app's DatabaseHelper.ConnString. Supports appsettings.json, UserSecrets,
// ConnectionStrings__AndonDB or ANDONDB_CONNECTION environment variables.
DatabaseHelper.ConnString = Environment.GetEnvironmentVariable("ANDONDB_CONNECTION")
    ?? builder.Configuration.GetConnectionString("AndonDB")
    ?? "";

// ---------------- Services ----------------
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<CurrentUserAccessor>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var idClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var roleClaim = context.Principal?.FindFirst(ClaimTypes.Role)?.Value ?? "";
                var svClaim = context.Principal?.FindFirst("sv")?.Value;
                if (!int.TryParse(idClaim, out int uid) || !int.TryParse(svClaim, out int cookieSv))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                try
                {
                    var state = DatabaseHelper.GetUserAuthState(uid);
                    if (state == null || !state.Value.IsActive ||
                        state.Value.SessionVersion != cookieSv ||
                        !string.Equals(state.Value.Role, roleClaim, StringComparison.Ordinal))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                }
                catch
                {
                    // If DB is temporarily unreachable, reject rather than trusting stale authority
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

// Authorization service (no FallbackPolicy => Dashboard & reports are OPEN by default for shop floor auto-startup)
builder.Services.AddAuthorization();

// The server-side poller uses direct FX5U MC Protocol 3E binary over Ethernet/TCP.
// It starts only when polling is enabled and a PLC IP address has been configured.
bool plcPollingEnabled = builder.Configuration.GetValue<bool>("PlcPolling:Enabled");
bool plcCommunicationEnabled = builder.Configuration.GetValue<bool>("PlcCommunication:Enabled");
string plcIpAddress = builder.Configuration["PlcCommunication:IpAddress"] ?? string.Empty;
builder.Services.AddSingleton<PlcPollingService>();
if (plcPollingEnabled && plcCommunicationEnabled && !string.IsNullOrWhiteSpace(plcIpAddress))
{
    builder.Services.AddHostedService(sp => sp.GetRequiredService<PlcPollingService>());
}
else
{
    Console.WriteLine("PLC polling is disabled. Configure PlcCommunication:IpAddress and enable PlcPolling/PlcCommunication to start FX5U MC Protocol polling.");
}

var app = builder.Build();

string? defaultAdminPassword = Environment.GetEnvironmentVariable("ANDON_ADMIN_PASSWORD")
    ?? builder.Configuration["Security:DefaultAdminPassword"];

// ---------------- First-run setup ----------------
try
{
    DatabaseHelper.EnsureDefaultAdmin(defaultAdminPassword);
}
catch (InvalidOperationException)
{
    // R9 FIX: Missing bootstrap secret when dbo.Users is empty must fail startup loudly.
    throw;
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Could not verify/create the default admin user at startup - " +
        "check the AndonDB connection string in appsettings.json. The app will keep running; " +
        "login will fail until SQL Server is reachable.");
}

// ---------------- Middleware ----------------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

// ---------------- Login / logout endpoints ----------------
// Plain (non-Blazor) POST endpoints, since setting an auth cookie requires
// writing to the HTTP response before the Blazor circuit takes over.
app.MapPost("/account/login", async (HttpContext http, [FromForm] string username, [FromForm] string password, [FromForm] string? returnUrl) =>
{
    try
    {
        DatabaseHelper.EnsureDefaultAdmin(defaultAdminPassword);
        var user = DatabaseHelper.ValidateLogin(username, password);

        if (user == null)
        {
            return Results.Redirect("/login?error=1");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role),
            new("sv", user.SessionVersion.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        string target = "/";
        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            string trimmed = returnUrl.Trim();
            if (IsLocalUrl(trimmed))
            {
                target = trimmed;
            }
        }

        return Results.LocalRedirect(target);
    }
    catch (Exception)
    {
        return Results.Redirect("/login?error=db");
    }
}).AllowAnonymous();

app.MapPost("/account/logout", async (HttpContext http, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(http);
    }
    catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException)
    {
        return Results.BadRequest("Invalid antiforgery token.");
    }

    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/");
}).AllowAnonymous();

static bool IsLocalUrl(string? url)
{
    if (string.IsNullOrEmpty(url)) return false;
    foreach (char c in url)
    {
        if (char.IsControl(c)) return false;
    }
    if (url[0] == '/')
    {
        if (url.Length == 1) return true;
        return url[1] != '/' && url[1] != '\\';
    }
    if (url.Length > 1 && url[0] == '~' && url[1] == '/')
    {
        return url.Length == 2 || (url[2] != '/' && url[2] != '\\');
    }
    return false;
}

// ---------------- Export Endpoints (Open / No Login Required) ----------------
app.MapGet("/export/dashboard-csv", (HttpContext http) =>
{
    DateTime productionDate = ShiftHelper.GetCurrentProductionDate(DateTime.Now);
    DataTable dt = DatabaseHelper.GetDashboardTable(productionDate, null, MachineGroups.VmcPrefix);

    var sb = new System.Text.StringBuilder();
    sb.AppendLine("MachineNo,PartName,TargetPerShift,S1Actual,S2Actual,IsActive");
    foreach (DataRow r in dt.Rows)
    {
        sb.AppendLine(string.Join(",",
            EscapeCsvCell(r["MachineNo"]),
            EscapeCsvCell(r["PartName"]),
            EscapeCsvCell(r["TargetPerShift"]),
            EscapeCsvCell(r["S1Actual"] == DBNull.Value ? 0 : r["S1Actual"]),
            EscapeCsvCell(r["S2Actual"] == DBNull.Value ? 0 : r["S2Actual"]),
            EscapeCsvCell(r["IsActive"])));
    }

    var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    return Results.File(bytes, "text/csv", $"ProductionReport_{DateTime.Now:ddMMyyyy}.csv");
});

static string EscapeCsvCell(object? val)
{
    if (val == null || val == DBNull.Value) return "";
    string s = val.ToString() ?? "";
    // CSV formula injection protection: if string starts with =, +, -, @, \t, \r, prepend single quote
    if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@' || s[0] == '\t' || s[0] == '\r'))
    {
        s = "'" + s;
    }
    // If contains comma, quote, or newline, escape quotes and wrap in quotes
    if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
    {
        s = "\"" + s.Replace("\"", "\"\"") + "\"";
    }
    return s;
}

static byte[] ReadAndDeleteTemp(string path)
{
    var bytes = File.ReadAllBytes(path);
    try { File.Delete(path); } catch { /* best effort */ }
    return bytes;
}

app.MapGet("/export/daily-report-excel", (DateTime date) =>
{
    DataTable dt = DailyReportHelper.BuildReportTable(date.Date);
    string path = Path.Combine(Path.GetTempPath(), $"DailyProduction_{date:ddMMyyyy}_{Guid.NewGuid():N}.xlsx");
    DailyReportHelper.ExportToExcel(dt, path, date.Date);
    return Results.File(ReadAndDeleteTemp(path),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        $"DailyProduction_{date:ddMMyyyy}.xlsx");
});

app.MapGet("/export/hourly-report-excel", (DateTime date, string? shift, int? machineId) =>
{
    DataTable dt = HourlyReportHelper.BuildPivotHourlyReportTable(date.Date, string.IsNullOrEmpty(shift) ? null : shift, machineId);
    string path = Path.Combine(Path.GetTempPath(), $"HourlyReport_{date:ddMMyyyy}_{Guid.NewGuid():N}.xlsx");
    HourlyReportHelper.ExportToExcel(dt, path, date.Date, shift ?? "");
    return Results.File(ReadAndDeleteTemp(path),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        $"HourlyReport_{date:ddMMyyyy}.xlsx");
});

app.MapGet("/export/production-history-excel", (DateTime from, DateTime to, int? machineId) =>
{
    DataTable dt = ProductionHistoryHelper.BuildHistoryTable(from.Date, to.Date, machineId);
    string path = Path.Combine(Path.GetTempPath(), $"ProductionHistory_{from:ddMMyyyy}_{to:ddMMyyyy}_{Guid.NewGuid():N}.xlsx");
    ProductionHistoryHelper.ExportToExcel(dt, path, from.Date, to.Date);
    return Results.File(ReadAndDeleteTemp(path),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        $"ProductionHistory_{from:ddMMyyyy}_to_{to:ddMMyyyy}.xlsx");
});

app.MapGet("/export/alarm-history-excel", (DateTime from, DateTime to, int? machineId, string? status) =>
{
    DataTable dt = AlarmHistoryHelper.BuildAlarmHistoryTable(from.Date, to.Date, machineId, status ?? "All");
    string path = Path.Combine(Path.GetTempPath(), $"AlarmHistory_{from:yyyyMMdd}_{to:yyyyMMdd}_{Guid.NewGuid():N}.xlsx");
    AlarmHistoryHelper.ExportToExcel(dt, path, from.Date, to.Date);
    return Results.File(ReadAndDeleteTemp(path),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        $"AlarmHistory_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
