using System.Windows.Forms;
using Microsoft.Win32;

namespace DualSenseTray.Windows;

/// <summary>Settings of the current user, kept in the registry.</summary>
internal static class AppSettings
{
    private const string SettingsKey = @"Software\DualSenseTray";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "DualSenseTray";

    public static bool ReadBatteryOverBluetooth
    {
        get => Get(nameof(ReadBatteryOverBluetooth), true);
        set => Set(nameof(ReadBatteryOverBluetooth), value);
    }

    public static bool WarnOnLowBattery
    {
        get => Get(nameof(WarnOnLowBattery), true);
        set => Set(nameof(WarnOnLowBattery), value);
    }

    public static bool StartWithWindows
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) is not null;
        }
        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                key.SetValue(RunValue, $"\"{Application.ExecutablePath}\"");
            else
                key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }

    /// <summary>Keeps "Start with Windows" working after the .exe was moved.</summary>
    public static void RefreshStartupPath()
    {
        if (StartWithWindows)
            StartWithWindows = true;
    }

    private static bool Get(string name, bool fallback)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SettingsKey);
        return key?.GetValue(name) is int value ? value != 0 : fallback;
    }

    private static void Set(string name, bool value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey);
        key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
    }
}
