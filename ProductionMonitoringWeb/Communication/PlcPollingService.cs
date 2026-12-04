using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using AnilAndonV2.Data;

namespace AnilAndonV2.Communication
{
    /// <summary>
    /// Polls the PLC on a timer, reads each active machine's shift-count register,
    /// works out Running / Idle / Behind status, and persists it to SQL Server.
    /// The dashboard reads from SQL (DatabaseHelper.GetDashboardTable) - it never
    /// talks to the PLC directly, so grid refresh and PLC polling are decoupled.
    /// </summary>
    public class PlcPollingService : IHostedService, IDisposable
    {
        private IPlcClient plc;
        private readonly string plcIpAddress;
        private readonly int plcPort;
        private readonly int plcTimeoutMs;
        private Thread pollingThread;
        private CancellationTokenSource stopping;
        private readonly ManualResetEventSlim stopSignal = new ManualResetEventSlim(false);
        private int disposed;
        private List<MachineConfig> machines;
        private List<DowntimeInputConfig> downtimeInputs = new List<DowntimeInputConfig>();
        private bool downtimeMonitoringAvailable;

        private int pollIntervalSeconds = 5;
        private int idleThresholdSeconds = 5 * 60;   // 5 minutes, matches "Idle for 5 Min." card
        private double behindTargetRatio = 0.85;     // running < 85% of expected pace => BEHIND

        private static readonly string LogPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plc_poll_log.txt");

        private readonly object statusLock = new object();
        private DateTime? lastSuccessfulReadLocal;
        private string lastReadError = "Waiting for first successful PLC read.";
        private bool pollingStarted;

        // R2/R5 FIX: Per-machine persisted checkpoint state loaded from dbo.MachinePollCheckpoint.
        // Only updated in SQL when a machine's PLC read and DB persistence succeed, so failed reads
        // or service restarts never lose a pending shift/hour boundary transition.
        private Dictionary<int, MachinePollCheckpointRow> machineCheckpoints = new Dictionary<int, MachinePollCheckpointRow>();
        private bool checkpointsLoaded;
        private readonly Dictionary<int, DateTime> lastSuccessByMachine = new Dictionary<int, DateTime>();
        private readonly Dictionary<int, int> resetConfirmByMachine = new Dictionary<int, int>();

        // A successful device read is the authoritative indication that MC Protocol
        // communication is working, rather than merely having an open TCP socket.
        // R7 FIX: IsPlcConnected is true only if all active configured machines have
        // a recent successful read within 25 seconds (a single healthy machine never
        // masks another machine's communication failure).
        public bool IsPlcConnected => GetIsPlcConnected(DateTime.Now);

        internal bool GetIsPlcConnected(DateTime now)
        {
            lock (statusLock)
            {
                if (!lastSuccessfulReadLocal.HasValue ||
                    (now - lastSuccessfulReadLocal.Value).TotalSeconds > 25)
                    return false;

                if (machines == null || machines.Count == 0)
                    return true;

                string shift = ShiftHelper.GetCurrentShiftCode(now);
                int configured = 0;
                foreach (var m in machines)
                {
                    string reg = shift == "S1" ? m.S1Register : m.S2Register;
                    if (string.IsNullOrWhiteSpace(reg)) continue;
                    configured++;
                    if (!lastSuccessByMachine.TryGetValue(m.MachineId, out var t) ||
                        (now - t).TotalSeconds > 25)
                    {
                        return false;
                    }
                }
                return configured > 0;
            }
        }

        public string PlcConnectionSummary
        {
            get
            {
                DateTime now = DateTime.Now;
                lock (statusLock)
                {
                    if (machines == null || machines.Count == 0)
                        return IsPlcConnected ? "PLC CONNECTED" : "PLC DISCONNECTED";

                    string shift = ShiftHelper.GetCurrentShiftCode(now);
                    int configured = 0, healthy = 0;
                    foreach (var m in machines)
                    {
                        string reg = shift == "S1" ? m.S1Register : m.S2Register;
                        if (string.IsNullOrWhiteSpace(reg)) continue;
                        configured++;
                        if (lastSuccessByMachine.TryGetValue(m.MachineId, out var t) &&
                            (now - t).TotalSeconds <= 25)
                        {
                            healthy++;
                        }
                    }
                    if (configured == 0 || healthy == 0) return "PLC DISCONNECTED";
                    if (healthy == configured) return $"PLC CONNECTED ({healthy}/{configured})";
                    return $"PLC PARTIAL ({healthy}/{configured})";
                }
            }
        }

        public DateTime? GetMachineLastSuccess(int machineId)
        {
            lock (statusLock)
                return lastSuccessByMachine.TryGetValue(machineId, out var dt) ? dt : (DateTime?)null;
        }
        public DateTime? LastSuccessfulReadLocal { get { lock (statusLock) return lastSuccessfulReadLocal; } }
        public string LastReadError { get { lock (statusLock) return lastReadError; } }
        public bool PollingStarted { get { lock (statusLock) return pollingStarted; } }
        public string PlcEndpoint => string.IsNullOrWhiteSpace(plcIpAddress) ? "Not configured" : plcIpAddress + ":" + plcPort;
        public event EventHandler PollCompleted;

        public PlcPollingService(IConfiguration configuration)
        {
            plcIpAddress = configuration["PlcCommunication:IpAddress"] ?? string.Empty;
            plcPort = int.TryParse(configuration["PlcCommunication:Port"], out int configuredPort) ? configuredPort : 5007;
            plcTimeoutMs = int.TryParse(configuration["PlcCommunication:TimeoutMs"], out int configuredTimeout) ? configuredTimeout : 2500;
            LoadSettings();
            Log("Hosted polling service created. MC Protocol endpoint=" +
                (string.IsNullOrWhiteSpace(plcIpAddress) ? "<not configured>" : plcIpAddress + ":" + plcPort));
        }

        internal PlcPollingService(IConfiguration configuration, IPlcClient customPlc) : this(configuration)
        {
            plc = customPlc;
        }

        /// <summary>
        /// Re-reads IdleThresholdMinutes / BehindTargetRatioPct / PollIntervalSeconds
        /// from dbo.AppSettings. Call after the Settings screen saves changes.
        /// </summary>
        public void LoadSettings()
        {
            try
            {
                var settings = DatabaseHelper.GetAllSettings();

                if (settings.TryGetValue("IdleThresholdMinutes", out string idleStr) && int.TryParse(idleStr, out int idleMin))
                    idleThresholdSeconds = idleMin * 60;

                if (settings.TryGetValue("BehindTargetRatioPct", out string ratioStr) && double.TryParse(ratioStr, out double ratioPct))
                    behindTargetRatio = ratioPct / 100.0;

                if (settings.TryGetValue("PollIntervalSeconds", out string pollStr) && int.TryParse(pollStr, out int pollSec) && pollSec > 0)
                {
                    pollIntervalSeconds = pollSec;
                }
            }
            catch (Exception ex)
            {
                Log("ERROR loading settings (using defaults): " + ex.Message);
            }
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            RefreshMachineList();
            lock (statusLock) pollingStarted = true;
            stopping = new CancellationTokenSource();
            pollingThread = new Thread(() => PollLoop(stopping.Token))
            {
                IsBackground = true,
                Name = "ProductionMonitoring-PLC-Poller"
            };
            // MC Protocol uses a normal TCP socket; no COM registration or STA thread is required.
            pollingThread.Start();
            Log("Polling started. Machine count=" + (machines?.Count ?? 0));
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            if (Volatile.Read(ref disposed) != 0) return;
            try { stopSignal.Set(); } catch (ObjectDisposedException) { }
            try { stopping?.Cancel(); } catch (ObjectDisposedException) { }
            if (pollingThread != null)
                await Task.Run(() => pollingThread.Join(TimeSpan.FromSeconds(15)), cancellationToken);
            Log("Polling stopped.");
        }

        private void PollLoop(CancellationToken token)
        {
            try
            {
                plc = new PLCconnection(plcIpAddress, plcPort, plcTimeoutMs);
                int cycleCount = 0;
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        if (cycleCount++ >= 60)
                        {
                            cycleCount = 0;
                            RefreshMachineList();
                            LoadSettings();
                        }
                        PollOnce();
                    }
                    catch (Exception ex) { Log("POLL LOOP ERROR: " + ex); }

                    try { stopSignal.Wait(Math.Max(1, pollIntervalSeconds) * 1000, token); }
                    catch (OperationCanceledException) { break; }
                    stopSignal.Reset();
                }
            }
            catch (Exception ex) { Log("FATAL PLC POLLER ERROR: " + ex); }
            finally { plc?.ClosePLC(); lock (statusLock) pollingStarted = false; }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            try { stopSignal.Set(); } catch (ObjectDisposedException) { }
            try { stopping?.Cancel(); } catch (ObjectDisposedException) { }
            try { stopping?.Dispose(); } catch (ObjectDisposedException) { }
            stopping = null;
            try { stopSignal.Dispose(); } catch (ObjectDisposedException) { }
        }

        public void RefreshMachineList()
        {
            try
            {
                machines = DatabaseHelper.GetActiveMachines();
                if (!checkpointsLoaded)
                {
                    try
                    {
                        machineCheckpoints = DatabaseHelper.LoadAllPollCheckpoints();
                        checkpointsLoaded = true;
                        lock (statusLock)
                        {
                            foreach (var kv in machineCheckpoints)
                                lastSuccessByMachine[kv.Key] = kv.Value.LastSuccessTime;
                        }
                    }
                    catch (Exception cpEx)
                    {
                        Log("Could not load persisted poll checkpoints: " + cpEx.Message);
                    }
                }
                try
                {
                    downtimeInputs = DatabaseHelper.GetActiveDowntimeInputs();
                    downtimeMonitoringAvailable = true;
                    Log("Loaded configured downtime inputs=" + downtimeInputs.Count);
                }
                catch (Exception downtimeEx)
                {
                    downtimeInputs = new List<DowntimeInputConfig>();
                    downtimeMonitoringAvailable = false;
                    Log("Downtime SQL upgrade is not available; production counter polling will continue. " + downtimeEx.Message);
                }
            }
            catch (Exception ex)
            {
                machines = new List<MachineConfig>();
                Log("ERROR loading machine list: " + ex);
            }
        }

        public void PollOnce() => PollOnce(DateTime.Now);

        internal void PollOnce(DateTime now)
        {
            if (machines == null)
            {
                Log("PollOnce skipped: machines list is null.");
                return;
            }

            string activeShift = ShiftHelper.GetCurrentShiftCode(now);
            DateTime productionDate = ShiftHelper.GetCurrentProductionDate(now);

            if (plc == null)
            {
                plc = new PLCconnection(plcIpAddress, plcPort, plcTimeoutMs);
            }

            if (!plc.CheckConnection())
            {
                bool ok = plc.Connect();
                Log("PLC was disconnected, reconnect attempt result=" + ok +
                    (ok ? "" : "; error=" + (plc?.LastError ?? "unknown")));
            }

            foreach (var machine in machines)
            {
                try
                {
                    PollMachine(machine, now, activeShift, productionDate);
                }
                catch (Exception ex)
                {
                    Log("ERROR polling " + machine.MachineNo + ": " + ex);
                }
            }

            PollCompleted?.Invoke(this, EventArgs.Empty);
        }

        private void PollMachine(MachineConfig machine, DateTime now, string shiftCode, DateTime productionDate)
        {
            string register = shiftCode == "S1" ? machine.S1Register : machine.S2Register;
            if (string.IsNullOrWhiteSpace(register))
            {
                // Register not configured; skip PLC read to avoid error spam
                return;
            }
            int rawCount;
            bool countReadOk = plc.TryReadDevice(register, out rawCount);
            lock (statusLock)
            {
                if (countReadOk)
                {
                    lastSuccessfulReadLocal = now;
                    lastSuccessByMachine[machine.MachineId] = now;
                    lastReadError = string.Empty;
                }
                else
                {
                    lastReadError = plc?.LastError ?? "PLC device read failed.";
                }
            }

            Log(machine.MachineNo + " [" + shiftCode + "/" + register + "] countReadOk=" + countReadOk +
                (countReadOk ? ", dailyPlcCount=" + rawCount : ", PLC read failed; last daily count preserved; error=" + (plc?.LastError ?? "unknown")) +
                " IsPlcConnected=" + IsPlcConnected);

            // Process every configured downtime M-bit independently of the D-register
            // production counter. A failed read is ignored for this cycle: it must not
            // open or close an event and must never be treated as bit OFF.
            string activeDowntimeReason = null;
            if (downtimeMonitoringAvailable)
            {
                PollMachineDowntimeInputs(machine, now);
                activeDowntimeReason = DatabaseHelper.GetHighestPriorityOpenDowntimeReason(machine.MachineId);
            }

            machineCheckpoints.TryGetValue(machine.MachineId, out var cp);
            bool shiftOrDateChanged = cp != null &&
                (cp.LastShift != shiftCode || cp.LastProductionDate.Date != productionDate.Date);
            bool hourChanged = cp != null && cp.LastHour != now.Hour;
            int prevHour = cp?.LastHour ?? -1;

            // R1/R2 FIX: When a machine crosses a shift/day boundary and we have a valid
            // read, durably freeze its outgoing shift total before touching the new shift.
            if (shiftOrDateChanged && countReadOk && cp != null)
            {
                bool wasCreatedTemp;
                ShiftStatusRow outgoingRow = DatabaseHelper.GetOrCreateShiftStatus(
                    machine.MachineId, cp.LastProductionDate, cp.LastShift, out wasCreatedTemp);

                DatabaseHelper.FreezeShiftTotal(machine.MachineId, cp.LastProductionDate, cp.LastShift, outgoingRow.CurrentCount);
                Log(machine.MachineNo + " C1-FREEZE: Preserved " + cp.LastShift + " " +
                    cp.LastProductionDate.ToString("yyyy-MM-dd") + " total=" + outgoingRow.CurrentCount +
                    " before boundary crossing to " + shiftCode + " " + productionDate.ToString("yyyy-MM-dd"));
            }

            bool wasCreated;
            ShiftStatusRow row = DatabaseHelper.GetOrCreateShiftStatus(machine.MachineId, productionDate, shiftCode, out wasCreated);

            // R8 FIX: Close any open AlarmLog from a previous shift when a new shift row is
            // created or a shift boundary is crossed.
            if (wasCreated || shiftOrDateChanged)
            {
                DatabaseHelper.CloseOpenAlarm(machine.MachineId);
            }

            // R7 FIX: If the PLC counter read failed, do NOT refresh LastPolled, do NOT
            // compute synthetic IDLE/RUNNING status, and do NOT insert a ProductionLog row.
            // Only persist initial 0 if a brand-new shift row was just created.
            if (!countReadOk)
            {
                if (wasCreated)
                {
                    row.BaselineCount = 0;
                    row.CurrentCount = 0;
                    row.LastChangeTime = now;
                    row.IdleSeconds = 0;
                    row.Status = machine.IsActive ? "COMM LOST" : "NO PLAN";
                    DatabaseHelper.SaveShiftStatus(row);
                }
                return;
            }

            // R1/R3 FIX: Durable finalisation + safe reset modeling.
            // Capture preUpdateCount BEFORE any mutation (R4 FIX).
            int preUpdateCount = row.CurrentCount;
            bool isFrozen = DatabaseHelper.IsShiftFrozen(machine.MachineId, productionDate, shiftCode);

            // R3 FIX: Only freeze on reset when ALL four hold:
            //  (a) outgoing shift is S2 (never freeze a newly started S1 at 06:00-06:05),
            //  (b) inside the 05:55-06:05 daily reset window,
            //  (c) rawCount is 0 or dropped sharply (< 25% of saved total),
            //  (d) confirmed on 2 consecutive polls (guards against single bad read).
            // Mid-shift rollbacks NEVER freeze the shift; they log an alarm and accept the new count.
            bool inDailyResetWindow = shiftCode == "S2" &&
                ((now.Hour == 5 && now.Minute >= 55) || (now.Hour == 6 && now.Minute <= 5));
            if (!isFrozen && inDailyResetWindow && !wasCreated && row.CurrentCount > 0 &&
                (rawCount == 0 || rawCount < row.CurrentCount * 0.25))
            {
                resetConfirmByMachine.TryGetValue(machine.MachineId, out int confirms);
                confirms++;
                resetConfirmByMachine[machine.MachineId] = confirms;

                if (confirms >= 2)
                {
                    Log(machine.MachineNo + " R3-RESET-PROTECT: Confirmed daily reset (raw=" + rawCount +
                        ", saved=" + row.CurrentCount + ", confirms=" + confirms + "). Finalising shift=" +
                        shiftCode + " date=" + productionDate.ToString("yyyy-MM-dd"));

                    DatabaseHelper.FreezeShiftTotal(machine.MachineId, productionDate, shiftCode, row.CurrentCount);
                    row.BaselineCount = row.CurrentCount;
                    row.Status = "SHIFT ENDED";
                    isFrozen = true;
                }
                else
                {
                    Log(machine.MachineNo + " R3-RESET-PENDING: Possible daily reset (raw=" + rawCount +
                        ", saved=" + row.CurrentCount + "). Waiting for confirmation poll.");
                    // Do not overwrite saved count while waiting for confirmation; still refresh LastSuccessTime.
                    var pendingCp = cp ?? new MachinePollCheckpointRow
                    {
                        MachineId = machine.MachineId,
                        LastShift = shiftCode,
                        LastProductionDate = productionDate.Date,
                        LastHour = now.Hour,
                        LastGoodCount = row.CurrentCount
                    };
                    pendingCp.LastSuccessTime = now;
                    DatabaseHelper.UpsertPollCheckpoint(pendingCp);
                    machineCheckpoints[machine.MachineId] = pendingCp;
                    return;
                }
            }
            else
            {
                resetConfirmByMachine[machine.MachineId] = 0;
            }

            if (isFrozen)
            {
                // R7 FIX: Even when the shift row is durably finalised, keep LastSuccessTime
                // fresh in dbo.MachinePollCheckpoint on a healthy PLC read so the dashboard
                // does not falsely show COMM LOST.
                var frozenCp = cp ?? new MachinePollCheckpointRow
                {
                    MachineId = machine.MachineId,
                    LastShift = shiftCode,
                    LastProductionDate = productionDate.Date,
                    LastHour = now.Hour,
                    LastGoodCount = row.CurrentCount
                };
                frozenCp.LastSuccessTime = now;
                DatabaseHelper.UpsertPollCheckpoint(frozenCp);
                machineCheckpoints[machine.MachineId] = frozenCp;
                return;
            }

            string previousStatus = row.Status;
            string previousCategory = GetStatusCategory(previousStatus);

            row.BaselineCount = 0; // retained only for compatibility with the existing SQL schema
            row.CurrentCount = Math.Max(0, rawCount);

            if (row.CurrentCount != preUpdateCount)
            {
                if (row.CurrentCount < preUpdateCount)
                {
                    Log(machine.MachineNo + " MID-SHIFT COUNTER ROLLBACK: previous=" +
                        preUpdateCount + ", current=" + row.CurrentCount + ". Raw count accepted; logging instantaneous alarm.");
                    DatabaseHelper.LogInstantAlarm(machine.MachineId,
                        $"Counter Rollback Detected (was {preUpdateCount}, now {row.CurrentCount})");
                }
                else
                {
                    Log(machine.MachineNo + " DAILY COUNT UPDATE: raw=" + rawCount +
                        ", oldApp=" + preUpdateCount + ", newApp=" + row.CurrentCount);
                }

                row.LastChangeTime = now;
            }
            else if (string.IsNullOrWhiteSpace(activeDowntimeReason) &&
                     (now - row.LastChangeTime).TotalSeconds >= idleThresholdSeconds)
            {
                row.IdleSeconds += pollIntervalSeconds;
            }

            if (previousCategory == "DOWNTIME" && string.IsNullOrWhiteSpace(activeDowntimeReason))
            {
                row.LastChangeTime = now;
            }

            row.Status = ComputeStatus(machine, row, now, shiftCode, activeDowntimeReason);
            string newCategory = GetStatusCategory(row.Status);

            bool downtimeReasonChanged = previousCategory == "DOWNTIME" && newCategory == "DOWNTIME" &&
                !string.Equals(previousStatus, row.Status, StringComparison.OrdinalIgnoreCase);
            if (previousCategory != newCategory || downtimeReasonChanged)
            {
                // Only real alarm states are closed here. BEHIND is a dashboard-only
                // performance indicator and must never create an AlarmLog record.
                if (previousCategory == "IDLE" || previousCategory == "DOWNTIME")
                {
                    DatabaseHelper.CloseOpenAlarm(machine.MachineId);
                    Log(machine.MachineNo + " ALARM CLEARED (was " + previousCategory + ", now " + newCategory + ")");
                }
                else if (previousCategory == "BEHIND")
                {
                    // Close any legacy BEHIND alarm left open by an earlier build.
                    // Alarm History also filters these legacy records from display.
                    DatabaseHelper.CloseOpenBehindAlarm(machine.MachineId);
                    Log(machine.MachineNo + " LEGACY BEHIND ALARM CLOSED (now " + newCategory + ")");
                }

                // IDLE and PLC downtime are alarm-history events.
                // BEHIND is intentionally excluded.
                if (newCategory == "IDLE")
                {
                    string alarmText = "Machine Idle (no count change for " +
                        (idleThresholdSeconds / 60) + "+ min)";
                    DatabaseHelper.OpenAlarm(machine.MachineId, alarmText);
                    Log(machine.MachineNo + " ALARM RAISED: " + alarmText);
                }
                else if (newCategory == "DOWNTIME")
                {
                    string alarmText = "Machine Downtime: " + row.Status;
                    DatabaseHelper.OpenAlarm(machine.MachineId, alarmText);
                    Log(machine.MachineNo + " ALARM RAISED: " + alarmText);
                }
            }

            bool hadToSelfHeal = DatabaseHelper.SaveShiftStatus(row);
            if (hadToSelfHeal)
                Log(machine.MachineNo + " WARNING: SaveShiftStatus self-healed a missing row.");

            DatabaseHelper.InsertProductionLog(machine.MachineId, productionDate, shiftCode, row.CurrentCount, row.Status);

            // ===================================================================
            // R4/R5/R6 FIX: Capture / update hourly snapshot in dbo.HourlyProduction
            // Finalize the PREVIOUS hour using preUpdateCount (same shift) or the
            // outgoing shift's saved count (shift boundary). Advance per-machine
            // checkpoint ONLY after successful writes.
            // ===================================================================
            try
            {
                if (hourChanged && prevHour != -1)
                {
                    string prevShift = (prevHour >= 6 && prevHour < 18) ? "S1" : "S2";
                    DateTime prevDate = (prevHour < 6 && now.Hour >= 6) ? productionDate.AddDays(-1) : productionDate;

                    int prevHourCount;
                    if (prevShift != shiftCode)
                    {
                        bool tempCreated;
                        ShiftStatusRow prevShiftRow = DatabaseHelper.GetOrCreateShiftStatus(
                            machine.MachineId, prevDate, prevShift, out tempCreated);
                        prevHourCount = prevShiftRow.CurrentCount;
                    }
                    else
                    {
                        // R4 FIX: Use immutable preUpdateCount (before this poll's rawCount)
                        prevHourCount = preUpdateCount;
                    }

                    DatabaseHelper.CaptureHourlySnapshot(machine.MachineId, prevDate, prevHour, prevShift, prevHourCount);
                }

                DatabaseHelper.CaptureHourlySnapshot(machine.MachineId, productionDate, now.Hour, shiftCode, row.CurrentCount);

                var newCp = new MachinePollCheckpointRow
                {
                    MachineId = machine.MachineId,
                    LastShift = shiftCode,
                    LastProductionDate = productionDate.Date,
                    LastHour = now.Hour,
                    LastGoodCount = row.CurrentCount,
                    LastSuccessTime = now
                };
                DatabaseHelper.UpsertPollCheckpoint(newCp);
                machineCheckpoints[machine.MachineId] = newCp;
            }
            catch (Exception snapEx)
            {
                Log(machine.MachineNo + " HOURLY SNAPSHOT ERROR: " + snapEx.Message);
            }
        }

        private void PollMachineDowntimeInputs(MachineConfig machine, DateTime now)
        {
            var machineInputs = downtimeInputs.FindAll(x => x.MachineId == machine.MachineId);
            if (machineInputs.Count == 0) return;

            // Re-read open events from SQL every cycle so an event remains recoverable
            // after an application restart.
            var openInputIds = DatabaseHelper.GetOpenDowntimeInputIds(machine.MachineId);
            foreach (var input in machineInputs)
            {
                int bitValue;
                if (!plc.TryReadDevice(input.PlcAddress, out bitValue))
                {
                    Log(machine.MachineNo + " DOWNTIME INPUT READ FAILED: " + input.PlcAddress +
                        " (" + input.DowntimeReason + "); existing event state preserved; error=" +
                        (plc?.LastError ?? "unknown"));
                    continue;
                }

                bool isOn = bitValue != 0;
                bool isOpen = openInputIds.Contains(input.DowntimeInputId);
                if (isOn && !isOpen)
                {
                    DatabaseHelper.OpenDowntimeEvent(input, now);
                    openInputIds.Add(input.DowntimeInputId);
                    Log(machine.MachineNo + " DOWNTIME START: " + input.DowntimeReason +
                        " [" + input.PlcAddress + "] at " + now.ToString("yyyy-MM-dd HH:mm:ss"));
                }
                else if (!isOn && isOpen)
                {
                    DatabaseHelper.CloseDowntimeEvent(input.DowntimeInputId, now);
                    openInputIds.Remove(input.DowntimeInputId);
                    Log(machine.MachineNo + " DOWNTIME END: " + input.DowntimeReason +
                        " [" + input.PlcAddress + "] at " + now.ToString("yyyy-MM-dd HH:mm:ss"));
                }
            }
        }

        private static string GetStatusCategory(string status)
        {
            if (string.IsNullOrEmpty(status)) return "RUNNING";
            if (status.StartsWith("IDLE")) return "IDLE";
            if (status.StartsWith("BEHIND")) return "BEHIND";
            if (status.StartsWith("NO PLAN")) return "NO PLAN";
            if (ShiftHelper.IsDowntimeReason(status)) return "DOWNTIME";
            return "RUNNING";
        }

        private static bool IsDowntimeReason(string status) => ShiftHelper.IsDowntimeReason(status);

        private static readonly object logLock = new object();
        private const long MaxLogFileSizeBytes = 10 * 1024 * 1024; // 10 MB limit before rotation

        private static void Log(string message)
        {
            try
            {
                lock (logLock)
                {
                    if (File.Exists(LogPath))
                    {
                        var info = new FileInfo(LogPath);
                        if (info.Length > MaxLogFileSizeBytes)
                        {
                            string oldLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plc_poll_log_old.txt");
                            if (File.Exists(oldLogPath))
                            {
                                File.Delete(oldLogPath);
                            }
                            File.Move(LogPath, oldLogPath);
                        }
                    }

                    File.AppendAllText(LogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
            }
            catch
            {
                // Never let logging failures crash the poll loop.
            }
        }

        /// <summary>
        /// Determines a machine's status in this priority order:
        ///   1. NO PLAN  - machine is inactive.
        ///   2. DOWNTIME - a configured PLC M-bit has an open downtime event; the
        ///                active reason with the lowest Priority value is displayed.
        ///   3. IDLE     - production count has not increased for the configured period.
        ///   4. BEHIND   - production is below the configured percentage of expected pace.
        ///   5. RUNNING  - none of the above conditions applies.
        /// IDLE and PLC downtime create AlarmLog events. BEHIND is dashboard-only
        /// and never creates an AlarmLog event.
        /// </summary>
        private string ComputeStatus(MachineConfig machine, ShiftStatusRow row, DateTime now, string shiftCode, string activeDowntimeReason)
        {
            if (!machine.IsActive)
                return "NO PLAN";

            // PLC downtime is an explicit machine condition and takes priority over
            // time-derived IDLE / BEHIND states. The reason text is shown directly.
            if (!string.IsNullOrWhiteSpace(activeDowntimeReason))
                return activeDowntimeReason;

            double secondsSinceChange = (now - row.LastChangeTime).TotalSeconds;
            if (secondsSinceChange >= idleThresholdSeconds)
            {
                TimeSpan idleFor = now - row.LastChangeTime;
                return "IDLE " + idleFor.ToString(@"hh\:mm\:ss");
            }

            DateTime shiftStart = ShiftHelper.GetShiftStart(now, shiftCode);
            double elapsedMinutes = Math.Max(0, (now - shiftStart).TotalMinutes);
            double expectedByNow = machine.TargetPerShift * (elapsedMinutes / ShiftHelper.ShiftDurationMinutes());

            if (expectedByNow > 0 && row.CurrentCount < expectedByNow * behindTargetRatio)
                return "BEHIND";

            return "RUNNING";
        }
    }
}
