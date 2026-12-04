using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace AnilAndonV2.Data
{
    public class MachineConfig
    {
        public int MachineId { get; set; }
        public string MachineNo { get; set; } = string.Empty;
        public string PartName { get; set; } = string.Empty;
        public string S1Register { get; set; } = string.Empty;
        public string S2Register { get; set; } = string.Empty;
        public int TargetPerShift { get; set; }
        public bool IsActive { get; set; }
    }

    public class DowntimeInputConfig
    {
        public int DowntimeInputId { get; set; }
        public int MachineId { get; set; }
        public string MachineNo { get; set; } = string.Empty;
        public string DowntimeReason { get; set; } = string.Empty;
        public string PlcAddress { get; set; } = string.Empty;
        public int Priority { get; set; }
    }

    public class ShiftStatusRow
    {
        public int MachineId { get; set; }
        public DateTime LogDate { get; set; }
        public string ShiftCode { get; set; } = string.Empty;
        public int CurrentCount { get; set; }
        public int BaselineCount { get; set; }
        public DateTime LastChangeTime { get; set; }
        public int IdleSeconds { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class MachineDowntimeInfo
    {
        public int MachineId { get; set; }
        public int S1DowntimeSeconds { get; set; }
        public int S2DowntimeSeconds { get; set; }
        public string ActiveReason { get; set; } = string.Empty;
        public DateTime? ActiveStartTime { get; set; }
    }

    public class PartMasterItem
    {
        public int PartId { get; set; }
        public string PartName { get; set; } = string.Empty;
        public int CycleTimeSeconds { get; set; }
        public int TargetPerShift { get; set; }
    }

    public class UserAccount
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int SessionVersion { get; set; } = 1;
    }

    public class MachinePollCheckpointRow
    {
        public int MachineId { get; set; }
        public string LastShift { get; set; } = string.Empty;
        public DateTime LastProductionDate { get; set; }
        public int LastHour { get; set; } = -1;
        public int LastGoodCount { get; set; }
        public DateTime LastSuccessTime { get; set; }
    }

    /// <summary>
    /// The VMC-* machines are a fully separate, exclusive group: they appear ONLY
    /// on FrmVMCDashboard, and are excluded from the main dashboard and every
    /// report screen reachable from it (Daily/Hourly/Production History, Trend
    /// Graph, Alarm History). This constant is the single source of truth for
    /// that split so both sides of the filter always agree.
    /// </summary>
    public static class MachineGroups
    {
        public const string VmcPrefix = "VMC-";
        public const string LtmPrefix = "LTM-";
    }

    public static class DatabaseHelper
    {
        // Set once at startup from Program.cs using the ASP.NET Core configuration
        // system (appsettings.json / environment variables), replacing the old
        // WinForms App.config + ConfigurationManager lookup.
        public static string ConnString { get; set; }

        private static void EnsureConnStringConfigured()
        {
            if (string.IsNullOrEmpty(ConnString))
                throw new InvalidOperationException(
                    "Connection string 'AndonDB' not configured. Check appsettings.json's " +
                    "ConnectionStrings:AndonDB value, or ANDONDB_CONNECTION environment variable.");
        }

        public static SqlConnection GetConnection()
        {
            EnsureConnStringConfigured();
            return new SqlConnection(ConnString);
        }

        // ---------------- Machines ----------------
        public static List<MachineConfig> GetActiveMachines(string excludeMachineNoPrefix = null, string includeOnlyPrefix = null)
        {
            var list = new List<MachineConfig>();
            var clauses = new List<string> { "IsActive = 1" };
            if (!string.IsNullOrEmpty(excludeMachineNoPrefix)) clauses.Add("MachineNo NOT LIKE @ExcludePrefix + '%'");
            if (!string.IsNullOrEmpty(includeOnlyPrefix)) clauses.Add("MachineNo LIKE @IncludePrefix + '%'");
            string whereClause = string.Join(" AND ", clauses);

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT MachineId, MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive
                  FROM dbo.Machines
                  WHERE " + whereClause + @"
                  ORDER BY DisplayOrder, MachineId", con))
            {
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix))
                    cmd.Parameters.AddWithValue("@ExcludePrefix", excludeMachineNoPrefix);
                if (!string.IsNullOrEmpty(includeOnlyPrefix))
                    cmd.Parameters.AddWithValue("@IncludePrefix", includeOnlyPrefix);

                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new MachineConfig
                        {
                            MachineId = r.GetInt32(0),
                            MachineNo = r.GetString(1),
                            PartName = r.IsDBNull(2) ? "" : r.GetString(2),
                            S1Register = r.GetString(3),
                            S2Register = r.GetString(4),
                            TargetPerShift = r.GetInt32(5),
                            IsActive = r.GetBoolean(6)
                        });
                    }
                }
            }

            return list;
        }

public static List<DowntimeInputConfig> GetActiveDowntimeInputs()
        {
            var list = new List<DowntimeInputConfig>();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT i.DowntimeInputId, i.MachineId, m.MachineNo,
                         i.DowntimeReason, i.PlcAddress, i.Priority
                  FROM dbo.MachineDowntimeInput i
                  INNER JOIN dbo.Machines m ON m.MachineId = i.MachineId
                  WHERE i.IsActive = 1 AND m.IsActive = 1
                    AND NULLIF(LTRIM(RTRIM(i.PlcAddress)), '') IS NOT NULL
                  ORDER BY i.MachineId, i.Priority, i.DowntimeInputId", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new DowntimeInputConfig
                        {
                            DowntimeInputId = r.GetInt32(0),
                            MachineId = r.GetInt32(1),
                            MachineNo = r.GetString(2),
                            DowntimeReason = r.GetString(3),
                            PlcAddress = r.GetString(4),
                            Priority = r.GetInt32(5)
                        });
                    }
                }
            }
            return list;
        }

public static HashSet<int> GetOpenDowntimeInputIds(int machineId)
        {
            var ids = new HashSet<int>();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT DowntimeInputId FROM dbo.MachineDowntimeLog
                  WHERE MachineId = @MachineId AND EndTime IS NULL", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                con.Open();
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) ids.Add(r.GetInt32(0));
            }
            return ids;
        }

public static void OpenDowntimeEvent(DowntimeInputConfig input, DateTime startTime)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"IF NOT EXISTS (SELECT 1 FROM dbo.MachineDowntimeLog
                                 WHERE DowntimeInputId = @InputId AND EndTime IS NULL)
                  INSERT INTO dbo.MachineDowntimeLog
                    (DowntimeInputId, MachineId, DowntimeReason, StartTime, EndTime, DurationSeconds)
                  VALUES (@InputId, @MachineId, @Reason, @StartTime, NULL, NULL);", con))
            {
                cmd.Parameters.AddWithValue("@InputId", input.DowntimeInputId);
                cmd.Parameters.AddWithValue("@MachineId", input.MachineId);
                cmd.Parameters.AddWithValue("@Reason", input.DowntimeReason);
                cmd.Parameters.AddWithValue("@StartTime", startTime);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

public static void CloseDowntimeEvent(int downtimeInputId, DateTime endTime)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.MachineDowntimeLog
                  SET EndTime = @EndTime,
                      DurationSeconds = CASE WHEN @EndTime >= StartTime
                          THEN DATEDIFF_BIG(SECOND, StartTime, @EndTime) ELSE 0 END
                  WHERE DowntimeInputId = @InputId AND EndTime IS NULL", con))
            {
                cmd.Parameters.AddWithValue("@EndTime", endTime);
                cmd.Parameters.AddWithValue("@InputId", downtimeInputId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

public static string GetHighestPriorityOpenDowntimeReason(int machineId)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT TOP 1 l.DowntimeReason
                  FROM dbo.MachineDowntimeLog l
                  INNER JOIN dbo.MachineDowntimeInput i ON i.DowntimeInputId = l.DowntimeInputId
                  WHERE l.MachineId = @MachineId AND l.EndTime IS NULL
                  ORDER BY i.Priority, l.StartTime, i.DowntimeInputId", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                con.Open();
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value ? null : Convert.ToString(result);
            }
        }

public static void CloseOpenBehindAlarm(int machineId)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.AlarmLog
                  SET EndTime = GETDATE()
                  WHERE MachineId = @MachineId
                    AND EndTime IS NULL
                    AND AlarmText LIKE N'Behind Target Pace%'", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static Dictionary<int, MachineDowntimeInfo> GetMachineDowntimeByDate(
            DateTime productionDate, string machineNoPrefix = null, string excludeMachineNoPrefix = null)
        {
            var result = new Dictionary<int, MachineDowntimeInfo>();
            DateTime s1Start = productionDate.Date.AddHours(6);
            DateTime s1End = productionDate.Date.AddHours(18);
            DateTime s2End = s1Start.AddDays(1);
            DateTime asOfTime = DateTime.Now;

            var clauses = new List<string>();
            if (!string.IsNullOrEmpty(machineNoPrefix)) clauses.Add("m.MachineNo LIKE @Prefix + '%'");
            if (!string.IsNullOrEmpty(excludeMachineNoPrefix)) clauses.Add("m.MachineNo NOT LIKE 'VMC-%' AND m.MachineNo NOT LIKE 'LTM-%'");
            string filter = clauses.Count > 0 ? "AND " + string.Join(" AND ", clauses) : "";

            string sql = @"
                SELECT l.MachineId,
                       SUM(CASE WHEN l.StartTime < @S1End AND (l.EndTime IS NULL OR l.EndTime > @S1Start)
                                THEN CASE WHEN
                                    (CASE WHEN l.EndTime IS NULL OR l.EndTime > @S1End
                                          THEN CASE WHEN @AsOfTime < @S1End THEN @AsOfTime ELSE @S1End END
                                          ELSE l.EndTime END) >
                                    (CASE WHEN l.StartTime < @S1Start THEN @S1Start ELSE l.StartTime END)
                                THEN DATEDIFF(SECOND,
                                    CASE WHEN l.StartTime < @S1Start THEN @S1Start ELSE l.StartTime END,
                                    CASE WHEN l.EndTime IS NULL OR l.EndTime > @S1End
                                         THEN CASE WHEN @AsOfTime < @S1End THEN @AsOfTime ELSE @S1End END
                                         ELSE l.EndTime END)
                                ELSE 0 END
                           ELSE 0 END) AS S1DowntimeSeconds,
                       SUM(CASE WHEN l.StartTime < @S2End AND (l.EndTime IS NULL OR l.EndTime > @S1End)
                                THEN CASE WHEN
                                    (CASE WHEN l.EndTime IS NULL OR l.EndTime > @S2End
                                          THEN CASE WHEN @AsOfTime < @S2End THEN @AsOfTime ELSE @S2End END
                                          ELSE l.EndTime END) >
                                    (CASE WHEN l.StartTime < @S1End THEN @S1End ELSE l.StartTime END)
                                THEN DATEDIFF(SECOND,
                                    CASE WHEN l.StartTime < @S1End THEN @S1End ELSE l.StartTime END,
                                    CASE WHEN l.EndTime IS NULL OR l.EndTime > @S2End
                                         THEN CASE WHEN @AsOfTime < @S2End THEN @AsOfTime ELSE @S2End END
                                         ELSE l.EndTime END)
                                ELSE 0 END
                           ELSE 0 END) AS S2DowntimeSeconds
                FROM dbo.MachineDowntimeLog l
                INNER JOIN dbo.Machines m ON m.MachineId = l.MachineId
                WHERE l.StartTime < @S2End
                  AND (l.EndTime IS NULL OR l.EndTime > @S1Start)
                  " + filter + @"
                GROUP BY l.MachineId;

                SELECT l.MachineId, l.DowntimeReason, l.StartTime
                FROM dbo.MachineDowntimeLog l
                INNER JOIN dbo.MachineDowntimeInput i ON i.DowntimeInputId = l.DowntimeInputId
                INNER JOIN dbo.Machines m ON m.MachineId = l.MachineId
                WHERE l.EndTime IS NULL
                  " + filter + @"
                ORDER BY l.MachineId, i.Priority, l.StartTime, i.DowntimeInputId;";

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@S1Start", s1Start);
                cmd.Parameters.AddWithValue("@S1End", s1End);
                cmd.Parameters.AddWithValue("@S2End", s2End);
                cmd.Parameters.AddWithValue("@AsOfTime", asOfTime);
                if (!string.IsNullOrEmpty(machineNoPrefix))
                    cmd.Parameters.AddWithValue("@Prefix", machineNoPrefix);

                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int machineId = r.GetInt32(0);
                        result[machineId] = new MachineDowntimeInfo
                        {
                            MachineId = machineId,
                            S1DowntimeSeconds = r.IsDBNull(1) ? 0 : Math.Max(0, r.GetInt32(1)),
                            S2DowntimeSeconds = r.IsDBNull(2) ? 0 : Math.Max(0, r.GetInt32(2))
                        };
                    }

                    if (r.NextResult())
                    {
                        while (r.Read())
                        {
                            int machineId = r.GetInt32(0);
                            if (!result.TryGetValue(machineId, out var info))
                            {
                                info = new MachineDowntimeInfo { MachineId = machineId };
                                result[machineId] = info;
                            }
                            if (string.IsNullOrEmpty(info.ActiveReason))
                            {
                                info.ActiveReason = r.IsDBNull(1) ? "" : r.GetString(1);
                                info.ActiveStartTime = r.IsDBNull(2) ? (DateTime?)null : r.GetDateTime(2);
                            }
                        }
                    }
                }
            }

            return result;
        }

public static DataTable GetDowntimeSummary(DateTime productionDate, string machineNoPrefix = null)
        {
            // Production date follows the configured 06:00-06:00 production day,
            // so S2 events after midnight remain attached to the previous date.
            DateTime fromTime = productionDate.Date.AddHours(6);
            DateTime toTime = fromTime.AddDays(1);
            DateTime asOfTime = DateTime.Now;
            const string sql = @"
                WITH DowntimeEvents AS
                (
                    SELECT N'Idle' AS DowntimeReason,
                           CASE WHEN a.StartTime < @FromTime THEN @FromTime ELSE a.StartTime END AS EventStart,
                           CASE WHEN a.EndTime IS NULL OR a.EndTime > @ToTime
                                THEN CASE WHEN @AsOfTime < @ToTime THEN @AsOfTime ELSE @ToTime END
                                ELSE a.EndTime END AS EventEnd
                    FROM dbo.AlarmLog a
                    INNER JOIN dbo.Machines m ON m.MachineId = a.MachineId
                    WHERE a.AlarmText LIKE N'Machine Idle%'
                      AND a.StartTime < @ToTime
                      AND (a.EndTime IS NULL OR a.EndTime > @FromTime)
                      {IDLE_FILTER}

                    UNION ALL

                    SELECT l.DowntimeReason,
                           CASE WHEN l.StartTime < @FromTime THEN @FromTime ELSE l.StartTime END AS EventStart,
                           CASE WHEN l.EndTime IS NULL OR l.EndTime > @ToTime
                                THEN CASE WHEN @AsOfTime < @ToTime THEN @AsOfTime ELSE @ToTime END
                                ELSE l.EndTime END AS EventEnd
                    FROM dbo.MachineDowntimeLog l
                    INNER JOIN dbo.Machines m ON m.MachineId = l.MachineId
                    WHERE l.StartTime < @ToTime
                      AND (l.EndTime IS NULL OR l.EndTime > @FromTime)
                      {PLC_FILTER}
                )
                SELECT DowntimeReason,
                       SUM(DATEDIFF(SECOND, EventStart, EventEnd)) AS DurationSeconds
                FROM DowntimeEvents
                WHERE EventEnd > EventStart
                GROUP BY DowntimeReason
                ORDER BY DowntimeReason;";

            string filter = string.IsNullOrEmpty(machineNoPrefix) ? "" : "AND m.MachineNo LIKE @Prefix + '%'";
            string finalSql = sql.Replace("{IDLE_FILTER}", filter).Replace("{PLC_FILTER}", filter);
            var dt = new DataTable();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(finalSql, con))
            {
                cmd.Parameters.AddWithValue("@FromTime", fromTime);
                cmd.Parameters.AddWithValue("@ToTime", toTime);
                cmd.Parameters.AddWithValue("@AsOfTime", asOfTime);
                if (!string.IsNullOrEmpty(machineNoPrefix))
                    cmd.Parameters.AddWithValue("@Prefix", machineNoPrefix);
                con.Open();
                using (var da = new SqlDataAdapter(cmd)) da.Fill(dt);
            }
            return dt;
        }

        // ---------------- Shift status upsert ----------------
        public static ShiftStatusRow GetOrCreateShiftStatus(int machineId, DateTime logDate, string shiftCode, out bool wasCreated)
        {
            using (var con = GetConnection())
            {
                con.Open();

                using (var cmd = new SqlCommand(
                    @"SELECT MachineId, LogDate, ShiftCode, CurrentCount, BaselineCount, LastChangeTime, IdleSeconds, Status
                      FROM dbo.MachineShiftStatus
                      WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode", con))
                {
                    cmd.Parameters.AddWithValue("@MachineId", machineId);
                    cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                    cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);

                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            wasCreated = false;
                            return new ShiftStatusRow
                            {
                                MachineId = r.GetInt32(0),
                                LogDate = r.GetDateTime(1),
                                ShiftCode = r.GetString(2),
                                CurrentCount = r.GetInt32(3),
                                BaselineCount = r.GetInt32(4),
                                LastChangeTime = r.GetDateTime(5),
                                IdleSeconds = r.GetInt32(6),
                                Status = r.GetString(7)
                            };
                        }
                    }
                }

                // Not found - insert a fresh row. BaselineCount starts at 0 here; the
                // caller (PlcPollingService) sets it to the first raw PLC reading for
                // this shift immediately after, so leftover counts from a previous
                // shift/day sitting in the PLC register don't get misread as new
                // production the moment a new shift starts.
                wasCreated = true;
                var fresh = new ShiftStatusRow
                {
                    MachineId = machineId,
                    LogDate = logDate.Date,
                    ShiftCode = shiftCode,
                    CurrentCount = 0,
                    BaselineCount = 0,
                    LastChangeTime = DateTime.Now,
                    IdleSeconds = 0,
                    Status = "RUNNING"
                };

                using (var cmd = new SqlCommand(
                    @"INSERT INTO dbo.MachineShiftStatus
                        (MachineId, LogDate, ShiftCode, CurrentCount, BaselineCount, LastChangeTime, IdleSeconds, Status, LastPolled)
                      VALUES
                        (@MachineId, @LogDate, @ShiftCode, @CurrentCount, @BaselineCount, @LastChangeTime, @IdleSeconds, @Status, GETDATE())", con))
                {
                    cmd.Parameters.AddWithValue("@MachineId", fresh.MachineId);
                    cmd.Parameters.AddWithValue("@LogDate", fresh.LogDate);
                    cmd.Parameters.AddWithValue("@ShiftCode", fresh.ShiftCode);
                    cmd.Parameters.AddWithValue("@CurrentCount", fresh.CurrentCount);
                    cmd.Parameters.AddWithValue("@BaselineCount", fresh.BaselineCount);
                    cmd.Parameters.AddWithValue("@LastChangeTime", fresh.LastChangeTime);
                    cmd.Parameters.AddWithValue("@IdleSeconds", fresh.IdleSeconds);
                    cmd.Parameters.AddWithValue("@Status", fresh.Status);
                    cmd.ExecuteNonQuery();
                }

                return fresh;
            }
        }

        public static void EnsureShiftFinalisationColumns()
        {
            using (var con = GetConnection())
            {
                con.Open();
                using (var cmd = new SqlCommand(
                    @"IF NOT EXISTS (SELECT 1 FROM sys.columns
                                     WHERE object_id = OBJECT_ID('dbo.MachineShiftStatus') AND name = 'IsFinal')
                          ALTER TABLE dbo.MachineShiftStatus ADD IsFinal BIT NOT NULL DEFAULT (0);
                      IF NOT EXISTS (SELECT 1 FROM sys.columns
                                     WHERE object_id = OBJECT_ID('dbo.MachineShiftStatus') AND name = 'FinalCount')
                          ALTER TABLE dbo.MachineShiftStatus ADD FinalCount INT NULL;", con))
                {
                    cmd.ExecuteNonQuery();
                }

                // Separate command so SQL Server compiles against the newly added columns
                using (var backfill = new SqlCommand(
                    @"UPDATE dbo.MachineShiftStatus
                      SET IsFinal = 1,
                          FinalCount = ISNULL(FinalCount, CurrentCount)
                      WHERE Status = N'SHIFT ENDED' AND IsFinal = 0;", con))
                {
                    backfill.ExecuteNonQuery();
                }
            }
        }

        public static void EnsurePollCheckpointTable()
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"IF OBJECT_ID('dbo.MachinePollCheckpoint', 'U') IS NULL
                  CREATE TABLE dbo.MachinePollCheckpoint (
                      MachineId INT NOT NULL PRIMARY KEY,
                      LastShift CHAR(2) NOT NULL,
                      LastProductionDate DATE NOT NULL,
                      LastHour INT NOT NULL,
                      LastGoodCount INT NOT NULL DEFAULT (0),
                      LastSuccessTime DATETIME NOT NULL
                  );", con))
            {
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static Dictionary<int, MachinePollCheckpointRow> LoadAllPollCheckpoints()
        {
            EnsurePollCheckpointTable();
            var map = new Dictionary<int, MachinePollCheckpointRow>();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT MachineId, LastShift, LastProductionDate, LastHour, LastGoodCount, LastSuccessTime
                  FROM dbo.MachinePollCheckpoint", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int id = r.GetInt32(0);
                        map[id] = new MachinePollCheckpointRow
                        {
                            MachineId = id,
                            LastShift = r.GetString(1).Trim(),
                            LastProductionDate = r.GetDateTime(2),
                            LastHour = r.GetInt32(3),
                            LastGoodCount = r.GetInt32(4),
                            LastSuccessTime = r.GetDateTime(5)
                        };
                    }
                }
            }
            return map;
        }

        public static void UpsertPollCheckpoint(MachinePollCheckpointRow cp)
        {
            EnsurePollCheckpointTable();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"MERGE dbo.MachinePollCheckpoint AS tgt
                  USING (SELECT @MachineId AS MachineId) AS src
                  ON tgt.MachineId = src.MachineId
                  WHEN MATCHED THEN
                      UPDATE SET LastShift = @LastShift,
                                 LastProductionDate = @LastProductionDate,
                                 LastHour = @LastHour,
                                 LastGoodCount = @LastGoodCount,
                                 LastSuccessTime = @LastSuccessTime
                  WHEN NOT MATCHED THEN
                      INSERT (MachineId, LastShift, LastProductionDate, LastHour, LastGoodCount, LastSuccessTime)
                      VALUES (@MachineId, @LastShift, @LastProductionDate, @LastHour, @LastGoodCount, @LastSuccessTime);", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", cp.MachineId);
                cmd.Parameters.AddWithValue("@LastShift", cp.LastShift);
                cmd.Parameters.AddWithValue("@LastProductionDate", cp.LastProductionDate.Date);
                cmd.Parameters.AddWithValue("@LastHour", cp.LastHour);
                cmd.Parameters.AddWithValue("@LastGoodCount", cp.LastGoodCount);
                cmd.Parameters.AddWithValue("@LastSuccessTime", cp.LastSuccessTime);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static bool SaveShiftStatus(ShiftStatusRow row)
        {
            EnsureShiftFinalisationColumns();
            int rowsAffected;

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.MachineShiftStatus
                  SET CurrentCount = @CurrentCount,
                      BaselineCount = @BaselineCount,
                      LastChangeTime = @LastChangeTime,
                      IdleSeconds = @IdleSeconds,
                      Status = @Status,
                      LastPolled = GETDATE()
                  WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode
                    AND IsFinal = 0
                    AND Status <> N'SHIFT ENDED'", con))
            {
                cmd.Parameters.AddWithValue("@CurrentCount", row.CurrentCount);
                cmd.Parameters.AddWithValue("@BaselineCount", row.BaselineCount);
                cmd.Parameters.AddWithValue("@LastChangeTime", row.LastChangeTime);
                cmd.Parameters.AddWithValue("@IdleSeconds", row.IdleSeconds);
                cmd.Parameters.AddWithValue("@Status", row.Status);
                cmd.Parameters.AddWithValue("@MachineId", row.MachineId);
                cmd.Parameters.AddWithValue("@LogDate", row.LogDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", row.ShiftCode);

                con.Open();
                rowsAffected = cmd.ExecuteNonQuery();
            }

            if (rowsAffected == 0)
            {
                // If the row exists, it was skipped because it is durably finalised/frozen.
                // Only insert if the row genuinely does not exist.
                using (var con = GetConnection())
                using (var cmd = new SqlCommand(
                    @"IF NOT EXISTS (SELECT 1 FROM dbo.MachineShiftStatus
                                     WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode)
                      BEGIN
                          INSERT INTO dbo.MachineShiftStatus
                            (MachineId, LogDate, ShiftCode, CurrentCount, BaselineCount, LastChangeTime, IdleSeconds, Status, LastPolled)
                          VALUES
                            (@MachineId, @LogDate, @ShiftCode, @CurrentCount, @BaselineCount, @LastChangeTime, @IdleSeconds, @Status, GETDATE());
                          SELECT 1;
                      END
                      ELSE
                          SELECT 0;", con))
                {
                    cmd.Parameters.AddWithValue("@MachineId", row.MachineId);
                    cmd.Parameters.AddWithValue("@LogDate", row.LogDate.Date);
                    cmd.Parameters.AddWithValue("@ShiftCode", row.ShiftCode);
                    cmd.Parameters.AddWithValue("@CurrentCount", row.CurrentCount);
                    cmd.Parameters.AddWithValue("@BaselineCount", row.BaselineCount);
                    cmd.Parameters.AddWithValue("@LastChangeTime", row.LastChangeTime);
                    cmd.Parameters.AddWithValue("@IdleSeconds", row.IdleSeconds);
                    cmd.Parameters.AddWithValue("@Status", row.Status);

                    con.Open();
                    int inserted = Convert.ToInt32(cmd.ExecuteScalar());
                    return inserted == 1; // anomaly only if had to self-heal a missing row
                }
            }

            return false;
        }

        public static void InsertProductionLog(int machineId, DateTime logDate, string shiftCode, int count, string status)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"INSERT INTO dbo.ProductionLog (MachineId, LogDate, ShiftCode, LogTime, CountValue, Status)
                  VALUES (@MachineId, @LogDate, @ShiftCode, GETDATE(), @CountValue, @Status)", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                cmd.Parameters.AddWithValue("@CountValue", count);
                cmd.Parameters.AddWithValue("@Status", status);

                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Users / authentication ----------------
        public static bool AnyUsersExist()
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Users", con))
            {
                con.Open();
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        public static void EnsureUserSessionVersionColumn()
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"IF NOT EXISTS (SELECT 1 FROM sys.columns
                                 WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SessionVersion')
                  ALTER TABLE dbo.Users ADD SessionVersion INT NOT NULL DEFAULT (1);", con))
            {
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void EnsureDefaultAdmin(string? defaultPassword = null)
        {
            EnsureUserSessionVersionColumn();
            if (!AnyUsersExist())
            {
                if (string.IsNullOrWhiteSpace(defaultPassword))
                    throw new InvalidOperationException(
                        "No users exist in dbo.Users and Security:DefaultAdminPassword (or ANDON_ADMIN_PASSWORD) is not configured. " +
                        "Set a bootstrap admin password before starting the application.");

                InsertUser("admin", defaultPassword, "Admin");
            }
        }

        public static (bool IsActive, string Role, int SessionVersion)? GetUserAuthState(int userId)
        {
            EnsureUserSessionVersionColumn();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                "SELECT IsActive, Role, SessionVersion FROM dbo.Users WHERE UserId = @UserId", con))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return (r.GetBoolean(0), r.GetString(1), r.GetInt32(2));
                }
            }
        }

        public static UserAccount ValidateLogin(string username, string password)
        {
            EnsureUserSessionVersionColumn();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT UserId, Username, PasswordHash, Role, IsActive, SessionVersion
                  FROM dbo.Users
                  WHERE Username = @Username", con))
            {
                cmd.Parameters.AddWithValue("@Username", username);
                con.Open();

                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;

                    bool isActive = r.GetBoolean(4);
                    if (!isActive) return null;

                    string storedHash = r.GetString(2);
                    if (!AnilAndonV2.Security.PasswordHelper.VerifyPassword(password, storedHash))
                        return null;

                    return new UserAccount
                    {
                        UserId = r.GetInt32(0),
                        Username = r.GetString(1),
                        Role = r.GetString(3),
                        IsActive = isActive,
                        SessionVersion = r.GetInt32(5)
                    };
                }
            }
        }

        public static List<UserAccount> GetAllUsers()
        {
            var list = new List<UserAccount>();

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT UserId, Username, Role, IsActive FROM dbo.Users ORDER BY Username", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new UserAccount
                        {
                            UserId = r.GetInt32(0),
                            Username = r.GetString(1),
                            Role = r.GetString(2),
                            IsActive = r.GetBoolean(3)
                        });
                    }
                }
            }

            return list;
        }

        public static bool UsernameExists(string username)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.Users WHERE Username = @Username", con))
            {
                cmd.Parameters.AddWithValue("@Username", username);
                con.Open();
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        public static void InsertUser(string username, string password, string role)
        {
            string hash = AnilAndonV2.Security.PasswordHelper.HashPassword(password);

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"INSERT INTO dbo.Users (Username, PasswordHash, Role, IsActive)
                  VALUES (@Username, @PasswordHash, @Role, 1)", con))
            {
                cmd.Parameters.AddWithValue("@Username", username);
                cmd.Parameters.AddWithValue("@PasswordHash", hash);
                cmd.Parameters.AddWithValue("@Role", role);

                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void UpdateUserRoleActive(int userId, string role, bool isActive)
        {
            EnsureUserSessionVersionColumn();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.Users
                  SET Role = @Role,
                      IsActive = @IsActive,
                      SessionVersion = SessionVersion + 1
                  WHERE UserId = @UserId", con))
            {
                cmd.Parameters.AddWithValue("@Role", role);
                cmd.Parameters.AddWithValue("@IsActive", isActive);
                cmd.Parameters.AddWithValue("@UserId", userId);

                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void ResetPassword(int userId, string newPassword)
        {
            EnsureUserSessionVersionColumn();
            string hash = AnilAndonV2.Security.PasswordHelper.HashPassword(newPassword);

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.Users
                  SET PasswordHash = @PasswordHash,
                      SessionVersion = SessionVersion + 1
                  WHERE UserId = @UserId", con))
            {
                cmd.Parameters.AddWithValue("@PasswordHash", hash);
                cmd.Parameters.AddWithValue("@UserId", userId);

                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Settings (machine master maintenance) ----------------
        public static List<MachineConfig> GetAllMachinesForSettings()
        {
            var list = new List<MachineConfig>();

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT MachineId, MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive
                  FROM dbo.Machines
                  ORDER BY DisplayOrder, MachineId", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new MachineConfig
                        {
                            MachineId = r.GetInt32(0),
                            MachineNo = r.GetString(1),
                            PartName = r.IsDBNull(2) ? "" : r.GetString(2),
                            S1Register = r.GetString(3),
                            S2Register = r.GetString(4),
                            TargetPerShift = r.GetInt32(5),
                            IsActive = r.GetBoolean(6)
                        });
                    }
                }
            }

            return list;
        }

        public static void UpdateMachine(MachineConfig m)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.Machines
                  SET PartName = @PartName,
                      S1Register = @S1Register,
                      S2Register = @S2Register,
                      TargetPerShift = @TargetPerShift,
                      IsActive = @IsActive
                  WHERE MachineId = @MachineId", con))
            {
                cmd.Parameters.AddWithValue("@PartName", (object)m.PartName ?? "");
                cmd.Parameters.AddWithValue("@S1Register", m.S1Register);
                cmd.Parameters.AddWithValue("@S2Register", m.S2Register);
                cmd.Parameters.AddWithValue("@TargetPerShift", m.TargetPerShift);
                cmd.Parameters.AddWithValue("@IsActive", m.IsActive);
                cmd.Parameters.AddWithValue("@MachineId", m.MachineId);

                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static int InsertMachine(MachineConfig m)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"INSERT INTO dbo.Machines (MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive, DisplayOrder)
                  OUTPUT INSERTED.MachineId
                  VALUES (@MachineNo, @PartName, @S1Register, @S2Register, @TargetPerShift, @IsActive,
                          (SELECT ISNULL(MAX(DisplayOrder), 0) + 1 FROM dbo.Machines))", con))
            {
                cmd.Parameters.AddWithValue("@MachineNo", m.MachineNo);
                cmd.Parameters.AddWithValue("@PartName", (object)m.PartName ?? "");
                cmd.Parameters.AddWithValue("@S1Register", m.S1Register);
                cmd.Parameters.AddWithValue("@S2Register", m.S2Register);
                cmd.Parameters.AddWithValue("@TargetPerShift", m.TargetPerShift);
                cmd.Parameters.AddWithValue("@IsActive", m.IsActive);

                con.Open();
                return (int)cmd.ExecuteScalar();
            }
        }

        // ---------------- Trend graph data ----------------
        public class LogPoint
        {
            public DateTime LogTime { get; set; }
            public int CountValue { get; set; }
            public string ShiftCode { get; set; } = string.Empty;
        }

        public static List<LogPoint> GetProductionLogPoints(int machineId, DateTime date)
        {
            var list = new List<LogPoint>();

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT LogTime, CountValue, ShiftCode
                  FROM dbo.ProductionLog
                  WHERE MachineId = @MachineId AND LogDate = @LogDate
                  ORDER BY LogTime", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@LogDate", date.Date);

                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new LogPoint
                        {
                            LogTime = r.GetDateTime(0),
                            CountValue = r.GetInt32(1),
                            ShiftCode = r.GetString(2)
                        });
                    }
                }
            }

            return list;
        }

        // ---------------- Diagnostics ----------------
        public static void GetShiftStatusDiagnostics(DateTime date, out int rowCount, out DateTime? lastPolled)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                "SELECT COUNT(*), MAX(LastPolled) FROM dbo.MachineShiftStatus WHERE LogDate = @LogDate", con))
            {
                cmd.Parameters.AddWithValue("@LogDate", date.Date);
                con.Open();

                using (var r = cmd.ExecuteReader())
                {
                    r.Read();
                    rowCount = r.GetInt32(0);
                    lastPolled = r.IsDBNull(1) ? (DateTime?)null : r.GetDateTime(1);
                }
            }
        }

        // ---------------- Freeze a completed shift (C1 fix) ----------------
        /// <summary>
        /// Marks a shift row as frozen and stores the final pre-reset total so that
        /// later polls (which may read a post-reset zero) cannot overwrite it.
        /// Called once at the moment the application detects a shift/day boundary
        /// crossing, BEFORE the new shift's first poll is persisted.
        /// </summary>
        public static void FreezeShiftTotal(int machineId, DateTime logDate, string shiftCode, int finalCount)
        {
            EnsureShiftFinalisationColumns();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.MachineShiftStatus
                  SET CurrentCount = @FinalCount,
                      BaselineCount = @FinalCount,
                      FinalCount = @FinalCount,
                      IsFinal = 1,
                      Status = N'SHIFT ENDED',
                      LastPolled = GETDATE()
                  WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode
                    AND IsFinal = 0", con))
            {
                cmd.Parameters.AddWithValue("@FinalCount", finalCount);
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Returns true if the shift row exists and is durably finalised via IsFinal = 1.
        /// </summary>
        public static bool IsShiftFrozen(int machineId, DateTime logDate, string shiftCode)
        {
            EnsureShiftFinalisationColumns();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT COUNT(*) FROM dbo.MachineShiftStatus
                  WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode
                    AND IsFinal = 1", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                con.Open();
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        /// <summary>
        /// Admin-only manual recovery to unfreeze a shift row that was finalised prematurely.
        /// </summary>
        public static void UnfreezeShiftTotal(int machineId, DateTime logDate, string shiftCode)
        {
            EnsureShiftFinalisationColumns();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.MachineShiftStatus
                  SET IsFinal = 0,
                      FinalCount = NULL,
                      BaselineCount = 0,
                      Status = N'RUNNING',
                      LastPolled = GETDATE()
                  WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode
                    AND IsFinal = 1", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Hourly production snapshots (C2 fix) ----------------
        /// <summary>
        /// Records a machine's cumulative count at the current hour and returns the
        /// production achieved during that hour (delta from the last captured hour
        /// for the SAME shift on the same production date). The baseline query is
        /// now keyed by ShiftCode so that S1 and S2 counters are never mixed.
        /// At the first hour of a new shift the baseline is 0, which is correct
        /// because separate PLC registers reset independently per shift.
        /// </summary>
        public static int CaptureHourlySnapshot(int machineId, DateTime logDate, int hourSlot, string shiftCode, int cumulativeCount)
        {
            int previousCumulative = 0;

            using (var con = GetConnection())
            {
                con.Open();

                // R6 FIX: Select the chronologically preceding production hour in the same
                // shift (S1: 06..17, S2: 18..23 then 00..05), never by CapturedAt write order.
                int currentSlotOrder = hourSlot < 6 ? hourSlot + 24 : hourSlot;
                using (var cmd = new SqlCommand(
                    @"SELECT TOP 1 CumulativeCount FROM dbo.HourlyProduction
                      WHERE MachineId = @MachineId AND LogDate = @LogDate
                        AND ShiftCode = @ShiftCode
                        AND (CASE WHEN HourSlot < 6 THEN HourSlot + 24 ELSE HourSlot END) < @CurrentSlotOrder
                      ORDER BY (CASE WHEN HourSlot < 6 THEN HourSlot + 24 ELSE HourSlot END) DESC", con))
                {
                    cmd.Parameters.AddWithValue("@MachineId", machineId);
                    cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                    cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                    cmd.Parameters.AddWithValue("@CurrentSlotOrder", currentSlotOrder);

                    object result = cmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        previousCumulative = Convert.ToInt32(result);
                }

                int hourlyCount = Math.Max(0, cumulativeCount - previousCumulative);

                using (var cmd = new SqlCommand(
                    @"MERGE dbo.HourlyProduction AS tgt
                      USING (SELECT @MachineId AS MachineId, @LogDate AS LogDate, @HourSlot AS HourSlot) AS src
                      ON tgt.MachineId = src.MachineId AND tgt.LogDate = src.LogDate AND tgt.HourSlot = src.HourSlot
                      WHEN MATCHED THEN
                          UPDATE SET CumulativeCount = @CumulativeCount, HourlyCount = @HourlyCount,
                                     ShiftCode = @ShiftCode, CapturedAt = GETDATE()
                      WHEN NOT MATCHED THEN
                          INSERT (MachineId, LogDate, HourSlot, ShiftCode, CumulativeCount, HourlyCount, CapturedAt)
                          VALUES (@MachineId, @LogDate, @HourSlot, @ShiftCode, @CumulativeCount, @HourlyCount, GETDATE());", con))
                {
                    cmd.Parameters.AddWithValue("@MachineId", machineId);
                    cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                    cmd.Parameters.AddWithValue("@HourSlot", hourSlot);
                    cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                    cmd.Parameters.AddWithValue("@CumulativeCount", cumulativeCount);
                    cmd.Parameters.AddWithValue("@HourlyCount", hourlyCount);

                    cmd.ExecuteNonQuery();
                }

                // R6 FIX: Recalculate chronological HourlyCount across the shift so any
                // out-of-order / historical correction updates affected successor hours too.
                using (var recalcCmd = new SqlCommand(
                    @"WITH Ordered AS (
                          SELECT MachineId, LogDate, HourSlot, CumulativeCount,
                                 LAG(CumulativeCount, 1, 0) OVER (
                                     ORDER BY (CASE WHEN HourSlot < 6 THEN HourSlot + 24 ELSE HourSlot END)
                                 ) AS PrevCum
                          FROM dbo.HourlyProduction
                          WHERE MachineId = @MachineId AND LogDate = @LogDate AND ShiftCode = @ShiftCode
                      )
                      UPDATE tgt
                      SET HourlyCount = CASE WHEN o.CumulativeCount >= o.PrevCum
                                             THEN o.CumulativeCount - o.PrevCum ELSE 0 END
                      FROM dbo.HourlyProduction tgt
                      INNER JOIN Ordered o
                        ON tgt.MachineId = o.MachineId AND tgt.LogDate = o.LogDate AND tgt.HourSlot = o.HourSlot;", con))
                {
                    recalcCmd.Parameters.AddWithValue("@MachineId", machineId);
                    recalcCmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                    recalcCmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                    recalcCmd.ExecuteNonQuery();
                }

                return hourlyCount;
            }
        }

        // ---------------- Hourly production snapshots ----------------
        public static DataTable GetHourlyProductionRaw(DateTime logDate, string shiftCode, int? machineId, string machineNoPrefix = null, string excludeMachineNoPrefix = null)
        {
            string shiftClause = string.IsNullOrEmpty(shiftCode) ? "" : "AND h.ShiftCode = @ShiftCode";
            string machineClause = machineId.HasValue ? "AND h.MachineId = @MachineId" : "";
            string prefixClause = string.IsNullOrEmpty(machineNoPrefix) ? "" : "AND m.MachineNo LIKE @Prefix + '%'";
            string excludeClause = string.IsNullOrEmpty(excludeMachineNoPrefix) ? "" : "AND m.MachineNo NOT LIKE @ExcludePrefix + '%'";

            string sql =
                @"SELECT m.MachineNo, m.PartName, h.ShiftCode, h.HourSlot,
                    h.CumulativeCount, h.HourlyCount, m.TargetPerShift
                  FROM dbo.HourlyProduction h
                  JOIN dbo.Machines m ON m.MachineId = h.MachineId
                  WHERE h.LogDate = @LogDate " + shiftClause + " " + machineClause + " " + prefixClause + " " + excludeClause + @"
                  ORDER BY CASE WHEN h.HourSlot < 6 THEN h.HourSlot + 24 ELSE h.HourSlot END, m.DisplayOrder";

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                if (!string.IsNullOrEmpty(shiftCode))
                    cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);
                if (machineId.HasValue)
                    cmd.Parameters.AddWithValue("@MachineId", machineId.Value);
                if (!string.IsNullOrEmpty(machineNoPrefix))
                    cmd.Parameters.AddWithValue("@Prefix", machineNoPrefix);
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix))
                    cmd.Parameters.AddWithValue("@ExcludePrefix", excludeMachineNoPrefix);

                var dt = new DataTable();
                con.Open();
                using (var da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
                return dt;
            }
        }

        /// <summary>
        /// Sum, across all active machines, of each machine's most recently captured
        /// HourlyProduction.CumulativeCount for the given date/shift (0 if a machine
        /// has no capture yet this shift). Used to compute "this hour's production so
        /// far" live: CurrentShiftActualTotal - this baseline.
        /// </summary>
        public static int GetHourBaselineTotal(DateTime logDate, string shiftCode)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT SUM(ISNULL(sub.LastCum, 0))
                  FROM (
                      SELECT m.MachineId,
                          (SELECT TOP 1 h.CumulativeCount FROM dbo.HourlyProduction h
                           WHERE h.MachineId = m.MachineId AND h.LogDate = @LogDate AND h.ShiftCode = @ShiftCode
                           ORDER BY (CASE WHEN h.HourSlot < 6 THEN h.HourSlot + 24 ELSE h.HourSlot END) DESC) AS LastCum
                      FROM dbo.Machines m WHERE m.IsActive = 1
                  ) sub", con))
            {
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@ShiftCode", shiftCode);

                con.Open();
                object result = cmd.ExecuteScalar();
                return (result == null || result == DBNull.Value) ? 0 : Convert.ToInt32(result);
            }
        }

        // ---------------- Alarms ----------------
        public static void OpenAlarm(int machineId, string alarmText)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"IF NOT EXISTS (SELECT 1 FROM dbo.AlarmLog
                                 WHERE MachineId = @MachineId AND EndTime IS NULL AND AlarmText = @AlarmText)
                  INSERT INTO dbo.AlarmLog (MachineId, AlarmText, StartTime)
                  VALUES (@MachineId, @AlarmText, GETDATE())", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@AlarmText", alarmText);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void LogInstantAlarm(int machineId, string alarmText)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"INSERT INTO dbo.AlarmLog (MachineId, AlarmText, StartTime, EndTime)
                  VALUES (@MachineId, @AlarmText, GETDATE(), GETDATE())", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                cmd.Parameters.AddWithValue("@AlarmText", alarmText);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void CloseOpenAlarm(int machineId)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.AlarmLog
                  SET EndTime = GETDATE()
                  WHERE MachineId = @MachineId AND EndTime IS NULL", con))
            {
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static DataTable GetAlarmHistoryRaw(DateTime from, DateTime to, int? machineId, string statusFilter, string machineNoPrefix = null, string excludeMachineNoPrefix = null)
        {
            string machineClause = machineId.HasValue ? "AND a.MachineId = @MachineId" : "";
            string statusClause = statusFilter == "Open" ? "AND a.EndTime IS NULL"
                                 : statusFilter == "Closed" ? "AND a.EndTime IS NOT NULL"
                                 : "";
            string prefixClause = string.IsNullOrEmpty(machineNoPrefix) ? "" : "AND m.MachineNo LIKE @Prefix + '%'";
            string excludeClause = string.IsNullOrEmpty(excludeMachineNoPrefix) ? "" : "AND m.MachineNo NOT LIKE @ExcludePrefix + '%'";

            string sql =
                @"SELECT a.AlarmId, m.MachineNo, a.AlarmText, a.StartTime, a.EndTime
                  FROM dbo.AlarmLog a
                  JOIN dbo.Machines m ON m.MachineId = a.MachineId
                  WHERE a.StartTime >= @From AND a.StartTime < @ToExclusive
                    AND a.AlarmText NOT LIKE N'Behind Target Pace%' " + machineClause + " " + statusClause + " " + prefixClause + " " + excludeClause + @"
                  ORDER BY a.StartTime DESC";

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@From", from.Date);
                cmd.Parameters.AddWithValue("@ToExclusive", to.Date.AddDays(1));
                if (machineId.HasValue)
                    cmd.Parameters.AddWithValue("@MachineId", machineId.Value);
                if (!string.IsNullOrEmpty(machineNoPrefix))
                    cmd.Parameters.AddWithValue("@Prefix", machineNoPrefix);
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix))
                    cmd.Parameters.AddWithValue("@ExcludePrefix", excludeMachineNoPrefix);

                var dt = new DataTable();
                con.Open();
                using (var da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
                return dt;
            }
        }

        // ---------------- Production history (date range) ----------------
        public static DataTable GetProductionHistoryRaw(DateTime from, DateTime to, int? machineId, string excludeMachineNoPrefix = null)
        {
            string machineFilter = machineId.HasValue ? "AND m.MachineId = @MachineId" : "";
            string excludeClause = string.IsNullOrEmpty(excludeMachineNoPrefix) ? "" : "AND m.MachineNo NOT LIKE @ExcludePrefix + '%'";

            string sql =
                @"SELECT m.MachineId, m.MachineNo, m.PartName, m.TargetPerShift, s.LogDate,
                    MAX(CASE WHEN s.ShiftCode = 'S1' THEN s.CurrentCount END) AS S1Actual,
                    MAX(CASE WHEN s.ShiftCode = 'S1' THEN s.IdleSeconds END) AS S1Idle,
                    MAX(CASE WHEN s.ShiftCode = 'S2' THEN s.CurrentCount END) AS S2Actual,
                    MAX(CASE WHEN s.ShiftCode = 'S2' THEN s.IdleSeconds END) AS S2Idle
                  FROM dbo.Machines m
                  JOIN dbo.MachineShiftStatus s ON s.MachineId = m.MachineId
                  WHERE s.LogDate BETWEEN @From AND @To " + machineFilter + " " + excludeClause + @"
                  GROUP BY m.MachineId, m.MachineNo, m.PartName, m.TargetPerShift, s.LogDate, m.DisplayOrder
                  ORDER BY s.LogDate, m.DisplayOrder";

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@From", from.Date);
                cmd.Parameters.AddWithValue("@To", to.Date);
                if (machineId.HasValue)
                    cmd.Parameters.AddWithValue("@MachineId", machineId.Value);
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix))
                    cmd.Parameters.AddWithValue("@ExcludePrefix", excludeMachineNoPrefix);

                var dt = new DataTable();
                con.Open();
                using (var da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
                return dt;
            }
        }

        // ---------------- Dashboard grid data ----------------
        public static DataTable GetDashboardTable(DateTime today, string machineNoPrefix = null, string excludeMachineNoPrefix = null)
        {
            EnsurePollCheckpointTable();
            var clauses = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(machineNoPrefix)) clauses.Add("m.MachineNo LIKE @Prefix + '%'");
            if (!string.IsNullOrEmpty(excludeMachineNoPrefix)) clauses.Add("m.MachineNo NOT LIKE 'VMC-%' AND m.MachineNo NOT LIKE 'LTM-%'");
            string whereClause = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : "";

            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT
                    m.MachineId, m.MachineNo, m.PartName, m.TargetPerShift, m.IsActive,
                    s1.CurrentCount AS S1Actual, s1.IdleSeconds AS S1IdleSec, s1.Status AS S1Status,
                    s2.CurrentCount AS S2Actual, s2.IdleSeconds AS S2IdleSec, s2.Status AS S2Status,
                    cp.LastSuccessTime AS LastSuccessTime
                  FROM dbo.Machines m
                  LEFT JOIN dbo.MachineShiftStatus s1
                    ON s1.MachineId = m.MachineId AND s1.LogDate = @Today AND s1.ShiftCode = 'S1'
                  LEFT JOIN dbo.MachineShiftStatus s2
                    ON s2.MachineId = m.MachineId AND s2.LogDate = @Today AND s2.ShiftCode = 'S2'
                  LEFT JOIN dbo.MachinePollCheckpoint cp
                    ON cp.MachineId = m.MachineId
                  " + whereClause + @"
                  ORDER BY m.DisplayOrder, m.MachineId", con))
            {
                cmd.Parameters.AddWithValue("@Today", today.Date);
                if (!string.IsNullOrEmpty(machineNoPrefix))
                    cmd.Parameters.AddWithValue("@Prefix", machineNoPrefix);
                if (!string.IsNullOrEmpty(excludeMachineNoPrefix))
                    cmd.Parameters.AddWithValue("@ExcludePrefix", excludeMachineNoPrefix);

                var dt = new DataTable();
                con.Open();
                using (var da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
                return dt;
            }
        }

        // ---------------- App Settings ----------------
        public static Dictionary<string, string> GetAllSettings()
        {
            var dict = new Dictionary<string, string>();

            using (var con = GetConnection())
            using (var cmd = new SqlCommand("SELECT SettingKey, SettingValue FROM dbo.AppSettings", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        dict[r.GetString(0)] = r.GetString(1);
                }
            }

            return dict;
        }

        public static void SaveSetting(string key, string value)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"MERGE dbo.AppSettings AS tgt
                  USING (SELECT @Key AS SettingKey) AS src
                  ON tgt.SettingKey = src.SettingKey
                  WHEN MATCHED THEN UPDATE SET SettingValue = @Value
                  WHEN NOT MATCHED THEN INSERT (SettingKey, SettingValue) VALUES (@Key, @Value);", con))
            {
                cmd.Parameters.AddWithValue("@Key", key);
                cmd.Parameters.AddWithValue("@Value", value);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Machines (full CRUD for Settings screen) ----------------
        public static DataTable GetAllMachinesTable()
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT MachineId, MachineNo, PartName, S1Register, S2Register,
                         TargetPerShift, IsActive, DisplayOrder
                  FROM dbo.Machines
                  ORDER BY DisplayOrder, MachineId", con))
            {
                var dt = new DataTable();
                con.Open();
                using (var da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
                return dt;
            }
        }

        public static void SaveMachineConfig(int machineId, string machineNo,
            string s1Register, string s2Register, int displayOrder)
        {
            using (var con = GetConnection())
            {
                con.Open();

                if (machineId > 0)
                {
                    using (var cmd = new SqlCommand(
                        @"UPDATE dbo.Machines
                          SET MachineNo = @MachineNo,
                              S1Register = @S1Register,
                              S2Register = @S2Register,
                              DisplayOrder = @DisplayOrder
                          WHERE MachineId = @MachineId", con))
                    {
                        cmd.Parameters.AddWithValue("@MachineNo", machineNo);
                        cmd.Parameters.AddWithValue("@S1Register", s1Register);
                        cmd.Parameters.AddWithValue("@S2Register", s2Register);
                        cmd.Parameters.AddWithValue("@DisplayOrder", displayOrder);
                        cmd.Parameters.AddWithValue("@MachineId", machineId);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(
                        @"INSERT INTO dbo.Machines
                            (MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive, DisplayOrder)
                          VALUES
                            (@MachineNo, '', @S1Register, @S2Register, 100, 1, @DisplayOrder)", con))
                    {
                        cmd.Parameters.AddWithValue("@MachineNo", machineNo);
                        cmd.Parameters.AddWithValue("@S1Register", s1Register);
                        cmd.Parameters.AddWithValue("@S2Register", s2Register);
                        cmd.Parameters.AddWithValue("@DisplayOrder", displayOrder);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public static void SaveMachine(int machineId, string machineNo, string partName,
            string s1Register, string s2Register, int targetPerShift, bool isActive, int displayOrder)
        {
            using (var con = GetConnection())
            {
                con.Open();

                if (machineId > 0)
                {
                    using (var cmd = new SqlCommand(
                        @"UPDATE dbo.Machines
                          SET MachineNo = @MachineNo, PartName = @PartName,
                              S1Register = @S1Register, S2Register = @S2Register,
                              TargetPerShift = @TargetPerShift, IsActive = @IsActive,
                              DisplayOrder = @DisplayOrder
                          WHERE MachineId = @MachineId", con))
                    {
                        cmd.Parameters.AddWithValue("@MachineNo", machineNo);
                        cmd.Parameters.AddWithValue("@PartName", (object)partName ?? "");
                        cmd.Parameters.AddWithValue("@S1Register", s1Register);
                        cmd.Parameters.AddWithValue("@S2Register", s2Register);
                        cmd.Parameters.AddWithValue("@TargetPerShift", targetPerShift);
                        cmd.Parameters.AddWithValue("@IsActive", isActive);
                        cmd.Parameters.AddWithValue("@DisplayOrder", displayOrder);
                        cmd.Parameters.AddWithValue("@MachineId", machineId);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(
                        @"INSERT INTO dbo.Machines
                            (MachineNo, PartName, S1Register, S2Register, TargetPerShift, IsActive, DisplayOrder)
                          VALUES
                            (@MachineNo, @PartName, @S1Register, @S2Register, @TargetPerShift, @IsActive, @DisplayOrder)", con))
                    {
                        cmd.Parameters.AddWithValue("@MachineNo", machineNo);
                        cmd.Parameters.AddWithValue("@PartName", (object)partName ?? "");
                        cmd.Parameters.AddWithValue("@S1Register", s1Register);
                        cmd.Parameters.AddWithValue("@S2Register", s2Register);
                        cmd.Parameters.AddWithValue("@TargetPerShift", targetPerShift);
                        cmd.Parameters.AddWithValue("@IsActive", isActive);
                        cmd.Parameters.AddWithValue("@DisplayOrder", displayOrder);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public static void DeleteMachine(int machineId)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand("DELETE FROM dbo.Machines WHERE MachineId = @Id", con))
            {
                cmd.Parameters.AddWithValue("@Id", machineId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Machine Planning & Part Master ----------------
        public static void UpdateMachinePlan(int machineId, string partName, int targetPerShift, bool isActive)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"UPDATE dbo.Machines
                  SET PartName = @PartName,
                      TargetPerShift = @TargetPerShift,
                      IsActive = @IsActive
                  WHERE MachineId = @MachineId", con))
            {
                cmd.Parameters.AddWithValue("@PartName", (object)partName ?? "");
                cmd.Parameters.AddWithValue("@TargetPerShift", Math.Max(0, targetPerShift));
                cmd.Parameters.AddWithValue("@IsActive", isActive);
                cmd.Parameters.AddWithValue("@MachineId", machineId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static void EnsurePartMasterTable()
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"IF OBJECT_ID('dbo.PartMaster', 'U') IS NULL
                  BEGIN
                      CREATE TABLE dbo.PartMaster (
                          PartId INT IDENTITY(1,1) PRIMARY KEY,
                          PartName NVARCHAR(100) NOT NULL UNIQUE,
                          CycleTimeSeconds INT NOT NULL DEFAULT 60,
                          TargetPerShift INT NOT NULL DEFAULT 720
                      );

                      INSERT INTO dbo.PartMaster (PartName, CycleTimeSeconds, TargetPerShift)
                      SELECT DISTINCT
                             LTRIM(RTRIM(PartName)),
                             CASE WHEN MAX(TargetPerShift) > 0
                                  THEN CASE WHEN 43200 / MAX(TargetPerShift) > 0 THEN 43200 / MAX(TargetPerShift) ELSE 1 END
                                  ELSE 60 END,
                             CASE WHEN MAX(TargetPerShift) > 0 THEN MAX(TargetPerShift) ELSE 720 END
                      FROM dbo.Machines
                      WHERE NULLIF(LTRIM(RTRIM(PartName)), '') IS NOT NULL
                      GROUP BY LTRIM(RTRIM(PartName));
                  END", con))
            {
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public static List<PartMasterItem> GetAllParts()
        {
            EnsurePartMasterTable();
            var list = new List<PartMasterItem>();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"SELECT PartId, PartName, CycleTimeSeconds, TargetPerShift
                  FROM dbo.PartMaster
                  ORDER BY PartName", con))
            {
                con.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new PartMasterItem
                        {
                            PartId = r.GetInt32(0),
                            PartName = r.GetString(1),
                            CycleTimeSeconds = r.GetInt32(2),
                            TargetPerShift = r.GetInt32(3)
                        });
                    }
                }
            }
            return list;
        }

        public static void SavePart(int partId, string partName, int cycleTimeSeconds, int targetPerShift)
        {
            EnsurePartMasterTable();
            using (var con = GetConnection())
            {
                con.Open();
                if (partId > 0)
                {
                    using (var cmd = new SqlCommand(
                        @"UPDATE dbo.PartMaster
                          SET PartName = @PartName,
                              CycleTimeSeconds = @CycleTimeSeconds,
                              TargetPerShift = @TargetPerShift
                          WHERE PartId = @PartId", con))
                    {
                        cmd.Parameters.AddWithValue("@PartName", partName.Trim());
                        cmd.Parameters.AddWithValue("@CycleTimeSeconds", Math.Max(1, cycleTimeSeconds));
                        cmd.Parameters.AddWithValue("@TargetPerShift", Math.Max(0, targetPerShift));
                        cmd.Parameters.AddWithValue("@PartId", partId);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(
                        @"MERGE dbo.PartMaster AS tgt
                          USING (SELECT @PartName AS PartName) AS src
                          ON tgt.PartName = src.PartName
                          WHEN MATCHED THEN
                              UPDATE SET CycleTimeSeconds = @CycleTimeSeconds, TargetPerShift = @TargetPerShift
                          WHEN NOT MATCHED THEN
                              INSERT (PartName, CycleTimeSeconds, TargetPerShift)
                              VALUES (@PartName, @CycleTimeSeconds, @TargetPerShift);", con))
                    {
                        cmd.Parameters.AddWithValue("@PartName", partName.Trim());
                        cmd.Parameters.AddWithValue("@CycleTimeSeconds", Math.Max(1, cycleTimeSeconds));
                        cmd.Parameters.AddWithValue("@TargetPerShift", Math.Max(0, targetPerShift));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public static void DeletePart(int partId)
        {
            EnsurePartMasterTable();
            using (var con = GetConnection())
            using (var cmd = new SqlCommand("DELETE FROM dbo.PartMaster WHERE PartId = @Id", con))
            {
                cmd.Parameters.AddWithValue("@Id", partId);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- Auto report tracking ----------------
        public static bool IsReportAlreadyGenerated(DateTime logDate)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.AutoReportLog WHERE LogDate = @LogDate", con))
            {
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                con.Open();
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        public static void MarkReportGenerated(DateTime logDate, string filePath)
        {
            using (var con = GetConnection())
            using (var cmd = new SqlCommand(
                @"MERGE dbo.AutoReportLog AS tgt
                  USING (SELECT @LogDate AS LogDate) AS src
                  ON tgt.LogDate = src.LogDate
                  WHEN MATCHED THEN UPDATE SET GeneratedAt = GETDATE(), FilePath = @FilePath
                  WHEN NOT MATCHED THEN INSERT (LogDate, GeneratedAt, FilePath)
                       VALUES (@LogDate, GETDATE(), @FilePath);", con))
            {
                cmd.Parameters.AddWithValue("@LogDate", logDate.Date);
                cmd.Parameters.AddWithValue("@FilePath", (object)filePath ?? "");
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }
    }
}
