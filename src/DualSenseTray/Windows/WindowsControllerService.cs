using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using DualSenseTray.Core;

namespace DualSenseTray.Windows;

/// <summary>Reads real controllers through the Windows HID and Bluetooth APIs. Not safe for concurrent calls.</summary>
internal sealed class WindowsControllerService : IControllerService
{
    // Reading this report makes a Bluetooth controller switch from basic to full reports.
    private const byte CalibrationReportId = 0x05;
    private const byte PairingReportId = 0x09;

    private static readonly TimeSpan FirstReadTimeout = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan SwitchTimeout = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan PowerOffTimeout = TimeSpan.FromSeconds(6);

    private string _lastScan = "No scan yet.";
    private string _lastPowerOff = "Not used yet.";

    public IReadOnlyList<ControllerStatus> Scan(bool switchToFullReports)
    {
        var log = new StringBuilder();
        var found = new List<ControllerStatus>();
        foreach (string path in HidDevice.ListPaths())
        {
            if (DeviceIdentity.ModelFromPath(path) is not { } model)
                continue;
            if (ReadController(path, model, switchToFullReports, log) is { } controller)
                found.Add(controller);
        }

        if (log.Length == 0)
            log.AppendLine("No DualSense found.");
        _lastScan = log.ToString();
        return ControllerList.MergeDuplicates(found);
    }

    private static ControllerStatus? ReadController(string path, string model, bool switchToFullReports, StringBuilder log)
    {
        Transport transport = DeviceIdentity.IsBluetoothPath(path) ? Transport.Bluetooth : Transport.Usb;
        log.AppendLine($"{model} over {transport}");

        using HidDevice? device = HidDevice.Open(path, forReading: true, out int openError);
        if (device is null)
        {
            log.AppendLine($"  open failed, error {openError}");
            string problem = openError is NativeMethods.ErrorAccessDenied or NativeMethods.ErrorSharingViolation
                ? "Another app is using this controller exclusively"
                : $"Windows could not open it (error {openError})";

            // The address is still needed to turn the controller off.
            using HidDevice? details = HidDevice.Open(path, forReading: false, out _);
            ulong? lockedAddress = details is null ? null : ReadAddress(details, transport);
            log.AppendLine($"  address {(lockedAddress is null ? "not found" : "found")}");
            return new ControllerStatus(path, model, transport, lockedAddress, null, problem);
        }

        log.AppendLine($"  report lengths: input {device.InputReportLength}, feature {device.FeatureReportLength}");
        int expectedLength = transport == Transport.Usb ? InputReport.UsbLength : InputReport.BluetoothLength;
        if (device.InputReportLength < expectedLength)
        {
            log.AppendLine("  skipped, not the gamepad interface");
            return null;
        }

        ulong? address = ReadAddress(device, transport);
        log.AppendLine($"  address {(address is null ? "not found" : "found")}");

        BatteryReading? battery = ReadBattery(device, transport, FirstReadTimeout, log, out int readError);
        if (battery is null && readError == 0 && transport == Transport.Bluetooth && switchToFullReports)
        {
            device.GetFeatureReport(CalibrationReportId, out int featureError);
            log.AppendLine($"  asked for full reports, error {featureError}");
            battery = ReadBattery(device, transport, SwitchTimeout, log, out readError);
        }

        // Windows can keep listing a controller for a moment after its Bluetooth link has dropped.
        if (battery is null && transport == Transport.Bluetooth && address is { } known
            && BluetoothLink.IsConnected(known) == false)
        {
            log.AppendLine("  skipped, Windows reports it as disconnected");
            return null;
        }

        string? noBattery = battery is not null ? null
            : transport == Transport.Bluetooth && !switchToFullReports ? "Battery reading over Bluetooth is off"
            : readError != 0 ? $"Windows could not read it (error {readError})"
            : "The controller did not send its battery level";
        return new ControllerStatus(path, model, transport, address, battery, noBattery);
    }

    private static ulong? ReadAddress(HidDevice device, Transport transport)
    {
        if (transport == Transport.Bluetooth)
            return DeviceIdentity.ParseAddress(device.GetSerialNumber());

        // Not used over Bluetooth, where reading a feature report could change the report mode.
        return device.GetFeatureReport(PairingReportId, out _) is { } report
            ? DeviceIdentity.AddressFromPairingReport(report)
            : null;
    }

    private static BatteryReading? ReadBattery(
        HidDevice device, Transport transport, TimeSpan timeout, StringBuilder log, out int error)
    {
        BatteryReading? result = null;
        var seen = new Dictionary<string, int>();
        // After a switch, a few basic reports can still arrive before the first full one.
        int basicReports = 0;
        error = device.ReadUntil(timeout, (report, length) =>
        {
            ReportKind kind = InputReport.Parse(report, length, transport, out BatteryReading battery);
            string key = $"0x{report[0]:x2} {kind}";
            seen[key] = seen.TryGetValue(key, out int count) ? count + 1 : 1;
            if (kind == ReportKind.Full)
                result = battery;
            else if (kind == ReportKind.Basic)
                basicReports++;
            return kind == ReportKind.Full || (basicReports >= 5 && timeout == FirstReadTimeout);
        });

        string summary = seen.Count == 0 ? "none" : string.Join(", ", seen.Select(p => $"{p.Key} x{p.Value}"));
        log.AppendLine($"  reports: {summary}; error {error}; battery {result?.Percent?.ToString() ?? "-"} {result?.State}");
        return result;
    }

    public PowerOffResult PowerOff(ControllerStatus controller)
    {
        if (!controller.CanPowerOff)
            return Finish(false, "Unplug the USB cable first. The cable keeps the controller powered.", "USB");
        if (controller.Address is not { } address)
            return Finish(false, "Windows did not give this controller's Bluetooth address.", "no address");

        int error = BluetoothLink.Disconnect(address);

        // Some Bluetooth drivers report an error and still drop the link, so check the link itself.
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < PowerOffTimeout)
        {
            if (BluetoothLink.IsConnected(address) == false || !HidDevice.ListPaths().Contains(controller.DevicePath))
                return Finish(true, "Controller disconnected.", $"error {error}, gone after {clock.ElapsedMilliseconds} ms");
            Thread.Sleep(250);
        }

        return Finish(false,
            $"Windows did not disconnect the controller (error {error}). Hold the PS button for 10 seconds to turn it off.",
            $"error {error}, still connected");
    }

    private PowerOffResult Finish(bool success, string message, string detail)
    {
        _lastPowerOff = $"{(success ? "worked" : "failed")}: {detail}";
        return new PowerOffResult(success, message);
    }

    public string GetDiagnostics() => $"Last scan:\n{_lastScan}\nLast turn-off: {_lastPowerOff}\n";
}
