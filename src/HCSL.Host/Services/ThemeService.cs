using Avalonia;
using Avalonia.Styling;
using TKCode.Arc;
using HCSL.UI.Shared.Styles.Themes;

namespace HCSL.Host.Services;

public sealed class ThemeService(Avalonia.Application application) : IThemeService
{
    public void Apply(ThemePreference preference, string accentKey = "violet")
    {
        ArcTheme.Apply(theme => theme.Preset(ThemeCatalog.ArcPreset).Accent(Accent(accentKey)).Appearance(preference switch
        {
            ThemePreference.Light => ArcAppearance.Light,
            ThemePreference.Dark => ArcAppearance.Dark,
            _ => ArcAppearance.System
        }));
        application.RequestedThemeVariant = preference switch
        {
            ThemePreference.Light => ThemeVariant.Light,
            ThemePreference.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    private static ArcAccentPreset Accent(string key) => key.ToLowerInvariant() switch
    {
        "neutral" => ArcAccentPreset.Neutral,
        "blue" => ArcAccentPreset.Blue,
        "green" => ArcAccentPreset.Green,
        "amber" => ArcAccentPreset.Amber,
        "orange" => ArcAccentPreset.Orange,
        "coral" => ArcAccentPreset.Coral,
        "rose" => ArcAccentPreset.Rose,
        _ => ArcAccentPreset.Violet
    };
}
