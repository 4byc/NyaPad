<p align="center"><img src="assets/nyapad.png" width="96" alt="Nya holding a controller"></p>

# NyaPad

Use DualShock 4 and DualSense controllers in Windows games. NyaPad hides the real controllers from games, so presses don't count twice, and gives them virtual ones instead.

<p align="center"><img src="assets/home.png" width="760" alt="Home with three controllers, each with its own player number, battery and mode"></p>

## What it does

- Three outputs: Xbox, PlayStation (a virtual DualShock 4) or Original (the controller as it is).
- Several players: up to 4 controllers as Xbox or 8 as PlayStation, each with its own number, light color and, if you like, its own profile and mode. Home lists the controllers, and each one has its own page. Swap two players whenever you like; NyaPad asks first and remembers the numbers.
- Adaptive triggers of the DualSense: heavy, gun or vibration. Other controllers imitate gun and vibration with rumble.
- Buttons, sticks and triggers can be changed, with a check for stick drift.
- Light color, rumble, gyro, and the touchpad as a mouse.
- Turns off an unused Bluetooth controller to save battery (off until you choose a time in Settings), or right away with Disconnect.
- Profiles, which switch by themselves when one of their games opens.
- Tells you when the battery is low.
- Can tell you when there is a new version (off at first).
- Works with the keyboard and names everything for screen readers.
- English, with Bahasa Indonesia in Settings.

<p align="center"><img src="assets/controller.png" width="760" alt="The page of one controller with its light, mode, buttons, sticks and triggers"></p>

## Install

You need Windows 10 or 11 (64-bit), a DualShock 4 or DualSense, and two free drivers that are **not** included: [HidHide](https://github.com/nefarius/HidHide/releases/latest) and [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/latest). NyaPad's setup opens these pages for you. The steps are in [installer/README.txt](installer/README.txt) ([Bahasa Indonesia](installer/BACA-DULU.txt)).

Tested on one PC with three controllers at once: a DualShock 4 v2 (USB and Bluetooth), a DualSense (Bluetooth) and a gamepad of another brand with its own dongle. More than three, the DualSense Edge and screen readers by ear are untested; the back buttons of the Edge are not supported.

Gamepads of other brands are a beta option in Settings. They get a player number, a profile and rumble, but their lights can't be set. In Xbox mode Windows passes on only buttons, sticks, triggers and rumble, so a touchpad, gyro or battery level can't be read there. If yours has a PlayStation mode, try that one.

## Linux (early version)

One file, `NyaPad-<version>-x86_64.AppImage`. Allow it to run (Properties, "Executable as program") and open it. For now it does the basics for the DualShock 4 and DualSense: games see an Xbox controller, buttons and sticks can be changed, and rumble works. Light, touchpad, gyro, adaptive triggers, profiles and the PlayStation mode are only in the Windows version.

- It needs no extra drivers. The first time it may ask for one permission: a small rule in `/etc/udev/rules.d/60-nyapad.rules` that lets the person logged in at the PC, and the programs they run, make virtual input devices. Settings can remove it again.
- While NyaPad runs, it takes the real controller for itself, and Linux gives it back when NyaPad ends. Steam and some games can read the controller another way and then see two; Settings tells what to do.
- It makes no internet connections. Settings and a log are in `~/.config/NyaPad`.

## Privacy and safety

- No telemetry. The only internet connection is the update check, which is off until you turn it on or press "Check now" in Settings. It asks github.com for the newest release and sends nothing about you; GitHub sees your IP address, as with any visit. Nothing is downloaded or installed. Links open in your browser, only when you click them.
- It runs without admin rights. Only the two drivers need them.
- Settings, profiles and a log stay in `%APPDATA%\NyaPad`. They hold your controllers' hardware addresses, to remember the player numbers, so look before you share these files.
- It doesn't read or change games. Some online games may still object to virtual controllers; check the game's rules first.
- The ViGEmBus project has ended, so the driver no longer gets updates. Download it only from the page above.
- The installer isn't digitally signed.

## Build

Needs the .NET 10 SDK.

```powershell
dotnet test tests\NyaPad.Tests
.\tools\Buat-Installer.ps1    # makes dist\NyaPad-Setup.msi, installs nothing
```

The Linux version is built on its own and packed on Linux (or WSL):

```
dotnet test tests/NyaPad.Linux.Tests
dotnet publish src/NyaPad.Linux -c Release -r linux-x64 --self-contained -o <publish>
sh packaging/linux/build-appimage.sh <publish> <runtime-x86_64> NyaPad-<version>-x86_64.AppImage
```

`tests/linux-e2e/pretend-pad.c` pretends to be a DualShock 4 and a game, and checks the real program between them. It needs root.

## Legal

Copyright (c) 2027 Maykel Murpi Walidan the First (byc). NyaPad is released under the MIT License; see [LICENSE](LICENSE).

Software by others keeps its own license (MIT and zlib), listed in [installer/THIRD-PARTY.txt](installer/THIRD-PARTY.txt).

NyaPad is not made, approved or sponsored by Sony, Microsoft or Nefarius. DualShock, DualSense and PlayStation are trademarks of Sony Interactive Entertainment; Xbox and Windows are trademarks of Microsoft. The names only say what NyaPad works with.
