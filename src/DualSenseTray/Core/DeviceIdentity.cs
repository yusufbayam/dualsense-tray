using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DualSenseTray.Core;

/// <summary>Recognises DualSense controllers and their Bluetooth addresses.</summary>
public static class DeviceIdentity
{
    // USB paths contain "vid_054c&pid_0ce6". Bluetooth paths contain "vid&0002054c_pid&0ce6".
    private static readonly Regex SonyPath = new(
        "vid[_&](?:[0-9a-f]{4})?054c[_&]pid[_&](?<pid>[0-9a-f]{4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Returns the controller's name, or null when the path is not a DualSense.</summary>
    public static string? ModelFromPath(string devicePath)
    {
        Match match = SonyPath.Match(devicePath);
        if (!match.Success)
            return null;

        return match.Groups["pid"].Value.ToLowerInvariant() switch
        {
            "0ce6" => "DualSense",
            "0df2" => "DualSense Edge",
            _ => null,
        };
    }

    /// <summary>Whether the path belongs to a Bluetooth HID device (HID service class 0x1124).</summary>
    public static bool IsBluetoothPath(string devicePath) =>
        devicePath.IndexOf("{00001124-", System.StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>Parses "a0b1c2d3e4f5" or "a0:b1:c2:d3:e4:f5". Returns null when it is not an address.</summary>
    public static ulong? ParseAddress(string? text)
    {
        if (text is null)
            return null;

        string hex = new(text.Where(c => c is not (':' or '-')).ToArray());
        return hex.Length == 12
            && ulong.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong address)
            && address != 0
                ? address
                : null;
    }

    /// <summary>Reads the address from the pairing feature report, where it is stored lowest byte first.</summary>
    public static ulong? AddressFromPairingReport(byte[] report)
    {
        if (report.Length < 7)
            return null;

        ulong address = 0;
        for (int i = 6; i >= 1; i--)
            address = address << 8 | report[i];
        return address != 0 ? address : null;
    }
}
