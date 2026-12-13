using System.Runtime.InteropServices;

namespace HCSL.Infrastructure.Platform;

/// <summary>Lets the client cover the visible frame without discarding native window styles.</summary>
public static class WindowsBorderlessFrame
{
    private const uint NcCalcSize = 0x0083;
    private const uint GetMinMaxInfo = 0x0024;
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
        if (message == GetMinMaxInfo)
        {
            var result = DefSubclassProc(window, message, wParam, lParam);
            ApplyMaximizedWorkArea(window, lParam);
            return result;
        }
        if (message == NcCalcSize)
        {
            if (IsZoomed(window) && lParam != 0)
            {
                var monitor = MonitorFromWindow(window, 2);
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (monitor != 0 && GetMonitorInfo(monitor, ref info))
                {
                    // A maximized borderless window must use the work rect explicitly: with
                    // extended DWM frame margins, the suggested client rect can start above it.
                    Marshal.StructureToPtr(info.Work, lParam, false);
                }
            }
            // The custom client area owns the title bar in both normal and maximized states.
            return 0;
        }
        if (message == NcDestroy)
            RemoveWindowSubclass(window, FrameProc, id);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private static void ApplyMaximizedWorkArea(nint window, nint address)
    {
        var monitor = MonitorFromWindow(window, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref info)) return;
        var limits = Marshal.PtrToStructure<MinMaxInfo>(address);
        limits.MaxPosition = new Point { X = info.Work.Left - info.Monitor.Left, Y = info.Work.Top - info.Monitor.Top };
        limits.MaxSize = new Point { X = info.Work.Right - info.Work.Left, Y = info.Work.Bottom - info.Work.Top };
        Marshal.StructureToPtr(limits, address, false);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo { public Point Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }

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
    private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
