using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MacWin.Core;

namespace MacWin.UI.Widgets;

public class CountdownWidget : DesktopWidgetWindow
{
    private readonly TextBlock _header, _daysText, _eventText, _dateText;

    public CountdownWidget(Action openSettings, Action<string> onHide)
        : base("Countdown", 220, 148, openSettings, onHide)
    {
        var root = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Vertical,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        _header = new TextBlock { Text = "COUNTDOWN", FontSize = 10.5, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        _daysText = new TextBlock { Text = "3d", FontSize = 34, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
        _eventText = new TextBlock { Text = "Weekend", FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        _dateText = new TextBlock { Text = "", FontSize = 11, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };

        root.Children.Add(_header);
        root.Children.Add(_daysText);
        root.Children.Add(_eventText);
        root.Children.Add(_dateText);
        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Refresh();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _header.Foreground = p.AccentBrush;
        _daysText.Foreground = p.TextPrimary;
        _eventText.Foreground = p.TextPrimary;
        _dateText.Foreground = p.TextSecondary;
        Refresh();
    }

    public void Refresh()
    {
        var cfg = AppConfig.Current;
        _eventText.Text = string.IsNullOrWhiteSpace(cfg.CountdownTitle) ? "Target Date" : cfg.CountdownTitle;
        if (DateTime.TryParse(cfg.CountdownDate, out var target))
        {
            var diff = (target.Date - DateTime.Now.Date).Days;
            _daysText.Text = diff > 0 ? $"{diff}d left" : diff == 0 ? "Today!" : $"{Math.Abs(diff)}d ago";
            _dateText.Text = target.ToString("MMM d, yyyy");
        }
        else
        {
            _daysText.Text = "--";
            _dateText.Text = "Set date in Settings";
        }
    }
}
