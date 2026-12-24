using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DualSenseTray.Core;
using DualSenseTray.Windows;

namespace DualSenseTray.UI;

/// <summary>Owns the tray icon, its menu and the regular battery checks.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private const int NormalInterval = 30_000;
    // Used after a missed reading, and to group the burst of messages when a device is plugged in.
    private const int RetryInterval = 5_000;
    private const int DeviceChangeDelay = 1_000;

    private readonly IControllerService _service;
    private readonly SemaphoreSlim _serviceLock = new(1, 1);
    private readonly LowBatteryMonitor _lowBattery = new();
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _menu = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly StatusPanel _panel;

    private IReadOnlyList<ControllerStatus> _controllers = [];
    private Icon? _icon;
    private string? _turningOff;
    private bool _refreshing;
    private bool _refreshAgain;

    public TrayApp(IControllerService service)
    {
        _service = service;
        _panel = new StatusPanel(TurnOff);
        _panel.DevicesChanged += () => Schedule(DeviceChangeDelay);
        _panel.ShowRequested += OpenPanel;
        // Creates the window without showing it, so that it receives device messages.
        _ = _panel.Handle;

        _menu.Opening += (_, e) =>
        {
            BuildMenu();
            e.Cancel = false;
        };
        _tray.ContextMenuStrip = _menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            _panel.Toggle();
            if (_panel.Visible)
                Refresh();
        };
        _timer.Tick += (_, _) => Refresh();

        ShowState();
        _tray.Visible = true;
        Refresh();
    }

    public void OpenPanel()
    {
        _panel.Open();
        Refresh();
    }

    private void Schedule(int milliseconds)
    {
        _timer.Stop();
        _timer.Interval = milliseconds;
        _timer.Start();
    }

    private async void Refresh()
    {
        if (_refreshing)
        {
            _refreshAgain = true;
            return;
        }

        _refreshing = true;
        _timer.Stop();
        try
        {
            do
            {
                _refreshAgain = false;
                bool readOverBluetooth = AppSettings.ReadBatteryOverBluetooth;
                _controllers = await UseService(s => s.Scan(readOverBluetooth));
                ShowState();
                WarnOnLowBattery();
            }
            while (_refreshAgain);
        }
        catch (Exception e)
        {
            _tray.Text = "DualSense Tray: could not check controllers";
            Program.LogError(e);
        }
        finally
        {
            _refreshing = false;
            bool missedReading = _controllers.Any(c => c.Battery is null) && AppSettings.ReadBatteryOverBluetooth;
            Schedule(missedReading ? RetryInterval : NormalInterval);
        }
    }

    private async void TurnOff(ControllerStatus controller)
    {
        if (_turningOff is not null)
            return;

        _turningOff = controller.Key;
        _panel.Update(_controllers, _turningOff);
        PowerOffResult result;
        try
        {
            result = await UseService(s => s.PowerOff(controller));
        }
        catch (Exception e)
        {
            Program.LogError(e);
            result = new PowerOffResult(false, e.Message);
        }

        _turningOff = null;
        if (result.Success)
            _controllers = _controllers.Where(c => c.Key != controller.Key).ToList();
        else
            Notify("Could not turn off the controller", result.Message, ToolTipIcon.Warning);
        ShowState();
        Schedule(DeviceChangeDelay);
    }

    /// <summary>Runs one call at a time off the UI thread, because reading a controller can take seconds.</summary>
    private async Task<T> UseService<T>(Func<IControllerService, T> call)
    {
        await _serviceLock.WaitAsync();
        try
        {
            return await Task.Run(() => call(_service));
        }
        finally
        {
            _serviceLock.Release();
        }
    }

    private void ShowState()
    {
        Icon? old = _icon;
        _icon = TrayIconRenderer.Create(
            StatusText.Lowest(_controllers), SystemInformation.SmallIconSize.Width, Theme.TaskbarText);
        _tray.Icon = _icon;
        if (old is not null)
            TrayIconRenderer.Destroy(old);

        _tray.Text = StatusText.Tooltip(_controllers);
        _panel.Update(_controllers, _turningOff);
    }

    private void WarnOnLowBattery()
    {
        // Runs even when warnings are off, so that turning them on does not warn about old news.
        IReadOnlyList<ControllerStatus> due = _lowBattery.Update(_controllers);
        if (!AppSettings.WarnOnLowBattery)
            return;
        foreach (ControllerStatus controller in due)
            Notify($"{controller.Model} battery is low", $"About {controller.Battery?.Percent}% left.", ToolTipIcon.Warning);
    }

    private void Notify(string title, string text, ToolTipIcon icon) => _tray.ShowBalloonTip(5000, title, text, icon);

    private void BuildMenu()
    {
        foreach (ToolStripItem old in _menu.Items.Cast<ToolStripItem>().ToList())
            old.Dispose();
        _menu.Items.Clear();

        foreach (ControllerStatus controller in _controllers)
        {
            string label = $"{controller.Model} ({StatusText.Battery(controller)})";
            _menu.Items.Add(new ToolStripMenuItem(
                controller.CanPowerOff ? $"Turn off {label}" : label, null, (_, _) => TurnOff(controller))
            {
                Enabled = controller.CanPowerOff && _turningOff is null,
            });
        }
        if (_controllers.Count == 0)
            _menu.Items.Add(new ToolStripMenuItem("No DualSense connected") { Enabled = false });

        _menu.Items.Add(new ToolStripSeparator());
        AddToggle("Start with Windows", AppSettings.StartWithWindows, v => AppSettings.StartWithWindows = v);
        AddToggle("Warn when the battery is low", AppSettings.WarnOnLowBattery, v => AppSettings.WarnOnLowBattery = v);
        AddToggle("Read battery over Bluetooth", AppSettings.ReadBatteryOverBluetooth, v =>
        {
            AppSettings.ReadBatteryOverBluetooth = v;
            Refresh();
        }).ToolTipText = "Turn this off if an older game stops seeing the controller, then reconnect the controller.";

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Copy diagnostics", null, (_, _) => CopyDiagnostics());
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private ToolStripMenuItem AddToggle(string text, bool on, Action<bool> set)
    {
        var item = new ToolStripMenuItem(text) { Checked = on };
        item.Click += (_, _) => set(!on);
        _menu.Items.Add(item);
        return item;
    }

    private async void CopyDiagnostics()
    {
        try
        {
            string details = await UseService(s => s.GetDiagnostics());
            Clipboard.SetText($"DualSense Tray {Application.ProductVersion}\n{Environment.OSVersion}\n\n{details}");
            Notify("Diagnostics copied", "Paste them into a bug report. They hold no Bluetooth address.", ToolTipIcon.Info);
        }
        catch (Exception e)
        {
            Program.LogError(e);
            Notify("Could not copy diagnostics", e.Message, ToolTipIcon.Warning);
        }
    }

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _tray.Visible = false;
        base.ExitThreadCore();
    }
}
