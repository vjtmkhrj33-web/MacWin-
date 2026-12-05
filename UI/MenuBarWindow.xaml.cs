using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using MacWin.Core;
using Button = System.Windows.Controls.Button;

namespace MacWin.UI;

public partial class MenuBarWindow : Window
{
    private readonly WindowTrackerService _tracker;
    private readonly SystemMonitorService _sysMon;
    private readonly Action _openSettings;
    private readonly Action _toggleWidgetsVisibility;
    private readonly Action _quitApp;
    private readonly DispatcherTimer _tickTimer;
    private IntPtr _lastExternalHwnd;
    private bool _appBarRegistered;

    public MenuBarWindow(
        WindowTrackerService tracker,
        SystemMonitorService sysMon,
        Action openSettings,
        Action toggleWidgetsVisibility,
        Action quitApp)
    {
        InitializeComponent();
        _tracker = tracker;
        _sysMon = sysMon;
        _openSettings = openSettings;
        _toggleWidgetsVisibility = toggleWidgetsVisibility;
        _quitApp = quitApp;

        Resources["MenuBarBtn"] = CreateMenuButtonStyle();

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.HideFromAltTab(hwnd);
            PositionAtTop();
            ApplyTheme();
            UpdateAppBarReservation();
        };

        Closing += (_, _) => UnregisterAppBar();

        _tracker.ActiveAppChanged += (name, hwnd) =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (name != "MacWin" && hwnd != IntPtr.Zero)
                    _lastExternalHwnd = hwnd;
                ActiveAppText.Text = name == "MacWin" ? "MacWin" : name;
            });
        };

        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += (_, _) => UpdateStatus();
        _tickTimer.Start();
        UpdateStatus();
    }

    private Style CreateMenuButtonStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(BackgroundProperty, System.Windows.Media.Brushes.Transparent));
        style.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(8, 2, 8, 2)));
        style.Setters.Add(new Setter(FontSizeProperty, 12.5));
        style.Setters.Add(new Setter(CursorProperty, System.Windows.Input.Cursors.Hand));
        return style;
    }

    public void PositionAtTop()
    {
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = 30;
    }

    public void ApplyTheme()
    {
        var palette = ThemeManager.Current;
        BarRoot.Background = palette.MenuBarBrush;
        BarRoot.BorderBrush = palette.BorderBrush;

        AppleMenuBtn.Foreground = palette.TextPrimary;
        ActiveAppText.Foreground = palette.TextPrimary;
        NetSpeedBtn.Foreground = palette.TextSecondary;
        BatteryBtn.Foreground = palette.TextPrimary;
        ClockBtn.Foreground = palette.TextPrimary;
        WifiBtn.Foreground = palette.TextPrimary;
        VolBtn.Foreground = palette.TextPrimary;
        ControlCenterBtn.Foreground = palette.TextPrimary;

        foreach (var child in ((StackPanel)((Grid)BarRoot.Child).Children[0]).Children)
        {
            if (child is Button b && b != AppleMenuBtn)
                b.Foreground = palette.TextPrimary;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            Win32Interop.EnableAcrylicBlur(hwnd, palette.AcrylicTintAbgr);
    }

    public void UpdateAppBarReservation()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (AppConfig.Current.ReserveMenuBarSpace && IsVisible)
        {
            RegisterAppBar(hwnd);
        }
        else
        {
            UnregisterAppBar();
        }
    }

    private void RegisterAppBar(IntPtr hwnd)
    {
        var abd = new Win32Interop.APPBARDATA
        {
            cbSize = Marshal.SizeOf<Win32Interop.APPBARDATA>(),
            hWnd = hwnd,
            uEdge = Win32Interop.ABE_TOP
        };

        if (!_appBarRegistered)
        {
            Win32Interop.SHAppBarMessage(Win32Interop.ABM_NEW, ref abd);
            _appBarRegistered = true;
        }

        // Convert WPF DIPs to physical pixels for AppBar
        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        abd.rc = new Win32Interop.RECT
        {
            Left = 0,
            Top = 0,
            Right = (int)(SystemParameters.PrimaryScreenWidth * dpiX),
            Bottom = (int)(30 * dpiY)
        };

        Win32Interop.SHAppBarMessage(Win32Interop.ABM_QUERYPOS, ref abd);
        Win32Interop.SHAppBarMessage(Win32Interop.ABM_SETPOS, ref abd);
    }

    private void UnregisterAppBar()
    {
        if (!_appBarRegistered) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        var abd = new Win32Interop.APPBARDATA
        {
            cbSize = Marshal.SizeOf<Win32Interop.APPBARDATA>(),
            hWnd = hwnd
        };
        Win32Interop.SHAppBarMessage(Win32Interop.ABM_REMOVE, ref abd);
        _appBarRegistered = false;
    }

    private void UpdateStatus()
    {
        ClockBtn.Content = DateTime.Now.ToString("ddd MMM d  h:mm tt");

        var cfg = AppConfig.Current;
        var snap = _sysMon.Sample();

        if (cfg.MenuBarShowNetSpeed)
        {
            NetSpeedBtn.Visibility = Visibility.Visible;
            NetSpeedBtn.Content = $"↓ {SystemMonitorService.FormatSpeed(snap.NetDownKbps)}  ↑ {SystemMonitorService.FormatSpeed(snap.NetUpKbps)}";
        }
        else
        {
            NetSpeedBtn.Visibility = Visibility.Collapsed;
        }

        if (cfg.MenuBarShowBattery && snap.HasBattery)
        {
            BatteryBtn.Visibility = Visibility.Visible;
            BatteryBtn.Content = snap.IsCharging ? $"⚡ {snap.BatteryPercent}%" : $"🔋 {snap.BatteryPercent}%";
        }
        else
        {
            BatteryBtn.Visibility = Visibility.Collapsed;
        }
    }

    private void AppleMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        var settingsMi = new MenuItem { Header = "System Settings..." };
        settingsMi.Click += (_, _) => _openSettings();
        menu.Items.Add(settingsMi);

        var widgetsMi = new MenuItem { Header = "Toggle Desktop Widgets" };
        widgetsMi.Click += (_, _) => _toggleWidgetsVisibility();
        menu.Items.Add(widgetsMi);

        menu.Items.Add(new Separator());

        var restoreTb = new MenuItem { Header = TaskbarManager.IsWindowsTaskbarVisible() ? "Hide Windows Taskbar" : "Restore Windows Taskbar" };
        restoreTb.Click += (_, _) =>
        {
            if (TaskbarManager.IsWindowsTaskbarVisible())
            {
                AppConfig.Current.HideWindowsTaskbar = true;
                TaskbarManager.HideWindowsTaskbar();
            }
            else
            {
                AppConfig.Current.HideWindowsTaskbar = false;
                TaskbarManager.RestoreWindowsTaskbar(force: true);
            }
            AppConfig.Current.Save();
        };
        menu.Items.Add(restoreTb);

        var lockMi = new MenuItem { Header = "Lock Screen" };
        lockMi.Click += (_, _) => Process.Start(new ProcessStartInfo("rundll32.exe", "user32.dll,LockWorkStation") { UseShellExecute = true });
        menu.Items.Add(lockMi);

        menu.Items.Add(new Separator());

        var quitMi = new MenuItem { Header = "Quit MacWin (Restores Taskbar)" };
        quitMi.Click += (_, _) => _quitApp();
        menu.Items.Add(quitMi);

        menu.PlacementTarget = AppleMenuBtn;
        menu.IsOpen = true;
    }

    private void WindowMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        var minMi = new MenuItem { Header = "Minimize Active Window" };
        minMi.Click += (_, _) =>
        {
            if (_lastExternalHwnd != IntPtr.Zero)
                Win32Interop.ShowWindow(_lastExternalHwnd, Win32Interop.SW_MINIMIZE);
        };
        var maxMi = new MenuItem { Header = "Maximize Active Window" };
        maxMi.Click += (_, _) =>
        {
            if (_lastExternalHwnd != IntPtr.Zero)
                Win32Interop.ShowWindow(_lastExternalHwnd, Win32Interop.SW_SHOWMAXIMIZED);
        };
        var closeMi = new MenuItem { Header = "Close Active Window" };
        closeMi.Click += (_, _) =>
        {
            if (_lastExternalHwnd != IntPtr.Zero)
                Win32Interop.PostMessage(_lastExternalHwnd, Win32Interop.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        };
        menu.Items.Add(minMi);
        menu.Items.Add(maxMi);
        menu.Items.Add(new Separator());
        menu.Items.Add(closeMi);
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void GoMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        void AddFolder(string label, Environment.SpecialFolder folder)
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", Environment.GetFolderPath(folder)) { UseShellExecute = true });
            menu.Items.Add(mi);
        }
        AddFolder("Desktop", Environment.SpecialFolder.Desktop);
        AddFolder("Documents", Environment.SpecialFolder.MyDocuments);
        var dl = new MenuItem { Header = "Downloads" };
        dl.Click += (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")) { UseShellExecute = true });
        menu.Items.Add(dl);
        menu.Items.Add(new Separator());
        var showDesktop = new MenuItem { Header = "Show Desktop" };
        showDesktop.Click += (_, _) => TaskbarManager.ShowDesktop();
        menu.Items.Add(showDesktop);

        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void WidgetsBtn_Click(object sender, RoutedEventArgs e) => _toggleWidgetsVisibility();
    private void SearchBtn_Click(object sender, RoutedEventArgs e) => TaskbarManager.OpenSearch();

    private static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
    }

    private static MenuItem MakeItem(string header, Action onClick)
    {
        var mi = new MenuItem { Header = header };
        mi.Click += (_, _) => onClick();
        return mi;
    }

    private void NetSpeedBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Network & Internet Settings...", () => OpenUri("ms-settings:network")));
        menu.Items.Add(MakeItem(AppConfig.Current.MenuBarShowNetSpeed ? "Hide Net Speed" : "Show Net Speed", () =>
        {
            AppConfig.Current.MenuBarShowNetSpeed = !AppConfig.Current.MenuBarShowNetSpeed;
            AppConfig.Current.Save();
            UpdateStatus();
        }));
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void WifiBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Windows Quick Settings (Win+A)", () => Win32Interop.SendKeyCombo(Win32Interop.VK_LWIN, Win32Interop.VK_A)));
        menu.Items.Add(MakeItem("Wi-Fi Settings...", () => OpenUri("ms-settings:network-wifi")));
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void BatteryBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Power & Battery Settings...", () => OpenUri("ms-settings:powersleep")));
        menu.Items.Add(MakeItem(AppConfig.Current.MenuBarShowBattery ? "Hide Battery %" : "Show Battery %", () =>
        {
            AppConfig.Current.MenuBarShowBattery = !AppConfig.Current.MenuBarShowBattery;
            AppConfig.Current.Save();
            UpdateStatus();
        }));
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void VolBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Mute / Unmute", () => Win32Interop.SendKeyCombo(Win32Interop.VK_VOLUME_MUTE)));
        menu.Items.Add(MakeItem("Volume Up (+)", () => Win32Interop.SendKeyCombo(Win32Interop.VK_VOLUME_UP)));
        menu.Items.Add(MakeItem("Volume Down (−)", () => Win32Interop.SendKeyCombo(Win32Interop.VK_VOLUME_DOWN)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Sound Settings...", () => OpenUri("ms-settings:sound")));
        menu.Items.Add(MakeItem("Volume Mixer...", () => OpenUri("ms-settings:apps-volume")));
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void ControlCenterBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Bluetooth Settings...", () => OpenUri("ms-settings:bluetooth")));
        menu.Items.Add(MakeItem("Display & Brightness...", () => OpenUri("ms-settings:display")));
        menu.Items.Add(new Separator());
        foreach (var theme in new[] { "DarkGlass", "Midnight", "LightGlass" })
        {
            string t = theme;
            string prefix = AppConfig.Current.Theme == t ? "✓ " : "   ";
            menu.Items.Add(MakeItem($"{prefix}Theme: {t}", () =>
            {
                AppConfig.Current.Theme = t;
                AppConfig.Current.Save();
                ApplyTheme();
            }));
        }
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    private void ClockBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Notification Center & Calendar (Win+N)", () => Win32Interop.SendKeyCombo(Win32Interop.VK_LWIN, Win32Interop.VK_N)));
        menu.Items.Add(MakeItem("Date & Time Settings...", () => OpenUri("ms-settings:dateandtime")));
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }
}
