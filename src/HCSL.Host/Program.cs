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
        if (OperatingSystem.IsWindows() && args is [var mode, var executable] &&
            mode is "--debug-cs2-console-probe" or "--debug-cs2-shared-vpk-probe")
        {
            // Retain the parent pipe before the helper attaches to the isolated game console.
            using var result = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            try
            {
                result.WriteLine(mode == "--debug-cs2-shared-vpk-probe"
                    ? HCSL.Infrastructure.Platform.WindowsSharedVpkProbe.Run(executable)
                    : HCSL.Infrastructure.Platform.WindowsCs2ConsoleProbe.Run(executable));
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
