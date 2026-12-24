using System.Collections.Generic;
using System.Linq;

namespace DualSenseTray.Core;

/// <summary>What the app knows about one connected controller. Problem says why Battery is null.</summary>
public sealed record ControllerStatus(
    string DevicePath,
    string Model,
    Transport Transport,
    ulong? Address,
    BatteryReading? Battery,
    string? Problem)
{
    /// <summary>A controller on a cable stays powered by it, so only Bluetooth ones can be turned off.</summary>
    public bool CanPowerOff => Transport == Transport.Bluetooth;

    /// <summary>Identifies the same controller between scans.</summary>
    public string Key => Address?.ToString("x12") ?? DevicePath;
}

public sealed record PowerOffResult(bool Success, string Message);

public interface IControllerService
{
    /// <param name="switchToFullReports">
    /// Whether a Bluetooth controller may be switched to full reports, which it needs to send its battery level.
    /// </param>
    IReadOnlyList<ControllerStatus> Scan(bool switchToFullReports);

    PowerOffResult PowerOff(ControllerStatus controller);

    string GetDiagnostics();
}

public static class ControllerList
{
    /// <summary>
    /// A controller that is paired and also plugged in can appear twice.
    /// Keeps its Bluetooth entry, because that is the one that can be turned off.
    /// </summary>
    public static IReadOnlyList<ControllerStatus> MergeDuplicates(IEnumerable<ControllerStatus> controllers) =>
        controllers
            .GroupBy(c => c.Key)
            .Select(g => g.OrderByDescending(c => c.Transport == Transport.Bluetooth)
                .ThenByDescending(c => c.Battery is not null)
                .First())
            .OrderBy(c => c.Key, System.StringComparer.Ordinal)
            .ToList();
}
