using System.Collections.Generic;
using System.Linq;

namespace DualSenseTray.Core;

public static class StatusText
{
    // NotifyIcon.Text throws on .NET Framework when the text is 64 characters or longer.
    private const int TooltipLimit = 63;

    public static string Battery(ControllerStatus controller)
    {
        if (controller.Battery is not { } battery)
            return controller.Problem ?? "Battery level not available";

        return battery.State switch
        {
            PowerState.Discharging => $"{battery.Percent}%",
            PowerState.Charging => $"{battery.Percent}%, charging",
            PowerState.Full => "100%, fully charged",
            PowerState.NotCharging => "Not charging: voltage or temperature out of range",
            _ => "Battery level not available",
        };
    }

    public static string Tooltip(IReadOnlyList<ControllerStatus> controllers)
    {
        string text = controllers.Count == 0
            ? "DualSense Tray: no controller connected"
            : string.Join("\n", controllers.Select(c => $"{c.Model}: {Battery(c)}"));
        return text.Length <= TooltipLimit ? text : text.Substring(0, TooltipLimit - 1) + "…";
    }

    /// <summary>The tray has room for one level, so it shows the controller that will run out first.</summary>
    public static BatteryReading? Lowest(IEnumerable<ControllerStatus> controllers) =>
        controllers
            .Where(c => c.Battery?.Percent is not null)
            .OrderBy(c => c.Battery!.Value.State != PowerState.Discharging)
            .ThenBy(c => c.Battery!.Value.Percent)
            .FirstOrDefault()?.Battery;
}
