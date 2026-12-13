using System.Runtime.InteropServices;
using HCSL.Infrastructure.Platform;

namespace HCSL.ServerTests;

internal static class WindowsFrameTests
{
    internal static void Run()
    {
        if (!OperatingSystem.IsWindows()) return;
        const uint overlappedWindow = 0x00CF0000;
        var window = CreateWindowExW(0, "STATIC", "HCSL frame verification", overlappedWindow,
            120, 120, 640, 480, 0, 0, 0, 0);
        if (window == 0) throw new Exception("Could not create native frame verification window.");
        try
        {
            if (!WindowsBorderlessFrame.TryAttach(window)) throw new Exception("Could not attach borderless frame.");
            for (var cycle = 0; cycle < 2; cycle++)
            {
                ShowWindow(window, 3); // SW_MAXIMIZE; messages run synchronously on this thread.
                var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (!GetMonitorInfoW(MonitorFromWindow(window, 2), ref monitor))
                    throw new Exception("Could not read monitor work area.");
                if (!GetClientRect(window, out var client)) throw new Exception("Could not read client rect.");
                var origin = new Point();
                ClientToScreen(window, ref origin);
                if (origin.X != monitor.Work.Left || origin.Y != monitor.Work.Top
                    || origin.X + client.Right != monitor.Work.Right || origin.Y + client.Bottom != monitor.Work.Bottom)
                    throw new Exception($"Maximized client exceeds work area: origin={origin.X},{origin.Y}, size={client.Right},{client.Bottom}; work={monitor.Work.Left},{monitor.Work.Top},{monitor.Work.Right},{monitor.Work.Bottom}.");

                // Exercise oversized proposed client rectangles on every edge. This does not depend
                // on which edge currently hosts the taskbar or the monitor's screen coordinates.
                var proposed = monitor.Work;
                proposed.Left -= 12; proposed.Top -= 12; proposed.Right += 12; proposed.Bottom += 12;
                var buffer = Marshal.AllocHGlobal(Marshal.SizeOf<Rect>());
                try
                {
                    Marshal.StructureToPtr(proposed, buffer, false);
                    SendMessageW(window, 0x0083, 0, buffer);
                    var actual = Marshal.PtrToStructure<Rect>(buffer);
                    if (!actual.Equals(monitor.Work)) throw new Exception("Maximized NCCALCSIZE must use the work rectangle on every edge.");
                }
                finally { Marshal.FreeHGlobal(buffer); }
                ShowWindow(window, 9); // SW_RESTORE
            }
        }
        finally { DestroyWindow(window); }
        Console.WriteLine("PASS windows-frame.maximize-client-within-work-area");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);
}
