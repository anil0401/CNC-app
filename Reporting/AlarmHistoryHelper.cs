using System;
using System.Data;
using System.Drawing;
using System.Linq;
using ClosedXML.Excel;
using AnilAndonV2.Data;

namespace AnilAndonV2.Reporting
{
    public static class AlarmHistoryHelper
    {
        public static DataTable BuildAlarmHistoryTable(DateTime fromDate, DateTime toDate, int? machineId = null, string statusFilter = "All")
        {
            DataTable raw = DatabaseHelper.GetAlarmHistoryRaw(fromDate, toDate, machineId, statusFilter);

            DataTable dt = new DataTable();

            dt.Columns.Add("Sr", typeof(int));
            dt.Columns.Add("Machine", typeof(string));
            dt.Columns.Add("Alarm", typeof(string));
            dt.Columns.Add("Start Time", typeof(string));
            dt.Columns.Add("End Time", typeof(string));
            dt.Columns.Add("Duration", typeof(string));
            dt.Columns.Add("Status", typeof(string));

            int sr = 1;

            foreach (DataRow r in raw.Rows)
            {
                DateTime start = Convert.ToDateTime(r["StartTime"]);

                bool open = r["EndTime"] == DBNull.Value;

                DateTime end =
                    open
                    ? DateTime.Now
                    : Convert.ToDateTime(r["EndTime"]);

                TimeSpan ts = end - start;

                dt.Rows.Add(
                    sr++,
                    r["MachineNo"].ToString(),
                    r["AlarmText"].ToString(),
                    start.ToString("dd-MMM-yyyy HH:mm:ss"),
                    open
                        ? "Ongoing"
                        : end.ToString("dd-MMM-yyyy HH:mm:ss"),
                    ts.TotalSeconds >= 0 ? FormatDuration(ts) : "00:00:00",
                    open ? "OPEN" : "CLOSED");
            }

            return dt;
        }

        /// <summary>
        /// Formats a TimeSpan as total elapsed HH:mm:ss without wrapping at 24 hours.
        /// </summary>
        public static string FormatDuration(TimeSpan ts)
        {
            if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
            long totalSeconds = (long)Math.Round(ts.TotalSeconds);
            long hours = totalSeconds / 3600;
            long minutes = (totalSeconds % 3600) / 60;
            long seconds = totalSeconds % 60;
            return $"{hours:00}:{minutes:00}:{seconds:00}";
        }

        /// <summary>
        /// Parses an HH:mm:ss duration string (supporting hours >= 24) into total seconds.
        /// </summary>
        public static double ParseDurationSeconds(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            var parts = text.Trim().Split(':');
            if (parts.Length == 3 &&
                long.TryParse(parts[0], out long h) &&
                long.TryParse(parts[1], out long m) &&
                long.TryParse(parts[2], out long s))
            {
                return Math.Max(0, h * 3600 + m * 60 + s);
            }
            return TimeSpan.TryParse(text, out TimeSpan ts) ? Math.Max(0, ts.TotalSeconds) : 0;
        }

        public static void ExportToExcel(
    DataTable dt,
    string fileName,
    DateTime fromDate,
    DateTime toDate)
        {
            using (XLWorkbook wb = new XLWorkbook())
            {
                //----------------------------------------------------------
                // Worksheets
                //----------------------------------------------------------

                IXLWorksheet dashboard = wb.Worksheets.Add("Dashboard");
                IXLWorksheet history = wb.Worksheets.Add("Alarm History");
                IXLWorksheet machine = wb.Worksheets.Add("Machine Summary");
                IXLWorksheet analysis = wb.Worksheets.Add("Alarm Analysis");

                //----------------------------------------------------------
                // KPI Calculation
                //----------------------------------------------------------

                int totalAlarms = dt.Rows.Count;

                int openAlarms =
                    dt.AsEnumerable()
                      .Count(r => r["Status"].ToString() == "OPEN");

                int closedAlarms = totalAlarms - openAlarms;

                double totalSeconds = 0;

                foreach (DataRow r in dt.Rows)
                {
                    totalSeconds += ParseDurationSeconds(r["Duration"]?.ToString());
                }

                TimeSpan totalDowntime =
                    TimeSpan.FromSeconds(totalSeconds);

                TimeSpan averageDuration =
                    totalAlarms == 0
                        ? TimeSpan.Zero
                        : TimeSpan.FromSeconds(totalSeconds / totalAlarms);

                TimeSpan longestAlarm = TimeSpan.Zero;

                foreach (DataRow r in dt.Rows)
                {
                    double sec = ParseDurationSeconds(r["Duration"]?.ToString());
                    if (sec > longestAlarm.TotalSeconds)
                        longestAlarm = TimeSpan.FromSeconds(sec);
                }

                //----------------------------------------------------------
                // Dashboard Header
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    dashboard,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "ALARM HISTORY DASHBOARD",
                    15);

                ReportStyleHelper.CreateReportInformation(
                    dashboard,
                    fromDate,
                    toDate);
                //----------------------------------------------------------
                // KPI Cards
                //----------------------------------------------------------

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    1,
                    "TOTAL ALARMS",
                    totalAlarms.ToString(),
                    XLColor.DarkBlue);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    4,
                    "OPEN",
                    openAlarms.ToString(),
                    XLColor.DarkOrange);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    7,
                    "CLOSED",
                    closedAlarms.ToString(),
                    XLColor.DarkGreen);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    10,
                    "DOWNTIME",
                    FormatDuration(totalDowntime),
                    XLColor.DarkRed);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    13,
                    "AVG TIME",
                    FormatDuration(averageDuration),
                    XLColor.DarkSlateBlue);
                //----------------------------------------------------------
                // DASHBOARD BODY
                //----------------------------------------------------------

                int topRow = 12;

                //==========================================================
                // TOP 10 MACHINES
                //==========================================================

                dashboard.Range($"A{topRow}:C{topRow}")
                    .Merge()
                    .Value = "TOP 10 MACHINES";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{topRow}:C{topRow}"));

                dashboard.Cell(topRow + 1, 1).Value = "Machine";
                dashboard.Cell(topRow + 1, 2).Value = "Alarm Count";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{topRow + 1}:B{topRow + 1}"));

                int machineRow = topRow + 2;

                var topMachines =
                    dt.AsEnumerable()
                      .GroupBy(r => r["Machine"].ToString())
                      .Select(g => new
                      {
                          Machine = g.Key,
                          Count = g.Count()
                      })
                      .OrderByDescending(x => x.Count)
                      .Take(10);

                foreach (var m in topMachines)
                {
                    dashboard.Cell(machineRow, 1).Value = m.Machine;
                    dashboard.Cell(machineRow, 2).Value = m.Count;
                    machineRow++;
                }

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range(
                        topRow + 1,
                        1,
                        machineRow - 1,
                        2));

                //==========================================================
                // TOP 10 ALARM TYPES
                //==========================================================

                dashboard.Range($"E{topRow}:H{topRow}")
                    .Merge()
                    .Value = "TOP 10 ALARM TYPES";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"E{topRow}:H{topRow}"));

                dashboard.Cell(topRow + 1, 5).Value = "Alarm";
                dashboard.Cell(topRow + 1, 6).Value = "Count";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"E{topRow + 1}:F{topRow + 1}"));

                int alarmRow = topRow + 2;

                var topAlarms =
                    dt.AsEnumerable()
                      .GroupBy(r => r["Alarm"].ToString())
                      .Select(g => new
                      {
                          Alarm = g.Key,
                          Count = g.Count()
                      })
                      .OrderByDescending(x => x.Count)
                      .Take(10);

                foreach (var a in topAlarms)
                {
                    dashboard.Cell(alarmRow, 5).Value = a.Alarm;
                    dashboard.Cell(alarmRow, 6).Value = a.Count;
                    alarmRow++;
                }

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range(
                        topRow + 1,
                        5,
                        alarmRow - 1,
                        6));
                //==========================================================
                // EXECUTIVE SUMMARY
                //==========================================================

                dashboard.Range($"J{topRow}:N{topRow}")
                    .Merge()
                    .Value = "EXECUTIVE SUMMARY";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"J{topRow}:N{topRow}"));

                dashboard.Cell(topRow + 1, 10).Value = "Date Range";
                dashboard.Cell(topRow + 1, 11).Value =
                    $"{fromDate:dd-MMM-yyyy} To {toDate:dd-MMM-yyyy}";

                dashboard.Cell(topRow + 2, 10).Value = "Total Alarms";
                dashboard.Cell(topRow + 2, 11).Value = totalAlarms;

                dashboard.Cell(topRow + 3, 10).Value = "Open";
                dashboard.Cell(topRow + 3, 11).Value = openAlarms;

                dashboard.Cell(topRow + 4, 10).Value = "Closed";
                dashboard.Cell(topRow + 4, 11).Value = closedAlarms;

                dashboard.Cell(topRow + 5, 10).Value = "Downtime";
                dashboard.Cell(topRow + 5, 11).Value =
                    FormatDuration(totalDowntime);

                dashboard.Cell(topRow + 6, 10).Value = "Average";
                dashboard.Cell(topRow + 6, 11).Value =
                    FormatDuration(averageDuration);

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range(
                        topRow + 1,
                        10,
                        topRow + 6,
                        11));
                //----------------------------------------------------------
                // MACHINE DOWNTIME SUMMARY
                //----------------------------------------------------------

                int summaryTitleRow = 26;

                dashboard.Range($"A{summaryTitleRow}:F{summaryTitleRow}")
                    .Merge();

                dashboard.Cell(summaryTitleRow, 1).Value = "MACHINE DOWNTIME SUMMARY";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{summaryTitleRow}:F{summaryTitleRow}"));

                dashboard.Cell(summaryTitleRow + 1, 1).Value = "Machine";
                dashboard.Cell(summaryTitleRow + 1, 2).Value = "Alarm Count";
                dashboard.Cell(summaryTitleRow + 1, 3).Value = "Downtime";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{summaryTitleRow + 1}:C{summaryTitleRow + 1}"));

                int summaryRow = summaryTitleRow + 2;

                var machineSummary =
                    dt.AsEnumerable()
                      .GroupBy(r => r["Machine"].ToString())
                      .Select(g => new
                      {
                          Machine = g.Key,
                          AlarmCount = g.Count(),

                          TotalSeconds =
                              g.Sum(x => ParseDurationSeconds(x["Duration"]?.ToString()))
                      })
                      .OrderByDescending(x => x.TotalSeconds);

                foreach (var item in machineSummary)
                {
                    dashboard.Cell(summaryRow, 1).Value = item.Machine;

                    dashboard.Cell(summaryRow, 2).Value =
                        item.AlarmCount;

                    dashboard.Cell(summaryRow, 3).Value =
                        FormatDuration(TimeSpan.FromSeconds(item.TotalSeconds));

                    summaryRow++;
                }

                ReportStyleHelper.ApplyBorders(
                    dashboard.Range(
                        summaryTitleRow + 1,
                        1,
                        summaryRow - 1,
                        3));

                ReportStyleHelper.ApplyAlternateRowColor(
                    dashboard,
                    summaryTitleRow + 2,
                    summaryRow - 1,
                    3);
                //----------------------------------------------------------
                // DASHBOARD FORMATTING
                //----------------------------------------------------------

                ReportStyleHelper.AutoFit(dashboard);

                ReportStyleHelper.ApplyPageSetup(dashboard);

                ReportStyleHelper.FreezeHeader(
                    dashboard,
                    11);

                ReportStyleHelper.ApplyFooter(
                    dashboard,
                    summaryRow + 3,
                    6);
                //----------------------------------------------------------
                // ALARM HISTORY SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    history,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "ALARM HISTORY REPORT",
                    dt.Columns.Count);

                ReportStyleHelper.CreateReportInformation(
                    history,
                    fromDate,
                    toDate);

                int headerRow = 8;

                // Column Headers
                for (int c = 0; c < dt.Columns.Count; c++)
                {
                    history.Cell(headerRow, c + 1).Value =
                        dt.Columns[c].ColumnName;
                }

                ReportStyleHelper.ApplyHeaderStyle(
                    history.Range(
                        headerRow,
                        1,
                        headerRow,
                        dt.Columns.Count));
                //----------------------------------------------------------
                // DATA
                //----------------------------------------------------------

                int dataRow = headerRow + 1;

                foreach (DataRow dr in dt.Rows)
                {
                    for (int c = 0; c < dt.Columns.Count; c++)
                    {
                        history.Cell(dataRow, c + 1).Value =
                            dr[c]?.ToString();
                    }

                    string status =
                        dr["Status"].ToString();

                    if (status == "OPEN")
                    {
                        history.Cell(dataRow, dt.Columns.Count)
                            .Style.Fill.BackgroundColor =
                            XLColor.LightPink;

                        history.Cell(dataRow, dt.Columns.Count)
                            .Style.Font.Bold = true;

                        history.Cell(dataRow, dt.Columns.Count)
                            .Style.Font.FontColor =
                            XLColor.DarkRed;
                    }
                    else
                    {
                        history.Cell(dataRow, dt.Columns.Count)
                            .Style.Fill.BackgroundColor =
                            XLColor.LightGreen;
                    }

                    dataRow++;
                }
                //----------------------------------------------------------
                // TOTAL
                //----------------------------------------------------------

                history.Cell(dataRow, 1).Value = "TOTAL";

                history.Cell(dataRow, 2).Value = totalAlarms;

                ReportStyleHelper.ApplyTotalStyle(
                    history.Range(
                        dataRow,
                        1,
                        dataRow,
                        dt.Columns.Count));
                //----------------------------------------------------------
                // FORMATTING
                //----------------------------------------------------------

                ReportStyleHelper.ApplyBorders(
                    history.Range(
                        headerRow,
                        1,
                        dataRow,
                        dt.Columns.Count));

                ReportStyleHelper.ApplyAlternateRowColor(
                    history,
                    headerRow + 1,
                    dataRow - 1,
                    dt.Columns.Count);

                history.Range(
                    headerRow,
                    1,
                    dataRow - 1,
                    dt.Columns.Count)
                    .SetAutoFilter();

                ReportStyleHelper.AutoFit(history);

                ReportStyleHelper.FreezeHeader(
                    history,
                    headerRow);

                ReportStyleHelper.ApplyPageSetup(
                    history);

                ReportStyleHelper.ApplyFooter(
                    history,
                    dataRow + 3,
                    dt.Columns.Count);
                //----------------------------------------------------------
                // MACHINE SUMMARY SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    machine,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "MACHINE ALARM SUMMARY",
                    6);

                ReportStyleHelper.CreateReportInformation(
                    machine,
                    fromDate,
                    toDate);

                int machineHeaderRow = 8;

                machine.Cell(machineHeaderRow, 1).Value = "Rank";
                machine.Cell(machineHeaderRow, 2).Value = "Machine";
                machine.Cell(machineHeaderRow, 3).Value = "Alarm Count";
                machine.Cell(machineHeaderRow, 4).Value = "Total Downtime";
                machine.Cell(machineHeaderRow, 5).Value = "Average Duration";

                ReportStyleHelper.ApplyHeaderStyle(
                    machine.Range(
                        machineHeaderRow,
                        1,
                        machineHeaderRow,
                        5));
                int machineDataRow = machineHeaderRow + 1;

                int rank = 1;

                var machineData =
                    dt.AsEnumerable()
                      .GroupBy(r => r["Machine"].ToString())
                      .Select(g =>
                      {
                          double seconds =
                              g.Sum(x => ParseDurationSeconds(x["Duration"]?.ToString()));

                          return new
                          {
                              Machine = g.Key,
                              AlarmCount = g.Count(),
                              TotalSeconds = seconds,
                              AvgSeconds =
                                  g.Count() == 0
                                  ? 0
                                  : seconds / g.Count()
                          };
                      })
                      .OrderByDescending(x => x.TotalSeconds);

                foreach (var m in machineData)
                {
                    machine.Cell(machineDataRow, 1).Value = rank++;

                    machine.Cell(machineDataRow, 2).Value =
                        m.Machine;

                    machine.Cell(machineDataRow, 3).Value =
                        m.AlarmCount;

                    machine.Cell(machineDataRow, 4).Value =
                        FormatDuration(TimeSpan.FromSeconds(m.TotalSeconds));

                    machine.Cell(machineDataRow, 5).Value =
                        FormatDuration(TimeSpan.FromSeconds(m.AvgSeconds));

                    machineDataRow++;
                }
                ReportStyleHelper.ApplyBorders(
    machine.Range(
        machineHeaderRow,
        1,
        machineDataRow - 1,
        5));

                ReportStyleHelper.ApplyAlternateRowColor(
                    machine,
                    machineHeaderRow + 1,
                    machineDataRow - 1,
                    5);

                machine.Range(
                    machineHeaderRow,
                    1,
                    machineDataRow - 1,
                    5)
                    .SetAutoFilter();

                ReportStyleHelper.AutoFit(machine);

                ReportStyleHelper.FreezeHeader(
                    machine,
                    machineHeaderRow);

                ReportStyleHelper.ApplyPageSetup(machine);

                ReportStyleHelper.ApplyFooter(
                    machine,
                    machineDataRow + 3,
                    5);
                //----------------------------------------------------------
                // ALARM ANALYSIS SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    analysis,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "ALARM ANALYSIS",
                    6);

                ReportStyleHelper.CreateReportInformation(
                    analysis,
                    fromDate,
                    toDate);

                int analysisHeaderRow = 8;

                analysis.Cell(analysisHeaderRow, 1).Value = "Rank";
                analysis.Cell(analysisHeaderRow, 2).Value = "Alarm Type";
                analysis.Cell(analysisHeaderRow, 3).Value = "Count";
                analysis.Cell(analysisHeaderRow, 4).Value = "%";
                analysis.Cell(analysisHeaderRow, 5).Value = "Pareto %";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range(
                        analysisHeaderRow,
                        1,
                        analysisHeaderRow,
                        5));
                int analysisRow = analysisHeaderRow + 1;

                int alarmRank = 1;

                double runningPercent = 0;

                var alarmSummary =
                    dt.AsEnumerable()
                      .GroupBy(r => r["Alarm"].ToString())
                      .Select(g => new
                      {
                          Alarm = g.Key,
                          Count = g.Count()
                      })
                      .OrderByDescending(x => x.Count);

                foreach (var a in alarmSummary)
                {
                    double percent =
                        totalAlarms == 0
                        ? 0
                        : a.Count * 100.0 / totalAlarms;

                    runningPercent += percent;

                    analysis.Cell(analysisRow, 1).Value =
                        alarmRank++;

                    analysis.Cell(analysisRow, 2).Value =
                        a.Alarm;

                    analysis.Cell(analysisRow, 3).Value =
                        a.Count;

                    analysis.Cell(analysisRow, 4).Value =
                        percent;

                    analysis.Cell(analysisRow, 5).Value =
                        runningPercent;

                    analysis.Cell(analysisRow, 4)
                        .Style.NumberFormat.Format = "0.00";

                    analysis.Cell(analysisRow, 5)
                        .Style.NumberFormat.Format = "0.00";

                    analysisRow++;
                }
                ReportStyleHelper.ApplyBorders(
    analysis.Range(
        analysisHeaderRow,
        1,
        analysisRow - 1,
        5));

                ReportStyleHelper.ApplyAlternateRowColor(
                    analysis,
                    analysisHeaderRow + 1,
                    analysisRow - 1,
                    5);

                analysis.Range(
                    analysisHeaderRow,
                    1,
                    analysisRow - 1,
                    5)
                    .SetAutoFilter();

                ReportStyleHelper.AutoFit(analysis);

                ReportStyleHelper.FreezeHeader(
                    analysis,
                    analysisHeaderRow);

                ReportStyleHelper.ApplyPageSetup(
                    analysis);

                ReportStyleHelper.ApplyFooter(
                    analysis,
                    analysisRow + 3,
                    5);
                //----------------------------------------------------------
                // SAVE
                //----------------------------------------------------------

                ReportStyleHelper.SaveWorkbook(
                    wb,
                    fileName);
            }
        }
    }
}