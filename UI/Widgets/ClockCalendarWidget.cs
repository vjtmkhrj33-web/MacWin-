using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;

namespace MacWin.UI.Widgets;

public class ClockCalendarWidget : DesktopWidgetWindow
{
    private readonly CalendarService _calendarService;
    private readonly TextBlock _timeText;
    private readonly TextBlock _dateText;
    private readonly TextBlock _monthText;
    private readonly Button _refreshBtn;
    private readonly UniformGrid _calGrid;
    private readonly StackPanel _agendaPanel;
    private CalendarAgendaSnapshot _agenda = new();
    private DateTime? _selectedDate;
    private int _lastDay = -1;

    public ClockCalendarWidget(CalendarService calendarService, Action openSettings, Action<string> onHide)
        : base("ClockCalendar", 268, 326, openSettings, onHide)
    {
        _calendarService = calendarService;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, Margin = new Thickness(0, 0, 0, 6) };

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _timeText = new TextBlock { FontSize = 28, FontWeight = FontWeights.Bold };
        _refreshBtn = new Button
        {
            Content = "↻",
            FontSize = 13,
            Padding = new Thickness(6, 1, 6, 1),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = "Sync Google Calendar & Holidays"
        };
        _refreshBtn.Click += async (_, _) => await RefreshAgendaAsync();

        Grid.SetColumn(_timeText, 0);
        Grid.SetColumn(_refreshBtn, 1);
        topRow.Children.Add(_timeText);
        topRow.Children.Add(_refreshBtn);

        _dateText = new TextBlock { FontSize = 12, Margin = new Thickness(0, -2, 0, 0) };
        _monthText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) };
        header.Children.Add(topRow);
        header.Children.Add(_dateText);
        header.Children.Add(_monthText);

        _calGrid = new UniformGrid { Columns = 7, Rows = 7, Height = 128 };

        _agendaPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, Margin = new Thickness(0, 8, 0, 0) };
        var agendaScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _agendaPanel };

        Grid.SetRow(header, 0);
        Grid.SetRow(_calGrid, 1);
        Grid.SetRow(agendaScroll, 2);
        root.Children.Add(header);
        root.Children.Add(_calGrid);
        root.Children.Add(agendaScroll);

        CardBorder.Child = root;

        var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) => RefreshClockAndGrid(forceGrid: false);
        clockTimer.Start();

        var syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        syncTimer.Tick += async (_, _) => await RefreshAgendaAsync();
        syncTimer.Start();

        RefreshClockAndGrid(forceGrid: true);
        Loaded += async (_, _) => await RefreshAgendaAsync();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _timeText.Foreground = p.TextPrimary;
        _dateText.Foreground = p.TextSecondary;
        _monthText.Foreground = p.AccentBrush;
        _refreshBtn.Foreground = p.TextSecondary;
        RefreshClockAndGrid(forceGrid: true);
        RebuildAgenda();
    }

    public async Task RefreshAgendaAsync()
    {
        _agenda = await _calendarService.FetchAsync(
            AppConfig.Current.HolidayCountryCode,
            AppConfig.Current.GoogleCalendarIcsUrls);
        RefreshClockAndGrid(forceGrid: true);
        RebuildAgenda();
    }

    private void RefreshClockAndGrid(bool forceGrid)
    {
        var now = DateTime.Now;
        _timeText.Text = now.ToString("h:mm tt");
        _dateText.Text = now.ToString("dddd, MMMM d");

        if (!forceGrid && _lastDay == now.Day) return;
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
            var date = new DateTime(now.Year, now.Month, day);
            bool isToday = day == now.Day;
            bool isSelected = _selectedDate.HasValue && _selectedDate.Value.Date == date.Date;
            bool hasHoliday = _agenda.HolidaysByDate.TryGetValue(date, out var holidays) && holidays.Count > 0;
            bool hasMeeting = _agenda.EventsByDate.TryGetValue(date, out var meetings) && meetings.Count > 0;

            var cell = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = isToday ? p.AccentBrush : (isSelected ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(70, 255, 255, 255)) : Brushes.Transparent),
                BorderBrush = isSelected && !isToday ? p.AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            cell.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _selectedDate = isSelected ? null : date;
                RefreshClockAndGrid(forceGrid: true);
                RebuildAgenda();
            };

            if (hasHoliday || hasMeeting)
            {
                var tipLines = new List<string>();
                if (hasHoliday) tipLines.AddRange(holidays!.Select(h => "🎉 " + h));
                if (hasMeeting) tipLines.AddRange(meetings!.Select(m => m.IsAllDay ? $"📅 {m.Title}" : $"📅 {m.StartLocal:h:mm tt} {m.Title}"));
                cell.ToolTip = string.Join("\n", tipLines);
            }

            var cellStack = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Vertical,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            cellStack.Children.Add(new TextBlock
            {
                Text = day.ToString(),
                FontSize = 10,
                FontWeight = isToday || hasHoliday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isToday ? Brushes.White : (hasHoliday ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 180, 60)) : p.TextPrimary),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });

            if (hasMeeting && !isToday)
            {
                cellStack.Children.Add(new Ellipse
                {
                    Width = 3.5,
                    Height = 3.5,
                    Fill = p.AccentBrush,
                    Margin = new Thickness(0, 1, 0, 0),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                });
            }

            cell.Child = cellStack;
            _calGrid.Children.Add(cell);
        }
    }

    private void RebuildAgenda()
    {
        _agendaPanel.Children.Clear();
        var p = ThemeManager.Current;

        if (_selectedDate.HasValue)
        {
            DateTime d = _selectedDate.Value.Date;
            _agendaPanel.Children.Add(new TextBlock
            {
                Text = $"{d:MMM d} • EVENTS & HOLIDAYS (click day again to reset)",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = p.AccentBrush,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var dayItems = new List<CalendarEventItem>();
            if (_agenda.HolidaysByDate.TryGetValue(d, out var hols))
                dayItems.AddRange(hols.Select(h => new CalendarEventItem { Title = h, StartLocal = d, IsAllDay = true, IsHoliday = true }));
            if (_agenda.EventsByDate.TryGetValue(d, out var evs))
                dayItems.AddRange(evs.OrderBy(x => x.StartLocal));

            if (dayItems.Count == 0)
            {
                _agendaPanel.Children.Add(new TextBlock
                {
                    Text = $"No events or holidays on {d:MMM d}.",
                    FontSize = 11,
                    Foreground = p.TextSecondary
                });
                return;
            }

            foreach (var ev in dayItems.Take(5))
            {
                string when = ev.IsAllDay ? "All day" : ev.StartLocal.ToString("h:mm tt");
                string prefix = ev.IsHoliday ? "🎉" : "📅";
                _agendaPanel.Children.Add(new TextBlock
                {
                    Text = $"{prefix} {when} • {ev.Title}",
                    FontSize = 11,
                    Foreground = ev.IsHoliday ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 190, 80)) : p.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 1.5, 0, 1.5)
                });
            }
            return;
        }

        _agendaPanel.Children.Add(new TextBlock
        {
            Text = "AGENDA & HOLIDAYS",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = p.AccentBrush,
            Margin = new Thickness(0, 0, 0, 4)
        });

        if (_agenda.UpcomingEvents.Count == 0)
        {
            _agendaPanel.Children.Add(new TextBlock
            {
                Text = _agenda.HasCalendarFeed
                    ? "No upcoming meetings or holidays in the next 7 days."
                    : "Add your Google Calendar .ics URL in Settings → Desktop Widgets to see meetings here.",
                FontSize = 11,
                Foreground = p.TextSecondary,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var ev in _agenda.UpcomingEvents.Take(4))
        {
            string when = ev.StartLocal.Date == DateTime.Now.Date
                ? (ev.IsAllDay ? "Today" : ev.StartLocal.ToString("h:mm tt"))
                : ev.StartLocal.ToString("ddd d");

            string prefix = ev.IsHoliday ? "🎉" : "📅";
            _agendaPanel.Children.Add(new TextBlock
            {
                Text = $"{prefix} {when} • {ev.Title}",
                FontSize = 11,
                Foreground = ev.IsHoliday ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 190, 80)) : p.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1.5, 0, 1.5)
            });
        }
    }
}
