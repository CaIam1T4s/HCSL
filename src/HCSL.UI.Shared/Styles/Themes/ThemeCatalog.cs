using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using TKCode.Arc;

namespace HCSL.UI.Shared.Styles.Themes;

/// <summary>Arc theme preset and the small set of shell resources shared by HOST and CLIENT.</summary>
public static class ThemeCatalog
{
    private sealed record Palette(
        string Background, string Surface, string Raised, string MutedSurface,
        string Sidebar, string Foreground, string Secondary, string Border,
        string BorderSubtle, string BorderStrong, string Disabled, string DisabledText,
        string GradientStart, string GradientEnd, string Scrim, string Shadow);

    private static readonly Palette Light = new(
        "#FFFFFF", "#FFFFFF", "#FFFFFF", "#F8F8F8",
        "#F8F8F8", "#0B0B0B", "#585858", "#E9E9E9",
        "#F3F3F3", "#C4C4C4", "#F3F3F3", "#7D7D7D",
        "#F5F3FF", "#ECE9F8", "#00000052", "0 4 16 0 #12000000");

    private static readonly Palette Dark = new(
        "#141414", "#191919", "#1F1F1F", "#242424",
        "#191919", "#F2F2F2", "#B4B4B4", "#2B2B2B",
        "#222222", "#484848", "#242424", "#8C8C8C",
        "#141414", "#1B1726", "#0000008C", "0 6 22 0 #70000000");

    public static ArcThemePreset ArcPreset { get; } = ArcThemePreset.Create(
        "HCSLArc", preset =>
        {
            preset.Token("Button", "FocusRingRadius", "999");
        }, "HCSLAppearance");

    public static ResourceDictionary CreateResources() => new()
    {
        ["PillRadius"] = new CornerRadius(999),
        ["AccentSwatchNeutral"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Neutral)),
        ["AccentSwatchViolet"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Violet)),
        ["AccentSwatchBlue"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Blue)),
        ["AccentSwatchGreen"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Green)),
        ["AccentSwatchAmber"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Amber)),
        ["AccentSwatchOrange"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Orange)),
        ["AccentSwatchCoral"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Coral)),
        ["AccentSwatchRose"] = new SolidColorBrush(ArcPalette.GetSeed(ArcAccentPreset.Rose)),
        // Thickness resource for surfaces whose padding cannot take Arc's double spacing tokens.
        ["PanelPadding"] = new Thickness(24),
        // Breathing room above a dialog body whose header already carries its own padding.
        ["DialogBodyInset"] = new Thickness(0, 8, 0, 8),
        // Console pages inset their content from the window edges; a Thickness resource because Arc's spacing
        // tokens are doubles and cannot be bound to Padding or Margin.
        ["ConsolePageInset"] = new Thickness(16),
        ["WorkspaceInset"] = new Thickness(8),
        ["WorkspaceCornerRadius"] = new CornerRadius(6),
        // Instance settings pages breathe a little more than the console pages.
        ["InstancePageInset"] = new Thickness(32),
        // Arc's edge rule plus one pixel: the roster frame reads better slightly heavier than a default rule.
        ["ConsoleFrameThickness"] = new Thickness(2),
        // Console search match colours are fixed, not accent-derived: a match must read the same in every theme
        // and under every accent, the way an editor's find highlight does. Low alpha keeps the log's own text legible.
        ["ConsoleSearchMatch"] = new SolidColorBrush(Color.Parse("#FFD400"), 0.28),
        ["ConsoleSearchMatchCurrent"] = new SolidColorBrush(Color.Parse("#FFB300"), 0.55),
        // Console player-table column widths, as GridLength so the XAML columns can bind them. They live with the
        // Auto width measures the sort value, not the templated cell (badge, action buttons).
        ["ConsoleTablePlayerWidth"] = new GridLength(220),
        ["ConsoleTableIdentityWidth"] = new GridLength(112),
        ["ConsoleTableSteamIdWidth"] = new GridLength(180),
        ["ConsoleTableAddressWidth"] = new GridLength(160),
        ["ConsoleTableStateWidth"] = new GridLength(96),
        ["ConsoleTablePingWidth"] = new GridLength(96),
        ["ConsoleTableConnectedWidth"] = new GridLength(120),
        ThemeDictionaries =
        {
            [ThemeVariant.Light] = CreatePaletteResources(Light),
            [ThemeVariant.Dark] = CreatePaletteResources(Dark)
        }
    };

    private static ResourceDictionary CreatePaletteResources(Palette palette)
    {
        var resources = new ResourceDictionary
        {
            ["ShellBackground"] = new SolidColorBrush(Color.Parse(palette.Background)),
            ["FloatingSurfaceBackground"] = new SolidColorBrush(Color.Parse(palette.Raised), 0.8),
            ["SidebarBackground"] = new SolidColorBrush(Color.Parse(palette.Sidebar)),
            ["BackgroundScrim"] = new SolidColorBrush(Color.Parse(palette.Scrim)),
            ["BackdropStartColor"] = Color.Parse(palette.GradientStart),
            ["BackdropEndColor"] = Color.Parse(palette.GradientEnd)
        };
        return resources;
    }
}
