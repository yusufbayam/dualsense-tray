using System.Linq;
using System.Text;
using DualSenseTray.Core;
using Xunit;

namespace DualSenseTray.Tests;

public class CoreTests
{
    [Theory]
    [InlineData(0x00, 5, PowerState.Discharging)]
    [InlineData(0x07, 75, PowerState.Discharging)]
    [InlineData(0x0A, 100, PowerState.Discharging)]
    [InlineData(0x13, 35, PowerState.Charging)]
    [InlineData(0x2A, 100, PowerState.Full)]
    [InlineData(0xA4, null, PowerState.NotCharging)]
    [InlineData(0xF4, null, PowerState.Unknown)]
    public void Decodes_battery_byte(byte status, int? percent, PowerState state) =>
        Assert.Equal(new BatteryReading(percent, state), BatteryReading.FromStatusByte(status));

    [Fact]
    public void Crc_matches_the_standard_check_value() =>
        Assert.Equal(0xCBF43926u, InputReport.Crc32((byte)'1', Encoding.ASCII.GetBytes("23456789"), 8));

    [Fact]
    public void Reads_usb_report()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[53] = 0x16;
        Assert.Equal(ReportKind.Full, InputReport.Parse(report, 64, Transport.Usb, out BatteryReading battery));
        Assert.Equal(new BatteryReading(65, PowerState.Charging), battery);
    }

    [Fact]
    public void Reads_full_bluetooth_report_and_rejects_a_corrupted_one()
    {
        byte[] report = BluetoothReport(0x04);
        Assert.Equal(ReportKind.Full, InputReport.Parse(report, 78, Transport.Bluetooth, out BatteryReading battery));
        Assert.Equal(new BatteryReading(45, PowerState.Discharging), battery);

        report[54] ^= 0x01;
        Assert.Equal(ReportKind.Unrecognized, InputReport.Parse(report, 78, Transport.Bluetooth, out _));
    }

    [Fact]
    public void Basic_bluetooth_report_has_no_battery_even_when_padded()
    {
        var report = new byte[78];
        report[0] = 0x01;
        Assert.Equal(ReportKind.Basic, InputReport.Parse(report, 78, Transport.Bluetooth, out _));
        Assert.Equal(ReportKind.Basic, InputReport.Parse(report, 10, Transport.Bluetooth, out _));
    }

    [Theory]
    [InlineData(@"\\?\hid#vid_054c&pid_0ce6&mi_03#8&2f&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", "DualSense", false)]
    [InlineData(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&0ce6#9&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", "DualSense", true)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0DF2#9&1&0&0000#{4d1e55b2}", "DualSense Edge", true)]
    [InlineData(@"\\?\hid#vid_054c&pid_09cc&mi_03#8&2f&0&0000#{4d1e55b2}", null, false)]
    [InlineData(@"\\?\hid#vid_045e&pid_0ce6#8&2f&0&0000#{4d1e55b2}", null, false)]
    public void Recognises_device_paths(string path, string? model, bool bluetooth)
    {
        Assert.Equal(model, DeviceIdentity.ModelFromPath(path));
        Assert.Equal(bluetooth, DeviceIdentity.IsBluetoothPath(path));
    }

    [Theory]
    [InlineData("a0b1c2d3e4f5", 0xA0B1C2D3E4F5UL)]
    [InlineData("A0:B1:C2:D3:E4:F5", 0xA0B1C2D3E4F5UL)]
    [InlineData("000000000000", null)]
    [InlineData("not an address", null)]
    [InlineData(null, null)]
    public void Parses_addresses(string? text, ulong? expected) =>
        Assert.Equal(expected, DeviceIdentity.ParseAddress(text));

    [Fact]
    public void Usb_and_bluetooth_give_the_same_address() =>
        Assert.Equal(
            DeviceIdentity.ParseAddress("a0b1c2d3e4f5"),
            DeviceIdentity.AddressFromPairingReport([0x09, 0xF5, 0xE4, 0xD3, 0xC2, 0xB1, 0xA0, 0x00]));

    [Fact]
    public void Keeps_the_bluetooth_entry_of_a_controller_that_is_also_plugged_in()
    {
        ControllerStatus[] both = [Controller(50, transport: Transport.Usb), Controller(50)];
        Assert.Equal(Transport.Bluetooth, Assert.Single(ControllerList.MergeDuplicates(both)).Transport);
    }

    [Fact]
    public void Warns_once_per_level_and_again_after_charging()
    {
        var monitor = new LowBatteryMonitor();
        int Warnings(int? percent, PowerState state = PowerState.Discharging) =>
            monitor.Update([Controller(percent, state)]).Count;

        Assert.Equal(0, Warnings(25));
        Assert.Equal(1, Warnings(15));
        Assert.Equal(0, Warnings(15));
        Assert.Equal(0, Warnings(null));
        Assert.Equal(0, Warnings(25));
        Assert.Equal(0, Warnings(15));
        Assert.Equal(1, Warnings(5));
        Assert.Equal(0, Warnings(5, PowerState.Charging));
        Assert.Equal(1, Warnings(5));
    }

    [Fact]
    public void Tooltip_stays_within_the_windows_limit()
    {
        ControllerStatus[] four = Enumerable.Repeat(Controller(100, PowerState.Charging), 4).ToArray();
        Assert.True(StatusText.Tooltip(four).Length <= 63);
        Assert.Equal("DualSense: 65%", StatusText.Tooltip([Controller(65)]));
    }

    [Fact]
    public void Tray_shows_the_lowest_controller_that_is_not_charging()
    {
        BatteryReading? shown = StatusText.Lowest(
            [Controller(5, PowerState.Charging), Controller(85), Controller(45), Controller(null)]);
        Assert.Equal(45, shown?.Percent);
        Assert.Null(StatusText.Lowest([]));
    }

    private static ControllerStatus Controller(
        int? percent, PowerState state = PowerState.Discharging, Transport transport = Transport.Bluetooth) =>
        new("path-" + transport, "DualSense", transport, 1, percent is null ? null : new BatteryReading(percent, state), null);

    private static byte[] BluetoothReport(byte status)
    {
        var report = new byte[78];
        report[0] = 0x31;
        report[54] = status;
        uint crc = InputReport.Crc32(0xA1, report, 74);
        for (int i = 0; i < 4; i++)
            report[74 + i] = (byte)(crc >> (8 * i));
        return report;
    }
}
