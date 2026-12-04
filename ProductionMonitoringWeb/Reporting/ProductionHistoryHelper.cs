using System;
using System.Data;
using AnilAndonV2.Data;
using ClosedXML.Excel;
using System.IO;
using System.Linq;

namespace AnilAndonV2.Reporting
{
    public static class ProductionHistoryHelper
    {
        public static DataTable BuildHistoryTable(DateTime from, DateTime to, int? machineId, string excludeMachineNoPrefix = null)
        {
            DataTable raw = DatabaseHelper.GetProductionHistoryRaw(from, to, machineId, excludeMachineNoPrefix);

            DataTable report = new DataTable();
            report.Columns.Add("Sr.", typeof(int));
            report.Columns.Add("Date", typeof(string));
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

            int sr = 1;
            foreach (DataRow r in raw.Rows)
            {
                string machineNo = r["MachineNo"].ToString();
                string partName = r["PartName"] == DBNull.Value ? "-" : r["PartName"].ToString();
                int target = Convert.ToInt32(r["TargetPerShift"]);
                DateTime logDate = Convert.ToDateTime(r["LogDate"]);

                int s1Actual = r["S1Actual"] == DBNull.Value ? 0 : Convert.ToInt32(r["S1Actual"]);
                int s1Idle = r["S1Idle"] == DBNull.Value ? 0 : Convert.ToInt32(r["S1Idle"]);
                int s2Actual = r["S2Actual"] == DBNull.Value ? 0 : Convert.ToInt32(r["S2Actual"]);
                int s2Idle = r["S2Idle"] == DBNull.Value ? 0 : Convert.ToInt32(r["S2Idle"]);

                double s1Pct = target > 0 ? s1Actual * 100.0 / target : 0;
                double s2Pct = target > 0 ? s2Actual * 100.0 / target : 0;
                int dayTarget = target * 2;
                int dayActual = s1Actual + s2Actual;
                double dayPct = dayTarget > 0 ? dayActual * 100.0 / dayTarget : 0;

                report.Rows.Add(
                    sr++, logDate.ToString("dd-MMM-yyyy"), machineNo, partName,
                    target, s1Actual, DailyReportHelper.FormatPct(s1Pct), DailyReportHelper.FormatSeconds(s1Idle),
                    target, s2Actual, DailyReportHelper.FormatPct(s2Pct), DailyReportHelper.FormatSeconds(s2Idle),
                    dayTarget, dayActual, DailyReportHelper.FormatPct(dayPct));
            }

            return report;
        }
        public static void ExportToExcel(DataTable dt,string fileName,DateTime fromDate,DateTime toDate)
        {
            using (var wb = new XLWorkbook())
            {
                //----------------------------------------------------
                // Worksheets
                //----------------------------------------------------
                var dashboard = wb.Worksheets.Add("Dashboard");
                var report = wb.Worksheets.Add("Production History");

                //----------------------------------------------------
                // Company Logo
                //----------------------------------------------------
                //----------------------------------------------------
                string logoPath = Path.Combine(
                    AppContext.BaseDirectory,
                    "Assets",
                    "rico_logo.png");

                if (File.Exists(logoPath))
                {
                    report.AddPicture(logoPath).MoveTo(report.Cell("A1"), 5, 5).WithSize(160, 55);
                }

                //----------------------------------------------------
                // Company Header
                //----------------------------------------------------
                report.Range("C1:O1").Merge();
                report.Cell("C1").Value = "RICO JINFEI WHEELS LTD.";

                report.Range("C2:O2").Merge();
                report.Cell("C2").Value = "Production Monitoring System";

                report.Range("C3:O3").Merge();
                report.Cell("C3").Value = "PRODUCTION HISTORY REPORT";

                ReportStyleHelper.ApplyTitleStyle(report.Range("C1:O1"));

                report.Range("C2:O3").Style.Font.Bold = true;
                report.Range("C2:O3").Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;
                report.Range("A1:B3").Merge().Merge();

                //----------------------------------------------------
                // Report Information
                //----------------------------------------------------
                report.Cell("A5").Value = "From Date";
                report.Cell("B5").Value = fromDate.ToString("dd-MMM-yyyy");

                report.Cell("D5").Value = "To Date";
                report.Cell("E5").Value = toDate.ToString("dd-MMM-yyyy");

                report.Cell("G5").Value = "Generated";
                report.Cell("H5").Value =
                    DateTime.Now.ToString("dd-MMM-yyyy HH:mm");

                report.Range("A5:H5").Style.Font.Bold = true;
                report.Range("A5:H5").Style.Fill.BackgroundColor =
                    XLColor.LightGray;

                //----------------------------------------------------
                // KPI Calculation
                //----------------------------------------------------
                int machineCount = dt.Rows.Count;

                double totalTarget =
                    dt.AsEnumerable()
                      .Sum(x => Convert.ToDouble(x["Day Target"]));

                double totalActual =
                    dt.AsEnumerable()
                      .Sum(x => Convert.ToDouble(x["Day Actual"]));

                double achievement =
                    totalTarget == 0
                        ? 0
                        : totalActual * 100.0 / totalTarget;

                double loss = totalTarget - totalActual;

                //----------------------------------------------------
                // KPI Cards
                //----------------------------------------------------
                ReportStyleHelper.  CreateKpiCard(report, 7, 1,
                    "MACHINES",
                    machineCount.ToString(),
                    XLColor.DarkBlue);

                ReportStyleHelper.CreateKpiCard(report, 7, 4,
                    "TARGET",
                    totalTarget.ToString("N0"),
                    XLColor.DarkGreen);

                ReportStyleHelper.CreateKpiCard(report, 7, 7,
                    "ACTUAL",
                    totalActual.ToString("N0"),
                    XLColor.DarkOrange);

                ReportStyleHelper.CreateKpiCard(report, 7, 10,
                    "ACHIEVEMENT",
                    achievement.ToString("0.0") + "%",
                    XLColor.Purple);

                ReportStyleHelper.CreateKpiCard(report, 7, 13,
                    "LOSS",
                    loss.ToString("N0"),
                    XLColor.Red);

                //----------------------------------------------------
                // Dashboard Header
                //----------------------------------------------------
                dashboard.Range("A1:J1").Merge();
                dashboard.Cell("A1").Value =
                    "PRODUCTION HISTORY DASHBOARD";

                ReportStyleHelper.ApplyTitleStyle(dashboard.Range("A1:J1"));

                ReportStyleHelper.CreateDashboardCard(
                    dashboard,
                    "A3",
                    "MACHINES",
                    machineCount.ToString(),
                    XLColor.DarkBlue);

                ReportStyleHelper.CreateDashboardCard(
                    dashboard,
                    "D3",
                    "TARGET",
                    totalTarget.ToString("N0"),
                    XLColor.DarkGreen);

                ReportStyleHelper.CreateDashboardCard(
                    dashboard,
                    "G3",
                    "ACTUAL",
                    totalActual.ToString("N0"),
                    XLColor.DarkOrange);

                ReportStyleHelper.CreateDashboardCard(
                    dashboard,
                    "J3",
                    "ACHIEVEMENT",
                    achievement.ToString("0.0") + "%",
                    XLColor.Purple);

                //----------------------------------------------------
                // Table starts here
                //----------------------------------------------------
                int startRow = 11;

                // Part 2B starts here...
                //----------------------------------------------------
                // COLUMN HEADER
                //----------------------------------------------------

                for (int c = 0; c < dt.Columns.Count; c++)
                {
                    report.Cell(startRow, c + 1).Value =
                        dt.Columns[c].ColumnName;
                }

                ReportStyleHelper.ApplyHeaderStyle(
                    report.Range(
                        startRow,
                        1,
                        startRow,
                        dt.Columns.Count));


                //----------------------------------------------------
                // WRITE DATA
                //----------------------------------------------------

                int dataRow = startRow + 1;

                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    for (int c = 0; c < dt.Columns.Count; c++)
                    {
                        report.Cell(dataRow + r, c + 1).Value =
                            dt.Rows[r][c]?.ToString();
                    }
                }


                //----------------------------------------------------
                // PERFORMANCE COLOUR
                //----------------------------------------------------

                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    string pctText =
                        dt.Rows[r]["Day %"]
                          .ToString()
                          .Replace("%", "");

                    double pct = 0;

                    double.TryParse(pctText, out pct);

                    report.Range(
                        dataRow + r,
                        1,
                        dataRow + r,
                        dt.Columns.Count)
                        .Style.Fill.BackgroundColor =
                            ReportStyleHelper.GetPerformanceColor(pct);
                }

                dashboard.Cell("A8").Value = "TOP 10 MACHINES";
                dashboard.Cell("A8").Style.Font.Bold = true;

                int dashRow = 9;

                foreach (DataRow machine in
                         dt.AsEnumerable()
                           .OrderByDescending(
                                x => Convert.ToDouble(x["Day Actual"]))
                           .Take(10))
                {
                    dashboard.Cell(dashRow, 1).Value =
                        machine["Machine No."].ToString();

                    dashboard.Cell(dashRow, 2).Value =
                        Convert.ToInt32(machine["Day Actual"]);

                    dashboard.Cell(dashRow, 3).Value =
                        machine["Day %"].ToString();

                    dashRow++;
                }

                dashboard.Cell("E8").Value = "BOTTOM 10 MACHINES";
                dashboard.Cell("E8").Style.Font.Bold = true;

                dashRow = 9;

                foreach (DataRow machine in
                         dt.AsEnumerable()
                           .OrderBy(
                                x => Convert.ToDouble(x["Day Actual"]))
                           .Take(10))
                {
                    dashboard.Cell(dashRow, 5).Value =
                        machine["Machine No."].ToString();

                    dashboard.Cell(dashRow, 6).Value =
                        Convert.ToInt32(machine["Day Actual"]);

                    dashboard.Cell(dashRow, 7).Value =
                        machine["Day %"].ToString();

                    dashRow++;
                }


                dashboard.Cell("J8").Value = "SUMMARY";
                dashboard.Cell("J8").Style.Font.Bold = true;

                dashboard.Cell("J9").Value = "Date Range";
                dashboard.Cell("K9").Value =
                    fromDate.ToString("dd-MMM-yyyy") +
                    " To " +
                    toDate.ToString("dd-MMM-yyyy");

                dashboard.Cell("J10").Value = "Machines";
                dashboard.Cell("K10").Value = machineCount;

                dashboard.Cell("J11").Value = "Target";
                dashboard.Cell("K11").Value = totalTarget;

                dashboard.Cell("J12").Value = "Actual";
                dashboard.Cell("K12").Value = totalActual;

                dashboard.Cell("J13").Value = "Achievement";
                dashboard.Cell("K13").Value =
                    achievement.ToString("0.00") + "%";

                dashboard.Cell("J14").Value = "Loss";
                dashboard.Cell("K14").Value =
                    loss.ToString("N0");

                dashboard.Columns().AdjustToContents();

                dashboard.RangeUsed()
                         .Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                dashboard.RangeUsed()
                         .Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;

                int totalRow = dataRow + dt.Rows.Count;

                report.Cell(totalRow, 1).Value = "TOTAL";

                report.Cell(totalRow, 5).FormulaA1 =
                    $"SUM(E{dataRow}:E{totalRow - 1})";

                report.Cell(totalRow, 6).FormulaA1 =
                    $"SUM(F{dataRow}:F{totalRow - 1})";

                report.Cell(totalRow, 9).FormulaA1 =
                    $"SUM(I{dataRow}:I{totalRow - 1})";

                report.Cell(totalRow, 10).FormulaA1 =
                    $"SUM(J{dataRow}:J{totalRow - 1})";

                report.Cell(totalRow, 13).FormulaA1 =
                    $"SUM(M{dataRow}:M{totalRow - 1})";

                report.Cell(totalRow, 14).FormulaA1 =
                    $"SUM(N{dataRow}:N{totalRow - 1})";

                ReportStyleHelper.ApplyTotalStyle(
                    report.Range(totalRow, 1, totalRow, dt.Columns.Count));



                ReportStyleHelper.ApplyAlternateRowColor(
                    report,
                    dataRow,
                    totalRow - 1,
                    dt.Columns.Count);


                var tableRange = report.Range(
                    startRow,
                    1,
                    totalRow,
                    dt.Columns.Count);

                tableRange.Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                tableRange.Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;


                report.Range(
                    startRow,
                    1,
                    totalRow - 1,
                    dt.Columns.Count)
                    .SetAutoFilter();

                report.SheetView.FreezeRows(startRow);


                report.Columns().AdjustToContents();


                report.PageSetup.PageOrientation =
                    XLPageOrientation.Landscape;

                report.PageSetup.PagesWide = 1;
                report.PageSetup.PagesTall = 0;

                report.PageSetup.CenterHorizontally = true;

                report.PageSetup.Margins.Top = 0.50;
                report.PageSetup.Margins.Bottom = 0.50;
                report.PageSetup.Margins.Left = 0.30;
                report.PageSetup.Margins.Right = 0.30;

                int footerRow = totalRow + 3;

                report.Range($"A{footerRow}:O{footerRow}")
                      .Merge();

                report.Cell($"A{footerRow}").Value =
                    "Generated Automatically by Production Monitoring System";

                report.Range($"A{footerRow}:O{footerRow}")
                      .Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                report.Range($"A{footerRow}:O{footerRow}")
                      .Style.Font.Italic = true;

                report.Range($"A{footerRow}:O{footerRow}")
                      .Style.Font.FontColor =
                    XLColor.Gray;

                dashboard.Columns().AdjustToContents();

                if (dashboard.RangeUsed() != null)
                {
                    dashboard.RangeUsed().Style.Border.OutsideBorder =
                        XLBorderStyleValues.Thin;

                    dashboard.RangeUsed().Style.Border.InsideBorder =
                        XLBorderStyleValues.Thin;
                }

                if (!fileName.EndsWith(".xlsx",
                    StringComparison.OrdinalIgnoreCase))
                {
                    fileName = Path.ChangeExtension(fileName, ".xlsx");
                }

                ReportStyleHelper.SaveWorkbook(wb, fileName);

            }   

        }   

        
    }
        }
