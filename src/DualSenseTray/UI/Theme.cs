using System.Drawing;
using DualSenseTray.Core;
using Microsoft.Win32;

namespace DualSenseTray.UI;

/// <summary>Colors that follow the Windows light and dark settings.</summary>
internal sealed record Theme(Color Background, Color Text, Color SubtleText, Color Border, Color Button, Color ButtonHover, Color Track)
{
    private static readonly Color Good = Color.FromArgb(0x2E, 0xA0, 0x57);
    private static readonly Color Low = Color.FromArgb(0xE0, 0x48, 0x3E);

    private static readonly Theme Light = new(
        Color.FromArgb(0xF9, 0xF9, 0xF9), Color.FromArgb(0x1B, 0x1B, 0x1B), Color.FromArgb(0x5C, 0x5C, 0x5C),
        Color.FromArgb(0xC8, 0xC8, 0xC8), Color.FromArgb(0xE6, 0xE6, 0xE6), Color.FromArgb(0xD8, 0xD8, 0xD8),
        Color.FromArgb(0xD5, 0xD5, 0xD5));

    private static readonly Theme Dark = new(
        Color.FromArgb(0x24, 0x24, 0x24), Color.FromArgb(0xF5, 0xF5, 0xF5), Color.FromArgb(0xB4, 0xB4, 0xB4),
        Color.FromArgb(0x4A, 0x4A, 0x4A), Color.FromArgb(0x3A, 0x3A, 0x3A), Color.FromArgb(0x4A, 0x4A, 0x4A),
        Color.FromArgb(0x4A, 0x4A, 0x4A));

    public static Theme ForApps => UsesLight("AppsUseLightTheme", fallback: true) ? Light : Dark;

    // The taskbar has its own setting, and Windows 10 uses a dark one by default.
    public static Color TaskbarText => UsesLight("SystemUsesLightTheme", fallback: false) ? Color.Black : Color.White;

    public static Color BatteryColor(BatteryReading battery) => LowBatteryMonitor.IsLow(battery) ? Low : Good;

    private static bool UsesLight(string name, bool fallback)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue(name) is int value ? value != 0 : fallback;
    }
}
