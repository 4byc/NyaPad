<p align="center"><img src="assets/nyapad.png" width="96" alt="Nya holding a controller"></p>

# NyaPad

Use DualShock 4 and DualSense controllers in Windows games. NyaPad hides the real controllers from games, so presses don't count twice, and gives them virtual ones instead.

## What it does

- Three outputs: Xbox, PlayStation (a virtual DualShock 4) or Original (the controller as it is).
- Several players: up to 4 controllers as Xbox or 8 as PlayStation, each with its own number, light color and, if you like, its own profile and mode. Home lists the controllers, and each one has its own page.
- Adaptive triggers of the DualSense: heavy, gun or vibration. Other controllers imitate gun and vibration with rumble.
- Buttons, sticks and triggers can be changed, with a check for stick drift.
- Light color, rumble, gyro, and the touchpad as a mouse.
- Turns off an unused Bluetooth controller to save battery (off until you choose a time in Settings), or right away with Disconnect.
- Profiles, which switch by themselves when one of their games opens.
- Tells you when the battery is low.
- English, with Bahasa Indonesia in Settings.

## Install

You need Windows 10 or 11 (64-bit), a DualShock 4 or DualSense, and two free drivers that are **not** included: [HidHide](https://github.com/nefarius/HidHide/releases/latest) and [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/latest). NyaPad's setup opens these pages for you. The steps are in [installer/README.txt](installer/README.txt) ([Bahasa Indonesia](installer/BACA-DULU.txt)).

Tested on one PC with one controller (DualShock 4 v2), by USB and Bluetooth. DualSense support is still being tested; the back buttons of the Edge are not supported. Gamepads of other brands, also in Xbox mode or with their own dongle, are a beta option in Settings; they get a player number, a profile and rumble, but their lights can't be set.

## Privacy and safety

- NyaPad makes no internet connections and has no telemetry. Links open in your browser, only when you click them.
- It runs without admin rights. Only the two drivers need them.
- Settings, profiles and a log stay in `%APPDATA%\NyaPad`.
- It doesn't read or change games. Some online games may still object to virtual controllers; check the game's rules first.
- The ViGEmBus project has ended, so the driver no longer gets updates. Download it only from the page above.
- The installer isn't digitally signed.

## Build

Needs the .NET 10 SDK.

```powershell
dotnet test tests\NyaPad.Tests
.\tools\Buat-Installer.ps1    # makes dist\NyaPad-Setup.msi, installs nothing
```

## Legal

Copyright (c) 2027 Maykel Murpi Walidan the First (byc). NyaPad is released under the MIT License; see [LICENSE](LICENSE).

Software by others keeps its own license (MIT and zlib), listed in [installer/THIRD-PARTY.txt](installer/THIRD-PARTY.txt).

NyaPad is not made, approved or sponsored by Sony, Microsoft or Nefarius. DualShock, DualSense and PlayStation are trademarks of Sony Interactive Entertainment; Xbox and Windows are trademarks of Microsoft. The names only say what NyaPad works with.
