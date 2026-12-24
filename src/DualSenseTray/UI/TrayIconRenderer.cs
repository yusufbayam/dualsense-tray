using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DualSenseTray.Core;
using DualSenseTray.Windows;

namespace DualSenseTray.UI;

/// <summary>Draws the tray icon: the battery level as a number, with a level bar under it.</summary>
internal static class TrayIconRenderer
{
    public static Bitmap Draw(BatteryReading? battery, int size, Color textColor)
    {
        var bitmap = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int barHeight = Math.Max(3, size / 5);
        var bar = new Rectangle(0, size - barHeight, size, barHeight);
        using (var track = new SolidBrush(Color.FromArgb(110, textColor)))
            g.FillRectangle(track, bar);

        string text = "–";
        if (battery is { Percent: int percent } reading)
        {
            text = percent.ToString();
            bar.Width = Math.Max(1, size * percent / 100);
            using var fill = new SolidBrush(Theme.BatteryColor(reading));
            g.FillRectangle(fill, bar);
        }

        DrawFitted(g, text, new RectangleF(0, 0, size, size - barHeight - 1), textColor);
        return bitmap;
    }

    /// <summary>Stretches the text to fill the area, since every pixel counts at 16 by 16.</summary>
    private static void DrawFitted(Graphics g, string text, RectangleF area, Color color)
    {
        using var path = new GraphicsPath();
        using var family = new FontFamily(GenericFontFamilies.SansSerif);
        using var format = new StringFormat(StringFormat.GenericTypographic);
        path.AddString(text, family, (int)FontStyle.Bold, 100, PointF.Empty, format);

        RectangleF bounds = path.GetBounds();
        // Letting the width shrink more than the height keeps "100" readable.
        float scaleY = text == "–" ? area.Width / 2 / bounds.Width : area.Height / bounds.Height;
        float scaleX = Math.Min(scaleY, area.Width / bounds.Width);
        using var transform = new Matrix();
        transform.Translate(area.X + (area.Width - bounds.Width * scaleX) / 2, area.Y + (area.Height - bounds.Height * scaleY) / 2);
        transform.Scale(scaleX, scaleY);
        transform.Translate(-bounds.X, -bounds.Y);
        path.Transform(transform);

        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    /// <summary>Creates an icon that the caller must release with <see cref="Destroy"/>.</summary>
    public static Icon Create(BatteryReading? battery, int size, Color textColor)
    {
        using Bitmap bitmap = Draw(battery, size, textColor);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// <summary>Icon.FromHandle does not own its handle, so Dispose alone would leak it.</summary>
    public static void Destroy(Icon icon)
    {
        NativeMethods.DestroyIcon(icon.Handle);
        icon.Dispose();
    }
}
