using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Image = System.Windows.Controls.Image;
using Point = System.Windows.Point;

namespace MacWin.UI;

public class WindowPreviewPopup : Window
{
    private readonly StackPanel _cardsPanel;
    private readonly List<(IntPtr ThumbId, Border HostBorder)> _thumbs = new();
    private readonly Action<IntPtr> _onSelectWindow;
    private readonly Action<IntPtr> _onCloseWindow;
    private IntPtr _hwnd;

    public bool IsMouseOverPopup => IsVisible && IsMouseOver;

    public WindowPreviewPopup(Action<IntPtr> onSelectWindow, Action<IntPtr> onCloseWindow)
    {
        _onSelectWindow = onSelectWindow;
        _onCloseWindow = onCloseWindow;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;

        _cardsPanel = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal
        };

        var outer = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(8),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromArgb(236, 26, 26, 32)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
            Child = _cardsPanel
        };

        Content = outer;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.HideFromAltTab(_hwnd);
        };

        Closed += (_, _) => UnregisterAllThumbs();
    }

    public void ShowPreviews(List<RunningWindowInfo> windows, ImageSource? appIcon, Point anchorCenterScreen)
    {
        if (windows.Count == 0)
        {
            HidePopup();
            return;
        }

        UnregisterAllThumbs();
        _cardsPanel.Children.Clear();

        var p = ThemeManager.Current;
        foreach (var win in windows.Take(6))
        {
            var card = new Border
            {
                Width = 212,
                Height = 152,
                Margin = new Thickness(4),
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            card.MouseEnter += (_, _) => card.Background = new SolidColorBrush(Color.FromArgb(58, 255, 255, 255));
            card.MouseLeave += (_, _) => card.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            card.MouseLeftButtonUp += (_, _) =>
            {
                HidePopup();
                _onSelectWindow(win.Hwnd);
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Header: Icon + Title + Close X
            var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (appIcon != null)
            {
                var ico = new Image
                {
                    Source = appIcon,
                    Width = 15,
                    Height = 15,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(ico, 0);
                header.Children.Add(ico);
            }

            var titleTb = new TextBlock
            {
                Text = win.Title,
                Foreground = Brushes.White,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleTb, 1);
            header.Children.Add(titleTb);

            var closeBtn = new Button
            {
                Content = "×",
                Width = 18,
                Height = 18,
                FontSize = 12,
                Padding = new Thickness(0),
                Margin = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 190)),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            closeBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _onCloseWindow(win.Hwnd);
                HidePopup();
            };
            Grid.SetColumn(closeBtn, 2);
            header.Children.Add(closeBtn);

            // Live DWM thumbnail host
            var thumbHost = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                Tag = win.Hwnd
            };

            Grid.SetRow(header, 0);
            Grid.SetRow(thumbHost, 1);
            grid.Children.Add(header);
            grid.Children.Add(thumbHost);

            card.Child = grid;
            _cardsPanel.Children.Add(card);
        }

        if (!IsVisible) Show();
        UpdateLayout();

        // Position centered above the dock icon, clamped within screen bounds
        double screenW = SystemParameters.PrimaryScreenWidth;
        double left = anchorCenterScreen.X - ActualWidth / 2.0;
        left = Math.Clamp(left, 8, Math.Max(8, screenW - ActualWidth - 8));
        Left = Math.Round(left);
        Top = Math.Round(anchorCenterScreen.Y - ActualHeight - 10);

        RegisterAndPositionThumbs();
    }

    public void HidePopup()
    {
        UnregisterAllThumbs();
        if (IsVisible) Hide();
    }

    private void RegisterAndPositionThumbs()
    {
        if (_hwnd == IntPtr.Zero)
            _hwnd = new WindowInteropHelper(this).Handle;
        if (_hwnd == IntPtr.Zero) return;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        foreach (Border card in _cardsPanel.Children)
        {
            if (card.Child is not Grid g || g.Children.Count < 2 || g.Children[1] is not Border host)
                continue;
            if (host.Tag is not IntPtr srcHwnd || srcHwnd == IntPtr.Zero)
                continue;

            if (Win32Interop.DwmRegisterThumbnail(_hwnd, srcHwnd, out IntPtr thumbId) != 0 || thumbId == IntPtr.Zero)
                continue;

            var topLeft = host.TranslatePoint(new Point(0, 0), this);
            double boxW = host.ActualWidth;
            double boxH = host.ActualHeight;

            if (Win32Interop.DwmQueryThumbnailSourceSize(thumbId, out var srcSize) == 0 && srcSize.cx > 0 && srcSize.cy > 0)
            {
                double scale = Math.Min(boxW / srcSize.cx, boxH / srcSize.cy);
                double drawW = srcSize.cx * scale;
                double drawH = srcSize.cy * scale;
                double offX = (boxW - drawW) / 2.0;
                double offY = (boxH - drawH) / 2.0;

                var props = new Win32Interop.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = Win32Interop.DWM_TNP_RECTDESTINATION | Win32Interop.DWM_TNP_VISIBLE | Win32Interop.DWM_TNP_OPACITY | Win32Interop.DWM_TNP_SOURCECLIENTAREAONLY,
                    rcDestination = new Win32Interop.RECT
                    {
                        Left = (int)((topLeft.X + offX) * dpiX),
                        Top = (int)((topLeft.Y + offY) * dpiY),
                        Right = (int)((topLeft.X + offX + drawW) * dpiX),
                        Bottom = (int)((topLeft.Y + offY + drawH) * dpiY)
                    },
                    opacity = 255,
                    fVisible = true,
                    fSourceClientAreaOnly = false
                };
                Win32Interop.DwmUpdateThumbnailProperties(thumbId, ref props);
            }

            _thumbs.Add((thumbId, host));
        }
    }

    private void UnregisterAllThumbs()
    {
        foreach (var (thumbId, _) in _thumbs)
        {
            try { Win32Interop.DwmUnregisterThumbnail(thumbId); } catch { }
        }
        _thumbs.Clear();
    }
}
