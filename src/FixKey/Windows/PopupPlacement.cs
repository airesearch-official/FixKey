using System.Runtime.InteropServices;
using System.Windows.Interop;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal static class PopupPlacement
{
    // Keep monitor origins and the caret in physical pixels. Scale only sizes and gaps.
    internal static Rectangle Calculate(Point anchor, Rectangle area, double width, double height, uint dpi)
    {
        int Scale(double value) => (int)Math.Ceiling(value * dpi / 96d);
        int w = Math.Min(area.Width, Scale(width));
        int h = Math.Min(area.Height, Scale(height));
        int gap = Scale(5);
        int below = anchor.Y + gap;
        int above = anchor.Y - gap - h;
        int y = below + h <= area.Bottom ? below : above;
        return new Rectangle(Math.Clamp(anchor.X - Scale(14), area.Left, area.Right - w),
            Math.Clamp(y, area.Top, area.Bottom - h), w, h);
    }

    internal static void Position(System.Windows.Window window, Point anchor, double width, double height)
    {
        var monitor = MonitorFromPoint(anchor, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0)
            throw new SessionError("Cannot determine screen bounds.");
        var work = info.Work;
        var area = Rectangle.FromLTRB(work.Left, work.Top, work.Right, work.Bottom);
        var bounds = Calculate(anchor, area, width, height, dpi);
        window.Width = Math.Min(width, bounds.Width * 96d / dpi);
        window.Height = Math.Min(height, bounds.Height * 96d / dpi);
        var handle = new WindowInteropHelper(window).EnsureHandle();
        if (!SetWindowPos(handle, -1, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x10))
            throw new SessionError("Cannot position the FixKey popup.");
    }
}
