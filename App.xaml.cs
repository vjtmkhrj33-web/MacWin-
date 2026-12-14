using System.IO;
using System.Windows;
using MacWin.Core;
using MacWin.UI;
using MacWin.UI.Widgets;
using Application = System.Windows.Application;

namespace MacWin;

public partial class App : Application
{
    private WindowTrackerService? _tracker;
    private SystemMonitorService? _sysMon;
    private MediaService? _media;
    private WeatherService? _weather;
    private CalendarService? _calendar;
    private DockWindow? _dock;
    private MenuBarWindow? _menuBar;
    private WidgetManager? _widgetManager;
    private SettingsWindow? _settingsWindow;
    private System.Windows.Forms.NotifyIcon? _trayIcon;

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MacWin", "macwin.log");

    private static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}{Environment.NewLine}");
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log("MacWin OnStartup entered.");

        if (e.Args.Any(a => a.Equals("--restore", StringComparison.OrdinalIgnoreCase)))
        {
            TaskbarManager.RestoreWindowsTaskbar(force: true);
            Shutdown();
            return;
        }

        // Safety net: always restore Windows taskbar on unexpected crash or exit
        AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
        {
            Log($"UnhandledException: {exArgs.ExceptionObject}");
            TaskbarManager.RestoreWindowsTaskbar(force: true);
        };
        DispatcherUnhandledException += (_, args) =>
        {
            Log($"DispatcherUnhandledException: {args.Exception}");
            args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log($"UnobservedTaskException: {args.Exception}");
            args.SetObserved();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            Log("ProcessExit triggered.");
            TaskbarManager.RestoreWindowsTaskbar();
        };

        try
        {
            SetupTrayIcon();

            _tracker = new WindowTrackerService();
            _tracker.Start();
            _sysMon = new SystemMonitorService();
            _media = new MediaService();
            _weather = new WeatherService();
            _calendar = new CalendarService();

            _widgetManager = new WidgetManager(_sysMon, _media, _weather, _calendar, OpenSettings);
            _dock = new DockWindow(_tracker, OpenSettings);
            _menuBar = new MenuBarWindow(_tracker, _sysMon, OpenSettings, () => _widgetManager.ToggleAllVisibility(), QuitApp);

            ApplyAllSettings();
            Log("ApplyAllSettings completed.");
        }
        catch (Exception ex)
        {
            Log($"Startup error: {ex}");
            System.Windows.MessageBox.Show($"MacWin failed to start:\n{ex.Message}", "MacWin Error", MessageBoxButton.OK, MessageBoxImage.Error);
            QuitApp();
        }
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "MacWin (Dock, Menu Bar & Widgets)",
            Visible = true
        };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Settings...", null, (_, _) => Dispatcher.Invoke(OpenSettings));
        menu.Items.Add("Toggle Widgets", null, (_, _) => Dispatcher.Invoke(() => _widgetManager?.ToggleAllVisibility()));
        menu.Items.Add("Restore Windows Taskbar", null, (_, _) => TaskbarManager.RestoreWindowsTaskbar(force: true));
        menu.Items.Add("-");
        menu.Items.Add("Quit MacWin", null, (_, _) => Dispatcher.Invoke(QuitApp));
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(OpenSettings);
    }

    private void ApplyAllSettings()
    {
        var cfg = AppConfig.Current;

        if (cfg.HideWindowsTaskbar)
            TaskbarManager.HideWindowsTaskbar();
        else
            TaskbarManager.RestoreWindowsTaskbar();

        if (_dock != null)
        {
            if (cfg.ShowDock)
            {
                if (!_dock.IsVisible) _dock.Show();
                _dock.ApplyTheme();
                _dock.RebuildDockItems();
            }
            else if (_dock.IsVisible)
            {
                _dock.Hide();
            }
        }

        if (_menuBar != null)
        {
            if (cfg.ShowMenuBar)
            {
                if (!_menuBar.IsVisible) _menuBar.Show();
                _menuBar.ApplyTheme();
                _menuBar.UpdateAppBarReservation();
            }
            else if (_menuBar.IsVisible)
            {
                _menuBar.Hide();
                _menuBar.UpdateAppBarReservation();
            }
        }

        if (_widgetManager != null)
        {
            _widgetManager.SyncWithConfig();
            _widgetManager.ApplyThemeAll();
        }
    }

    private void OpenSettings()
    {
        if (_settingsWindow != null && _settingsWindow.IsVisible)
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(
            onConfigChanged: ApplyAllSettings,
            onWeatherCityChanged: async () =>
            {
                if (_widgetManager != null) await _widgetManager.RefreshWeatherAsync();
            },
            onCalendarChanged: async () =>
            {
                if (_widgetManager != null) await _widgetManager.RefreshCalendarAsync();
            },
            onQuit: QuitApp);
        _settingsWindow.Show();
    }

    private void QuitApp()
    {
        TaskbarManager.RestoreWindowsTaskbar(force: true);
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _widgetManager?.CloseAll();
        _dock?.Close();
        _menuBar?.Close();
        _tracker?.Dispose();
        Shutdown();
    }
}
