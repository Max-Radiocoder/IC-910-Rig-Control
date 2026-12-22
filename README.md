# IC-910 Rig Control

A Windows desktop rig-control application for the Icom IC-910 / IC-910H, designed specifically for its dual-band architecture.

![IC-910 Rig Control v1.7 in demo mode](Demo-preview.png)

## Features

- Independent MAIN and SUB frequency readback and tuning
- FM, USB, LSB and CW mode control
- Independent VFO A/B selection
- MAIN/SUB RF-band exchange with frequency readback verification
- 2 m, 70 cm and optional 23 cm frequency presets
- FM PL/CTCSS encode and tone squelch with readback verification
- Optional automatic refresh, activity logging and simulated demo mode

## Download and installation

Open the repository's **Releases** section and download the v1.7 Windows ZIP. Extract the entire archive and run **IC910RigControl-Setup.exe** for a per-user installation, or use the portable executable in the Portable directory.

The installer is unsigned; verify its origin before installing. Requires Windows with .NET Framework 4.5 or later.

## Radio connection

The default Direct CI-V engine communicates directly with the radio through a CT-17 interface and does not require Hamlib to be installed. In the tested configuration:

| Setting | Value |
|---|---|
| Port | COM3 (verify the assigned port on your computer) |
| Serial rate | 9600 baud |
| CI-V address | 60 hexadecimal |
| DTR and RTS | Disabled |

If selecting the optional Hamlib + CI-V engine, install Hamlib separately and locate its rigctld.exe file. Connecting via Direct CI-V is recommended for this radio because the Hamlib relay did not reliably read both bands during physical testing.

Use normal VFO operation. Leave Auto Refresh disabled while transmitting and during initial connection tests. This version does not provide software PTT, satellite-mode control or Doppler correction.

## Development

The WinForms application and the installer are built in C#. See **README.txt** for operating instructions. Run **build.cmd** on Windows with the .NET Framework compiler installed to build the portable app, setup executable and run the offline tests.

The v1.7 release passed 99 offline application tests and 8 isolated installer tests. Independent tuning, mode, VFO A/B, PL, presets and band exchange were confirmed in earlier releases on the physical IC-910. The v1.7 installer has not yet been tested on a second physical computer.

No third-party Hamlib binaries are included. This repository is independent of Icom and Hamlib.
