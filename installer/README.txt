NyaPad - use a DualShock 4 or DualSense in Windows games
========================================================
(Bahasa Indonesia: see BACA-DULU.txt)

Needs: Windows 10 or 11 (64-bit) and a DualShock 4 or DualSense. .NET is already inside.

Install
1. Double-click NyaPad-Setup.msi.
2. If a blue "Windows protected your PC" screen appears, click "More info", then "Run anyway".
   It appears because the installer isn't digitally signed.
3. Accept the text, click Install, then Finish. No admin rights needed.
4. NyaPad opens its setup. If a driver is missing it opens the official page:
   - HidHide: hides the real controller, so presses don't count twice
   - ViGEmBus: creates the controller that games see
   Get the .exe file there and install it (this does need admin rights). Restart the PC if it asks.
5. Plug in the controller and follow the button test.

Use
- Closing the window keeps NyaPad running in the small icon near the clock. Right-click it to exit.
- Several controllers: each gets a player number on Home. Pick another number there to swap two players.
- Gamepads of other brands: turn them on in Settings (beta).
- Bahasa Indonesia, themes and "Start with Windows" are in Settings.
- Disconnect (Home, or right-click the icon) turns a Bluetooth controller off; press PS to use it again.
  Settings can do this by itself after 5 to 30 unused minutes.
- Close DS4Windows or DSX while you use NyaPad.

Update or remove
- Run a newer NyaPad-Setup.msi and choose Update or Remove. Close your game first.
- Or remove it in Windows Settings > Apps > Installed apps.
- Profiles stay in %APPDATA%\NyaPad. HidHide and ViGEmBus stay too; remove them in Installed apps
  if no other program uses them.
