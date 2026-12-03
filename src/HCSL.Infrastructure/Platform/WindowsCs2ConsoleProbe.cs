#if DEBUG
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace HCSL.Infrastructure.Platform;

/// <summary>Runs only in the isolated debug helper process, never on the GUI's console.</summary>
public static class WindowsCs2ConsoleProbe
{
    private const int Port = 27025;
    private const uint GenericReadWrite = 0xC0000000;
    private static readonly nint InvalidHandle = new(-1);

    internal static string ResolveGameDirectory(string executable)
    {
        executable = Path.GetFullPath(executable);
        var win64 = Directory.GetParent(executable);
        var game = win64?.Parent?.Parent;
        if (!File.Exists(executable) || !Path.GetFileName(executable).Equals("cs2.exe", StringComparison.OrdinalIgnoreCase) ||
            win64?.Name != "win64" || win64.Parent?.Name != "bin" || game?.Name != "game")
            throw new IOException("请选择 Steam 安装中的 game/bin/win64/cs2.exe。");
        return game.FullName;
    }

    public static string Run(string executable)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        executable = Path.GetFullPath(executable);
        var game = ResolveGameDirectory(executable);
        var running = Process.GetProcessesByName("cs2");
        try
        {
            if (running.Length != 0) throw new IOException("请先退出已运行的 CS2，再启动测试。");
        }
        finally { foreach (var existing in running) existing.Dispose(); }
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(endpoint => endpoint.Port == Port))
            throw new IOException($"测试端口 UDP {Port} 已被占用。");

        var command = new StringBuilder($"\"{executable}\" -dedicated -console -insecure -nomaster -ip 127.0.0.1 -port {Port} +map de_dust2");
        var startup = new Startup { Size = Marshal.SizeOf<Startup>(), Flags = 1, Show = 0 }; // STARTF_USESHOWWINDOW / SW_HIDE
        if (!CreateProcess(executable, command, 0, 0, false, 0x10, 0, game, ref startup, out var child))
            throw NativeError("无法启动 CS2");
        CloseHandle(child.Thread);
        using var process = Process.GetProcessById(child.ProcessId);
        nint input = 0, output = 0;
        try
        {
            FreeConsole();
            var deadline = Stopwatch.StartNew();
            while (!AttachConsole((uint)child.ProcessId))
            {
                if (process.HasExited || deadline.Elapsed >= TimeSpan.FromSeconds(10)) throw NativeError("无法连接 CS2 的控制台");
                Thread.Sleep(100);
            }
            var consoleWindow = GetConsoleWindow();
            if (consoleWindow != 0 && IsWindowVisible(consoleWindow))
            {
                ShowWindow(consoleWindow, 0);
                if (IsWindowVisible(consoleWindow)) throw new IOException("无法隐藏 CS2 的控制台。");
            }
            input = OpenConsole("CONIN$");
            output = OpenConsole("CONOUT$");
            if (!WaitForText(process, output, "ss_loading -> ss_active", TimeSpan.FromSeconds(60)))
                throw new IOException("CS2 未在 60 秒内进入地图就绪状态。");
            Send(input, "status");
            if (!WaitForText(process, output, $"Server:  Running [127.0.0.1:{Port}]", TimeSpan.FromSeconds(8)))
                throw new IOException("CS2 已加载地图，但没有返回 status。");
            Send(input, "quit");
            if (!process.WaitForExit(12000) || !GetExitCodeProcess(child.Process, out var exit) || exit != 0)
                throw new IOException("CS2 未正常退出；测试进程将被清理。");
            return $"测试通过：de_dust2 已就绪，status 返回 127.0.0.1:{Port}，quit 正常退出。";
        }
        finally
        {
            try
            {
                if (!process.HasExited)
                {
                    try { process.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) when (process.HasExited) { }
                    process.WaitForExit(5000);
                }
            }
            finally
            {
                if (input != 0 && input != InvalidHandle) CloseHandle(input);
                if (output != 0 && output != InvalidHandle) CloseHandle(output);
                FreeConsole();
                CloseHandle(child.Process);
            }
        }
    }

    private static nint OpenConsole(string name)
    {
        var handle = CreateFile(name, GenericReadWrite, 3, 0, 3, 0, 0);
        return handle != InvalidHandle ? handle : throw NativeError($"无法打开 {name}");
    }

    private static bool WaitForText(Process process, nint output, string text, TimeSpan timeout)
    {
        var deadline = Stopwatch.StartNew();
        var screen = new StringBuilder(160000);
        while (!process.HasExited && deadline.Elapsed < timeout)
        {
            screen.Clear();
            if (!ReadConsoleOutputCharacter(output, screen, 159999, 0, out _)) throw NativeError("无法读取 CS2 的控制台");
            if (screen.ToString().Contains(text, StringComparison.Ordinal)) return true;
            Thread.Sleep(150);
        }
        return false;
    }

    private static void Send(nint input, string command)
    {
        var text = command + "\r";
        var records = new KeyInput[text.Length * 2];
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var key = new KeyInput { Type = 1, Down = 1, Repeat = 1, Key = (ushort)(c == '\r' ? 13 : char.ToUpperInvariant(c)), Character = c };
            records[i * 2] = key;
            key.Down = 0;
            records[i * 2 + 1] = key;
        }
        if (!WriteConsoleInput(input, records, (uint)records.Length, out var written) || written != records.Length)
            throw NativeError("无法向 CS2 写入控制台命令");
    }

    private static IOException NativeError(string message) => new($"{message}（Win32 {Marshal.GetLastWin32Error()}）。");

    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public uint X, Y, XSize, YSize, XCount, YCount, Fill, Flags;
        public ushort Show, ReservedSize;
        public nint Reserved2, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public nint Process, Thread; public int ProcessId, ThreadId; }

    [StructLayout(LayoutKind.Explicit, Size = 20)]
    private struct KeyInput
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(4)] public int Down;
        [FieldOffset(8)] public ushort Repeat;
        [FieldOffset(10)] public ushort Key;
        [FieldOffset(14)] public ushort Character;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string app, StringBuilder command, nint processAttributes, nint threadAttributes,
        bool inherit, uint flags, nint environment, string directory, ref Startup startup, out ProcessInfo info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateFile(string name, uint access, uint share, nint attributes, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AttachConsole(uint pid);
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [DllImport("kernel32.dll")] private static extern nint GetConsoleWindow();
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(nint handle, out uint code);
    [DllImport("kernel32.dll", EntryPoint = "WriteConsoleInputW", SetLastError = true)]
    private static extern bool WriteConsoleInput(nint handle, KeyInput[] records, uint count, out uint written);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ReadConsoleOutputCharacter(nint handle, StringBuilder text, uint size, int origin, out uint read);
}
#endif
