using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ClosedXML.Excel;
using System.IO;


namespace AnilAndonV2.Reporting
{
    public static class ReportStyleHelper
    {
        #region Report Title

        public static void ApplyTitleStyle(IXLRange range)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 20;
            range.Style.Font.FontColor = XLColor.White;

            range.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#1F4E79");

            range.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;
        }

        public static void ApplySubTitleStyle(IXLRange range)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 12;
            range.Style.Font.FontColor = XLColor.Black;

            range.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#D9EAD3");

            range.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;
        }

        #endregion

        #region Header

        public static void ApplyHeaderStyle(IXLRange range)
        {
            range.Style.Font.Bold = true;

            range.Style.Font.FontColor =
                XLColor.White;

            range.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#4472C4");

            range.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            range.Style.Border.BottomBorder =
                XLBorderStyleValues.Thin;
        }

        #endregion

        #region KPI Card

        public static void CreateKpiCard(
            IXLWorksheet ws,
            int row,
            int col,
            string title,
            string value,
            XLColor color)
        {
            var titleRange =
                ws.Range(row, col, row, col + 2);

            titleRange.Merge();

            titleRange.Value = title;

            titleRange.Style.Fill.BackgroundColor =
                color;

            titleRange.Style.Font.Bold = true;

            titleRange.Style.Font.FontColor =
                XLColor.White;

            titleRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            var valueRange =
                ws.Range(row + 1, col, row + 1, col + 2);

            valueRange.Merge();

            valueRange.Value = value;

            valueRange.Style.Font.Bold = true;

            valueRange.Style.Font.FontSize = 18;

            valueRange.Style.Fill.BackgroundColor =
                XLColor.AliceBlue;

            valueRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            valueRange.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;
        }

        #endregion

        #region Dashboard Card

        public static void CreateDashboardCard(
            IXLWorksheet ws,
            string cell,
            string title,
            string value,
            XLColor color)
        {
            ws.Cell(cell).Value = title;

            ws.Cell(cell).Style.Fill.BackgroundColor =
                color;

            ws.Cell(cell).Style.Font.Bold = true;

            ws.Cell(cell).Style.Font.FontColor =
                XLColor.White;

            ws.Cell(cell).Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            ws.Cell(cell).CellBelow().Value = value;

            ws.Cell(cell).CellBelow().Style.Font.Bold = true;

            ws.Cell(cell).CellBelow().Style.Font.FontSize = 18;

            ws.Cell(cell).CellBelow().Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            ws.Cell(cell).CellBelow().Style.Fill.BackgroundColor =
                XLColor.AliceBlue;
        }

        #endregion
        
        #region Table Style

        public static void ApplyTableStyle(IXLRange range)
        {
            range.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            range.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;
        }

        public static void ApplyBorders(IXLRange range)
        {
            range.Style.Border.TopBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.BottomBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.LeftBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.RightBorder =
                XLBorderStyleValues.Thin;
        }

        #endregion


        #region Total Row

        public static void ApplyTotalStyle(IXLRange range)
        {
            range.Style.Font.Bold = true;

            range.Style.Font.FontColor =
                XLColor.White;

            range.Style.Fill.BackgroundColor =
                XLColor.DarkBlue;

            range.Style.Border.TopBorder =
                XLBorderStyleValues.Thick;

            range.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        #endregion


        #region Alternate Row

        public static void ApplyAlternateRowColor(
            IXLWorksheet ws,
            int firstRow,
            int lastRow,
            int lastColumn)
        {
            for (int r = firstRow; r <= lastRow; r++)
            {
                if ((r - firstRow) % 2 == 1)
                {
                    ws.Range(r, 1, r, lastColumn)
                      .Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#F7F9FC");
                }
            }
        }

        #endregion


        #region Performance

        public static XLColor GetPerformanceColor(double value)
        {
            if (value >= 100)
                return XLColor.Green;

            if (value >= 95)
                return XLColor.LightGreen;

            if (value >= 90)
                return XLColor.Gold;

            if (value >= 80)
                return XLColor.LightYellow;

            return XLColor.LightPink;
        }

        public static void ApplyPerformanceColor(
            IXLCell cell,
            double value)
        {
            cell.Style.Fill.BackgroundColor =
                GetPerformanceColor(value);

            if (value >= 100)
                cell.Style.Font.FontColor =
                    XLColor.White;

            cell.Style.Font.Bold = true;

            cell.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        #endregion


        #region Freeze

        public static void FreezeHeader(
            IXLWorksheet ws,
            int headerRow)
        {
            ws.SheetView.FreezeRows(headerRow);
        }

        #endregion


        #region AutoFit

        public static void AutoFit(IXLWorksheet ws)
        {
            ws.Columns().AdjustToContents();
        }

        #endregion

        #region Company Logo

        public static void AddCompanyLogo(
            IXLWorksheet ws,
            string logoPath)
        {
            if (File.Exists(logoPath))
            {
                ws.AddPicture(logoPath)
                  .MoveTo(ws.Cell("A1"))
                  .WithSize(170, 55);
            }
        }

        #endregion


        #region Report Information

        public static void CreateReportInformation(
            IXLWorksheet ws,
            DateTime fromDate,
            DateTime toDate)
        {
            ws.Cell("A5").Value = "From Date";
            ws.Cell("B5").Value = fromDate.ToString("dd-MMM-yyyy");

            ws.Cell("D5").Value = "To Date";
            ws.Cell("E5").Value = toDate.ToString("dd-MMM-yyyy");

            ws.Cell("G5").Value = "Generated";

            ws.Cell("H5").Value =
                DateTime.Now.ToString("dd-MMM-yyyy HH:mm");

            ws.Range("A5:H5").Style.Font.Bold = true;

            ws.Range("A5:H5").Style.Fill.BackgroundColor =
                XLColor.LightGray;
        }

        #endregion


        #region Footer

        public static void ApplyFooter(
            IXLWorksheet ws,
            int footerRow,
            int lastColumn)
        {
            string lastCol =
                XLHelper.GetColumnLetterFromNumber(lastColumn);

            ws.Range($"A{footerRow}:{lastCol}{footerRow}")
              .Merge();

            ws.Cell($"A{footerRow}").Value =
                "Generated Automatically by Production Monitoring System";

            ws.Range($"A{footerRow}:{lastCol}{footerRow}")
              .Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            ws.Range($"A{footerRow}:{lastCol}{footerRow}")
              .Style.Font.Italic = true;

            ws.Range($"A{footerRow}:{lastCol}{footerRow}")
              .Style.Font.FontColor =
                XLColor.Gray;
        }

        #endregion


        #region Signature

        public static void CreateSignature(
            IXLWorksheet ws,
            int row)
        {
            ws.Cell(row, 2).Value = "Prepared By";
            ws.Cell(row, 7).Value = "Checked By";
            ws.Cell(row, 12).Value = "Approved By";

            ws.Range(row + 2, 2, row + 2, 4)
              .Style.Border.TopBorder =
                XLBorderStyleValues.Thin;

            ws.Range(row + 2, 7, row + 2, 9)
              .Style.Border.TopBorder =
                XLBorderStyleValues.Thin;

            ws.Range(row + 2, 12, row + 2, 14)
              .Style.Border.TopBorder =
                XLBorderStyleValues.Thin;
        }

        #endregion


        #region Page Setup

        public static void ApplyPageSetup(
            IXLWorksheet ws)
        {
            ws.PageSetup.PageOrientation =
                XLPageOrientation.Landscape;

            ws.PageSetup.PagesWide = 1;
            ws.PageSetup.PagesTall = 0;

            ws.PageSetup.CenterHorizontally = true;

            ws.PageSetup.Margins.Top = 0.50;
            ws.PageSetup.Margins.Bottom = 0.50;
            ws.PageSetup.Margins.Left = 0.30;
            ws.PageSetup.Margins.Right = 0.30;
        }

        #endregion


        #region Dashboard Header

        public static void CreateDashboardHeader(
            IXLWorksheet ws,
            string title)
        {
            ws.Range("A1:J1").Merge();

            ws.Cell("A1").Value = title;

            ApplyTitleStyle(ws.Range("A1:J1"));
        }

        #endregion


        #region Safe Conversion

        public static int SafeToInt(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0;

            int result;

            return int.TryParse(value.ToString(), out result)
                ? result
                : 0;
        }

        public static double SafeToDouble(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0;

            double result;

            return double.TryParse(value.ToString(), out result)
                ? result
                : 0;
        }

        public static decimal SafeToDecimal(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0;

            decimal result;

            return decimal.TryParse(value.ToString(), out result)
                ? result
                : 0;
        }

        public static DateTime SafeToDate(object value)
        {
            if (value == null || value == DBNull.Value)
                return DateTime.MinValue;

            DateTime result;

            return DateTime.TryParse(value.ToString(), out result)
                ? result
                : DateTime.MinValue;
        }

        #endregion


        #region Format

        public static string FormatPercentage(double value)
        {
            return value.ToString("0.00") + "%";
        }

        public static string FormatNumber(double value)
        {
            return value.ToString("N0");
        }

        public static string FormatDate(DateTime value)
        {
            return value.ToString("dd-MMM-yyyy");
        }

        #endregion


        #region Workbook

        public static void SaveWorkbook(XLWorkbook wb,string fileName)
        {
            if (!fileName.EndsWith(
                ".xlsx",
                StringComparison.OrdinalIgnoreCase))
            {
                fileName =
                    Path.ChangeExtension(
                        fileName,
                        ".xlsx");
            }

            wb.SaveAs(fileName);
        }

        #endregion


        #region Executive Header

        public static void CreateExecutiveHeader(
            IXLWorksheet ws,
            string company,
            string system,
            string reportTitle,
            int lastColumn)
        {
            string lastCol =
                XLHelper.GetColumnLetterFromNumber(lastColumn);

            ws.Range($"A1:{lastCol}1").Merge();
            ws.Range($"A2:{lastCol}2").Merge();
            ws.Range($"A3:{lastCol}3").Merge();

            ws.Cell("A1").Value = company;
            ws.Cell("A2").Value = system;
            ws.Cell("A3").Value = reportTitle;

            ApplyTitleStyle(
                ws.Range($"A1:{lastCol}1"));

            ws.Range($"A2:{lastCol}3")
              .Style.Font.Bold = true;

            ws.Range($"A2:{lastCol}3")
              .Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        #endregion


        #region Summary Card

        public static void CreateSummaryCard(
            IXLWorksheet ws,
            string cell,
            string title,
            string value)
        {
            ws.Cell(cell).Value = title;

            ws.Cell(cell).Style.Font.Bold = true;

            ws.Cell(cell).Style.Fill.BackgroundColor =
                XLColor.LightSteelBlue;

            var c = ws.Cell(cell);

            c.CellBelow().Value = value;
            c.CellBelow().Style.Font.Bold = true;
            c.CellBelow().Style.Font.FontSize = 16;
            c.CellBelow().Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        #endregion

        public static double ParsePercentage(object value)
        {
            if (value == null || value == DBNull.Value)
                return 0;

            string s = value.ToString()
                            .Replace("%", "")
                            .Trim();

            return double.TryParse(
                s,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out double result)
                ? result
                : 0;
        }

    }
}
    
