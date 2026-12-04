# Windows Forms v35 → Blazor Server migration notes

This web project is the target application. The Windows Forms v35 archive remains the
behavioral reference for PLC polling, shift/count calculations, downtime events,
status priority, and report behavior.

## Included in this migration update

- Windows Forms `PlcPollingService` logic moved to a hosted server-side service.
- Polling runs on a dedicated background thread using direct Mitsubishi FX5U MC Protocol 3E binary over TCP.
- `PLCconnection` uses a native .NET TCP socket; MX Component, ActUtlType COM,
  COM registration, and x86 are not required.
- Existing 5-second default polling, daily PLC counter value, counter-reset handling, 5-minute
  IDLE detection, 85% BEHIND threshold, and downtime reason priority are retained.
- All configured downtime M bits are polled independently. ON opens an event; OFF
  closes it. Failed reads are ignored and never treated as OFF.
- Multiple downtime inputs can be open at the same time. The lowest configured
  Priority is displayed as the machine status.
- IDLE and PLC downtime create AlarmLog events. BEHIND is dashboard-only.
- Alarm History excludes legacy `Behind Target Pace` records.
- Main, VMC and LTM dashboard status categorization now recognizes PLC downtime.
- VMC/LTM downtime charts use actual IDLE and PLC downtime durations, not BEHIND time.
- The v35 SQL upgrade, mapping script, and configuration guide are included.

## SQL migration order

1. Back up `AndonDB`.
2. Run `Database/Upgrade_DowntimeMonitoring_v35.sql` against `AndonDB`.
3. Review `Database/Downtime_Input_Configuration_Guide.sql`.
4. **Do not run `Database/Configure_Downtime_MBits_v35.sql` until its machine names
   have been checked against the live `dbo.Machines` table.**

### Important mapping mismatch found during audit

The shipped base schema `Database/AndonDB_Schema.sql` seeds the first ten machines as
`RJWL-*`, while the v35 M-bit mapping script expects names such as
`Doosan(19-21)`, `RIFA(64-65)`, and `HYUNDAI(134-135)`. The remaining 29 names align
with the seeded M-01 through LTM-243 entries. The mapping script has 195 rows
(M100-M294), but its first ten machine names will fail validation against a fresh
database created from the shipped base schema. No machine names or M-bit assignments
have been guessed or silently changed. Confirm the live machine master and mapping
before running that script.

## Windows / IIS prerequisites

- Configure the FX5U Ethernet parameters for MC Protocol 3E binary TCP and set the
  PLC IP/port under `PlcCommunication` in `appsettings.json`.
- The IIS application-pool identity must have permission to reach the configured
  PLC IP/TCP port and connect to SQL Server. No MX Component station is used.
- Keep the application pool to one worker process while this in-process poller is used;
  multiple worker processes would start duplicate pollers.
- `PlcPolling:Enabled` and `PlcCommunication:Enabled` must both be true, and
  `PlcCommunication:IpAddress` must be configured, for PLC polling to start.
- The application writes `plc_poll_log.txt` under the application base directory when
  filesystem permissions allow it.

## Validation status

The code and project files were updated in this environment, but a .NET build, SQL
migration execution, IIS deployment, and physical PLC test
could not be run here. Validate on the Windows server with the required .NET 8 runtime,
SQL Server access, FX5U Ethernet settings, and a controlled PLC test before
production use.


## PLC communication update

- Replaced MX Component `ActUtlType` with direct MC Protocol 3E binary TCP.
- Supported devices: D word registers and M/X/Y bit devices.
- Existing SQL register maps and downtime input addresses are unchanged.
- Removed the Interop assembly reference and x86 platform target.
- Set `PlcCommunication:IpAddress` to the actual FX5U IP and verify the configured
  TCP port (default package value: 5007) in GX Works3 / PLC Ethernet parameters.
- The PLC poller is not registered until PLC communication is enabled and an IP
  address is supplied.


## FX5U direct MC Protocol update

The MX Component COM wrapper has been replaced by a direct .NET TCP client using
MC Protocol 3E binary. D word devices and M/X/Y bit devices are supported.
Existing D-register and M-bit addresses remain stored in SQL and have not been
rewritten. Configure `PlcCommunication:IpAddress` and the exact TCP port opened
for MC Protocol in GX Works3. The package uses 5007 as a configurable default,
not as a claim about the user's PLC configuration.


## Daily PLC counter rule

The production day runs from 06:00 to 05:59 the following day. The Mitsubishi PLC register is treated as the daily production count and read directly; the application does not initialize or subtract a shift/application baseline. The existing BaselineCount SQL column is retained for schema compatibility and written as 0. Hourly production remains calculated from successive snapshots within the same production date. Because the PLC counter is a single daily total spanning both shifts, the raw register value is not itself an S2-only shift quantity.
