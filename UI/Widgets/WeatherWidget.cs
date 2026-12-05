using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MacWin.Core;

namespace MacWin.UI.Widgets;

public class WeatherWidget : DesktopWidgetWindow
{
    private readonly WeatherService _weather;
    private readonly TextBlock _cityText, _iconText, _tempText, _condText, _detailsText;

    public WeatherWidget(WeatherService weather, Action openSettings, Action<string> onHide)
        : base("Weather", 268, 156, openSettings, onHide)
    {
        _weather = weather;
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _cityText = new TextBlock { Text = "Loading weather...", FontSize = 12, FontWeight = FontWeights.SemiBold };

        var mid = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4), VerticalAlignment = VerticalAlignment.Center };
        _iconText = new TextBlock { Text = "🌤️", FontSize = 36, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        var tempStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
        _tempText = new TextBlock { Text = "--°C", FontSize = 28, FontWeight = FontWeights.Bold };
        _condText = new TextBlock { Text = "Fetching...", FontSize = 12 };
        tempStack.Children.Add(_tempText);
        tempStack.Children.Add(_condText);
        mid.Children.Add(_iconText);
        mid.Children.Add(tempStack);

        _detailsText = new TextBlock { Text = "H: --°  L: --°  •  Humidity --%", FontSize = 11 };

        Grid.SetRow(_cityText, 0);
        Grid.SetRow(mid, 1);
        Grid.SetRow(_detailsText, 2);
        root.Children.Add(_cityText);
        root.Children.Add(mid);
        root.Children.Add(_detailsText);

        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        timer.Tick += async (_, _) => await RefreshAsync();
        timer.Start();
        Loaded += async (_, _) => await RefreshAsync();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _cityText.Foreground = p.AccentBrush;
        _tempText.Foreground = p.TextPrimary;
        _condText.Foreground = p.TextSecondary;
        _detailsText.Foreground = p.TextSecondary;
    }

    public async Task RefreshAsync()
    {
        var s = await _weather.FetchAsync(AppConfig.Current.WeatherCity);
        if (!s.IsLoaded)
        {
            _condText.Text = "Offline / Retry later";
            return;
        }
        _cityText.Text = s.City.ToUpperInvariant();
        _iconText.Text = s.Icon;
        _tempText.Text = $"{s.TemperatureC:F0}°C";
        _condText.Text = s.Condition;
        _detailsText.Text = $"H: {s.HighC:F0}°  L: {s.LowC:F0}°  •  💧 {s.Humidity}%  •  💨 {s.WindKmh:F0} km/h";
    }
}
