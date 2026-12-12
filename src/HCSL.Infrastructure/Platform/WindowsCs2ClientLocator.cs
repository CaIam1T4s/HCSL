using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HCSL.Infrastructure.Platform;

public static class WindowsCs2ClientLocator
{
    public static bool IsSameVolume(string runtimeRoot, string executable)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(runtimeRoot) || !Path.IsPathFullyQualified(executable)) return false;
        var runtimeDrive = Path.GetPathRoot(Path.GetFullPath(runtimeRoot));
        var clientDrive = Path.GetPathRoot(Path.GetFullPath(executable));
        return !string.IsNullOrEmpty(runtimeDrive) && string.Equals(runtimeDrive, clientDrive, StringComparison.OrdinalIgnoreCase);
    }

    public static string? FindSteamRoot()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var path = key?.GetValue("SteamPath") as string;
            return !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) ? Path.GetFullPath(path) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            return null;
        }
    }

    public static string? Find()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            var steam = FindSteamRoot();
            if (steam is null) return null;
            string? FindIn(string library)
            {
                if (!Path.IsPathFullyQualified(library)) return null;
                var apps = Path.Combine(library, "steamapps");
                var exe = Path.Combine(apps, "common", "Counter-Strike Global Offensive", "game", "bin", "win64", "cs2.exe");
                return File.Exists(Path.Combine(apps, "appmanifest_730.acf")) && File.Exists(exe)
                    ? Path.GetFullPath(exe) : null;
            }

            if (FindIn(steam) is { } primary) return primary;
            var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(list) || new FileInfo(list).Length > 1024 * 1024) return null;
            foreach (Match match in Regex.Matches(File.ReadAllText(list), "(?m)^\\s*\"path\"[ \\t]+\"([^\"\\r\\n]+)\""))
                if (FindIn(match.Groups[1].Value.Replace(@"\\", @"\")) is { } executable) return executable;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            // Steam discovery is optional; the caller still offers manual selection.
        }
        return null;
    }
}
