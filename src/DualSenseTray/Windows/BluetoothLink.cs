using System;
using System.Runtime.InteropServices;
using static DualSenseTray.Windows.NativeMethods;

namespace DualSenseTray.Windows;

/// <summary>Checks and drops the Bluetooth link to a paired device. The pairing itself is kept.</summary>
internal static class BluetoothLink
{
    /// <summary>
    /// Asks every Bluetooth adapter to drop the link, since only one of them holds it.
    /// Returns 0 when an adapter accepted, or the last Windows error code.
    /// </summary>
    public static int Disconnect(ulong address)
    {
        int result = 0;
        bool accepted = false;
        int adapters = ForEachRadio(radio =>
        {
            ulong target = address;
            if (DeviceIoControl(radio, IoctlBthDisconnectDevice, ref target, sizeof(ulong),
                    IntPtr.Zero, 0, out _, IntPtr.Zero))
                accepted = true;
            else
                result = Marshal.GetLastWin32Error();
        }, out int findError);

        if (accepted)
            return 0;
        return adapters == 0 ? findError : result;
    }

    /// <summary>Returns null when Windows does not know the device.</summary>
    public static bool? IsConnected(ulong address)
    {
        bool? connected = null;
        ForEachRadio(radio =>
        {
            var info = new BluetoothDeviceInfo { Size = Marshal.SizeOf<BluetoothDeviceInfo>(), Address = address };
            if (BluetoothGetDeviceInfo(radio, ref info) == 0)
                connected = connected == true || info.Connected;
        }, out _);
        return connected;
    }

    private static int ForEachRadio(Action<IntPtr> action, out int error)
    {
        error = 0;
        var parameters = new BluetoothFindRadioParams { Size = Marshal.SizeOf<BluetoothFindRadioParams>() };
        IntPtr find = BluetoothFindFirstRadio(ref parameters, out IntPtr radio);
        if (find == IntPtr.Zero)
        {
            error = Marshal.GetLastWin32Error();
            return 0;
        }

        int count = 0;
        try
        {
            do
            {
                count++;
                try
                {
                    action(radio);
                }
                finally
                {
                    CloseHandle(radio);
                }
            }
            while (BluetoothFindNextRadio(find, out radio));
        }
        finally
        {
            BluetoothFindRadioClose(find);
        }
        return count;
    }
}
