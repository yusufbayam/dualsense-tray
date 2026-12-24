using System.Collections.Generic;
using System.Linq;

namespace DualSenseTray.Core;

/// <summary>Decides when to warn about a low battery, so that each level warns once per discharge.</summary>
public sealed class LowBatteryMonitor
{
    /// <summary>At or below this level the battery counts as low. Readings are 5, 15, 25 and so on.</summary>
    public const int LowPercent = 15;

    private readonly Dictionary<string, int> _warnedAt = new();

    public static bool IsLow(BatteryReading battery) =>
        battery is { State: PowerState.Discharging, Percent: <= LowPercent };

    /// <summary>Returns the controllers that need a warning now.</summary>
    public IReadOnlyList<ControllerStatus> Update(IEnumerable<ControllerStatus> controllers)
    {
        var due = new List<ControllerStatus>();
        foreach (ControllerStatus controller in controllers)
        {
            // A missed reading says nothing about the battery, so it must not re-arm the warning.
            if (controller.Battery is not { Percent: int percent } battery)
                continue;

            if (!IsLow(battery))
            {
                // One step above the limit can be the level wavering, so wait for a clear rise.
                if (battery.State != PowerState.Discharging || percent > LowPercent + 10)
                    _warnedAt.Remove(controller.Key);
                continue;
            }

            if (_warnedAt.TryGetValue(controller.Key, out int previous) && percent >= previous)
                continue;

            _warnedAt[controller.Key] = percent;
            due.Add(controller);
        }
        return due;
    }
}
