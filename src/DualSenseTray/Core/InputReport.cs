namespace DualSenseTray.Core;

public enum Transport
{
    Usb,
    Bluetooth,
}

public enum ReportKind
{
    /// <summary>Not a report we understand, or a corrupted one.</summary>
    Unrecognized,

    /// <summary>The short Bluetooth report. It holds buttons and sticks, but no battery level.</summary>
    Basic,

    /// <summary>A full report that includes the battery level.</summary>
    Full,
}

/// <summary>Parses DualSense HID input reports.</summary>
public static class InputReport
{
    public const int UsbLength = 64;
    public const int BluetoothLength = 78;

    private const byte UsbReportId = 0x01;
    private const byte BluetoothBasicReportId = 0x01;
    private const byte BluetoothFullReportId = 0x31;

    // The battery byte is 52 bytes into the shared payload. The payload follows a one-byte
    // header over USB (report id) and a two-byte header over Bluetooth (report id, sequence).
    private const int UsbBatteryOffset = 1 + 52;
    private const int BluetoothBatteryOffset = 2 + 52;

    private const byte BluetoothInputCrcSeed = 0xA1;

    public static ReportKind Parse(byte[] report, int length, Transport transport, out BatteryReading battery)
    {
        battery = default;
        if (length < 1 || length > report.Length)
            return ReportKind.Unrecognized;

        if (transport == Transport.Usb)
        {
            if (report[0] != UsbReportId || length < UsbLength)
                return ReportKind.Unrecognized;

            battery = BatteryReading.FromStatusByte(report[UsbBatteryOffset]);
            return ReportKind.Full;
        }

        // Windows can pad the short report, so its id decides, not its length.
        if (report[0] == BluetoothBasicReportId)
            return ReportKind.Basic;

        if (report[0] != BluetoothFullReportId || length < BluetoothLength || !HasValidCrc(report))
            return ReportKind.Unrecognized;

        battery = BatteryReading.FromStatusByte(report[BluetoothBatteryOffset]);
        return ReportKind.Full;
    }

    private static bool HasValidCrc(byte[] report)
    {
        const int crcOffset = BluetoothLength - 4;
        uint expected = (uint)(report[crcOffset]
            | report[crcOffset + 1] << 8
            | report[crcOffset + 2] << 16
            | report[crcOffset + 3] << 24);
        return Crc32(BluetoothInputCrcSeed, report, crcOffset) == expected;
    }

    /// <summary>Standard CRC-32 over the seed byte followed by the first <paramref name="count"/> bytes.</summary>
    public static uint Crc32(byte seed, byte[] data, int count)
    {
        uint crc = Update(0xFFFFFFFF, seed);
        for (int i = 0; i < count; i++)
            crc = Update(crc, data[i]);
        return ~crc;

        static uint Update(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            return crc;
        }
    }
}
