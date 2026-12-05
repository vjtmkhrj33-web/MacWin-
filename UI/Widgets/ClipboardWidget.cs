using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;

namespace MacWin.UI.Widgets;

public class ClipboardWidget : DesktopWidgetWindow
{
    private readonly TextBlock _header;
    private readonly StackPanel _itemsPanel;
    private readonly List<string> _history = new();
    private string _lastSeen = "";

    public ClipboardWidget(Action openSettings, Action<string> onHide)
        : base("Clipboard", 268, 200, openSettings, onHide)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _header = new TextBlock
        {
            Text = "CLIPBOARD HISTORY (Click to Copy)",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 6)
        };

        _itemsPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _itemsPanel };

        Grid.SetRow(_header, 0);
        Grid.SetRow(scroll, 1);
        root.Children.Add(_header);
        root.Children.Add(scroll);
        CardBorder.Child = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        timer.Tick += (_, _) => PollClipboard();
        timer.Start();
        PollClipboard();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        _header.Foreground = ThemeManager.Current.AccentBrush;
        RebuildList();
    }

    private void PollClipboard()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText().Trim();
            if (string.IsNullOrWhiteSpace(text) || text == _lastSeen) return;

            _lastSeen = text;
            _history.RemoveAll(h => h == text);
            _history.Insert(0, text);
            if (_history.Count > 6) _history.RemoveAt(_history.Count - 1);
            RebuildList();
        }
        catch { }
    }

    private void RebuildList()
    {
        _itemsPanel.Children.Clear();
        var p = ThemeManager.Current;

        if (_history.Count == 0)
        {
            _itemsPanel.Children.Add(new TextBlock
            {
                Text = "Copy any text to see it here.",
                FontSize = 11.5,
                Foreground = p.TextSecondary
            });
            return;
        }

        foreach (var item in _history)
        {
            string preview = item.Replace("\r", " ").Replace("\n", " ");
            if (preview.Length > 42) preview = preview[..42] + "…";

            var btn = new Button
            {
                Content = preview,
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 2),
                Padding = new Thickness(8, 5, 8, 5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                Foreground = p.TextPrimary,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.Click += (_, _) =>
            {
                try
                {
                    _lastSeen = item;
                    Clipboard.SetText(item);
                }
                catch { }
            };
            _itemsPanel.Children.Add(btn);
        }
    }
}
