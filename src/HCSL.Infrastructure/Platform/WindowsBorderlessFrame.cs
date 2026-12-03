using System.Runtime.InteropServices;

namespace HCSL.Infrastructure.Platform;

/// <summary>Lets the client cover the visible frame without discarding native window styles.</summary>
public static class WindowsBorderlessFrame
{
    private const uint NcCalcSize = 0x0083;
    private const uint NcDestroy = 0x0082;
    private const uint FrameChangedWithoutMoving = 0x0037;
    private static readonly SubclassProc FrameProc = HandleMessage;

    public static double? GetTitleBarHeight(nint window)
    {
        if (!OperatingSystem.IsWindows() || window == 0) return null;
        var dpi = GetDpiForWindow(window);
        if (dpi == 0) return null;
        const int caption = 4, sizingFrameY = 33, paddedBorder = 92;
        var pixels = GetSystemMetricsForDpi(caption, dpi) + GetSystemMetricsForDpi(sizingFrameY, dpi)
            + GetSystemMetricsForDpi(paddedBorder, dpi);
        return pixels > 0 ? pixels * 96d / dpi : null;
    }

    public static bool TryAttach(nint window)
    {
        if (!OperatingSystem.IsWindows() || window == 0 || !SetWindowSubclass(window, FrameProc, 1, 0))
            return false;

        var margins = new Margins { Left = 1, Right = 1, Top = 1, Bottom = 1 };
        if (DwmExtendFrameIntoClientArea(window, ref margins) >= 0 &&
            SetWindowPos(window, 0, 0, 0, 0, 0, FrameChangedWithoutMoving))
            return true;

        RemoveWindowSubclass(window, FrameProc, 1);
        margins = default;
        DwmExtendFrameIntoClientArea(window, ref margins);
        SetWindowPos(window, 0, 0, 0, 0, 0, FrameChangedWithoutMoving);
        return false;
    }

    private static nint HandleMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        // Preserve the platform's maximized layout so it can respect the monitor work area.
        if (message == NcCalcSize && !IsZoomed(window))
            return 0;
        if (message == NcDestroy)
            RemoveWindowSubclass(window, FrameProc, id);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins { public int Left, Right, Top, Bottom; }

    private delegate nint SubclassProc(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint window, SubclassProc callback, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProc callback, nuint id);
    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(nint window, ref Margins margins);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
