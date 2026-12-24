using System.Collections.Generic;
using System.Linq;
using DualSenseTray.Core;

namespace DualSenseTray.Windows;

/// <summary>Made-up controllers for trying the interface without hardware. Used with --demo.</summary>
internal sealed class DemoControllerService : IControllerService
{
    private readonly List<ControllerStatus> _controllers =
    [
        new("demo-1", "DualSense", Transport.Bluetooth, 1, new BatteryReading(65, PowerState.Discharging), null),
        new("demo-2", "DualSense Edge", Transport.Usb, 2, new BatteryReading(85, PowerState.Charging), null),
        new("demo-3", "DualSense", Transport.Bluetooth, 3, new BatteryReading(15, PowerState.Discharging), null),
    ];

    public IReadOnlyList<ControllerStatus> Scan(bool switchToFullReports) => _controllers.ToList();

    public PowerOffResult PowerOff(ControllerStatus controller)
    {
        _controllers.RemoveAll(c => c.Key == controller.Key);
        return new PowerOffResult(true, "Controller disconnected.");
    }

    public string GetDiagnostics() => "Demo mode.\n";
}
