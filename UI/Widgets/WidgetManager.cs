using MacWin.Core;

namespace MacWin.UI.Widgets;

public class WidgetManager
{
    private readonly SystemMonitorService _sysMon;
    private readonly MediaService _media;
    private readonly WeatherService _weather;
    private readonly CalendarService _calendar;
    private readonly Action _openSettings;
    private readonly Dictionary<string, DesktopWidgetWindow> _activeWidgets = new();
    private bool _allHidden;

    public WidgetManager(SystemMonitorService sysMon, MediaService media, WeatherService weather, CalendarService calendar, Action openSettings)
    {
        _sysMon = sysMon;
        _media = media;
        _weather = weather;
        _calendar = calendar;
        _openSettings = openSettings;
    }

    public void SyncWithConfig()
    {
        foreach (var kv in AppConfig.Current.Widgets)
        {
            bool shouldShow = kv.Value.Enabled && !_allHidden;
            if (shouldShow && !_activeWidgets.ContainsKey(kv.Key))
            {
                var w = CreateWidget(kv.Key);
                if (w != null)
                {
                    _activeWidgets[kv.Key] = w;
                    w.Show();
                }
            }
            else if (!shouldShow && _activeWidgets.TryGetValue(kv.Key, out var existing))
            {
                existing.Close();
                _activeWidgets.Remove(kv.Key);
            }
        }
    }

    public void ToggleAllVisibility()
    {
        _allHidden = !_allHidden;
        SyncWithConfig();
    }

    public void ApplyThemeAll()
    {
        foreach (var w in _activeWidgets.Values)
            w.ApplyTheme();
    }

    public async Task RefreshWeatherAsync()
    {
        if (_activeWidgets.TryGetValue("Weather", out var w) && w is WeatherWidget ww)
            await ww.RefreshAsync();
    }

    public async Task RefreshCalendarAsync()
    {
        if (_activeWidgets.TryGetValue("ClockCalendar", out var w) && w is ClockCalendarWidget cw)
            await cw.RefreshAgendaAsync();
    }

    public void CloseAll()
    {
        foreach (var w in _activeWidgets.Values.ToList())
            w.Close();
        _activeWidgets.Clear();
    }

    private void HideWidget(string key)
    {
        if (AppConfig.Current.Widgets.TryGetValue(key, out var placement))
        {
            placement.Enabled = false;
            AppConfig.Current.Save();
        }
        SyncWithConfig();
    }

    private DesktopWidgetWindow? CreateWidget(string key) => key switch
    {
        "ClockCalendar" => new ClockCalendarWidget(_calendar, _openSettings, HideWidget),
        "SystemStats" => new SystemStatsWidget(_sysMon, _openSettings, HideWidget),
        "Media" => new MediaWidget(_media, _openSettings, HideWidget),
        "Weather" => new WeatherWidget(_weather, _openSettings, HideWidget),
        "NotesTodo" => new NotesTodoWidget(_openSettings, HideWidget),
        "ShortcutsPower" => new ShortcutsPowerWidget(_sysMon, _openSettings, HideWidget),
        "FocusTimer" => new FocusTimerWidget(_openSettings, HideWidget),
        "Clipboard" => new ClipboardWidget(_openSettings, HideWidget),
        "Storage" => new StorageDrivesWidget(_openSettings, HideWidget),
        "Countdown" => new CountdownWidget(_openSettings, HideWidget),
        _ => null
    };
}
