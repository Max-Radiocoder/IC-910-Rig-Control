IC-910 Rig Control v1.13 PHILIPPINES
========================

RELEASE SUMMARY
---------------
The Philippine edition is based on v1.13 US, with a different
repeater recommendation policy. Auto (PARA) checks a dated
Philippine Amateur Radio Association directory snapshot rather
than applying US frequency ranges. No live repeater availability
verification is claimed. The Windows installer has its own PH
install folder, shortcut, and uninstall identity and allows
Just me or All users. No PTT or satellite operation is implemented.

AUTO REFRESH
------------
Auto Refresh now defaults to 0.5 seconds (500 ms). Select 0.5, 1
or 3 seconds beside the checkbox. The actual interval depends on
serial speed and radio response times. Only one transaction runs
at a time. All manual controls await any pending poll. Drop-down
and staged frequency edits are not changed by background reads.

Direct CI-V polling sends only these read requests:
  03       current RF frequency
  15 02    active receive S-meter level
  1C 00    RX/TX status, if supported (read query only)
No background band selection, retuning, tone, power, duplex or
PTT write is performed. One missed frequency response is retried;
two misses stop Auto Refresh without unsafe repeat writes. Use
Read both while receiving to recover, or Disconnect.
Read both must be used after a physical M/S band exchange because
a frequency read alone cannot detect a changed MAIN/SUB assignment.
The last verified RF assignment is used to update one display only.

SIGNAL METER
------------
Previously the S-meter updated only on explicit radio reads.
Now it is sampled approximately once per second during Auto
Refresh, or at the selected slower refresh interval. The displayed
raw 0-255 level is relative, not a calibrated S-unit or dBm value.
Two stacked rows show MAIN access and SUB access. One receiver
can be sampled at a time via the documented CI-V S-meter query.
Click Monitor MAIN or Monitor SUB (equivalent to selecting the
target and clicking Select band). These are explicit access
operations, not MAIN/SUB RF swaps. The other row prompts you to
select it to sample. The operator verified each access works.
The app never alternates MAIN/SUB in the background, because
previous automatic band selection caused instability. Unsupported or
malformed meter responses are shown as unavailable. The app backs
off 5-10 seconds before retrying the optional read; the frequency
poll continues. If the actual S-meter shows a strong signal but
the app stays at zero or unavailable, copy the Activity log.

MAIN TX DISPLAY
---------------
A later IC-910H instruction manual lists a read of transceiver
condition, CI-V 1C 00. Earlier radios may reject this query.
The app NEVER sends a 1C status data byte or a PTT write; it only
reads status. No actual TX capability is assumed until a valid
response is received. A rejected query is not sent again during
that connection; a timeout is backed off. 

During reported TX, the app now continues read-only CI-V 03
frequency queries, without changing radio access. If the response
is a changed frequency on the verified MAIN RF band, the display
shows the actual reported frequency in red, marked TX frequency
read. It is not a calibrated RF measurement. If a response is
missing, from SUB, or still reports the receive frequency, the
last applied/read MAIN duplex setting can provide the calculated
TX frequency; this is explicitly labelled TX calculated. Without
either source the app holds RX rather than guessing. The separate
RX and SUB frequencies and repeater preview are preserved
internally. RX colour and value return upon release. A rejected
or missing frequency reply during TX backs off briefly without
stopping Auto Refresh. The S-meter is paused during reported TX.
If a recently confirmed RX sample changes the MAIN frequency,
a second status query checks for PTT beginning mid-poll.

If TX status is unavailable and a frequency query matches the
known duplex TX frequency, the large MAIN display shows the
sampled offset and explicitly labels it possible TX (unconfirmed).
A matching frequency alone does not establish PTT state. If the
older firmware reports only RX or only SUB while keyed, the
display cannot reliably follow PTT via CI-V alone. The separate
TX preview still shows the planned frequency. Never change radio
settings while transmitting. Known/possible TX samples block
manual writes until receive readback or receive-only recovery.
Turn Auto Refresh on to use the display; turning it off holds
the last RX snapshot. Use only a suitable dummy load and low
power for initial brief TX-display testing.

REPEATER / DUPLEX
-----------------
MAIN is the normal-mode transmit band, independent of the app's
frequency tuning target. To operate a repeater on the other RF
band, exchange MAIN/SUB, then verify receive frequency and FM.
The repeater panel always applies to MAIN. Auto (PARA) uses an
exact output-frequency match against 26 unambiguous, standard
shift reference pairs in the PARA Philippine repeaters directory,
snapshot 2026-12-23 (source links below). It is not an official
nationwide offset-range rule and does not identify a particular
repeater, current operating status, access permission or PL tone.
Confirm the actual local pair and tone before applying. Examples
of directory suggestions:
  144.740 MHz -0.600 MHz     434.400 MHz +5.000 MHz
  144.340 MHz +0.600 MHz     439.000 MHz -5.000 MHz
Missing, conflicting, blank, nonstandard and expressly digital-only
entries are excluded from Auto (including 145.150 MHz, 145.900 MHz,
144.860 MHz, 144.120 MHz and 434.650 MHz). No match: select the
known local standard shift manually, or explicitly select Simplex;
Auto sends no duplex writes and does not assume simplex.
Unusual shifts beyond 0.600/5.000 MHz require front-panel setup.
The app checks Philippine 2 m / 70 cm frequency centers (inside
144-146 and 430-440 MHz) for duplex writes. This does not determine
legal authority, permitted emissions, occupied bandwidth, equipment
restrictions or local coordination. Receive tuning and readback
are unchanged. Confirm the actual radio and authorization limits.
Simplex, DUP- and DUP+ override Auto. Auto only recommends;
Apply duplex explicitly sets the radio. No new offset support
for 23 cm. Read duplex verifies stored magnitude and direction
if supported; direction ACK is not independently verified.
If a fresh valid dual-band snapshot differs from the preview,
review it and click Apply duplex again. No stale request is sent.
An uncertain write stops control until Read both.

TX POWER
--------
Set MAIN RF power with the 0-100% slider, then Apply power.
Read power queries the setting. 0% is minimum control level,
not zero transmitted watts. 100% is maximum control level.
The control range depends on the regional model. Actual watts
are not measured or assumed to vary linearly. With supported
readback the app checks the raw setting. Acknowledgment without
readback is marked ACK only. Neither the power control nor
repeater controls key the radio. Change settings in receive only.

OTHER CONTROLS
--------------
Independent MAIN/SUB frequency and A/B selection, mode controls,
frequency presets, swap MAIN/SUB, PL tone/CTCSS, and Probe bands
are retained. Presets fill the frequency field; Set frequency
applies it. Select band changes the accessed band and obtains a
verified two-band snapshot. Read both restores original access.
Probe bands obtains a diagnostic snapshot and restores the chosen
target. Read PL reports stored tone settings, when supported.
Apply PL verifies the reported flags and tone. Optional 23 cm
operation requires the UX-910. Use normal VFO mode.

TEST ON YOUR RADIO
------------------
1. Close v1.12. Install or run this version. Direct CI-V with
   COM3 / 9600 / CI-V 60h if connection settings are unchanged.
2. Enable Auto Refresh; choose 0.5 s. Tune the radio dial on
   both RF bands and verify that only the matching slot changes.
3. Receive a strong signal on the accessed band and compare the
   actual S-meter with the app raw level. Click Monitor MAIN, then Monitor SUB while receiving the same signal, and note both raw levels. Then tune a quiet
   frequency. If the meter stays zero/unavailable, share the log.
4. Set MAIN to FM at a locally appropriate, supported repeater
   receive frequency, using a confirmed local pair; the directory preview is only a suggestion
   if authorized. Click Apply duplex in receive. Confirm the
   stored shift, the direction, and DUP indication on the radio.
   If the radio does not shift with the app disconnected, stop
   and check its settings before connecting for the next TX test.
5. With a suitable dummy load, low power and Auto Refresh ON,
   briefly key the mic. Observe whether MAIN shows TX frequency read, TX calculated,
   possible TX offset, or the RX frequency. Release the mic before
   any further app commands. Confirm return to RX.
6. If the new features malfunction, open Activity log, copy the
   recent entries (especially 03, 15 02 and 1C 00 replies), and share.
   Report whether Auto Refresh stops or stays stable.

INSTALLATION
------------
Extract ZIP, close the previous app and run IC910RigControl-Setup.exe.
Choose Just me (default, no admin) or All users (Program Files,
shared Start Menu, optional shared desktop shortcut and Windows
administrator approval). Both scopes have separate ownership
markers, registry entries and uninstall behavior. The PH edition
uses a distinct install location and shortcuts; it can coexist
with the US edition. Do not connect two app instances to one radio.
Requires .NET Framework 4.5+
and is unsigned. Check its origin before accepting Windows prompts.
The portable executable can run without installing. Direct CI-V
needs no Hamlib. Optional Hamlib + CI-V requires Hamlib installed;
the earlier physical relay connection was unsuccessful. New TX
status, live raw S-meter and fast direct polls are intended for
Direct CI-V. Hamlib mode uses its existing read operation and
does not implement the new CI-V status query.

VALIDATION
----------
Offline tests cover: CI-V frame validation, live S-meter,
optional status readback/fallback, selectable refresh interval,
separate RX data and TX display, no PTT writes, serialized polling,
previous tuning/duplex/PL/power tests and recovery.
Isolated installer test report included. Actual UAC, Program Files,
registry entries, and shared desktop were not modified during tests.
The Philippine edition requires radio testing; no GitHub publishing until approved.
Source, build.cmd, checksums, test reports and demo preview included.

REFERENCES
----------
Icom IC-910H instruction manual, later command table p. 79:
https://www.manualslib.com/manual/514338/Icom-Ic-910h.html?page=81
Icom Japanese IC-910/D instructions:
https://www.radiomanual.info/schemi/ICOM_VU/IC-910_D_user_JA.pdf
PARA Philippine Repeaters (output/offset reference snapshot, 2026-12-23):
https://www.para.org.ph/philippine-repeaters.html
PARA net directory (144.340 +600 confirmation):
https://www.para.org.ph/nets.html
PARA frequency allocation:
https://www.para.org.ph/frequency-allocations.html
NTC repeater circular (does not establish the exact pair table here):
https://ntc5.ntc.gov.ph/wp-content/uploads/2025/03/MC-07-08-86-amateur-repeaters.pdf
