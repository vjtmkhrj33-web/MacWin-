using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;

namespace MacWin.UI;

public partial class SettingsWindow : Window
{
    private readonly Action _onConfigChanged;
    private readonly Action _onWeatherCityChanged;
    private readonly Action _onCalendarChanged;
    private readonly Action _onQuit;
    private bool _loading = true;
    private List<InstalledAppEntry> _allInstalledApps = new();

    private static readonly (string Key, string Label)[] WidgetCatalog =
    {
        ("ClockCalendar", "Clock & Mini Calendar"),
        ("SystemStats", "System Stats (CPU, RAM, Disk, Net)"),
        ("Media", "Media / Now Playing"),
        ("Weather", "Weather Forecast"),
        ("NotesTodo", "Tasks & Quick Notes"),
        ("ShortcutsPower", "Quick Launch & Power"),
        ("FocusTimer", "Focus / Pomodoro Timer (25:00)"),
        ("Clipboard", "Clipboard History"),
        ("Storage", "Storage Drives"),
        ("Countdown", "Event Countdown")
    };

    public SettingsWindow(Action onConfigChanged, Action onWeatherCityChanged, Action onCalendarChanged, Action onQuit)
    {
        InitializeComponent();
        _onConfigChanged = onConfigChanged;
        _onWeatherCityChanged = onWeatherCityChanged;
        _onCalendarChanged = onCalendarChanged;
        _onQuit = onQuit;
        LoadFromConfig();
        _allInstalledApps = InstalledAppsHelper.GetStartMenuApps();
        RebuildPinnedAppsList();
        RebuildInstalledAppsList("");
        RebuildWidgetsConfigList();
    }

    private void LoadFromConfig()
    {
        _loading = true;
        var cfg = AppConfig.Current;

        foreach (ComboBoxItem item in ThemeCombo.Items)
        {
            if ((string)item.Tag == cfg.Theme)
            {
                ThemeCombo.SelectedItem = item;
                break;
            }
        }

        HideTaskbarCheck.IsChecked = cfg.HideWindowsTaskbar;
        StartupCheck.IsChecked = cfg.LaunchOnStartup;

        ShowDockCheck.IsChecked = cfg.ShowDock;
        AutoHideDockCheck.IsChecked = cfg.DockAutoHide;
        IconSizeSlider.Value = cfg.DockIconSize;
        IconSizeLabel.Text = $"Icon Size: {cfg.DockIconSize:F0} px";
        MagSlider.Value = cfg.DockMagnification;
        MagLabel.Text = $"Hover Magnification: {cfg.DockMagnification:F2}x";
        MarginSlider.Value = cfg.DockBottomMargin;
        MarginLabel.Text = $"Distance from Bottom / Taskbar: {cfg.DockBottomMargin:F0} px";

        ShowMenuBarCheck.IsChecked = cfg.ShowMenuBar;
        ReserveSpaceCheck.IsChecked = cfg.ReserveMenuBarSpace;
        ShowNetCheck.IsChecked = cfg.MenuBarShowNetSpeed;
        ShowBatteryCheck.IsChecked = cfg.MenuBarShowBattery;

        LockWidgetsCheck.IsChecked = cfg.WidgetsLocked;
        CityBox.Text = cfg.WeatherCity;
        CountdownTitleBox.Text = cfg.CountdownTitle;
        CountdownDateBox.Text = cfg.CountdownDate;
        HolidayCountryBox.Text = cfg.HolidayCountryCode;
        GoogleCalUrlsBox.Text = string.Join(Environment.NewLine, cfg.GoogleCalendarIcsUrls);

        _loading = false;
    }

    private void RebuildPinnedAppsList()
    {
        PinnedAppsPanel.Children.Clear();
        var pinned = AppConfig.Current.PinnedApps;
        for (int i = 0; i < pinned.Count; i++)
        {
            int idx = i;
            var app = pinned[idx];
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameTb = new TextBlock
            {
                Text = app.IsSeparator ? "──── Separator ────" : app.Name,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = app.IsSeparator ? Brushes.Gray : Brushes.White
            };

            var upBtn = SmallBtn("▲", () =>
            {
                if (idx > 0)
                {
                    (pinned[idx - 1], pinned[idx]) = (pinned[idx], pinned[idx - 1]);
                    AppConfig.Current.Save();
                    RebuildPinnedAppsList();
                    _onConfigChanged();
                }
            });
            var downBtn = SmallBtn("▼", () =>
            {
                if (idx < pinned.Count - 1)
                {
                    (pinned[idx + 1], pinned[idx]) = (pinned[idx], pinned[idx + 1]);
                    AppConfig.Current.Save();
                    RebuildPinnedAppsList();
                    _onConfigChanged();
                }
            });
            var delBtn = SmallBtn("×", () =>
            {
                pinned.RemoveAt(idx);
                AppConfig.Current.Save();
                RebuildPinnedAppsList();
                _onConfigChanged();
            });

            Grid.SetColumn(nameTb, 0);
            Grid.SetColumn(upBtn, 1);
            Grid.SetColumn(downBtn, 2);
            Grid.SetColumn(delBtn, 3);
            row.Children.Add(nameTb);
            row.Children.Add(upBtn);
            row.Children.Add(downBtn);
            row.Children.Add(delBtn);
            PinnedAppsPanel.Children.Add(row);
        }
    }

    private void RebuildInstalledAppsList(string filter)
    {
        InstalledAppsPanel.Children.Clear();
        var matches = _allInstalledApps
            .Where(a => string.IsNullOrWhiteSpace(filter) || a.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Take(60);

        foreach (var app in matches)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameTb = new TextBlock
            {
                Text = app.Name,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Brushes.White
            };

            var addBtn = new Button
            {
                Content = "+ Pin",
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(6, 0, 0, 0),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(48, 209, 88)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            addBtn.Click += (_, _) =>
            {
                if (!AppConfig.Current.PinnedApps.Any(p => p.ExecutablePath.Equals(app.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    AppConfig.Current.PinnedApps.Add(new PinnedAppConfig { Name = app.Name, ExecutablePath = app.Path });
                    AppConfig.Current.Save();
                    RebuildPinnedAppsList();
                    _onConfigChanged();
                }
            };

            Grid.SetColumn(nameTb, 0);
            Grid.SetColumn(addBtn, 1);
            row.Children.Add(nameTb);
            row.Children.Add(addBtn);
            InstalledAppsPanel.Children.Add(row);
        }
    }

    private void RebuildWidgetsConfigList()
    {
        WidgetsConfigPanel.Children.Clear();
        foreach (var (key, label) in WidgetCatalog)
        {
            if (!AppConfig.Current.Widgets.TryGetValue(key, out var placement))
            {
                placement = new WidgetPlacement { Enabled = false };
                AppConfig.Current.Widgets[key] = placement;
            }

            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cb = new CheckBox
            {
                Content = label,
                IsChecked = placement.Enabled,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            cb.Checked += (_, _) => { placement.Enabled = true; AppConfig.Current.Save(); _onConfigChanged(); };
            cb.Unchecked += (_, _) => { placement.Enabled = false; AppConfig.Current.Save(); _onConfigChanged(); };

            var shapeBox = new ComboBox { Width = 96, Margin = new Thickness(8, 0, 6, 0) };
            foreach (var s in new[] { "Card", "Squircle", "Pill", "Circle", "Sharp" })
                shapeBox.Items.Add(s);
            shapeBox.SelectedItem = placement.Shape;
            shapeBox.SelectionChanged += (_, _) =>
            {
                if (shapeBox.SelectedItem is string s)
                {
                    placement.Shape = s;
                    AppConfig.Current.Save();
                    _onConfigChanged();
                }
            };

            var sizeBox = new ComboBox { Width = 86 };
            sizeBox.Items.Add(new ComboBoxItem { Content = "Compact", Tag = 0.85 });
            sizeBox.Items.Add(new ComboBoxItem { Content = "Standard", Tag = 1.0 });
            sizeBox.Items.Add(new ComboBoxItem { Content = "Large", Tag = 1.2 });
            sizeBox.SelectedIndex = placement.Scale < 0.95 ? 0 : placement.Scale > 1.05 ? 2 : 1;
            sizeBox.SelectionChanged += (_, _) =>
            {
                if (sizeBox.SelectedItem is ComboBoxItem ci && ci.Tag is double sc)
                {
                    placement.Scale = sc;
                    AppConfig.Current.Save();
                    _onConfigChanged();
                }
            };

            Grid.SetColumn(cb, 0);
            Grid.SetColumn(shapeBox, 1);
            Grid.SetColumn(sizeBox, 2);
            row.Children.Add(cb);
            row.Children.Add(shapeBox);
            row.Children.Add(sizeBox);
            WidgetsConfigPanel.Children.Add(row);
        }
    }

    private static Button SmallBtn(string text, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            Width = 24,
            Height = 22,
            Margin = new Thickness(3, 0, 0, 0),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(58, 58, 68)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void AppSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RebuildInstalledAppsList(AppSearchBox.Text);

    private void AddSeparator_Click(object sender, RoutedEventArgs e)
    {
        AppConfig.Current.PinnedApps.Add(new PinnedAppConfig
        {
            Name = "Separator",
            ExecutablePath = "__SEPARATOR__",
            IsSeparator = true
        });
        AppConfig.Current.Save();
        RebuildPinnedAppsList();
        _onConfigChanged();
    }

    private void BrowseApp_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Applications & Shortcuts (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            string path = dlg.FileName;
            string name = Path.GetFileNameWithoutExtension(path);
            if (!AppConfig.Current.PinnedApps.Any(p => p.ExecutablePath.Equals(path, StringComparison.OrdinalIgnoreCase)))
            {
                AppConfig.Current.PinnedApps.Add(new PinnedAppConfig { Name = name, ExecutablePath = path });
                AppConfig.Current.Save();
                RebuildPinnedAppsList();
                _onConfigChanged();
            }
        }
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeCombo.SelectedItem is not ComboBoxItem item) return;
        AppConfig.Current.Theme = (string)item.Tag;
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void HideTaskbar_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppConfig.Current.HideWindowsTaskbar = HideTaskbarCheck.IsChecked == true;
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void Startup_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        bool enable = StartupCheck.IsChecked == true;
        AppConfig.Current.LaunchOnStartup = enable;
        AppConfig.Current.Save();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
            if (key != null)
            {
                if (enable)
                {
                    string exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
                    if (!string.IsNullOrEmpty(exe)) key.SetValue("MacWin", $"\"{exe}\"");
                }
                else
                {
                    key.DeleteValue("MacWin", false);
                }
            }
        }
        catch { }
    }

    private void RestoreTaskbar_Click(object sender, RoutedEventArgs e)
    {
        AppConfig.Current.HideWindowsTaskbar = false;
        AppConfig.Current.Save();
        _loading = true;
        HideTaskbarCheck.IsChecked = false;
        _loading = false;
        TaskbarManager.RestoreWindowsTaskbar(force: true);
    }

    private void DockSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppConfig.Current.ShowDock = ShowDockCheck.IsChecked == true;
        AppConfig.Current.DockAutoHide = AutoHideDockCheck.IsChecked == true;
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void DockSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        AppConfig.Current.DockIconSize = IconSizeSlider.Value;
        AppConfig.Current.DockMagnification = MagSlider.Value;
        AppConfig.Current.DockBottomMargin = MarginSlider.Value;
        IconSizeLabel.Text = $"Icon Size: {IconSizeSlider.Value:F0} px";
        MagLabel.Text = $"Hover Magnification: {MagSlider.Value:F2}x";
        MarginLabel.Text = $"Distance from Bottom / Taskbar: {MarginSlider.Value:F0} px";
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void MenuBar_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppConfig.Current.ShowMenuBar = ShowMenuBarCheck.IsChecked == true;
        AppConfig.Current.ReserveMenuBarSpace = ReserveSpaceCheck.IsChecked == true;
        AppConfig.Current.MenuBarShowNetSpeed = ShowNetCheck.IsChecked == true;
        AppConfig.Current.MenuBarShowBattery = ShowBatteryCheck.IsChecked == true;
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void LockWidgets_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppConfig.Current.WidgetsLocked = LockWidgetsCheck.IsChecked == true;
        AppConfig.Current.Save();
    }

    private void ApplyCity_Click(object sender, RoutedEventArgs e)
    {
        AppConfig.Current.WeatherCity = string.IsNullOrWhiteSpace(CityBox.Text) ? "Auto" : CityBox.Text.Trim();
        AppConfig.Current.Save();
        _onWeatherCityChanged();
    }

    private void ApplyCountdown_Click(object sender, RoutedEventArgs e)
    {
        AppConfig.Current.CountdownTitle = string.IsNullOrWhiteSpace(CountdownTitleBox.Text) ? "Event" : CountdownTitleBox.Text.Trim();
        AppConfig.Current.CountdownDate = CountdownDateBox.Text.Trim();
        AppConfig.Current.Save();
        _onConfigChanged();
    }

    private void ApplyCalendar_Click(object sender, RoutedEventArgs e)
    {
        SaveCalendarFields();
        _onCalendarChanged();
    }

    private void Done_Click(object sender, RoutedEventArgs e)
    {
        SaveCalendarFields();
        _onCalendarChanged();
        Close();
    }

    private void SaveCalendarFields()
    {
        AppConfig.Current.HolidayCountryCode = string.IsNullOrWhiteSpace(HolidayCountryBox.Text) ? "IN" : HolidayCountryBox.Text.Trim().ToUpperInvariant();
        AppConfig.Current.GoogleCalendarIcsUrls = GoogleCalUrlsBox.Text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
        AppConfig.Current.Save();
    }
    private void Quit_Click(object sender, RoutedEventArgs e) => _onQuit();
}
