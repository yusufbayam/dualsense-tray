using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DualSenseTray.Core;
using DualSenseTray.Windows;

namespace DualSenseTray.UI;

/// <summary>The small window above the tray. It hides itself when the user clicks elsewhere.</summary>
internal sealed class StatusPanel : Form
{
    private readonly Action<ControllerStatus> _powerOff;
    private readonly float _scale;
    private Theme _theme = Theme.ForApps;
    private DateTime _hiddenAt;

    public StatusPanel(Action<ControllerStatus> powerOff)
    {
        _powerOff = powerOff;
        using (Graphics g = CreateGraphics())
            _scale = g.DpiX / 96f;

        AutoScaleMode = AutoScaleMode.None;
        Text = "DualSense Tray";
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
    }

    /// <summary>Raised when a device was plugged in or removed.</summary>
    public event Action? DevicesChanged;

    /// <summary>Raised when a second copy of the app was started.</summary>
    public event Action? ShowRequested;

    public static int ShowMessage { get; set; }

    public void Update(IReadOnlyList<ControllerStatus> controllers, string? turningOff)
    {
        _theme = Theme.ForApps;
        BackColor = _theme.Background;

        SuspendLayout();
        foreach (Control old in Controls.Cast<Control>().ToList())
            old.Dispose();

        int top = 1;
        foreach (ControllerStatus controller in controllers)
        {
            var row = new ControllerRow(controller, _theme, _scale, controller.Key == turningOff, _powerOff)
            {
                Location = new Point(1, top),
            };
            Controls.Add(row);
            top += row.Height;
        }

        int width = (int)Math.Round(320 * _scale);
        if (controllers.Count == 0)
        {
            var empty = new Label
            {
                Text = "No DualSense connected.\nPress the PS button to connect a paired one.",
                ForeColor = _theme.SubtleText,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(1, 1),
                Size = new Size(width, (int)Math.Round(76 * _scale)),
            };
            Controls.Add(empty);
            top += empty.Height;
        }

        Size = new Size(width + 2, top + 1);
        ResumeLayout();
        if (Visible)
            MoveToTray();
        Invalidate();
    }

    public void Toggle()
    {
        // Clicking the tray icon first takes the focus away, which already hid the panel.
        if (Visible || DateTime.UtcNow - _hiddenAt < TimeSpan.FromMilliseconds(300))
            Hide();
        else
            Open();
    }

    public void Open()
    {
        MoveToTray();
        Show();
        Activate();
    }

    private void MoveToTray()
    {
        Screen screen = Screen.PrimaryScreen;
        Rectangle area = screen.WorkingArea;
        int gap = (int)Math.Round(8 * _scale);
        // The tray sits at the right or the bottom, except when the taskbar is on the left or on top.
        bool taskbarOnLeft = area.Left > screen.Bounds.Left;
        bool taskbarOnTop = area.Top > screen.Bounds.Top;
        Location = new Point(
            taskbarOnLeft ? area.Left + gap : area.Right - Width - gap,
            taskbarOnTop ? area.Top + gap : area.Bottom - Height - gap);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        _hiddenAt = DateTime.UtcNow;
        Hide();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
            Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Alt+F4 closes the panel, not the app.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(_theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WmDeviceChange)
            DevicesChanged?.Invoke();
        else if (ShowMessage != 0 && m.Msg == ShowMessage)
            ShowRequested?.Invoke();
        base.WndProc(ref m);
    }
}
