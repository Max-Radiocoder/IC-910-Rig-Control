# IC-910 Rig Control v1.13 PH

The Philippine edition is based on v1.13 US. Auto (PARA) uses 26 exact standard repeater pairs from the Philippine Amateur Radio Association directory snapshot (2026-12-23). Unlisted, ambiguous, nonstandard or digital-only pairs are not guessed. Choose Simplex or an appropriate manual shift where verified; standard manual shifts are 0.600 MHz and 5.000 MHz. Nonstandard shifts require front-panel setup. No live availability or authorization is implied. Check the local repeater pair and tone. This edition passed 193 offline checks and still requires physical radio testing.

Reference: https://para.org.ph/philippine-repeaters.html

Windows desktop control for the Icom IC-910/IC-910H, using direct CI-V or optional Hamlib + CI-V.

![Demo screen](Demo-preview.png)

## Installation

Obtain the matching Windows ZIP from the repository Releases page. Extract it and run IC910RigControl-Setup.exe, or launch the executable from Portable. Just me is the default; All users requests administrator approval through Windows UAC and installs in Program Files. The installer is unsigned. The US and Philippine editions have independent installation and uninstall identities.

The new installer passed 14 isolated checks per edition. Actual UAC, registry, Program Files and shared desktop installation have not been exercised.

## Connect

Connect your CT-17 interface, set the correct COM port (COM3 in the original setup), 9600 baud, CI-V address 60 hex and DTR/RTS off. Select Direct CI-V; Hamlib is not required for this mode. Optional Hamlib + CI-V requires rigctld separately.

MAIN/SUB frequencies, VFO A/B, mode, PL/CTCSS, power and repeater duplex controls are supported. MAIN is the normal-mode transmit band. Auto Refresh updates the accessed band's frequency and S-meter at the selected interval (default 0.5 seconds; actual latency depends on the radio). Only one receiver's meter is sampled at a time. Use Read both after a physical band swap. TX status and frequency are read when supported; calculated TX frequencies are labelled. There is no software PTT or satellite operation.

## Documentation

See [the illustrated operator guide](IC910RigControl-Operator-Guide-v1.13.pdf) and [detailed notes](README.txt). Verify every repeater input, offset and tone before transmitting.

## Build and test

Run build.cmd on Windows with .NET Framework 4.x and its C# compiler installed. This builds the portable application and installer and runs offline tests without contacting the radio. Source is in Source; tests are in Tests.
