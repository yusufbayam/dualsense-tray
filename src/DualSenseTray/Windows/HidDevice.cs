using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using static DualSenseTray.Windows.NativeMethods;

namespace DualSenseTray.Windows;

/// <summary>A HID device opened for reading, shared with games and other apps.</summary>
internal sealed class HidDevice : IDisposable
{
    private readonly SafeFileHandle _handle;

    private HidDevice(SafeFileHandle handle, HidpCaps caps)
    {
        _handle = handle;
        InputReportLength = caps.InputReportByteLength;
        FeatureReportLength = caps.FeatureReportByteLength;
    }

    public int InputReportLength { get; }

    public int FeatureReportLength { get; }

    public static List<string> ListPaths()
    {
        var paths = new List<string>();
        HidD_GetHidGuid(out Guid hidGuid);
        IntPtr set = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == InvalidHandle)
            return paths;

        try
        {
            var data = new SpDeviceInterfaceData { Size = Marshal.SizeOf<SpDeviceInterfaceData>() };
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref data); i++)
            {
                if (GetPath(set, ref data) is { } path)
                    paths.Add(path);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return paths;
    }

    private static string? GetPath(IntPtr set, ref SpDeviceInterfaceData data)
    {
        SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int size, IntPtr.Zero);
        if (size <= 4)
            return null;

        IntPtr detail = Marshal.AllocHGlobal(size);
        try
        {
            // cbSize covers the fixed part of the structure, which Windows pads to 8 bytes on 64-bit.
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
            return SetupDiGetDeviceInterfaceDetail(set, ref data, detail, size, out _, IntPtr.Zero)
                ? Marshal.PtrToStringUni(detail + 4)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(detail);
        }
    }

    /// <summary>
    /// Returns null and sets <paramref name="error"/> to the Windows error code on failure.
    /// Without <paramref name="forReading"/> only the device's details are available,
    /// which works even while another app holds the device exclusively.
    /// </summary>
    public static HidDevice? Open(string path, bool forReading, out int error)
    {
        SafeFileHandle handle = CreateFile(
            path, forReading ? GenericRead : 0, FileShareReadWrite, IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            error = Marshal.GetLastWin32Error();
            handle.Dispose();
            return null;
        }

        if (!HidD_GetPreparsedData(handle, out IntPtr preparsed))
        {
            error = Marshal.GetLastWin32Error();
            handle.Dispose();
            return null;
        }

        int status = HidP_GetCaps(preparsed, out HidpCaps caps);
        HidD_FreePreparsedData(preparsed);
        if (status != HidpStatusSuccess)
        {
            error = status;
            handle.Dispose();
            return null;
        }

        error = 0;
        return new HidDevice(handle, caps);
    }

    public string? GetSerialNumber()
    {
        var buffer = new StringBuilder(127);
        return HidD_GetSerialNumberString(_handle, buffer, 126 * sizeof(char)) ? buffer.ToString() : null;
    }

    public byte[]? GetFeatureReport(byte id, out int error)
    {
        var buffer = new byte[Math.Max(FeatureReportLength, 64)];
        buffer[0] = id;
        bool ok = HidD_GetFeature(_handle, buffer, buffer.Length);
        error = ok ? 0 : Marshal.GetLastWin32Error();
        return ok ? buffer : null;
    }

    /// <summary>
    /// Reads input reports until <paramref name="accept"/> returns true or the time is up.
    /// Returns 0, or the Windows error code that stopped the reading.
    /// </summary>
    public int ReadUntil(TimeSpan timeout, Func<byte[], int, bool> accept)
    {
        var clock = Stopwatch.StartNew();
        var report = new byte[InputReportLength];
        using var ready = new ManualResetEvent(false);
        // Windows writes to both blocks while a read is pending, so they live outside the managed heap.
        IntPtr buffer = Marshal.AllocHGlobal(InputReportLength);
        IntPtr overlapped = Marshal.AllocHGlobal(Marshal.SizeOf<NativeOverlapped>());
        try
        {
            while (clock.Elapsed < timeout)
            {
                int error = ReadOnce(buffer, overlapped, ready, timeout - clock.Elapsed, out int length);
                if (error != 0)
                    return error;
                if (length == 0)
                    continue;

                Marshal.Copy(buffer, report, 0, length);
                if (accept(report, length))
                    break;
            }
            return 0;
        }
        finally
        {
            Marshal.FreeHGlobal(overlapped);
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Reads one report. A length of 0 with no error means that none arrived in time.</summary>
    private int ReadOnce(IntPtr buffer, IntPtr overlapped, ManualResetEvent ready, TimeSpan timeout, out int length)
    {
        ready.Reset();
        var request = new NativeOverlapped { EventHandle = ready.SafeWaitHandle.DangerousGetHandle() };
        Marshal.StructureToPtr(request, overlapped, false);

        length = 0;
        if (!ReadFile(_handle, buffer, InputReportLength, IntPtr.Zero, overlapped))
        {
            int error = Marshal.GetLastWin32Error();
            if (error != ErrorIoPending)
                return error;
        }

        bool timedOut = !ready.WaitOne(Math.Max(0, (int)timeout.TotalMilliseconds));
        if (timedOut)
            CancelIoEx(_handle, overlapped);

        // Waits for a cancelled read to finish too, because the memory must not be freed before that.
        if (GetOverlappedResult(_handle, overlapped, out length, wait: true))
            return 0;

        length = 0;
        return timedOut ? 0 : Marshal.GetLastWin32Error();
    }

    public void Dispose() => _handle.Dispose();
}
