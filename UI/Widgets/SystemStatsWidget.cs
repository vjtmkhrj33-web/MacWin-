using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using ProgressBar = System.Windows.Controls.ProgressBar;

namespace MacWin.UI.Widgets;

public class SystemStatsWidget : DesktopWidgetWindow
{
    private readonly SystemMonitorService _sysMon;
    private readonly TextBlock _titleText;
    private readonly TextBlock _cpuVal, _ramVal, _diskVal, _netVal;
    private readonly ProgressBar _cpuBar, _ramBar, _diskBar;

    public SystemStatsWidget(SystemMonitorService sysMon, Action openSettings, Action<string> onHide)
        : base("SystemStats", 268, 196, openSettings, onHide)
    {
        _sysMon = sysMon;
        var root = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };

        _titleText = new TextBlock { Text = "SYSTEM STATS", FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        root.Children.Add(_titleText);

        (_cpuVal, _cpuBar) = AddMetricRow(root, "CPU", "#FF0A84FF");
        (_ramVal, _ramBar) = AddMetricRow(root, "RAM", "#FF30D158");
        (_diskVal, _diskBar) = AddMetricRow(root, "Disk", "#FFFF9F0A");

        _netVal = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0) };
        root.Children.Add(_netVal);

        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Refresh();
    }

    private static (TextBlock Val, ProgressBar Bar) AddMetricRow(StackPanel parent, string label, string barHex)
    {
        var row = new Grid { Margin = new Thickness(0, 3, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var lbl = new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = ThemeManager.Current.TextSecondary };
        var val = new TextBlock { Text = "0%", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = ThemeManager.Current.TextPrimary };
        Grid.SetColumn(lbl, 0);
        Grid.SetColumn(val, 1);
        row.Children.Add(lbl);
        row.Children.Add(val);

        var bar = new ProgressBar
        {
            Height = 6,
            Minimum = 0,
            Maximum = 100,
            Foreground = (SolidColorBrush)new BrushConverter().ConvertFromString(barHex)!,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255)),
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 4)
        };

        parent.Children.Add(row);
        parent.Children.Add(bar);
        return (val, bar);
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _titleText.Foreground = p.AccentBrush;
        _cpuVal.Foreground = p.TextPrimary;
        _ramVal.Foreground = p.TextPrimary;
        _diskVal.Foreground = p.TextPrimary;
        _netVal.Foreground = p.TextSecondary;
    }

    private void Refresh()
    {
        var s = _sysMon.Sample();
        _cpuVal.Text = $"{s.CpuPercent:F0}%";
        _cpuBar.Value = s.CpuPercent;

        _ramVal.Text = $"{s.RamUsedGb:F1}/{s.RamTotalGb:F0} GB ({s.RamPercent:F0}%)";
        _ramBar.Value = s.RamPercent;

        _diskVal.Text = $"{s.DiskLabel} {s.DiskPercent:F0}%";
        _diskBar.Value = s.DiskPercent;

        _netVal.Text = $"Net  ↓ {SystemMonitorService.FormatSpeed(s.NetDownKbps)}   ↑ {SystemMonitorService.FormatSpeed(s.NetUpKbps)}";
    }
}
