using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;

namespace MacWin.UI.Widgets;

public class DesktopWidgetWindow : Window
{
    public string WidgetKey { get; }
    protected Border CardBorder { get; }
    private readonly double _baseWidth;
    private readonly double _baseHeight;
    private readonly Action _openSettings;
    private readonly Action<string> _onHide;

    public DesktopWidgetWindow(string widgetKey, double width, double height, Action openSettings, Action<string> onHide)
    {
        WidgetKey = widgetKey;
        _baseWidth = width;
        _baseHeight = height;
        _openSettings = openSettings;
        _onHide = onHide;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Width = width;
        Height = height;

        if (AppConfig.Current.Widgets.TryGetValue(widgetKey, out var placement))
        {
            Left = placement.Left;
            Top = placement.Top;
        }

        CardBorder = new Border
        {
            CornerRadius = new CornerRadius(20),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(2),
            ClipToBounds = true
        };

        Content = CardBorder;
        ContextMenu = BuildContextMenu();

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && !AppConfig.Current.WidgetsLocked)
            {
                try { DragMove(); } catch { }
                SavePosition();
            }
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.HideFromAltTab(hwnd);
            PinToBottom(hwnd);
            ApplyShapeAndScale();
            ApplyTheme();
        };

        Activated += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            PinToBottom(hwnd);
        };
    }

    private static void PinToBottom(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        Win32Interop.SetWindowPos(hwnd, Win32Interop.HWND_BOTTOM, 0, 0, 0, 0,
            Win32Interop.SWP_NOMOVE | Win32Interop.SWP_NOSIZE | Win32Interop.SWP_NOACTIVATE);
    }

    public void ApplyShapeAndScale()
    {
        if (!AppConfig.Current.Widgets.TryGetValue(WidgetKey, out var p))
            p = new WidgetPlacement();

        double scale = p.Scale is >= 0.7 and <= 1.5 ? p.Scale : 1.0;

        if (p.Shape == "Circle")
        {
            double side = Math.Max(_baseWidth, _baseHeight);
            Width = side * scale;
            Height = side * scale;
            CardBorder.CornerRadius = new CornerRadius(side * scale / 2.0);
            CardBorder.Padding = new Thickness(20);
        }
        else
        {
            Width = _baseWidth * scale;
            Height = _baseHeight * scale;
            CardBorder.Padding = new Thickness(14);
            CardBorder.CornerRadius = p.Shape switch
            {
                "Squircle" => new CornerRadius(34),
                "Pill" => new CornerRadius(Math.Min(Width, Height) / 2.0),
                "Sharp" => new CornerRadius(6),
                _ => new CornerRadius(20) // Card
            };
        }

        CardBorder.LayoutTransform = new ScaleTransform(scale, scale);
        Width = p.Shape == "Circle" ? Math.Max(_baseWidth, _baseHeight) * scale : _baseWidth * scale;
        Height = p.Shape == "Circle" ? Math.Max(_baseWidth, _baseHeight) * scale : _baseHeight * scale;
    }

    public virtual void ApplyTheme()
    {
        var palette = ThemeManager.Current;
        CardBorder.Background = palette.SurfaceBrush;
        CardBorder.BorderBrush = palette.BorderBrush;
        ApplyShapeAndScale();
    }

    private void SavePosition()
    {
        if (!AppConfig.Current.Widgets.TryGetValue(WidgetKey, out var placement))
        {
            placement = new WidgetPlacement { Enabled = true };
            AppConfig.Current.Widgets[WidgetKey] = placement;
        }
        placement.Left = Left;
        placement.Top = Top;
        AppConfig.Current.Save();
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        // Shape submenu
        var shapeMenu = new MenuItem { Header = "Shape" };
        foreach (var shape in new[] { "Card", "Squircle", "Pill", "Circle", "Sharp" })
        {
            var sMi = new MenuItem { Header = shape };
            sMi.Click += (_, _) =>
            {
                if (AppConfig.Current.Widgets.TryGetValue(WidgetKey, out var p))
                {
                    p.Shape = shape;
                    AppConfig.Current.Save();
                    ApplyShapeAndScale();
                }
            };
            shapeMenu.Items.Add(sMi);
        }
        menu.Items.Add(shapeMenu);

        // Size submenu
        var sizeMenu = new MenuItem { Header = "Size" };
        foreach (var (label, val) in new[] { ("Compact (0.85x)", 0.85), ("Standard (1.0x)", 1.0), ("Large (1.2x)", 1.2) })
        {
            var szMi = new MenuItem { Header = label };
            szMi.Click += (_, _) =>
            {
                if (AppConfig.Current.Widgets.TryGetValue(WidgetKey, out var p))
                {
                    p.Scale = val;
                    AppConfig.Current.Save();
                    ApplyShapeAndScale();
                }
            };
            sizeMenu.Items.Add(szMi);
        }
        menu.Items.Add(sizeMenu);
        menu.Items.Add(new Separator());

        var lockMi = new MenuItem { Header = AppConfig.Current.WidgetsLocked ? "Unlock Widget Positions" : "Lock Widget Positions" };
        lockMi.Click += (_, _) =>
        {
            AppConfig.Current.WidgetsLocked = !AppConfig.Current.WidgetsLocked;
            AppConfig.Current.Save();
            lockMi.Header = AppConfig.Current.WidgetsLocked ? "Unlock Widget Positions" : "Lock Widget Positions";
        };

        var hideMi = new MenuItem { Header = "Hide This Widget" };
        hideMi.Click += (_, _) => _onHide(WidgetKey);

        var settingsMi = new MenuItem { Header = "Widget Settings..." };
        settingsMi.Click += (_, _) => _openSettings();

        menu.Items.Add(lockMi);
        menu.Items.Add(hideMi);
        menu.Items.Add(new Separator());
        menu.Items.Add(settingsMi);
        return menu;
    }
}
