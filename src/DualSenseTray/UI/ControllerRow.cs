using System;
using System.Drawing;
using System.Windows.Forms;
using DualSenseTray.Core;

namespace DualSenseTray.UI;

/// <summary>One controller in the panel: name, level, bar and the turn-off button.</summary>
internal sealed class ControllerRow : Panel
{
    private readonly ControllerStatus _controller;
    private readonly Theme _theme;
    private readonly Rectangle _bar;

    public ControllerRow(ControllerStatus controller, Theme theme, float scale, bool busy, Action<ControllerStatus> powerOff)
    {
        _controller = controller;
        _theme = theme;
        int Px(int value) => (int)Math.Round(value * scale);

        Size = new Size(Px(320), Px(84));
        BackColor = theme.Background;
        DoubleBuffered = true;
        _bar = new Rectangle(Px(16), Px(66), Px(176), Px(6));

        string link = controller.Transport == Transport.Bluetooth ? "Bluetooth" : "USB";
        Controls.Add(new Label
        {
            Text = $"{controller.Model} · {link}",
            ForeColor = theme.SubtleText,
            Location = new Point(Px(13), Px(10)),
            Size = new Size(Px(190), Px(18)),
        });

        bool hasLevel = controller.Battery?.Percent is not null;
        Controls.Add(new Label
        {
            Text = StatusText.Battery(controller),
            ForeColor = theme.Text,
            Font = new Font("Segoe UI", hasLevel ? 13f : 9f),
            Location = new Point(Px(13), Px(29)),
            Size = new Size(Px(190), Px(34)),
        });

        if (controller.CanPowerOff)
        {
            var button = new Button
            {
                Text = busy ? "Turning off…" : "Turn off",
                AccessibleName = $"Turn off {controller.Model}",
                Enabled = !busy,
                FlatStyle = FlatStyle.Flat,
                BackColor = theme.Button,
                ForeColor = theme.Text,
                Location = new Point(Px(210), Px(27)),
                Size = new Size(Px(96), Px(32)),
            };
            button.FlatAppearance.BorderColor = theme.Border;
            button.FlatAppearance.MouseOverBackColor = theme.ButtonHover;
            button.Click += (_, _) => powerOff(controller);
            Controls.Add(button);
        }
        else
        {
            Controls.Add(new Label
            {
                Text = "Unplug to\nturn off",
                ForeColor = theme.SubtleText,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(Px(210), Px(24)),
                Size = new Size(Px(96), Px(38)),
            });
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_controller.Battery is not { Percent: int percent } battery)
            return;

        using var track = new SolidBrush(_theme.Track);
        using var fill = new SolidBrush(Theme.BatteryColor(battery));
        e.Graphics.FillRectangle(track, _bar);
        e.Graphics.FillRectangle(fill, _bar.X, _bar.Y, _bar.Width * percent / 100, _bar.Height);
    }
}
