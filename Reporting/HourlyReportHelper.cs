using AnilAndonV2.Data;
using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
namespace AnilAndonV2.Reporting
{
    public static class HourlyReportHelper
    {
        /// <summary>
        /// Captures this hour's cumulative count for every active machine (storing
        /// the delta into HourlyProduction) and returns a report table of the result.
        /// The capture itself always covers EVERY active machine (including VMC-*),
        /// since the shared HourlyProduction table backs both the main and VMC
        /// dashboards - excludeMachineNoPrefix only filters which rows appear in the
        /// returned report/CSV, not what gets captured.
        /// </summary>
        public static DataTable CaptureAndBuildReport(DateTime productionDate, string shiftCode, DateTime capturedAt, string excludeMachineNoPrefix = null)
        {
            var machines = DatabaseHelper.GetActiveMachines();

            DataTable report = new DataTable();
            report.Columns.Add("Sr.", typeof(int));
            report.Columns.Add("Machine No.", typeof(string));
            report.Columns.Add("Part Name", typeof(string));
            report.Columns.Add("Shift", typeof(string));
            report.Columns.Add("Hour", typeof(string));
            report.Columns.Add("Cumulative Count", typeof(int));
            report.Columns.Add("Hourly Count", typeof(int));
            report.Columns.Add("Target / Hour", typeof(int));
            report.Columns.Add("Hourly %", typeof(string));

            int hourSlot = capturedAt.Hour;
            string hourLabel = capturedAt.ToString("HH:00");
            int sr = 1;

            foreach (var m in machines)
            {
                bool wasCreated;
                ShiftStatusRow row = DatabaseHelper.GetOrCreateShiftStatus(m.MachineId, productionDate, shiftCode, out wasCreated);
                int hourlyCount = DatabaseHelper.CaptureHourlySnapshot(m.MachineId, productionDate, hourSlot, shiftCode, row.CurrentCount);

                // Capture (above) always happens for every machine. This exclusion
                // only affects whether the machine shows up in the report/CSV.
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix) && m.MachineNo.StartsWith(excludeMachineNoPrefix))
                    continue;

                int targetPerHour = m.TargetPerShift / 12; // shifts are 12 hours
                double hourlyPct = targetPerHour > 0 ? hourlyCount * 100.0 / targetPerHour : 0;

                report.Rows.Add(
                    sr++, m.MachineNo, m.PartName, shiftCode, hourLabel,
                    row.CurrentCount, hourlyCount, targetPerHour, DailyReportHelper.FormatPct(hourlyPct));
            }

            return report;
        }

        /// <summary>
        /// Builds a report from already-stored HourlyProduction rows for a given date -
        /// used by the Hourly Report viewer/export screen. Does not capture anything new.
        /// shiftCode: "S1", "S2", or null/empty for both shifts.
        /// machineId: a specific machine, or null for all machines.
        /// </summary>
        public static DataTable BuildHistoryReportTable(DateTime logDate, string shiftCode, int? machineId, string excludeMachineNoPrefix = null)
        {
            DataTable raw = DatabaseHelper.GetHourlyProductionRaw(logDate, shiftCode, machineId, null, excludeMachineNoPrefix);

            DataTable report = new DataTable();
            report.Columns.Add("Sr.", typeof(int));
            report.Columns.Add("Machine No.", typeof(string));
            report.Columns.Add("Part Name", typeof(string));
            report.Columns.Add("Shift", typeof(string));
            report.Columns.Add("Hour", typeof(string));
            report.Columns.Add("Cumulative Count", typeof(int));
            report.Columns.Add("Hourly Count", typeof(int));
            report.Columns.Add("Target / Hour", typeof(int));
            report.Columns.Add("Hourly %", typeof(string));

            int sr = 1;
            foreach (DataRow r in raw.Rows)
            {
                string machineNo = r["MachineNo"].ToString();
                string partName = r["PartName"] == DBNull.Value ? "-" : r["PartName"].ToString();
                string shift = r["ShiftCode"].ToString();
                int hourSlot = Convert.ToInt32(r["HourSlot"]);
                int cumulative = Convert.ToInt32(r["CumulativeCount"]);
                int hourlyCount = Convert.ToInt32(r["HourlyCount"]);
                int targetPerShift = Convert.ToInt32(r["TargetPerShift"]);
                int targetPerHour = targetPerShift / 12;

                double hourlyPct = targetPerHour > 0 ? hourlyCount * 100.0 / targetPerHour : 0;
                string hourLabel = hourSlot.ToString("00") + ":00";

                report.Rows.Add(
                    sr++, machineNo, partName, shift, hourLabel,
                    cumulative, hourlyCount, targetPerHour, DailyReportHelper.FormatPct(hourlyPct));
            }

            return report;
        }
        public static void ExportToExcel(DataTable dt,string fileName,DateTime reportDate,string shiftCode)
        {
            using (var wb = new XLWorkbook())
            {
                //----------------------------------------------------
                // Worksheets
                //----------------------------------------------------
                var dashboard = wb.Worksheets.Add("Dashboard");
                var report = wb.Worksheets.Add("Hourly Report");

                //----------------------------------------------------
                // Company Logo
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
                report.Range("C1:Q1").Merge().Value = "RICO JINFEI WHEELS LTD.";
                report.Range("C2:Q2").Merge().Value = "Production Monitoring System";
                report.Range("C3:Q3").Merge().Value = "HOURLY PRODUCTION REPORT";
                report.Range("A1:B3").Merge().Value = "";
                

                var title = report.Range("C1:Q1");
                title.Style.Font.Bold = true;
                title.Style.Font.FontSize = 20;
                title.Style.Font.FontColor = XLColor.White;
                title.Style.Fill.BackgroundColor = XLColor.DarkBlue;
                title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                report.Range("C2:Q3").Style.Font.Bold = true;
                report.Range("C2:Q3").Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                //----------------------------------------------------
                // Report Information
                //----------------------------------------------------
                report.Cell("A5").Value = "Report Date";
                report.Cell("B5").Value = reportDate.ToString("dd-MMM-yyyy");

                report.Cell("D5").Value = "Shift";
                report.Cell("E5").Value =
                    string.IsNullOrWhiteSpace(shiftCode)
                        ? "Both"
                        : shiftCode;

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
                    dt.AsEnumerable().Sum(x => ReportStyleHelper.SafeToDouble(x["Target"]));

                double totalActual =
                    dt.AsEnumerable().Sum(x => ReportStyleHelper.SafeToDouble(x["Total"]));

                double achievement =
                    totalTarget == 0
                        ? 0
                        : totalActual * 100.0 / totalTarget;

                double loss = totalTarget - totalActual;

                //----------------------------------------------------
                // KPI Cards
                //----------------------------------------------------
                ReportStyleHelper.CreateKpiCard(report, 6, 1,"MACHINES",machineCount.ToString(),XLColor.DarkBlue);

                ReportStyleHelper.CreateKpiCard(report, 6, 4,"TARGET",totalTarget.ToString("N0"),XLColor.DarkGreen);

                ReportStyleHelper.CreateKpiCard(report, 6, 7,"ACTUAL",totalActual.ToString("N0"),XLColor.DarkOrange);

                ReportStyleHelper.CreateKpiCard(report, 6, 10,"ACHIEVEMENT",achievement.ToString("0.0") + "%",XLColor.Purple);

                ReportStyleHelper.CreateKpiCard(report, 6, 13,"LOSS",loss.ToString("N0"),XLColor.Red);

                //----------------------------------------------------
                // Dashboard
                //----------------------------------------------------
                dashboard.Range("A1:H1").Merge();
                dashboard.Cell("A1").Value =
                    "HOURLY PRODUCTION DASHBOARD";

                dashboard.Range("A1:H1").Style.Font.Bold = true;
                dashboard.Range("A1:H1").Style.Font.FontSize = 22;
                dashboard.Range("A1:H1").Style.Font.FontColor = XLColor.White;
                dashboard.Range("A1:H1").Style.Fill.BackgroundColor =
                    XLColor.DarkBlue;

                dashboard.Range("A1:H1").Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                dashboard.Cell("A3").Value = "Machines";
                dashboard.Cell("B3").Value = machineCount;

                dashboard.Cell("A4").Value = "Target";
                dashboard.Cell("B4").Value = totalTarget;

                dashboard.Cell("A5").Value = "Actual";
                dashboard.Cell("B5").Value = totalActual;

                dashboard.Cell("A6").Value = "Achievement";
                dashboard.Cell("B6").Value =
                    achievement.ToString("0.00") + "%";

                dashboard.Range("A3:B6").Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                dashboard.Range("A3:B6").Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;

                dashboard.Range("A3:A6").Style.Font.Bold = true;

                dashboard.Columns().AdjustToContents();

                //----------------------------------------------------
                // Table starts here
                //----------------------------------------------------
                int startRow = 10;

                //----------------------------------------------------
                // Column Headers
                //----------------------------------------------------

                for (int col = 0; col < dt.Columns.Count; col++)
                {
                    report.Cell(startRow, col + 1).Value =
                        dt.Columns[col].ColumnName;
                }

                var header = report.Range(
                    startRow,
                    1,
                    startRow,
                    dt.Columns.Count);

                header.Style.Font.Bold = true;
                header.Style.Font.FontColor = XLColor.White;
                header.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#1F4E79");

                header.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                header.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;

                //----------------------------------------------------
                // Write Data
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
                // Heat Map
                //----------------------------------------------------

                int firstHourColumn = 3;
                int lastHourColumn = 26;

                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    int excelRow = dataRow + r;

                    double targetPerHour =
                        ReportStyleHelper.SafeToDouble(dt.Rows[r]["Target"]) / 12.0;

                    for (int c = firstHourColumn; c <= lastHourColumn; c++)
                    {
                        var cell = report.Cell(excelRow, c);

                        double qty;

                        double.TryParse(cell.GetString(), out qty);

                        if (qty >= targetPerHour)
                        {
                            cell.Style.Fill.BackgroundColor =
                                XLColor.LightGreen;
                        }
                        else if (qty >= targetPerHour * 0.90)
                        {
                            cell.Style.Fill.BackgroundColor =
                                XLColor.LightYellow;
                        }
                        else
                        {
                            cell.Style.Fill.BackgroundColor =
                                XLColor.LightPink;
                        }

                        cell.Style.Alignment.Horizontal =
                            XLAlignmentHorizontalValues.Center;
                    }
                }

                //----------------------------------------------------
                // Highlight Total Column
                //----------------------------------------------------

                int totalColumn =dt.Columns["Total"].Ordinal + 1;

                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    var cell =
                        report.Cell(dataRow + r, totalColumn);

                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor =
                        XLColor.LightBlue;
                }

                //----------------------------------------------------
                // Highlight Achievement Column
                //----------------------------------------------------

                int achievementColumn =
                    dt.Columns["Achievement"].Ordinal + 1;

                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    var cell =
                        report.Cell(dataRow + r, achievementColumn);

                    double pct;

                    double.TryParse(
                        cell.GetString().Replace("%", ""),
                        out pct);

                    if (pct >= 100)
                    {
                        cell.Style.Fill.BackgroundColor =
                            XLColor.Green;

                        cell.Style.Font.FontColor =
                            XLColor.White;
                    }
                    else if (pct >= 90)
                    {
                        cell.Style.Fill.BackgroundColor =
                            XLColor.Gold;
                    }
                    else
                    {
                        cell.Style.Fill.BackgroundColor =
                            XLColor.Red;

                        cell.Style.Font.FontColor =
                            XLColor.White;
                    }

                    cell.Style.Font.Bold = true;
                }

                //----------------------------------------------------
                // Top 5 Machines
                //----------------------------------------------------

                dashboard.Cell("D3").Value = "TOP 5 MACHINES";
                dashboard.Cell("D3").Style.Font.Bold = true;

                int dashRow = 4;

                foreach (DataRow machine in dt.AsEnumerable().OrderByDescending(x => ReportStyleHelper.SafeToInt(x["Total"])).Take(5))
                {
                    dashboard.Cell(dashRow, 4).Value =machine["Machine"]?.ToString();

                    dashboard.Cell(dashRow, 5).Value =ReportStyleHelper.SafeToInt(machine["Total"]);

                    dashRow++;
                }

                //----------------------------------------------------
                // Bottom 5 Machines
                //----------------------------------------------------

                dashboard.Cell("G3").Value = "BOTTOM 5 MACHINES";
                dashboard.Cell("G3").Style.Font.Bold = true;

                dashRow = 4;

                foreach (DataRow machine in dt.AsEnumerable().OrderBy(x => ReportStyleHelper.SafeToInt(x["Total"])).Take(5))
                {
                    dashboard.Cell(dashRow, 7).Value =machine["Machine"]?.ToString();

                    dashboard.Cell(dashRow, 8).Value =
                        ReportStyleHelper.SafeToInt(machine["Total"]);
                    dashRow++;
                }
                //----------------------------------------------------
                // TOTAL ROW
                //----------------------------------------------------

                int totalRow = dataRow + dt.Rows.Count;

                report.Cell(totalRow, 1).Value = "TOTAL";

                report.Cell(totalRow, 1).Style.Font.Bold = true;

                 totalColumn = dt.Columns["Total"].Ordinal + 1;
                int targetColumn = dt.Columns["Target"].Ordinal + 1;

                report.Cell(totalRow, totalColumn).FormulaA1 =
                    $"SUM({XLHelper.GetColumnLetterFromNumber(totalColumn)}{dataRow}:{XLHelper.GetColumnLetterFromNumber(totalColumn)}{totalRow - 1})";

                report.Cell(totalRow, targetColumn).FormulaA1 =
                    $"SUM({XLHelper.GetColumnLetterFromNumber(targetColumn)}{dataRow}:{XLHelper.GetColumnLetterFromNumber(targetColumn)}{totalRow - 1})";

                report.Range(totalRow, 1, totalRow, dt.Columns.Count)
                      .Style.Fill.BackgroundColor = XLColor.DarkBlue;

                report.Range(totalRow, 1, totalRow, dt.Columns.Count)
                      .Style.Font.FontColor = XLColor.White;

                report.Range(totalRow, 1, totalRow, dt.Columns.Count)
                      .Style.Font.Bold = true;


                //----------------------------------------------------
                // BORDERS
                //----------------------------------------------------

                var tableRange =
                    report.Range(
                        startRow,
                        1,
                        totalRow,
                        dt.Columns.Count);

                tableRange.Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                tableRange.Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;


                //----------------------------------------------------
                // AUTO FILTER
                //----------------------------------------------------

                report.Range(
                    startRow,
                    1,
                    totalRow - 1,
                    dt.Columns.Count)
                    .SetAutoFilter();


                //----------------------------------------------------
                // FREEZE HEADER
                //----------------------------------------------------

                report.SheetView.FreezeRows(startRow);


                //----------------------------------------------------
                // AUTO FIT
                //----------------------------------------------------

                report.Columns().AdjustToContents();


                //----------------------------------------------------
                // PAGE SETUP
                //----------------------------------------------------

                report.PageSetup.PageOrientation =
                    XLPageOrientation.Landscape;

                report.PageSetup.PagesWide = 1;
                report.PageSetup.PagesTall = 0;

                report.PageSetup.CenterHorizontally = true;

                report.PageSetup.Margins.Top = 0.5;
                report.PageSetup.Margins.Bottom = 0.5;
                report.PageSetup.Margins.Left = 0.3;
                report.PageSetup.Margins.Right = 0.3;


                //----------------------------------------------------
                // FOOTER
                //----------------------------------------------------

                int footerRow = totalRow + 3;

                report.Range(
                    $"A{footerRow}:P{footerRow}")
                    .Merge();

                report.Cell($"A{footerRow}").Value =
                    "Generated Automatically by Production Monitoring System";

                report.Range(
                    $"A{footerRow}:P{footerRow}")
                    .Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                report.Range(
                    $"A{footerRow}:P{footerRow}")
                    .Style.Font.Italic = true;

                report.Range(
                    $"A{footerRow}:P{footerRow}")
                    .Style.Font.FontColor =
                    XLColor.Gray;


                //----------------------------------------------------
                // DASHBOARD FORMATTING
                //----------------------------------------------------

                dashboard.Columns().AdjustToContents();

                dashboard.RangeUsed().Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                dashboard.RangeUsed().Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;


                //----------------------------------------------------
                // SAVE
                //----------------------------------------------------

                if (!fileName.EndsWith(".xlsx",
                    StringComparison.OrdinalIgnoreCase))
                {
                    fileName = Path.ChangeExtension(fileName, ".xlsx");
                }

                ReportStyleHelper.SaveWorkbook(wb, fileName);

            }  

        }   

        public static DataTable BuildPivotHourlyReportTable(DateTime logDate,string shiftCode,int? machineId)
        {
            DataTable source =
                BuildHistoryReportTable(logDate, shiftCode, machineId);

            DataTable pivot = CreatePivotStructure(shiftCode);
           
            var machineGroups = source.AsEnumerable()
                                      .GroupBy(x => x.Field<string>("Machine No."));

            foreach (var machine in machineGroups)
            {
                DataRow newRow = pivot.NewRow();

                newRow["Machine"] = machine.Key;
                newRow["Part"] = machine.First()["Part Name"];

                int total = 0;
                int target = 0;

                foreach (DataRow historyRow in machine)
                {
                    string hourText = historyRow["Hour"].ToString();

                    // "06:00" -> "06"
                    DateTime hour = DateTime.Parse(hourText);
                    string hourColumn = hour.ToString("HH");

                    int qty = Convert.ToInt32(historyRow["Hourly Count"]);

                    if (pivot.Columns.Contains(hourColumn))
                        newRow[hourColumn] = qty;

                    total += qty;
                    target += Convert.ToInt32(historyRow["Target / Hour"]);
                }

                newRow["Total"] = total;
                newRow["Target"] = target;

                double pct = target == 0
                    ? 0
                    : total * 100.0 / target;

                newRow["Achievement"] = pct.ToString("0.0") + "%";

                pivot.Rows.Add(newRow);
            }

            return pivot;
        }


        private static DataTable CreatePivotStructure(string shiftCode)
        {
            DataTable dt = new DataTable();

            dt.Columns.Add("Machine");
            dt.Columns.Add("Part");

            List<string> hourColumns = new List<string>();

            switch (shiftCode)
            {
                case "S1":
                    for (int h = 6; h <= 17; h++)
                        hourColumns.Add(h.ToString("00"));
                    break;

                case "S2":
                    for (int h = 18; h <= 23; h++)
                        hourColumns.Add(h.ToString("00"));

                    for (int h = 0; h <= 5; h++)
                        hourColumns.Add(h.ToString("00"));
                    break;

                default:        // Both Shifts
                    for (int h = 6; h <= 17; h++)
                        hourColumns.Add(h.ToString("00"));

                    for (int h = 18; h <= 23; h++)
                        hourColumns.Add(h.ToString("00"));

                    for (int h = 0; h <= 5; h++)
                        hourColumns.Add(h.ToString("00"));
                    break;
            }

            foreach (string hr in hourColumns)
                dt.Columns.Add(hr, typeof(int));

            dt.Columns.Add("Total", typeof(int));
            dt.Columns.Add("Target", typeof(int));
            dt.Columns.Add("Achievement");

            return dt;
        }


    }
}
