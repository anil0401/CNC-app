# Production Monitoring System - Blazor Server

This is the Blazor Server target for the Windows Forms `Production_Monitoring_System_v35`
application. The v35 Windows Forms source archive is the behavioral reference for
production calculations, shift handling, PLC polling, downtime event processing,
dashboards, and reporting.

## Migrated functionality

- Main, VMC, and LTM production dashboards.
- Daily, hourly, production-history, trend, and alarm-history reports.
- CSV and Excel exports.
- SQL Server persistence through `AndonDB`.
- Direct Mitsubishi FX5U MC Protocol 3E binary communication over Ethernet/TCP;
  MX Component and ActUtlType COM are not used.
- Hosted PLC polling service on a dedicated background thread, independent of browser
  sessions.
- Configured D-register production count reads and per-machine downtime M-bit reads.
- 5-second default polling, daily PLC counter read (PLC reset at 06:00; no baseline subtraction), 5-minute IDLE
  detection, and 85% BEHIND pace threshold (values remain configurable in AppSettings).
- Five PLC downtime reasons: Breakdown, Quality Issue, Material Shortage, Setup,
  and Operator Unavailable.
- Multiple simultaneous downtime inputs; lowest configured priority is displayed
  as the machine status.
- PLC read failures do not become zero counts or OFF signals.
- IDLE and PLC downtime are Alarm History events. BEHIND is dashboard-only and
  must not be inserted into AlarmLog or displayed in Alarm History. RUNNING and
  NO PLAN are not Alarm History events.

## SQL migration

For an existing `AndonDB`:

1. Back up the database.
2. Run `Database/Upgrade_DowntimeMonitoring_v35.sql`.
3. Review `Database/Downtime_Input_Configuration_Guide.sql`.
4. Review the mapping mismatch documented in `Database/Migration_Notes_v35.md`
   before running `Database/Configure_Downtime_MBits_v35.sql`.

The M-bit mapping script contains 195 M100-M294 entries, but the first ten machine
names in that script differ from the first ten machine names seeded by the shipped
`AndonDB_Schema.sql`. Do not run the mapping script until the live machine master
and mapping have been reconciled. The application does not guess or rewrite those
machine names.

## PLC / IIS prerequisites

- The IIS application-pool identity needs permission to access SQL Server and the PLC network.
- Enable only one IIS worker process for this app pool; each process would start
  its own PLC poller. No x86 app-pool setting or COM registration is required.
- `PlcPolling:Enabled` in `appsettings.json` controls the hosted poller.
- The poller writes `plc_poll_log.txt` in the application base directory when
  filesystem permissions permit it.

## Run and verify

1. Restore packages with `dotnet restore`.
2. Build with `dotnet build`.
3. Confirm the `AndonDB` connection string in `appsettings.json` or the
   `ConnectionStrings__AndonDB` environment variable.
4. Apply the SQL migration scripts in the order above.
5. Enable MC Protocol 3E binary TCP on the FX5U Ethernet port and confirm the configured IP/port are reachable from the web server.
6. Confirm PLC communication, live count updates, downtime ON/OFF transitions,
   alarm history, and dashboard refresh using a controlled test before production.

A .NET build, SQL execution, IIS deployment, and physical
PLC test have not been performed in this environment. Production deployment must
wait until those Windows-side validations pass.


## FX5U direct Ethernet communication

The web app now uses Mitsubishi MC Protocol 3E binary over TCP. Configure the
following values in `appsettings.json` under `PlcCommunication`:

- `Enabled`: true to allow PLC polling.
- `IpAddress`: the FX5U Ethernet IP address (required; left blank in this package).
- `Port`: TCP port configured for MC Protocol on the FX5U (default value in this
  package is 5007; confirm it against the PLC Ethernet parameters).
- `TimeoutMs`: socket connect/read/write timeout.

The existing `Machines.S1Register`, `Machines.S2Register`, and
`MachineDowntimeInput.PlcAddress` values remain the register map. The client
supports D word devices and M/X/Y bit devices. The PLC Ethernet parameters must
have MC Protocol 3E binary TCP enabled. No MX Component installation, COM
registration, or x86 application-pool setting is required.

The polling service starts only when `PlcPolling:Enabled`, `PlcCommunication:Enabled`,
and a non-empty `PlcCommunication:IpAddress` are all set. When the IP is blank,
the web application still starts and dashboards continue to read SQL data, but
PLC polling is not started.


## Home dashboard PLC communication indicator

The Home dashboard displays PLC CONNECTED / PLC DISCONNECTED beside the dashboard title. It refreshes with the dashboard's existing 3-second refresh cycle and shows the configured PLC endpoint and last successful device-read time. CONNECTED means at least one MC Protocol device read succeeded within the last 20 seconds; a TCP socket alone is not treated as proof of PLC data communication.


## Daily PLC counter rule

The production day runs from 06:00 to 05:59 the following day. The Mitsubishi PLC register is treated as the daily production count and read directly; the application does not initialize or subtract a shift/application baseline. The existing BaselineCount SQL column is retained for schema compatibility and written as 0. Hourly production remains calculated from successive snapshots within the same production date. Because the PLC counter is a single daily total spanning both shifts, the raw register value is not itself an S2-only shift quantity.
