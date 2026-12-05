using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;

namespace MacWin.UI.Widgets;

public class MediaWidget : DesktopWidgetWindow
{
    private readonly MediaService _media;
    private readonly Image _artImg;
    private readonly TextBlock _artPlaceholder;
    private readonly TextBlock _titleText;
    private readonly TextBlock _artistText;
    private readonly Button _playBtn;

    public MediaWidget(MediaService media, Action openSettings, Action<string> onHide)
        : base("Media", 268, 144, openSettings, onHide)
    {
        _media = media;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var artBox = new Border
        {
            Width = 86,
            Height = 86,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(45, 255, 255, 255)),
            ClipToBounds = true,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var artGrid = new Grid();
        _artPlaceholder = new TextBlock
        {
            Text = "🎵",
            FontSize = 30,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _artImg = new Image { Stretch = Stretch.UniformToFill };
        artGrid.Children.Add(_artPlaceholder);
        artGrid.Children.Add(_artImg);
        artBox.Child = artGrid;

        var right = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
        _titleText = new TextBlock { Text = "Nothing Playing", FontSize = 13.5, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        _artistText = new TextBlock { Text = "Play music or video", FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 10) };

        var controls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var prevBtn = MakeCtrlBtn("⏮", async () => { await _media.PreviousAsync(); await RefreshAsync(); });
        _playBtn = MakeCtrlBtn("▶", async () => { await _media.TogglePlayPauseAsync(); await RefreshAsync(); });
        var nextBtn = MakeCtrlBtn("⏭", async () => { await _media.NextAsync(); await RefreshAsync(); });

        controls.Children.Add(prevBtn);
        controls.Children.Add(_playBtn);
        controls.Children.Add(nextBtn);

        right.Children.Add(_titleText);
        right.Children.Add(_artistText);
        right.Children.Add(controls);

        Grid.SetColumn(artBox, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(artBox);
        grid.Children.Add(right);

        CardBorder.Child = grid;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += async (_, _) => await RefreshAsync();
        timer.Start();
        Loaded += async (_, _) => await RefreshAsync();
    }

    private static Button MakeCtrlBtn(string text, Func<Task> onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 15,
            Width = 34,
            Height = 30,
            Margin = new Thickness(0, 0, 6, 0),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
            Foreground = ThemeManager.Current.TextPrimary,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btn.Click += async (_, _) => await onClick();
        return btn;
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _titleText.Foreground = p.TextPrimary;
        _artistText.Foreground = p.TextSecondary;
        _playBtn.Foreground = p.TextPrimary;
    }

    private async Task RefreshAsync()
    {
        var snap = await _media.GetCurrentMediaAsync();
        _titleText.Text = snap.Title;
        _artistText.Text = snap.Artist;
        _playBtn.Content = snap.IsPlaying ? "⏸" : "▶";
        _artImg.Source = snap.Thumbnail;
        _artPlaceholder.Visibility = snap.Thumbnail == null ? Visibility.Visible : Visibility.Collapsed;
    }
}
