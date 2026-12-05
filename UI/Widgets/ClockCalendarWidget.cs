using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;

namespace MacWin.UI.Widgets;

public class ClockCalendarWidget : DesktopWidgetWindow
{
    private readonly TextBlock _timeText;
    private readonly TextBlock _dateText;
    private readonly TextBlock _monthText;
    private readonly UniformGrid _calGrid;
    private int _lastDay = -1;

    public ClockCalendarWidget(Action openSettings, Action<string> onHide)
        : base("ClockCalendar", 268, 218, openSettings, onHide)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, Margin = new Thickness(0, 0, 0, 8) };
        _timeText = new TextBlock { FontSize = 30, FontWeight = FontWeights.Bold };
        _dateText = new TextBlock { FontSize = 12, Margin = new Thickness(0, -2, 0, 0) };
        _monthText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) };
        header.Children.Add(_timeText);
        header.Children.Add(_dateText);
        header.Children.Add(_monthText);

        _calGrid = new UniformGrid { Columns = 7, Rows = 7 };

        Grid.SetRow(header, 0);
        Grid.SetRow(_calGrid, 1);
        root.Children.Add(header);
        root.Children.Add(_calGrid);

        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Refresh();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _timeText.Foreground = p.TextPrimary;
        _dateText.Foreground = p.TextSecondary;
        _monthText.Foreground = p.AccentBrush;
        _lastDay = -1;
        Refresh();
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        _timeText.Text = now.ToString("h:mm tt");
        _dateText.Text = now.ToString("dddd, MMMM d");

        if (_lastDay == now.Day) return;
        _lastDay = now.Day;

        _monthText.Text = now.ToString("MMMM yyyy").ToUpperInvariant();
        _calGrid.Children.Clear();

        var p = ThemeManager.Current;
        string[] days = { "S", "M", "T", "W", "T", "F", "S" };
        foreach (var d in days)
        {
            _calGrid.Children.Add(new TextBlock
            {
                Text = d,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = p.TextSecondary,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var first = new DateTime(now.Year, now.Month, 1);
        int offset = (int)first.DayOfWeek;
        int totalDays = DateTime.DaysInMonth(now.Year, now.Month);

        for (int i = 0; i < offset; i++)
            _calGrid.Children.Add(new Border());

        for (int day = 1; day <= totalDays; day++)
        {
            bool isToday = day == now.Day;
            var cell = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = isToday ? p.AccentBrush : Brushes.Transparent,
                Margin = new Thickness(1)
            };
            cell.Child = new TextBlock
            {
                Text = day.ToString(),
                FontSize = 10.5,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isToday ? Brushes.White : p.TextPrimary,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _calGrid.Children.Add(cell);
        }
    }
}
