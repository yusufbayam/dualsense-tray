using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using DualSenseTray.Core;
using DualSenseTray.UI;
using DualSenseTray.Windows;

namespace DualSenseTray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool demo = args.Contains("--demo");
        using var singleInstance = new Mutex(true, @"Local\DualSenseTray", out bool isFirst);
        StatusPanel.ShowMessage = NativeMethods.RegisterWindowMessage("DualSenseTray.Show");
        if (!isFirst)
        {
            NativeMethods.PostMessage(NativeMethods.HwndBroadcast, StatusPanel.ShowMessage, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => LogError(e.Exception);

        AppSettings.RefreshStartupPath();
        IControllerService service = demo ? new DemoControllerService() : new WindowsControllerService();
        var app = new TrayApp(service);
        if (demo)
            app.OpenPanel();
        Application.Run(app);
        GC.KeepAlive(singleInstance);
    }

    /// <summary>Writes the error to %TEMP%\DualSenseTray.log.</summary>
    public static void LogError(Exception error)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "DualSenseTray.log"),
                $"{DateTime.Now:u} {error}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Nothing useful is left to do when the log itself cannot be written.
        }
    }
}
