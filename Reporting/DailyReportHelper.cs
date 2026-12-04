using AnilAndonV2.Data;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;

namespace AnilAndonV2.Reporting
{
    public static class DailyReportHelper
    {
        public static DataTable BuildReportTable(DateTime date, string excludeMachineNoPrefix = null, string includeOnlyPrefix = null)
        {
            DataTable raw = DatabaseHelper.GetDashboardTable(date, includeOnlyPrefix, excludeMachineNoPrefix);

            DataTable report = new DataTable();
            report.Columns.Add("Sr.", typeof(int));
            report.Columns.Add("Machine No.", typeof(string));
            report.Columns.Add("Part Name", typeof(string));
            report.Columns.Add("S1 Target", typeof(int));
            report.Columns.Add("S1 Actual", typeof(int));
            report.Columns.Add("S1 %", typeof(string));
            report.Columns.Add("S1 Loss", typeof(string));
            report.Columns.Add("S2 Target", typeof(int));
            report.Columns.Add("S2 Actual", typeof(int));
            report.Columns.Add("S2 %", typeof(string));
            report.Columns.Add("S2 Loss", typeof(string));
            report.Columns.Add("Day Target", typeof(int));
            report.Columns.Add("Day Actual", typeof(int));
            report.Columns.Add("Day %", typeof(string));
            report.Columns.Add("Status", typeof(string));

            int sr = 1;
            foreach (DataRow r in raw.Rows)
            {
                string machineNo = r["MachineNo"].ToString();
                string partName = r["PartName"] == DBNull.Value ? "-" : r["PartName"].ToString();
                int target = Convert.ToInt32(r["TargetPerShift"]);

                int s1Actual = r["S1Actual"] == DBNull.Value ? 0 : Convert.ToInt32(r["S1Actual"]);
                int s1IdleSec = r["S1IdleSec"] == DBNull.Value ? 0 : Convert.ToInt32(r["S1IdleSec"]);

                int s2Actual = r["S2Actual"] == DBNull.Value ? 0 : Convert.ToInt32(r["S2Actual"]);
                int s2IdleSec = r["S2IdleSec"] == DBNull.Value ? 0 : Convert.ToInt32(r["S2IdleSec"]);

                double s1Pct = target > 0 ? s1Actual * 100.0 / target : 0;
                double s2Pct = target > 0 ? s2Actual * 100.0 / target : 0;
                int dayTarget = target * 2;
                int dayActual = s1Actual + s2Actual;
                double dayPct = dayTarget > 0 ? dayActual * 100.0 / dayTarget : 0;

                string status;

                if (dayPct >= 100)
                    status = "Excellent";
                else if (dayPct >= 90)
                    status = "Good";
                else
                    status = "Low";

                report.Rows.Add(
                    sr++,
                    machineNo,
                    partName,
                    target,
                    s1Actual,
                    FormatPct(s1Pct),
                    FormatSeconds(s1IdleSec),
                    target,
                    s2Actual,
                    FormatPct(s2Pct),
                    FormatSeconds(s2IdleSec),
                    dayTarget,
                    dayActual,
                    FormatPct(dayPct),
                    status);
            }

            return report;
        }

        public static void ExportToCsv(DataTable table, string path)
        {
            var sb = new StringBuilder();

            string[] headers = new string[table.Columns.Count];
            for (int i = 0; i < table.Columns.Count; i++)
                headers[i] = table.Columns[i].ColumnName;
            sb.AppendLine(string.Join(",", headers));

            foreach (DataRow row in table.Rows)
            {
                string[] cells = new string[table.Columns.Count];
                for (int i = 0; i < table.Columns.Count; i++)
                    cells[i] = row[i]?.ToString() ?? "";
                sb.AppendLine(string.Join(",", cells));
            }

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(path, sb.ToString());
        }

        public static string FormatPct(double pct)
        {
            return pct.ToString("0.00") + " %";
        }

        public static string FormatSeconds(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss");
        }
        public static void ExportToExcel(DataTable dt,string fileName,DateTime reportDate)
        {
            //string cols = string.Join(Environment.NewLine,dt.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
            //MessageBox.Show(cols);

            using (XLWorkbook wb = new XLWorkbook())
            {
                //----------------------------------------------------------
                // Worksheets
                //----------------------------------------------------------

                IXLWorksheet dashboard = wb.Worksheets.Add("Dashboard");
                IXLWorksheet daily = wb.Worksheets.Add("Daily Report");
                IXLWorksheet summary = wb.Worksheets.Add("Machine Summary");
                IXLWorksheet analysis = wb.Worksheets.Add("Performance Analysis");

                //----------------------------------------------------------
                // KPI Calculation
                //----------------------------------------------------------

                int machineCount = dt.Rows.Count;

                double totalTarget = dt.AsEnumerable()
                    .Sum(r => ReportStyleHelper.SafeToDouble(r["Day Target"]));

                double totalActual = dt.AsEnumerable()
                    .Sum(r => ReportStyleHelper.SafeToDouble(r["Day Actual"]));

                double achievement =
                    totalTarget == 0
                        ? 0
                        : totalActual * 100.0 / totalTarget;

                double loss = totalTarget - totalActual;

                //----------------------------------------------------------
                // Dashboard Header
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(dashboard,"RICO JINFEI WHEELS LTD.","Production Monitoring System","DAILY PRODUCTION DASHBOARD",15);

                ReportStyleHelper.CreateReportInformation(
                    dashboard,
                    reportDate,
                    reportDate);
                //----------------------------------------------------------
                // KPI Cards
                //----------------------------------------------------------

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    1,
                    "TOTAL MACHINES",
                    machineCount.ToString(),
                    XLColor.DarkBlue);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    4,
                    "DAY TARGET",
                    totalTarget.ToString("N0"),
                    XLColor.DarkGreen);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    7,
                    "DAY ACTUAL",
                    totalActual.ToString("N0"),
                    XLColor.DarkOrange);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    10,
                    "ACHIEVEMENT",
                    achievement.ToString("0.00") + "%",
                    XLColor.Purple);

                ReportStyleHelper.CreateKpiCard(
                    dashboard,
                    7,
                    13,
                    "LOSS",
                    loss.ToString("N0"),
                    XLColor.Red);
                //----------------------------------------------------------
                // TOP PERFORMERS
                //----------------------------------------------------------

                var topMachines = dt.AsEnumerable()
    .OrderByDescending(r => ReportStyleHelper.ParsePercentage(r["Day %"]))
    .Take(10);

                var bottomMachines = dt.AsEnumerable()
                    .OrderBy(r => ReportStyleHelper.ParsePercentage(r["Day %"]))
                    .Take(10);
                //----------------------------------------------------------
                // DASHBOARD
                //----------------------------------------------------------

                int topRow = 12;

                //==========================================================
                // TOP 10 PERFORMING MACHINES
                //==========================================================

                dashboard.Range($"A{topRow}:D{topRow}").Merge();
                dashboard.Cell(topRow, 1).Value = "TOP 10 PERFORMING MACHINES";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{topRow}:D{topRow}"));

                dashboard.Cell(topRow + 1, 1).Value = "Machine";
                dashboard.Cell(topRow + 1, 2).Value = "Target";
                dashboard.Cell(topRow + 1, 3).Value = "Actual";
                dashboard.Cell(topRow + 1, 4).Value = "Day %";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"A{topRow + 1}:D{topRow + 1}"));

                int dashboardRow = topRow + 2;

                foreach (DataRow r in topMachines)
                {
                    dashboard.Cell(dashboardRow, 1).SetValue(r["Machine No."].ToString());

                    dashboard.Cell(dashboardRow, 2).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Target"]));

                    dashboard.Cell(dashboardRow, 3).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Actual"]));

                    double dayPct = ReportStyleHelper.ParsePercentage(r["Day %"]);

                    dashboard.Cell(dashboardRow, 4).SetValue(dayPct);

                    dashboard.Cell(dashboardRow, 4)
                        .Style.NumberFormat.Format = "0.00\\%";

                    ReportStyleHelper.ApplyPerformanceColor(
                        dashboard.Cell(dashboardRow, 4),
                        dayPct);

                    dashboardRow++;
                }

                ReportStyleHelper.ApplyBorders(
                    dashboard.Range(
                        topRow + 1,
                        1,
                        dashboardRow - 1,
                        4));

                ReportStyleHelper.ApplyAlternateRowColor(
                    dashboard,
                    topRow + 2,
                    dashboardRow - 1,
                    4);
                //==========================================================
                // BOTTOM 10 PERFORMING MACHINES
                //==========================================================

                dashboard.Range($"F{topRow}:I{topRow}").Merge();
                dashboard.Cell(topRow, 6).Value = "BOTTOM 10 PERFORMING MACHINES";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"F{topRow}:I{topRow}"));

                dashboard.Cell(topRow + 1, 6).Value = "Machine";
                dashboard.Cell(topRow + 1, 7).Value = "Target";
                dashboard.Cell(topRow + 1, 8).Value = "Actual";
                dashboard.Cell(topRow + 1, 9).Value = "Day %";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"F{topRow + 1}:I{topRow + 1}"));

                dashboardRow = topRow + 2;

                foreach (DataRow r in bottomMachines)
                {
                    dashboard.Cell(dashboardRow, 6).SetValue(r["Machine No."]?.ToString() ?? "");

                    dashboard.Cell(dashboardRow, 7).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Target"]));

                    dashboard.Cell(dashboardRow, 8).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Actual"]));

                    double dayPct = ReportStyleHelper.ParsePercentage(r["Day %"]);

                    dashboard.Cell(dashboardRow, 9).SetValue(dayPct);
                    dashboard.Cell(dashboardRow, 9)
                             .Style.NumberFormat.Format = "0.00\\%";

                    ReportStyleHelper.ApplyPerformanceColor(
                        dashboard.Cell(dashboardRow, 9),
                        dayPct);

                    dashboardRow++;
                }

                ReportStyleHelper.ApplyBorders(
                    dashboard.Range(
                        topRow + 1,
                        6,
                        dashboardRow - 1,
                        9));

                ReportStyleHelper.ApplyAlternateRowColor(
                    dashboard,
                    topRow + 2,
                    dashboardRow - 1,
                    9);
                //==========================================================
                // EXECUTIVE SUMMARY
                //==========================================================

                dashboard.Range($"K{topRow}:N{topRow}").Merge();
                dashboard.Cell(topRow, 11).Value = "EXECUTIVE SUMMARY";

                ReportStyleHelper.ApplyHeaderStyle(
                    dashboard.Range($"K{topRow}:N{topRow}"));

                dashboard.Cell(topRow + 1, 11).Value = "Date";
                dashboard.Cell(topRow + 1, 12).Value =
                    reportDate.ToString("dd-MMM-yyyy");

                dashboard.Cell(topRow + 2, 11).Value = "Machines";
                dashboard.Cell(topRow + 2, 12).Value = machineCount;

                dashboard.Cell(topRow + 3, 11).Value = "Target";
                dashboard.Cell(topRow + 3, 12).Value = totalTarget;

                dashboard.Cell(topRow + 4, 11).Value = "Actual";
                dashboard.Cell(topRow + 4, 12).Value = totalActual;

                dashboard.Cell(topRow + 5, 11).Value = "Achievement";
                dashboard.Cell(topRow + 5, 12).Value =
                    achievement.ToString("0.00") + "%";

                dashboard.Cell(topRow + 6, 11).Value = "Loss";
                dashboard.Cell(topRow + 6, 12).Value = loss;

                ReportStyleHelper.ApplyBorders(
                    dashboard.Range(
                        topRow + 1,
                        11,
                        topRow + 6,
                        12));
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
                    32,
                    15);
                //----------------------------------------------------------
                // DAILY REPORT SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(daily,"RICO JINFEI WHEELS LTD.","Production Monitoring System","DAILY PRODUCTION REPORT",dt.Columns.Count);

                ReportStyleHelper.CreateReportInformation(daily,reportDate,reportDate);

                int headerRow = 8;

                //==========================================================
                // COLUMN HEADERS
                //==========================================================

                for (int c = 0; c < dt.Columns.Count; c++)
                {
                    daily.Cell(headerRow, c + 1).Value =
                        dt.Columns[c].ColumnName;
                }

                ReportStyleHelper.ApplyHeaderStyle(
                    daily.Range(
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
                        daily.Cell(dataRow, c + 1).SetValue(dr[c]?.ToString() ?? "");
                    }

                    //------------------------------------------------------
                    // Day %
                    //------------------------------------------------------

                    if (dt.Columns.Contains("Day %"))
                    {
                        double ach =
                            ReportStyleHelper.SafeToDouble(
                                dr["Day %"]);

                        int achCol =
                            dt.Columns["Day %"].Ordinal + 1;

                        ReportStyleHelper.ApplyPerformanceColor(
                            daily.Cell(dataRow, achCol),
                            ach);
                    }

                    //------------------------------------------------------
                    // Loss
                    //------------------------------------------------------

                    if (dt.Columns.Contains("Loss"))
                    {
                        double lossValue =
                            ReportStyleHelper.SafeToDouble(
                                dr["Loss"]);

                        int lossCol =
                            dt.Columns["Loss"].Ordinal + 1;

                        if (lossValue > 0)
                        {
                            daily.Cell(dataRow, lossCol)
                                 .Style.Fill.BackgroundColor =
                                 XLColor.LightPink;
                        }
                    }

                    dataRow++;
                }
                //----------------------------------------------------------
                // TOTAL
                //----------------------------------------------------------

                daily.Cell(dataRow, 1).Value = "TOTAL";

                if (dt.Columns.Contains("Day Target"))
                {
                    int col = dt.Columns["Day Target"].Ordinal + 1;

                    daily.Cell(dataRow, col).Value =
                        totalTarget;
                }

                if (dt.Columns.Contains("Day Actual"))
                {
                    int col = dt.Columns["Day Actual"].Ordinal + 1;

                    daily.Cell(dataRow, col).Value =
                        totalActual;
                }

                ReportStyleHelper.ApplyTotalStyle(
                    daily.Range(
                        dataRow,
                        1,
                        dataRow,
                        dt.Columns.Count));
                //----------------------------------------------------------
                // FORMATTING
                //----------------------------------------------------------

                ReportStyleHelper.ApplyBorders(
                    daily.Range(
                        headerRow,
                        1,
                        dataRow,
                        dt.Columns.Count));

                ReportStyleHelper.ApplyAlternateRowColor(
                    daily,
                    headerRow + 1,
                    dataRow - 1,
                    dt.Columns.Count);

                daily.Range(
                    headerRow,
                    1,
                    dataRow - 1,
                    dt.Columns.Count)
                    .SetAutoFilter();

                ReportStyleHelper.AutoFit(daily);

                ReportStyleHelper.FreezeHeader(
                    daily,
                    headerRow);

                ReportStyleHelper.ApplyPageSetup(
                    daily);

                ReportStyleHelper.ApplyFooter(
                    daily,
                    dataRow + 3,
                    dt.Columns.Count);
                //----------------------------------------------------------
                // MACHINE SUMMARY SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    summary,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "MACHINE PERFORMANCE SUMMARY",
                    7);

                ReportStyleHelper.CreateReportInformation(
                    summary,
                    reportDate,
                    reportDate);

                int summaryHeaderRow = 8;

                summary.Cell(summaryHeaderRow, 1).Value = "Rank";
                summary.Cell(summaryHeaderRow, 2).Value = "Machine";
                summary.Cell(summaryHeaderRow, 3).Value = "Target";
                summary.Cell(summaryHeaderRow, 4).Value = "Actual";
                summary.Cell(summaryHeaderRow, 5).Value = "Day %";
                summary.Cell(summaryHeaderRow, 6).Value = "Loss (S1 / S2)";

                ReportStyleHelper.ApplyHeaderStyle(
                    summary.Range(
                        summaryHeaderRow,
                        1,
                        summaryHeaderRow,
                        6));
                int summaryRow = summaryHeaderRow + 1;

                int rank = 1;

                var machineSummary =
                    dt.AsEnumerable()
                      .OrderByDescending(r =>
                          ReportStyleHelper.SafeToDouble(r["Day %"]));

                foreach (DataRow r in machineSummary)
                {
                    summary.Cell(summaryRow, 1).Value = rank++;

                    summary.Cell(summaryRow, 2)
       .SetValue(r["Machine No."]?.ToString() ?? "");

                    summary.Cell(summaryRow, 3).Value =
                        ReportStyleHelper.SafeToDouble(r["Day Target"]);

                    summary.Cell(summaryRow, 4).Value =
                        ReportStyleHelper.SafeToDouble(r["Day Actual"]);

                    double ach = ReportStyleHelper.ParsePercentage(r["Day %"]);

                    summary.Cell(summaryRow, 5).Value = ach;

                    summary.Cell(summaryRow, 5)
                        .Style.NumberFormat.Format = "0.00";

                    ReportStyleHelper.ApplyPerformanceColor(
                        summary.Cell(summaryRow, 5),
                        ach);

                    summary.Cell(summaryRow, 6).Value =$"{r["S1 Loss"]} / {r["S2 Loss"]}";

                    summaryRow++;
                }
                summary.Cell(summaryRow, 1).Value = "TOTAL";

                summary.Cell(summaryRow, 3).Value =
                    totalTarget;

                summary.Cell(summaryRow, 4).Value =
                    totalActual;

                summary.Cell(summaryRow, 5).Value =
                    achievement;

                summary.Cell(summaryRow, 5)
                       .Style.NumberFormat.Format = "0.00";

                summary.Cell(summaryRow, 6).Value =
                    loss;

                ReportStyleHelper.ApplyTotalStyle(
                    summary.Range(
                        summaryRow,
                        1,
                        summaryRow,
                        6));
                ReportStyleHelper.ApplyBorders(
    summary.Range(
        summaryHeaderRow,
        1,
        summaryRow,
        6));

                ReportStyleHelper.ApplyAlternateRowColor(
                    summary,
                    summaryHeaderRow + 1,
                    summaryRow - 1,
                    6);

                summary.Range(
                    summaryHeaderRow,
                    1,
                    summaryRow - 1,
                    6)
                    .SetAutoFilter();

                ReportStyleHelper.AutoFit(summary);

                ReportStyleHelper.FreezeHeader(
                    summary,
                    summaryHeaderRow);

                ReportStyleHelper.ApplyPageSetup(summary);

                ReportStyleHelper.ApplyFooter(
                    summary,
                    summaryRow + 3,
                    6);
                //----------------------------------------------------------
                // PERFORMANCE ANALYSIS SHEET
                //----------------------------------------------------------

                ReportStyleHelper.CreateExecutiveHeader(
                    analysis,
                    "RICO JINFEI WHEELS LTD.",
                    "Production Monitoring System",
                    "PERFORMANCE ANALYSIS",
                    8);

                ReportStyleHelper.CreateReportInformation(
                    analysis,
                    reportDate,
                    reportDate);

                int analysisHeaderRow = 8;
                analysis.Range($"A{analysisHeaderRow}:D{analysisHeaderRow}")
        .Merge();

                analysis.Cell(analysisHeaderRow, 1).Value =
                    "TOP 10 PERFORMING MACHINES";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range($"A{analysisHeaderRow}:D{analysisHeaderRow}"));

                analysis.Cell(analysisHeaderRow + 1, 1).Value = "Machine";
                analysis.Cell(analysisHeaderRow + 1, 2).Value = "Target";
                analysis.Cell(analysisHeaderRow + 1, 3).Value = "Actual";
                analysis.Cell(analysisHeaderRow + 1, 4).Value = "Day %";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range($"A{analysisHeaderRow + 1}:D{analysisHeaderRow + 1}"));

                int analysisTopRow = analysisHeaderRow + 2;

                foreach (DataRow r in topMachines)
                {
                    analysis.Cell(analysisTopRow, 1).SetValue(r["Machine No."]?.ToString() ?? "");

                    analysis.Cell(analysisTopRow, 2).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Target"]));

                    analysis.Cell(analysisTopRow, 3).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Actual"]));

                    analysis.Cell(analysisTopRow, 4).SetValue(
     ReportStyleHelper.ParsePercentage(r["Day %"]));

                    analysis.Cell(analysisTopRow, 4)
                        .Style.NumberFormat.Format = "0.00\\%";

                    analysisTopRow++;
                }
                analysis.Range($"F{analysisHeaderRow}:I{analysisHeaderRow}")
        .Merge();

                analysis.Cell(analysisHeaderRow, 6).Value =
                    "BOTTOM 10 PERFORMING MACHINES";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range($"F{analysisHeaderRow}:I{analysisHeaderRow}"));

                analysis.Cell(analysisHeaderRow + 1, 6).Value = "Machine";
                analysis.Cell(analysisHeaderRow + 1, 7).Value = "Target";
                analysis.Cell(analysisHeaderRow + 1, 8).Value = "Actual";
                analysis.Cell(analysisHeaderRow + 1, 9).Value = "Day %";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range($"F{analysisHeaderRow + 1}:I{analysisHeaderRow + 1}"));

                int bottomRow = analysisHeaderRow + 2;

                foreach (DataRow r in bottomMachines)
                {
                    analysis.Cell(bottomRow, 6).SetValue(r["Machine No."]?.ToString() ?? "");

                    analysis.Cell(bottomRow, 7).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Target"]));

                    analysis.Cell(bottomRow, 8).SetValue(
                        ReportStyleHelper.SafeToDouble(r["Day Actual"]));

                    analysis.Cell(bottomRow, 9).SetValue(
    ReportStyleHelper.ParsePercentage(r["Day %"]));

                    analysis.Cell(bottomRow, 9)
                        .Style.NumberFormat.Format = "0.00\\%";

                    bottomRow++;
                }
                analysis.Cell(25, 1).Value = "PERFORMANCE DISTRIBUTION";

                ReportStyleHelper.ApplyHeaderStyle(
                    analysis.Range("A25:D25"));

                int above100 = 0;
                int between95 = 0;
                int between90 = 0;
                int below90 = 0;

                foreach (DataRow r in dt.Rows)
                {
                    double pct = ReportStyleHelper.ParsePercentage(r["Day %"]);

                    if (pct >= 100)
                        above100++;
                    else if (pct >= 95)
                        between95++;
                    else if (pct >= 90)
                        between90++;
                    else
                        below90++;
                }

                analysis.Cell(26, 2).Value = above100;
                analysis.Cell(27, 2).Value = between95;
                analysis.Cell(28, 2).Value = between90;
                analysis.Cell(29, 2).Value = below90;

                analysis.Cell(26, 1).Value = ">=100%";
                analysis.Cell(27, 1).Value = "95-99%";
                analysis.Cell(28, 1).Value = "90-94%";
                analysis.Cell(29, 1).Value = "<90%";
                
                ReportStyleHelper.AutoFit(analysis);

                ReportStyleHelper.ApplyPageSetup(analysis);

                ReportStyleHelper.ApplyFooter(
                    analysis,
                    35,
                    10);
                //----------------------------------------------------------
                // SAVE WORKBOOK
                //----------------------------------------------------------

                ReportStyleHelper.SaveWorkbook(
                    wb,
                    fileName);
            }
        }


    }
}
