using System.Windows.Media;

namespace MacWin.Core;

public record MacThemePalette(
    SolidColorBrush SurfaceBrush,
    SolidColorBrush MenuBarBrush,
    SolidColorBrush BorderBrush,
    SolidColorBrush TextPrimary,
    SolidColorBrush TextSecondary,
    SolidColorBrush AccentBrush,
    SolidColorBrush CardHoverBrush,
    uint AcrylicTintAbgr
);

public static class ThemeManager
{
    public static MacThemePalette Current => GetPalette(AppConfig.Current.Theme);

    public static MacThemePalette GetPalette(string name) => name switch
    {
        "LightGlass" => new MacThemePalette(
            SurfaceBrush: Brush("#CCFFFFFF"),
            MenuBarBrush: Brush("#B8F5F5F7"),
            BorderBrush: Brush("#40000000"),
            TextPrimary: Brush("#FF1D1D1F"),
            TextSecondary: Brush("#FF515154"),
            AccentBrush: Brush("#FF007AFF"),
            CardHoverBrush: Brush("#22000000"),
            AcrylicTintAbgr: 0xAAFFFFFF
        ),
        "Midnight" => new MacThemePalette(
            SurfaceBrush: Brush("#D90B0E17"),
            MenuBarBrush: Brush("#CC080A12"),
            BorderBrush: Brush("#337AA2F7"),
            TextPrimary: Brush("#FFF0F4FF"),
            TextSecondary: Brush("#FF9AA5CE"),
            AccentBrush: Brush("#FF7AA2F7"),
            CardHoverBrush: Brush("#267AA2F7"),
            AcrylicTintAbgr: 0xCC120E0B
        ),
        _ => new MacThemePalette( // DarkGlass (default)
            SurfaceBrush: Brush("#C81C1C22"),
            MenuBarBrush: Brush("#B816161A"),
            BorderBrush: Brush("#38FFFFFF"),
            TextPrimary: Brush("#FFF5F5F7"),
            TextSecondary: Brush("#FFA1A1AA"),
            AccentBrush: Brush("#FF0A84FF"),
            CardHoverBrush: Brush("#22FFFFFF"),
            AcrylicTintAbgr: 0xAA221C1C
        )
    };

    private static SolidColorBrush Brush(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }
}
