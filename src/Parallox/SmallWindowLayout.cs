using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Parallox;

// Pure slot math plus primary-display helpers for the compact right-edge window stack.
internal static class SmallWindowLayout
{
    internal const int LogicalWidth = 400;
    internal const int LogicalHeight = 300;
    internal const int TinyLogicalWidth = 280;
    internal const int TinyLogicalHeight = 210;
    internal const int DefaultNormalWidth = 1024;
    internal const int DefaultNormalHeight = 720;
    internal const int Gap = 10;
    internal const int EdgePadding = 10;
    internal const int SnapMinWidth = 800;
    internal const int SnapMinHeight = 600;
    internal static readonly TimeSpan LaunchGrace = TimeSpan.FromSeconds(8);

    private static double SafeScale(double dpiScale) =>
        double.IsFinite(dpiScale) && dpiScale > 0 ? dpiScale : 1.0;

    private static int ScalePixels(int logical, double dpiScale) =>
        Math.Max(1, (int)Math.Round(logical * SafeScale(dpiScale), MidpointRounding.AwayFromZero));

    internal static Size CompactSize(Rectangle area, double dpiScale) =>
        CompactSize(area, dpiScale, LogicalWidth, LogicalHeight);

    internal static Size CompactSize(Rectangle area, double dpiScale, int logicalWidth, int logicalHeight)
    {
        double scale = SafeScale(dpiScale);
        int width = (int)Math.Round(logicalWidth * scale, MidpointRounding.AwayFromZero);
        int height = (int)Math.Round(logicalHeight * scale, MidpointRounding.AwayFromZero);
        width = Math.Clamp(width, 1, Math.Max(1, area.Width));
        height = Math.Clamp(height, 1, Math.Max(1, area.Height));
        return new Size(width, height);
    }

    internal static Rectangle[] StackSlots(Rectangle area, int count, double dpiScale = 1.0) =>
        StackSlots(area, count, dpiScale, LogicalWidth, LogicalHeight);

    internal static Rectangle[] StackSlots(Rectangle area, int count, double dpiScale, int logicalWidth, int logicalHeight)
    {
        if (count <= 0 || area.Width <= 0 || area.Height <= 0) return [];
        var size = CompactSize(area, dpiScale, logicalWidth, logicalHeight);
        int padding = ScalePixels(EdgePadding, dpiScale);
        int gap = ScalePixels(Gap, dpiScale);
        int slotWidth = Math.Min(size.Width, area.Width);
        int slotHeight = Math.Min(size.Height, area.Height);

        int usable = area.Height - padding * 2;
        int rows = usable >= slotHeight ? 1 + (usable - slotHeight) / (slotHeight + gap) : 1;

        int top = area.Top + padding;
        if (top + slotHeight > area.Bottom) top = area.Bottom - slotHeight;
        if (top < area.Top) top = area.Top;

        int right = area.Right - padding - slotWidth;
        if (right < area.Left) right = area.Right - slotWidth;
        if (right < area.Left) right = area.Left;

        var slots = new Rectangle[count];
        for (int i = 0; i < count; i++)
        {
            int column = i / rows;
            int row = i % rows;
            int x = right - column * (slotWidth + gap);
            if (x < area.Left) x = area.Left;
            int y = top + row * (slotHeight + gap);
            slots[i] = new Rectangle(x, y, slotWidth, slotHeight);
        }
        return slots;
    }

    internal static Rectangle RestoreRect(Rectangle saved, Rectangle area)
    {
        if (saved.Width > 0 && saved.Height > 0 && area.Width > 0 && area.Height > 0)
        {
            int width = Math.Min(saved.Width, area.Width);
            int height = Math.Min(saved.Height, area.Height);
            int x = Math.Clamp(saved.X, area.Left, area.Right - width);
            int y = Math.Clamp(saved.Y, area.Top, area.Bottom - height);
            return new Rectangle(x, y, width, height);
        }
        return Centered(area, DefaultNormalWidth, DefaultNormalHeight);
    }

    internal static Rectangle Centered(Rectangle area, int width, int height)
    {
        int w = Math.Clamp(width, 1, Math.Max(1, area.Width));
        int h = Math.Clamp(height, 1, Math.Max(1, area.Height));
        return new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
    }

    internal static bool ShouldReapply(int width, int height, TimeSpan elapsed) =>
        elapsed >= TimeSpan.Zero && elapsed < LaunchGrace &&
        width >= SnapMinWidth && height >= SnapMinHeight;

    internal static int[] LayoutTargets(IEnumerable<int> ids, Func<int, bool> isSmallWindow, Func<int, bool> isMain) =>
        ids.Where(id => !isSmallWindow(id)).OrderByDescending(id => isMain(id)).ToArray();

    internal static Rectangle PrimaryWorkArea()
    {
        var screen = Screen.PrimaryScreen;
        return screen != null ? screen.WorkingArea : SystemInformation.WorkingArea;
    }

    internal static double PrimaryDpiScale()
    {
        try
        {
            uint dpi = NativeWin32.GetDpiForSystem();
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        catch (EntryPointNotFoundException) { return 1.0; }
    }

    internal static double WindowDpiScale(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return PrimaryDpiScale();
        try
        {
            uint dpi = NativeWin32.GetDpiForWindow(hwnd);
            return dpi > 0 ? dpi / 96.0 : PrimaryDpiScale();
        }
        catch (EntryPointNotFoundException) { return PrimaryDpiScale(); }
    }
}
