using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;

namespace MacWin.UI.Widgets;

public class ClockCalendarWidget : DesktopWidgetWindow
{
    private readonly CalendarService _calendarService;
    private readonly TextBlock _timeText;
    private readonly TextBlock _dateText;
    private readonly Button _worldClockBtn;
    private readonly TextBlock _monthText;
    private readonly Button _refreshBtn;
    private readonly Button _prevMonthBtn;
    private readonly Button _nextMonthBtn;
    private readonly Button _todayBtn;
    private readonly UniformGrid _calGrid;
    private readonly StackPanel _agendaPanel;
    private CalendarAgendaSnapshot _agenda = new();
    private DateTime _viewMonth = new(DateTime.Now.Year, DateTime.Now.Month, 1);
    private DateTime? _selectedDate;
    private int _lastDay = -1;

    public ClockCalendarWidget(CalendarService calendarService, Action openSettings, Action<string> onHide)
        : base("ClockCalendar", 284, 376, openSettings, onHide)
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

        _timeText = new TextBlock { FontSize = 27, FontWeight = FontWeights.Bold };
        _refreshBtn = MakeNavBtn("↻", "Sync Calendar & Holidays", async () => await RefreshAgendaAsync());

        Grid.SetColumn(_timeText, 0);
        Grid.SetColumn(_refreshBtn, 1);
        topRow.Children.Add(_timeText);
        topRow.Children.Add(_refreshBtn);

        _dateText = new TextBlock { FontSize = 12, Margin = new Thickness(0, -2, 0, 2) };

        _worldClockBtn = new Button
        {
            Content = "🌍 New York: --:--",
            FontSize = 11.5,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(-6, 0, 0, 4),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Click to change World Clock region"
        };
        _worldClockBtn.Click += (_, e) => { e.Handled = true; OpenRegionPicker(); };

        // Month navigation row: < DECEMBER 2026 > Today (Month name appears ONCE)
        var monthRow = new Grid { Margin = new Thickness(0, 4, 0, 2) };
        monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _monthText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        _prevMonthBtn = MakeNavBtn("◀", "Previous Month", () => { _viewMonth = _viewMonth.AddMonths(-1); RefreshClockAndGrid(true); });
        _nextMonthBtn = MakeNavBtn("▶", "Next Month", () => { _viewMonth = _viewMonth.AddMonths(1); RefreshClockAndGrid(true); });
        _todayBtn = MakeNavBtn("Today", "Jump to Today", () =>
        {
            _viewMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            _selectedDate = DateTime.Now.Date;
            RefreshClockAndGrid(true);
            RebuildAgenda();
        });
        _todayBtn.FontSize = 10.5;

        Grid.SetColumn(_monthText, 0);
        Grid.SetColumn(_prevMonthBtn, 1);
        Grid.SetColumn(_todayBtn, 2);
        Grid.SetColumn(_nextMonthBtn, 3);
        monthRow.Children.Add(_monthText);
        monthRow.Children.Add(_prevMonthBtn);
        monthRow.Children.Add(_todayBtn);
        monthRow.Children.Add(_nextMonthBtn);

        header.Children.Add(topRow);
        header.Children.Add(_dateText);
        header.Children.Add(_worldClockBtn);
        header.Children.Add(monthRow);

        _calGrid = new UniformGrid { Columns = 7, Rows = 7, Height = 136 };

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

    private static Button MakeNavBtn(string text, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(5, 1, 5, 1),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = tooltip
        };
        btn.Click += (_, e) => { e.Handled = true; onClick(); };
        return btn;
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _timeText.Foreground = p.TextPrimary;
        _dateText.Foreground = p.TextSecondary;
        _worldClockBtn.Foreground = p.TextPrimary;
        _monthText.Foreground = p.AccentBrush;
        _refreshBtn.Foreground = p.TextSecondary;
        _prevMonthBtn.Foreground = p.TextSecondary;
        _nextMonthBtn.Foreground = p.TextSecondary;
        _todayBtn.Foreground = p.TextSecondary;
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

    private static DateTime ConvertToWorldClock(DateTime localDt)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(AppConfig.Current.WorldClockTimeZoneId);
            return TimeZoneInfo.ConvertTime(localDt, TimeZoneInfo.Local, tz);
        }
        catch
        {
            return localDt;
        }
    }

    private void RefreshClockAndGrid(bool forceGrid)
    {
        var now = DateTime.Now;
        _timeText.Text = now.ToString("h:mm tt");
        _dateText.Text = now.ToString("dddd");

        var worldNow = ConvertToWorldClock(now);
        string dayDiff = worldNow.Date == now.Date ? "" : (worldNow.Date < now.Date ? " (Prev day)" : " (Next day)");
        _worldClockBtn.Content = $"🌍 {AppConfig.Current.WorldClockLabel}: {worldNow:h:mm tt}{dayDiff}";

        if (!forceGrid && _lastDay == now.Day) return;
        _lastDay = now.Day;

        _monthText.Text = _viewMonth.ToString("MMMM yyyy").ToUpperInvariant();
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

        int offset = (int)_viewMonth.DayOfWeek;
        int totalDays = DateTime.DaysInMonth(_viewMonth.Year, _viewMonth.Month);

        for (int i = 0; i < offset; i++)
            _calGrid.Children.Add(new Border());

        for (int day = 1; day <= totalDays; day++)
        {
            var date = new DateTime(_viewMonth.Year, _viewMonth.Month, day);
            bool isToday = date == now.Date;
            bool isSelected = _selectedDate.HasValue && _selectedDate.Value.Date == date.Date;
            bool hasHoliday = _agenda.HolidaysByDate.TryGetValue(date, out var holidays) && holidays.Count > 0;
            bool hasMeeting = _agenda.EventsByDate.TryGetValue(date, out var meetings) && meetings.Count > 0;

            var cell = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = isToday ? p.AccentBrush : (isSelected ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(65, 255, 255, 255)) : Brushes.Transparent),
                BorderBrush = isSelected && !isToday ? p.AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            // Use MouseLeftButtonDown with Handled=true so DesktopWidgetWindow.DragMove() never swallows date clicks!
            cell.MouseLeftButtonDown += (_, e) =>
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
                FontSize = 10.5,
                FontWeight = isToday || hasHoliday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isToday ? Brushes.White : (hasHoliday ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 180, 60)) : p.TextPrimary),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });

            if (hasMeeting && !isToday)
            {
                cellStack.Children.Add(new Ellipse
                {
                    Width = 4,
                    Height = 4,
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

        DateTime targetDate = _selectedDate?.Date ?? DateTime.Now.Date;

        var headerRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var hdrText = new TextBlock
        {
            Text = _selectedDate.HasValue ? $"{targetDate:MMM d} • SCHEDULE" : "UPCOMING AGENDA & HOLIDAYS",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = p.AccentBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var schedBtn = new Button
        {
            Content = "+ Schedule",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(7, 2, 7, 2),
            Background = p.AccentBrush,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        schedBtn.Click += (_, e) => { e.Handled = true; OpenQuickScheduleDialog(targetDate); };

        Grid.SetColumn(hdrText, 0);
        Grid.SetColumn(schedBtn, 1);
        headerRow.Children.Add(hdrText);
        headerRow.Children.Add(schedBtn);
        _agendaPanel.Children.Add(headerRow);

        if (_selectedDate.HasValue)
        {
            var dayItems = new List<CalendarEventItem>();
            if (_agenda.HolidaysByDate.TryGetValue(targetDate, out var hols))
                dayItems.AddRange(hols.Select(h => new CalendarEventItem { Title = h, StartLocal = targetDate, IsAllDay = true, IsHoliday = true }));
            if (_agenda.EventsByDate.TryGetValue(targetDate, out var evs))
                dayItems.AddRange(evs.OrderBy(x => x.StartLocal));

            if (dayItems.Count == 0)
            {
                _agendaPanel.Children.Add(new TextBlock
                {
                    Text = $"No events on {targetDate:MMM d}. Click + Schedule to add one.",
                    FontSize = 11,
                    Foreground = p.TextSecondary,
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                foreach (var ev in dayItems.Take(5))
                    AddAgendaRow(ev, showDate: false);
            }
            return;
        }

        if (_agenda.UpcomingEvents.Count == 0)
        {
            _agendaPanel.Children.Add(new TextBlock
            {
                Text = "No upcoming events in the next 14 days. Click any date + Schedule or add Google Calendar .ics in Settings.",
                FontSize = 11,
                Foreground = p.TextSecondary,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var ev in _agenda.UpcomingEvents.Take(5))
            AddAgendaRow(ev, showDate: true);
    }

    private void AddAgendaRow(CalendarEventItem ev, bool showDate)
    {
        var p = ThemeManager.Current;
        string when = showDate
            ? (ev.StartLocal.Date == DateTime.Now.Date ? (ev.IsAllDay ? "Today" : ev.StartLocal.ToString("h:mm tt")) : ev.StartLocal.ToString("ddd d"))
            : (ev.IsAllDay ? "All day" : ev.StartLocal.ToString("h:mm tt"));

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

    private void OpenRegionPicker()
    {
        var dlg = new Window
        {
            Title = "Select World Clock Region",
            Width = 380,
            Height = 420,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 28, 34)),
            Foreground = Brushes.White,
            ResizeMode = ResizeMode.NoResize
        };

        var root = new DockPanel { Margin = new Thickness(14) };

        var searchBox = new TextBox
        {
            Padding = new Thickness(8, 5, 8, 5),
            Margin = new Thickness(0, 0, 0, 8),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 22, 26)),
            Foreground = Brushes.White,
            BorderBrush = Brushes.Gray
        };
        DockPanel.SetDock(searchBox, Dock.Top);
        root.Children.Add(searchBox);

        var presets = new (string Label, string TzId)[]
        {
            ("New York", "Eastern Standard Time"),
            ("San Francisco", "Pacific Standard Time"),
            ("London", "GMT Standard Time"),
            ("Frankfurt / Paris", "W. Europe Standard Time"),
            ("Dubai", "Arabian Standard Time"),
            ("Singapore", "Singapore Standard Time"),
            ("Tokyo", "Tokyo Standard Time"),
            ("Sydney", "AUS Eastern Standard Time")
        };

        var listPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = listPanel };
        root.Children.Add(scroll);

        void Populate(string filter)
        {
            listPanel.Children.Clear();
            var allTzs = TimeZoneInfo.GetSystemTimeZones();

            IEnumerable<(string Label, TimeZoneInfo Tz)> items;
            if (string.IsNullOrWhiteSpace(filter))
            {
                items = presets.Select(pr =>
                {
                    try { return (pr.Label, TimeZoneInfo.FindSystemTimeZoneById(pr.TzId)); }
                    catch { return (pr.Label, TimeZoneInfo.Utc); }
                });
            }
            else
            {
                items = allTzs
                    .Where(t => t.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                t.Id.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    .Take(30)
                    .Select(t => (t.DisplayName, t));
            }

            foreach (var (label, tz) in items)
            {
                var tzNow = TimeZoneInfo.ConvertTime(DateTime.Now, TimeZoneInfo.Local, tz);
                var btn = new Button
                {
                    Content = $"{label}   —   {tzNow:h:mm tt (ddd)}",
                    HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 2, 0, 2),
                    Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 42, 50)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                btn.Click += (_, _) =>
                {
                    AppConfig.Current.WorldClockTimeZoneId = tz.Id;
                    AppConfig.Current.WorldClockLabel = label.Length > 20 ? tz.StandardName : label;
                    AppConfig.Current.Save();
                    RefreshClockAndGrid(forceGrid: false);
                    dlg.Close();
                };
                listPanel.Children.Add(btn);
            }
        }

        searchBox.TextChanged += (_, _) => Populate(searchBox.Text);
        Populate("");

        dlg.Content = root;
        dlg.ShowDialog();
    }

    private void OpenQuickScheduleDialog(DateTime date)
    {
        var dlg = new Window
        {
            Title = $"Schedule Event — {date:ddd, MMM d, yyyy}",
            Width = 380,
            Height = 260,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 28, 34)),
            Foreground = Brushes.White,
            ResizeMode = ResizeMode.NoResize
        };

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Event / Meeting Title:", FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var titleBox = new TextBox { Padding = new Thickness(6, 4, 6, 4), Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 22, 26)), Foreground = Brushes.White, BorderBrush = Brushes.Gray };
        panel.Children.Add(titleBox);

        panel.Children.Add(new TextBlock { Text = "Local Time (24h HH:mm, e.g. 14:30):", FontSize = 12, Margin = new Thickness(0, 10, 0, 4) });
        var timeBox = new TextBox { Text = "10:00", Padding = new Thickness(6, 4, 6, 4), Width = 90, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 22, 26)), Foreground = Brushes.White, BorderBrush = Brushes.Gray };
        panel.Children.Add(timeBox);

        var worldPreview = new TextBlock { FontSize = 11.5, Foreground = ThemeManager.Current.AccentBrush, Margin = new Thickness(0, 8, 0, 0) };
        void UpdateWorldPreview()
        {
            TimeSpan.TryParse(timeBox.Text.Trim(), out var ts);
            var localDt = date.Date.Add(ts);
            var worldDt = ConvertToWorldClock(localDt);
            worldPreview.Text = $"🌍 {AppConfig.Current.WorldClockLabel}: {worldDt:h:mm tt (ddd, MMM d)}";
        }
        timeBox.TextChanged += (_, _) => UpdateWorldPreview();
        UpdateWorldPreview();
        panel.Children.Add(worldPreview);

        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var gcalBtn = new Button
        {
            Content = "Open in Google Calendar ↗",
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(58, 58, 68)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        gcalBtn.Click += (_, _) =>
        {
            string t = Uri.EscapeDataString(string.IsNullOrWhiteSpace(titleBox.Text) ? "New Meeting" : titleBox.Text.Trim());
            TimeSpan.TryParse(timeBox.Text.Trim(), out var ts);
            var st = date.Date.Add(ts);
            var en = st.AddHours(1);
            string dates = $"{st.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}/{en.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}";
            string url = $"https://calendar.google.com/calendar/render?action=TEMPLATE&text={t}&dates={dates}";
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            dlg.Close();
        };

        var saveBtn = new Button
        {
            Content = "Save to Widget",
            Padding = new Thickness(12, 5, 12, 5),
            Background = ThemeManager.Current.AccentBrush,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        saveBtn.Click += async (_, _) =>
        {
            string title = titleBox.Text.Trim();
            if (string.IsNullOrEmpty(title)) return;
            TimeSpan.TryParse(timeBox.Text.Trim(), out var ts);
            var st = date.Date.Add(ts);
            AppConfig.Current.LocalEvents.Add(new LocalCalendarEventConfig
            {
                Title = title,
                StartLocal = st,
                EndLocal = st.AddHours(1),
                IsAllDay = false
            });
            AppConfig.Current.Save();
            dlg.Close();
            await RefreshAgendaAsync();
        };

        btns.Children.Add(gcalBtn);
        btns.Children.Add(saveBtn);
        panel.Children.Add(btns);
        dlg.Content = panel;
        dlg.ShowDialog();
    }
}
