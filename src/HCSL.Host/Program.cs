using Avalonia;
using TKCode.Arc;
using HCSL.UI.Shared.Styles.Themes;
#if DEBUG
using Spyglass.Agent;
#endif

namespace HCSL.Host;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
#if DEBUG
        if (OperatingSystem.IsWindows() && args is ["--debug-cs2-shared-vpk-runtime", var action, var executable, var slot])
        {
            // Retain the parent pipe before the helper attaches to the isolated game console.
            using var result = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            try
            {
                using var commands = new StreamReader(Console.OpenStandardInput());
                result.WriteLine(HCSL.Infrastructure.Platform.WindowsSharedVpkDebugRuntime.Execute(
                    action, executable, slot, commands.ReadLineAsync, result.WriteLine));
                return 0;
            }
            catch (Exception error)
            {
                result.WriteLine(error.Message);
                return 1;
            }
        }
#endif
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
#if DEBUG
        .UseSpyglass()
#endif
        .WithInterFont()
        .UseArc(arc => arc.UseArcControls().UseArcBlocks().UseArcSpecial()
            .WithTheme(theme => theme.Appearance(ArcAppearance.System)
                .Accent(ArcAccentPreset.Violet)
                .Preset(ThemeCatalog.ArcPreset)));
}
