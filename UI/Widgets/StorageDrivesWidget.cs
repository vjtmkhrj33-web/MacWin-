using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using ProgressBar = System.Windows.Controls.ProgressBar;

namespace MacWin.UI.Widgets;

public class StorageDrivesWidget : DesktopWidgetWindow
{
    private readonly TextBlock _header;
    private readonly StackPanel _drivesPanel;

    public StorageDrivesWidget(Action openSettings, Action<string> onHide)
        : base("Storage", 268, 176, openSettings, onHide)
    {
        var root = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
        _header = new TextBlock { Text = "STORAGE DRIVES", FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        _drivesPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };

        root.Children.Add(_header);
        root.Children.Add(_drivesPanel);
        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Refresh();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        _header.Foreground = ThemeManager.Current.AccentBrush;
        Refresh();
    }

    private void Refresh()
    {
        _drivesPanel.Children.Clear();
        var p = ThemeManager.Current;
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.TotalSize > 0).Take(3))
            {
                double totalGb = d.TotalSize / (1024.0 * 1024 * 1024);
                double freeGb = d.TotalFreeSpace / (1024.0 * 1024 * 1024);
                double usedPct = (totalGb - freeGb) * 100.0 / totalGb;

                var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var name = string.IsNullOrWhiteSpace(d.VolumeLabel) ? d.Name.TrimEnd('\\') : $"{d.Name.TrimEnd('\\')} ({d.VolumeLabel})";
                var lbl = new TextBlock { Text = name, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = p.TextPrimary };
                var val = new TextBlock { Text = $"{freeGb:F0} GB free / {totalGb:F0} GB", FontSize = 11, Foreground = p.TextSecondary };
                Grid.SetColumn(lbl, 0);
                Grid.SetColumn(val, 1);
                row.Children.Add(lbl);
                row.Children.Add(val);

                var bar = new ProgressBar
                {
                    Height = 6,
                    Minimum = 0,
                    Maximum = 100,
                    Value = usedPct,
                    Foreground = usedPct > 85 ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 69, 58)) : p.AccentBrush,
                    Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255)),
                    BorderThickness = new Thickness(0),
                    Margin = new Thickness(0, 2, 0, 6)
                };

                _drivesPanel.Children.Add(row);
                _drivesPanel.Children.Add(bar);
            }
        }
        catch { }
    }
}
