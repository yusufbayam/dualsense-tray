# DualSense Tray

A small Windows tray app that shows the battery level of your DualSense controller and turns the controller off.

- The tray icon shows the battery level as a number.
- Click the icon to see every connected controller, each with a **Turn off** button.
- Windows warns you at about 15% and again at about 5%.
- Works with the DualSense and the DualSense Edge, over Bluetooth and USB.

> **Status: early version.** Confirmed working on Windows 10 with a DualSense over Bluetooth.
> Windows 11, USB and the DualSense Edge have not been tried on real hardware yet.

## Install

You need Windows 10 (version 1903 or later) or Windows 11. There is nothing else to install.

1. Put `DualSenseTray.exe` in a folder where it can stay, then run it.
2. Windows may warn about an unknown publisher, because the app is not signed.
3. Windows hides new tray icons. Open the **^** menu next to the clock and drag the icon onto the taskbar.

Right-click the icon for the settings, including **Start with Windows**.

## Good to know

- **The level moves in steps of 10%.** The controller reports nothing finer, so 65% means 60 to 69%.
- **Turn off works over Bluetooth only.** The app drops the Bluetooth connection, and the controller then turns itself off.
  It stays paired, so the PS button connects it again. A controller on a USB cable stays on.
- **Some older games can stop seeing the controller over Bluetooth.** To read the battery, the app switches the
  controller to the fuller data format that Steam also uses. Games that read controllers through DirectInput do not
  understand it. If that happens, untick **Read battery over Bluetooth**, then turn the controller off and on again.

## Report a problem

Right-click the icon, choose **Copy diagnostics**, and paste the text into an issue.
It holds no Bluetooth address. Errors are logged in `%TEMP%\DualSenseTray.log`.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build src/DualSenseTray -c Release
dotnet test tests/DualSenseTray.Tests
```

Run `DualSenseTray.exe --demo` to try the interface with made-up controllers.

| Folder | Contents |
| --- | --- |
| `src/DualSenseTray/Core` | Report parsing and battery logic, with no Windows dependency |
| `src/DualSenseTray/Windows` | Windows HID and Bluetooth calls, settings |
| `src/DualSenseTray/UI` | Tray icon, menu and panel |

## License

[MIT](LICENSE). This project is not affiliated with Sony. DualSense and PlayStation are trademarks of Sony Interactive Entertainment.
