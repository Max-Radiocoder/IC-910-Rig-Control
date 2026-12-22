IC-910 Rig Control v1.7
=======================

INSTALLING ON ANOTHER WINDOWS COMPUTER
--------------------------------------
1. Extract this ZIP completely, then run IC910RigControl-Setup.exe.
2. Choose Install. Setup installs for the current Windows user under
   %LOCALAPPDATA%\Programs\IC910RigControl, creates a Start Menu
   shortcut and optionally creates a desktop shortcut.
3. Launch IC-910 Rig Control. Demo mode needs no radio.
4. On the radio computer, verify the serial port in Device Manager;
   COM3 is the app's default but the other PC may assign a different
   COM number. Install the correct serial adapter driver separately
   if your CT-17 interface requires one.
5. Connect using Direct CI-V; 9600 baud, CI-V 60h, DTR/RTS disabled.
   Confirm both frequencies match the radio. Keep Auto Refresh off
   during initial tests and when transmitting.

No administrator rights or internet download are needed by Setup.
Requires Windows with .NET Framework 4.5 or later. Setup is unsigned,
so Windows may show a publisher/verification warning. Verify its
origin before installing. An optional portable copy is included.
Hamlib's rigctld.exe is not bundled: Direct CI-V (the physically
tested default) does not need Hamlib installed. For the optional
Hamlib + CI-V engine, install Hamlib on that computer separately
and use Browse to locate rigctld.exe.

To upgrade, close the app and run the newer installer. To uninstall,
use Windows Settings > Apps > Installed apps > IC-910 Rig Control
or Control Panel > Programs and Features. Only the installed files
and matching shortcuts are removed; standalone portable copies and
unrelated files remain untouched.

WHAT IS NEW IN v1.7
-------------------
* Beveled metallic-blue title with shaded depth and highlighted edges.
* Removed the bottom embedded Activity log. The button at the top
  opens the session log and lets you Copy log. Command results/errors
  still appear in the compact status line.
* Shorter main window. All radio control functionality from v1.6
  remains unchanged.
* Per-user Windows setup executable and optional desktop shortcut,
  Start Menu shortcut, and uninstall registration.

OPERATING CONTROLS
------------------
Frequency Presets fill the entry and target the existing RF slot:
2 m 145.500 MHz; 70 cm 435.000 MHz; 23 cm 1296.100 MHz (UX-910
option required). Click Set frequency to change the radio. Assign
an unassigned RF band at the radio, then Read both.

Target band chooses MAIN or SUB for frequency, +/- step, mode and PL.
Select Active Band accesses that target directly, without exchanging
RF bands or selecting VFO A/B.

Auto Refresh tries to update radio readback approximately every 2.5
seconds. It temporarily selects the two access bands before restoring
the original. Keep off while transmitting. Read both refreshes
manual changes; application writes also refresh both displays.

VFO A / VFO B are independent buttons above MAIN and SUB. Last req is
the acknowledged request, not an independent A/B readback; confirm
the radio's indicators.

Swap MAIN/SUB exchanges the RF assignments with one command, verifies
both exact frequencies and makes no automatic frequency write or retry.
Use while receiving only. If unverified, check the front panel and
Activity log. The front-panel M/S button plus Read both is a fallback.

PL: select an FM target, then Read PL. Choose TX encode, TSQL or Off,
select a CTCSS frequency and Apply PL. The app compares the requested
settings with the radio readback. No transmission is required.
No software PTT or transmit control is supplied.

VALIDATION
----------
The owner physically tested v1.4 frequency, mode, VFO A/B and PL,
and v1.5 frequency presets and RF-band exchange. v1.7 maintains
the tested behavior and readback safeguards. 99 offline app checks
passed, including activity-log retention and command status display.
All 8 installer tests exercise the embedded payload, updates, shortcuts
and targeted removal in a workspace test directory, not a live
installation on the owner's machine. The new release still needs
a physical radio test.

Source code, setup source, build instructions, tests and screenshot
are included. Demo-preview.png depicts simulated data.