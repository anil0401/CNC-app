using System;

namespace AnilAndonV2.Communication
{
    public static class ShiftHelper
    {
        // Working hours: S1 06:00-18:00, S2 18:00-06:00 (next day).
        // The whole 24 hours is covered by exactly one of the two shifts -
        // there is no "off shift" gap anymore.

        public static string GetCurrentShiftCode(DateTime now)
        {
            TimeSpan t = now.TimeOfDay;

            if (t >= new TimeSpan(6, 0, 0) && t < new TimeSpan(18, 0, 0))
                return "S1";

            return "S2"; // 18:00 - 24:00 and 00:00 - 06:00
        }

        /// <summary>
        /// Production day is 06:00 through 05:59 the next day, matching the PLC's
        /// daily counter reset at 06:00. The early-morning part of S2 belongs to
        /// the previous production date.
        /// </summary>
        public static DateTime GetCurrentProductionDate(DateTime now)
        {
            if (now.TimeOfDay < new TimeSpan(6, 0, 0))
                return now.Date.AddDays(-1);

            return now.Date;
        }

        public static DateTime GetShiftStart(DateTime now, string shiftCode)
        {
            DateTime productionDate = GetCurrentProductionDate(now);

            if (shiftCode == "S1")
                return productionDate.AddHours(6);

            if (shiftCode == "S2")
                return productionDate.AddHours(18);

            return productionDate;
        }

        public static int ShiftDurationMinutes()
        {
            return 12 * 60; // both shifts are 12 hours
        }

        public static string ShiftDisplayName(string shiftCode)
        {
            if (shiftCode == "S1") return "S1 (06:00 AM - 06:00 PM)";
            if (shiftCode == "S2") return "S2 (06:00 PM - 06:00 AM)";
            return "Off Shift";
        }

        public static bool IsDowntimeReason(string status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            return status.Equals("Breakdown", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("Setup", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("Operator Unavailable", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("Material Shortage", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("Quality Issue", StringComparison.OrdinalIgnoreCase);
        }

        public static string CategorizeStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "RUNNING";
            if (status.Equals("RUNNING", StringComparison.OrdinalIgnoreCase)) return "RUNNING";
            if (status.Equals("IDLE", StringComparison.OrdinalIgnoreCase)) return "IDLE";
            if (status.Equals("BEHIND", StringComparison.OrdinalIgnoreCase)) return "BEHIND";
            if (status.Equals("NO PLAN", StringComparison.OrdinalIgnoreCase)) return "NO PLAN";
            if (IsDowntimeReason(status)) return "DOWNTIME";
            return "RUNNING";
        }
    }
}

