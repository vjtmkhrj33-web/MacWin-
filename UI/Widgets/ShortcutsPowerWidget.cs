using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using Button = System.Windows.Controls.Button;

namespace MacWin.UI.Widgets;

public class ShortcutsPowerWidget : DesktopWidgetWindow
{
    private readonly SystemMonitorService _sysMon;
    private readonly TextBlock _header, _powerText;
    private readonly UniformGrid _grid;

    public ShortcutsPowerWidget(SystemMonitorService sysMon, Action openSettings, Action<string> onHide)
        : base("ShortcutsPower", 268, 176, openSettings, onHide)
    {
        _sysMon = sysMon;
        var root = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
        _header = new TextBlock { Text = "QUICK LAUNCH & POWER", FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        root.Children.Add(_header);

        _grid = new UniformGrid { Columns = 3, Rows = 2 };
        AddTile("📁 Downloads", () => OpenFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")));
        AddTile("📄 Docs", () => OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
        AddTile("💻 Terminal", () => Launch("wt.exe", "cmd.exe"));
        AddTile("🌐 Browser", () => Launch("msedge.exe", "explorer.exe"));
        AddTile("🔵 Bluetooth", () => LaunchUri("ms-settings:bluetooth"));
        AddTile("⚙️ Settings", openSettings);

        root.Children.Add(_grid);

        _powerText = new TextBlock { Text = "🔋 Battery: Checking...", FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0) };
        root.Children.Add(_powerText);

        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) => RefreshPower();
        timer.Start();
        RefreshPower();
    }

    private void AddTile(string label, Action action)
    {
        var btn = new Button
        {
            Content = label,
            FontSize = 11,
            Margin = new Thickness(3),
            Padding = new Thickness(4, 8, 4, 8),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
            Foreground = ThemeManager.Current.TextPrimary,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btn.Click += (_, _) => action();
        _grid.Children.Add(btn);
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _header.Foreground = p.AccentBrush;
        _powerText.Foreground = p.TextSecondary;
        foreach (var child in _grid.Children)
            if (child is Button b) b.Foreground = p.TextPrimary;
    }

    private void RefreshPower()
    {
        var s = _sysMon.Sample();
        if (!s.HasBattery)
        {
            _powerText.Text = "🔌 AC Power Connected (Desktop)";
        }
        else
        {
            _powerText.Text = s.IsCharging
                ? $"⚡ Charging • {s.BatteryPercent}%"
                : $"🔋 On Battery • {s.BatteryPercent}% remaining";
        }
    }

    private static void OpenFolder(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true }); } catch { }
    }

    private static void Launch(string primary, string fallback)
    {
        try { Process.Start(new ProcessStartInfo(primary) { UseShellExecute = true }); }
        catch
        {
            try { Process.Start(new ProcessStartInfo(fallback) { UseShellExecute = true }); } catch { }
        }
    }

    private static void LaunchUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
    }
}
