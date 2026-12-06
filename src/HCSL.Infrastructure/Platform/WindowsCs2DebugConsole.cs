#if DEBUG
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace HCSL.Infrastructure.Platform;

/// <summary>Runs only in the isolated debug helper process, never on the GUI's console.</summary>
public static class WindowsCs2DebugConsole
{
    public sealed class ClientExitException(int exitCode) : IOException($"CS2 退出码：0x{unchecked((uint)exitCode):X8}")
    {
        public int ExitCode { get; } = exitCode;
    }

    private const uint GenericReadWrite = 0xC0000000;
    private static readonly nint InvalidHandle = new(-1);

    public static string Run(string executable, int port, string map,
        Func<Task<string?>> nextCommand, Action<string> report, string logPath)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        executable = Path.GetFullPath(executable);
        var game = WindowsCs2ClientSource.ResolveGameDirectory(executable);
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(endpoint => endpoint.Port == port))
            throw new IOException($"测试端口 UDP {port} 已被占用。");

        var nativePath = Path.Combine(game, "csgo", "console.log");
        HCSL.Infrastructure.Storage.LocalPaths.RejectLink(Path.GetDirectoryName(nativePath)!);
        HCSL.Infrastructure.Storage.LocalPaths.RejectLink(nativePath);
        if (File.Exists(nativePath)) File.Move(nativePath, logPath + ".previous-native.log");
        using var nativeLog = new NativeConsoleLog(nativePath);
        var command = new StringBuilder($"\"{executable}\" -dedicated -console -condebug -insecure -nomaster -ip 127.0.0.1 -port {port} +sv_lan 1 +game_type 0 +game_mode 1 +map {map}");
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
            string[] previousRows = [];
            var outputProbe = Stopwatch.StartNew();
            var useScreen = false;
            var pendingEchoes = new Queue<(string Command, long Sent)>();
            long? lastUserCommand = null;
            string? pendingUnknown = null;
            long? quietStatus = null;
            bool quietTable = false;
            List<string>? nativeRoster = null;
            void PublishNativeLine(string line)
            {
                if (quietStatus is { } started && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(4))
                {
                    // Native log lines start with MM/dd HH:mm:ss; only suppress the internal status response.
                    var text = line.Length > 15 && line[2] == '/' && line[5] == ' ' ? line[15..] : line;
                    if (text.StartsWith("Server:  Running [", StringComparison.Ordinal)) { quietTable = true; return; }
                    if (quietTable)
                    {
                        if (nativeRoster is { Count: < 128 } && text.StartsWith("[Server] ", StringComparison.Ordinal))
                        {
                            var row = text[9..].Trim();
                            if (nativeRoster.Count > 0 || row == "---------players--------") nativeRoster.Add(row);
                        }
                        if (text == "[Server] #end") { quietStatus = null; quietTable = false; return; }
                        if (text.StartsWith("Client: ", StringComparison.Ordinal) ||
                            text.StartsWith("[EngineServiceManager] ----- Status", StringComparison.Ordinal) ||
                            text.StartsWith("[EngineServiceManager] @ Current", StringComparison.Ordinal) ||
                            System.Text.RegularExpressions.Regex.IsMatch(text, @"^\[Server\]\s+(?:(?:source|hostname|spawn|version|steamid|udp/ip|os/type|players)\s*:|---------|loaded spawngroup\(|id\s+time|\d+\s+)")) return;
                    }
                }
                report(line);
            }
            void PublishConsole()
            {
                while (pendingEchoes.TryPeek(out var sent) && Stopwatch.GetElapsedTime(sent.Sent) >= TimeSpan.FromSeconds(4))
                    pendingEchoes.Dequeue();
                if (useScreen || lastUserCommand is { } last && Stopwatch.GetElapsedTime(last) < TimeSpan.FromSeconds(4))
                    ReadNewScreenRows(PublishScreenRow);
                if (!useScreen)
                {
                    try
                    {
                        var available = nativeLog.Pump(PublishNativeLine);
                        if (available || outputProbe.Elapsed < TimeSpan.FromSeconds(8)) return;
                        report("HCSL: 未收到 CS2 原生日志，改用控制台缓冲区采集。");
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        report("HCSL: 无法读取 CS2 原生日志，改用控制台缓冲区采集。");
                    }
                    useScreen = true;
                    ReadNewScreenRows(PublishScreenRow);
                }
            }

            void PublishScreenRow(string line)
            {
                if (pendingEchoes.TryPeek(out var echo) && string.Equals(line.Trim(), echo.Command.Trim(), StringComparison.Ordinal))
                {
                    pendingEchoes.Dequeue();
                    report(HCSL.Core.ServerConsoleRules.Display(line));
                }
                else if (line.TrimStart().StartsWith("Unknown command ", StringComparison.OrdinalIgnoreCase))
                {
                    if (pendingUnknown is { } command && line.Contains($"'{command}'", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingUnknown = null;
                        report(HCSL.Core.ServerConsoleRules.Display(line));
                    }
                }
                else if (useScreen && line.Length != 0 && !string.Equals(line.Trim(), "status", StringComparison.Ordinal))
                    report(HCSL.Core.ServerConsoleRules.Display(line));
            }

            void ReadNewScreenRows(Action<string> observe)
            {
                if (!GetConsoleScreenBufferInfo(output, out var info)) throw NativeError("无法读取 CS2 控制台位置");
                // The cursor row may still be written to; publish only complete rows.
                var width = (int)info.Size.X;
                var end = (int)info.Cursor.Y;
                if (width <= 0 || end <= 0) return;
                var first = Math.Max(0, end - Math.Min(512, 159999 / width));
                var length = (end - first) * width;
                if (length <= 0) return;
                var buffer = new StringBuilder(length + 1);
                if (!ReadConsoleOutputCharacter(output, buffer, (uint)length, first << 16, out var count))
                    throw NativeError("无法读取 CS2 控制台输出");
                var text = buffer.ToString();
                var rows = Enumerable.Range(0, Math.Min(text.Length, (int)count) / width)
                    .Select(row => text.Substring(row * width, width).TrimEnd(' ', '\0')).ToArray();
                var overlap = Math.Min(previousRows.Length, rows.Length);
                while (overlap > 0 && !previousRows.AsSpan(previousRows.Length - overlap).SequenceEqual(rows.AsSpan(0, overlap)))
                    overlap--;
                foreach (var line in rows.Skip(overlap)) observe(line);
                previousRows = rows;
            }

            if (!WaitForText(process, output, "ss_loading -> ss_active", TimeSpan.FromSeconds(60), observe: PublishConsole))
                throw new IOException("CS2 未在 60 秒内进入地图就绪状态。");
            CheckStatus();
            report("HCSL_CLIENT_READY");
            while (true)
            {
                var pending = nextCommand();
                while (!pending.Wait(150))
                {
                    if (process.HasExited) throw new ClientExitException(process.ExitCode == 0 ? 1 : process.ExitCode);
                    PublishConsole();
                }
                var request = pending.GetAwaiter().GetResult();
                if (request is null or "quit") break;
                if (request.StartsWith("\u001fplayers:", StringComparison.Ordinal) && Guid.TryParse(request[9..], out var queryId))
                {
                    var marker = "hcsl" + queryId.ToString("N");
                    Send(input, "echo " + marker);
                    var table = new List<string>();
                    if (WaitForText(process, output, marker, TimeSpan.FromSeconds(1), observe: PublishConsole))
                    {
                        ReadNewScreenRows(PublishScreenRow);
                        quietStatus = Stopwatch.GetTimestamp();
                        quietTable = false;
                        nativeRoster = [];
                        Send(input, "status");
                        var wait = Stopwatch.StartNew();
                        while (!process.HasExited && wait.Elapsed < TimeSpan.FromSeconds(2))
                        {
                            ReadNewScreenRows(row =>
                            {
                                var text = row.Trim();
                                if (table.Count == 0 && text != "---------players--------") return;
                                if (table.Count < 128 && (table.Count == 0 || table[^1] != "#end")) table.Add(text);
                            });
                            if (!useScreen) nativeLog.Pump(PublishNativeLine);
                            if (nativeRoster is { Count: > 0 } && nativeRoster[^1] == "#end")
                            {
                                table = nativeRoster;
                                break;
                            }
                            if (table.Count > 0 && table[^1] == "#end") break;
                            Thread.Sleep(100);
                        }
                    }
                    nativeRoster = null;
                    var payload = table.Count > 0 && table[^1] == "#end"
                        ? Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join('\n', table))) : "";
                    report($"\u001fplayers:{queryId:D}:{payload}");
                    continue;
                }
                try { HCSL.Core.ServerConsoleRules.Validate(request); }
                catch (HCSL.Core.ServerException error) { report(error.Message); continue; }
                PublishConsole();
                quietStatus = null;
                quietTable = false;
                if (!useScreen && pendingEchoes.Count == 0) ReadNewScreenRows(_ => { });
                Send(input, request);
                var sentAt = Stopwatch.GetTimestamp();
                lastUserCommand = sentAt;
                pendingUnknown = request.TrimStart().Split([' ', '\t', ';'], 2)[0];
                pendingEchoes.Enqueue((request, sentAt));
            }
            Send(input, "quit");
            var shutdown = Stopwatch.StartNew();
            while (shutdown.Elapsed < TimeSpan.FromSeconds(12) && !process.WaitForExit(150))
            {
                try { PublishConsole(); }
                catch (IOException) when (process.HasExited) { break; }
            }
            if (!process.HasExited) throw new IOException("CS2 未响应 quit；运行进程将被清理。");
            if (!useScreen)
            {
                try { nativeLog.Pump(PublishNativeLine, flush: true); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { report("HCSL: 无法读取 CS2 停服日志的最后一段。"); }
            }
            if (!GetExitCodeProcess(child.Process, out var exit)) throw NativeError("无法读取 CS2 退出码");
            if (exit != 0) throw new ClientExitException(unchecked((int)exit));
            return $"测试通过：{map} 已就绪，status 返回 127.0.0.1:{port}，quit 正常退出。";

            void CheckStatus()
            {
                var marker = "hcsl" + Guid.NewGuid().ToString("N")[..6];
                Send(input, "echo " + marker);
                var receivedMarker = WaitForText(process, output, marker, TimeSpan.FromSeconds(4), observe: PublishConsole);
                Send(input, "status");
                var receivedStatus = receivedMarker && WaitForText(process, output,
                    $"Server:  Running [127.0.0.1:{port}]", TimeSpan.FromSeconds(8), marker, PublishConsole);
                File.WriteAllText(logPath, ReadScreen(output));
                if (!receivedStatus) throw new IOException("CS2 已加载地图，但没有返回新的 status；请查看测试目录中的 console.log。");
            }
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

    private sealed class NativeConsoleLog(string path) : IDisposable
    {
        private StreamReader? reader;
        private readonly StringBuilder line = new();
        private readonly char[] buffer = new char[4096];
        private bool hasOutput;
        private bool truncated;

        internal bool Pump(Action<string> report, bool flush = false)
        {
            if (reader is null)
            {
                if (!File.Exists(path)) return false;
                HCSL.Infrastructure.Storage.LocalPaths.RejectLink(path);
                reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete));
            }
            for (int blocks = 0, count; (flush || blocks < 64) && (count = reader.Read(buffer, 0, buffer.Length)) > 0; blocks++)
            {
                for (var i = 0; i < count; i++)
                {
                    var character = buffer[i];
                    if (character == '\n')
                    {
                        Emit();
                    }
                    else if (!char.IsControl(character) || character == '\t')
                    {
                        if (line.Length < 2048) line.Append(character);
                        else truncated = true;
                    }
                }
            }
            if (flush && line.Length > 0) Emit();
            return hasOutput;

            void Emit()
            {
                if (line.Length > 0)
                {
                    report(line.ToString() + (truncated ? " [truncated]" : ""));
                    hasOutput = true;
                }
                line.Clear();
                truncated = false;
            }
        }

        public void Dispose() => reader?.Dispose();
    }

    private static nint OpenConsole(string name)
    {
        var handle = CreateFile(name, GenericReadWrite, 3, 0, 3, 0, 0);
        return handle != InvalidHandle ? handle : throw NativeError($"无法打开 {name}");
    }

    private static string ReadScreen(nint output)
    {
        var screen = new StringBuilder(160000);
        if (!ReadConsoleOutputCharacter(output, screen, 159999, 0, out _)) throw NativeError("无法读取 CS2 的控制台");
        return screen.ToString();
    }

    private static bool WaitForText(Process process, nint output, string text, TimeSpan timeout, string? after = null, Action? observe = null)
    {
        var deadline = Stopwatch.StartNew();
        while (!process.HasExited && deadline.Elapsed < timeout)
        {
            observe?.Invoke();
            var screen = ReadScreen(output);
            var index = after is null ? 0 : screen.IndexOf(after, StringComparison.Ordinal);
            if (index >= 0 && screen.AsSpan(index).Contains(text, StringComparison.Ordinal)) return true;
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
    private struct Coordinate { public short X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenBufferInfo
    {
        public Coordinate Size, Cursor;
        public ushort Attributes;
        public short Left, Top, Right, Bottom;
        public Coordinate MaximumWindowSize;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleScreenBufferInfo(nint output, out ScreenBufferInfo info);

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
