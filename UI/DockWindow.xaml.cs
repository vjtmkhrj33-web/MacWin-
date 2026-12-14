using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MacWin.Core;
using DragEventArgs = System.Windows.DragEventArgs;
using DataFormats = System.Windows.DataFormats;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Image = System.Windows.Controls.Image;

namespace MacWin.UI;

public partial class DockWindow : Window
{
    private readonly WindowTrackerService _tracker;
    private readonly Action _openSettings;
    private readonly List<DockItemView> _itemViews = new();
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _autoHideTimer;
    private readonly DispatcherTimer _animTimer;
    private readonly DispatcherTimer _hoverPreviewTimer;
    private readonly WindowPreviewPopup _previewPopup;
    private DockItemView? _hoveredItem;
    private double _mouseX = -1;
    private bool _isHovered;
    private bool _isHiddenByAutoHide;

    private class DockItemView
    {
        public Border Container { get; init; } = null!;
        public Border IconBox { get; init; } = null!;
        public Border RunningIndicator { get; init; } = null!;
        public ImageSource? IconImage { get; init; }
        public string Title { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string Arguments { get; init; } = "";
        public bool IsPinned { get; init; }
        public bool IsSystem { get; init; }
        public List<RunningWindowInfo> RunningWindows { get; init; } = new();
        public double CurrentSize { get; set; }
        public double TargetSize { get; set; }
        public Action? CustomAction { get; init; }
    }

    public DockWindow(WindowTrackerService tracker, Action openSettings)
    {
        InitializeComponent();
        _tracker = tracker;
        _openSettings = openSettings;

        _previewPopup = new WindowPreviewPopup(
            onSelectWindow: FocusWindow,
            onCloseWindow: hwnd =>
            {
                Win32Interop.PostMessage(hwnd, Win32Interop.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                RebuildDockItems();
            });

        _hoverPreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _hoverPreviewTimer.Tick += (_, _) =>
        {
            _hoverPreviewTimer.Stop();
            if (_isHovered && _hoveredItem != null && !_hoveredItem.IsSystem && _hoveredItem.RunningWindows.Count > 0)
            {
                ShowItemPreview(_hoveredItem);
            }
        };

        Closing += (_, _) => _previewPopup.Close();

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.HideFromAltTab(hwnd);
            ApplyTheme();
            CenterOnScreen();
        };

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _refreshTimer.Tick += (_, _) =>
        {
            if (!_isHovered) RebuildDockItems();
        };
        _refreshTimer.Start();

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _autoHideTimer.Tick += (_, _) => HandleAutoHide();
        _autoHideTimer.Start();

        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _animTimer.Tick += (_, _) => AnimateIcons();
        _animTimer.Start();

        _tracker.WindowsChanged += () => Dispatcher.BeginInvoke(() =>
        {
            if (!_isHovered) RebuildDockItems();
        });

        Loaded += (_, _) =>
        {
            RebuildDockItems();
            CenterOnScreen();
        };
    }

    public void ApplyTheme()
    {
        var palette = ThemeManager.Current;
        DockPill.Background = palette.SurfaceBrush;
        DockPill.BorderBrush = palette.BorderBrush;
    }

    public void RebuildDockItems()
    {
        var cfg = AppConfig.Current;
        double baseSize = cfg.DockIconSize;
        var running = _tracker.GetRunningWindows();

        AppsPanel.Children.Clear();
        SystemPanel.Children.Clear();
        _itemViews.Clear();

        var handledHwnds = new HashSet<IntPtr>();
        var matchedByIndex = new Dictionary<int, List<RunningWindowInfo>>();
        var resolvedAumidByIndex = new Dictionary<int, string>();

        static string ResolvePinnedAumid(PinnedAppConfig pinned)
        {
            if (pinned.ExecutablePath.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
                return pinned.ExecutablePath["shell:AppsFolder\\".Length..];
            if (pinned.ExecutablePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var fromLnk = IconHelper.GetShortcutAppUserModelId(pinned.ExecutablePath);
                if (!string.IsNullOrEmpty(fromLnk)) return fromLnk;
            }
            return InstalledAppsHelper.FindAumidByName(pinned.Name);
        }

        // Pass 1: Match specific AUMIDs / Store apps / PWAs FIRST and claim ALL their windows (e.g. multiple Gmail accounts)
        for (int i = 0; i < cfg.PinnedApps.Count; i++)
        {
            var pinned = cfg.PinnedApps[i];
            if (pinned.IsSeparator || pinned.ExecutablePath == "__SEPARATOR__") continue;

            string pinnedAumid = ResolvePinnedAumid(pinned);
            resolvedAumidByIndex[i] = pinnedAumid;

            bool isStoreOrShortcut = !string.IsNullOrEmpty(pinnedAumid) ||
                                     pinned.ExecutablePath.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ||
                                     pinned.ExecutablePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

            if (!isStoreOrShortcut) continue;

            var matches = new List<RunningWindowInfo>();
            foreach (var w in running)
            {
                if (handledHwnds.Contains(w.Hwnd)) continue;

                bool matched = false;
                if (!string.IsNullOrEmpty(pinnedAumid) && !string.IsNullOrEmpty(w.AppUserModelId))
                {
                    matched = w.AppUserModelId.Equals(pinnedAumid, StringComparison.OrdinalIgnoreCase);
                }
                if (!matched && string.IsNullOrEmpty(w.AppUserModelId))
                {
                    matched = w.ProcessName.Equals(pinned.Name, StringComparison.OrdinalIgnoreCase) ||
                              (!w.Title.EndsWith(" - Google Chrome", StringComparison.OrdinalIgnoreCase) &&
                               !w.Title.EndsWith(" - Microsoft Edge", StringComparison.OrdinalIgnoreCase) &&
                               (w.Title.Equals(pinned.Name, StringComparison.OrdinalIgnoreCase) ||
                                w.Title.EndsWith(" - " + pinned.Name, StringComparison.OrdinalIgnoreCase)));
                }

                if (matched)
                {
                    handledHwnds.Add(w.Hwnd);
                    matches.Add(w);
                }
            }

            if (matches.Count > 0)
                matchedByIndex[i] = matches;
        }

        // Pass 2: Match remaining regular .exe pinned apps & render all pinned items in order
        for (int i = 0; i < cfg.PinnedApps.Count; i++)
        {
            var pinned = cfg.PinnedApps[i];
            if (pinned.IsSeparator || pinned.ExecutablePath == "__SEPARATOR__")
            {
                AppsPanel.Children.Add(new Border
                {
                    Width = 1.5,
                    Height = baseSize * 0.72,
                    Margin = new Thickness(7, 0, 7, 7),
                    Background = new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    CornerRadius = new CornerRadius(1)
                });
                continue;
            }

            if (!matchedByIndex.TryGetValue(i, out var matches))
            {
                matches = new List<RunningWindowInfo>();
                string pinnedExeName = System.IO.Path.GetFileNameWithoutExtension(pinned.ExecutablePath);
                foreach (var w in running)
                {
                    if (handledHwnds.Contains(w.Hwnd)) continue;
                    // Never absorb Chrome/Edge PWA windows into generic Chrome/Edge icon
                    if (w.AppUserModelId.Contains("_crx_", StringComparison.OrdinalIgnoreCase)) continue;

                    bool exeMatch = (!string.IsNullOrEmpty(w.ExecutablePath) &&
                                     w.ExecutablePath.Equals(pinned.ExecutablePath, StringComparison.OrdinalIgnoreCase)) ||
                                    w.ProcessName.Equals(pinnedExeName, StringComparison.OrdinalIgnoreCase);

                    if (exeMatch)
                    {
                        handledHwnds.Add(w.Hwnd);
                        matches.Add(w);
                    }
                }
            }

            string aumid = resolvedAumidByIndex.TryGetValue(i, out var a) ? a : "";
            var img = IconHelper.GetAppIcon(pinned.ExecutablePath);
            if (img == null && !string.IsNullOrEmpty(aumid))
                img = IconHelper.GetAppIcon($"shell:AppsFolder\\{aumid}");
            if (img == null && matches.Count > 0)
                img = IconHelper.GetWindowIcon(matches[0].Hwnd, matches[0].ExecutablePath, matches[0].AppUserModelId);

            string launchPath = !File.Exists(pinned.ExecutablePath) && !string.IsNullOrEmpty(aumid)
                ? $"shell:AppsFolder\\{aumid}"
                : pinned.ExecutablePath;

            AddDockItem(AppsPanel, pinned.Name, launchPath, pinned.Arguments, img, null,
                isPinned: true, isSystem: false, runningWindows: matches, baseSize: baseSize);
        }

        // Pass 3: Unpinned running apps (grouped by AUMID first, then ExecutablePath, then ProcessName)
        var unpinnedGroups = running
            .Where(w => !handledHwnds.Contains(w.Hwnd))
            .GroupBy(w => !string.IsNullOrEmpty(w.AppUserModelId)
                ? w.AppUserModelId
                : (!string.IsNullOrEmpty(w.ExecutablePath) ? w.ExecutablePath : w.ProcessName),
                StringComparer.OrdinalIgnoreCase);

        foreach (var grp in unpinnedGroups)
        {
            var winList = grp.ToList();
            var first = winList[0];
            string displayName = !string.IsNullOrEmpty(first.ProcessName) &&
                                 !first.ProcessName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)
                ? first.ProcessName
                : first.Title;
            if (displayName.EndsWith(".Root", StringComparison.OrdinalIgnoreCase))
                displayName = displayName[..^5];

            string resolvedAumid = !string.IsNullOrEmpty(first.AppUserModelId)
                ? first.AppUserModelId
                : InstalledAppsHelper.FindAumidByName(displayName);

            var img = IconHelper.GetWindowIcon(first.Hwnd, first.ExecutablePath, resolvedAumid);
            string launchOrAumid = !string.IsNullOrEmpty(resolvedAumid)
                ? $"shell:AppsFolder\\{resolvedAumid}"
                : first.ExecutablePath;

            AddDockItem(AppsPanel, displayName, launchOrAumid, "", img, null,
                isPinned: false, isSystem: false, runningWindows: winList, baseSize: baseSize);
        }

        // 3. System items (Search, Task View, Recycle Bin, Settings)
        AddSystemButton("Add App", "➕", "#FF30D158", baseSize, _openSettings);
        AddSystemButton("Search", "🔍", "#FF0A84FF", baseSize, TaskbarManager.OpenSearch);
        AddSystemButton("Task View", "🪟", "#FF5E5CE6", baseSize, TaskbarManager.OpenTaskView);
        AddSystemButton("Recycle Bin", "🗑️", "#FF8E8E93", baseSize, TaskbarManager.OpenRecycleBin);
        AddSystemButton("Settings", "⚙️", "#FF636366", baseSize, _openSettings);

        CenterOnScreen();
    }

    private void AddSystemButton(string title, string emoji, string bgHex, double baseSize, Action action)
    {
        var tb = new TextBlock
        {
            Text = emoji,
            FontSize = baseSize * 0.48,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AddDockItem(SystemPanel, title, "", "", null, tb,
            isPinned: true, isSystem: true, runningWindows: new List<RunningWindowInfo>(), baseSize: baseSize,
            customAction: action, badgeHex: bgHex);
    }

    private void AddDockItem(
        StackPanel targetPanel, string title, string exePath, string args,
        ImageSource? iconImg, UIElement? fallbackContent,
        bool isPinned, bool isSystem, List<RunningWindowInfo> runningWindows, double baseSize,
        Action? customAction = null, string? badgeHex = null)
    {
        var container = new Border
        {
            Margin = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Bottom,
            Cursor = System.Windows.Input.Cursors.Hand,
            Background = Brushes.Transparent
        };

        var stack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };

        var iconBox = new Border
        {
            Width = baseSize,
            Height = baseSize,
            CornerRadius = new CornerRadius(12),
            Background = badgeHex != null
                ? (SolidColorBrush)new BrushConverter().ConvertFromString(badgeHex)!
                : new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            ClipToBounds = true
        };

        if (iconImg != null)
        {
            iconBox.Background = Brushes.Transparent;
            iconBox.Child = new Image { Source = iconImg, Stretch = Stretch.Uniform };
        }
        else if (fallbackContent != null)
        {
            iconBox.Child = fallbackContent;
        }
        else
        {
            iconBox.Child = new TextBlock
            {
                Text = string.IsNullOrEmpty(title) ? "?" : title[..1].ToUpper(),
                Foreground = Brushes.White,
                FontSize = baseSize * 0.45,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        var indicator = new Border
        {
            Width = runningWindows.Count > 1 ? 14 : 5,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 4, 0, 0),
            Background = ThemeManager.Current.AccentBrush,
            Visibility = runningWindows.Count > 0 ? Visibility.Visible : Visibility.Hidden
        };

        stack.Children.Add(iconBox);
        stack.Children.Add(indicator);
        container.Child = stack;

        var item = new DockItemView
        {
            Container = container,
            IconBox = iconBox,
            RunningIndicator = indicator,
            IconImage = iconImg,
            Title = title,
            ExePath = exePath,
            Arguments = args,
            IsPinned = isPinned,
            IsSystem = isSystem,
            RunningWindows = runningWindows,
            CurrentSize = baseSize,
            TargetSize = baseSize,
            CustomAction = customAction
        };

        container.MouseLeftButtonUp += (_, _) => OnItemClicked(item);
        if (!isSystem)
        {
            container.ContextMenu = BuildItemContextMenu(item);
        }

        _itemViews.Add(item);
        targetPanel.Children.Add(container);
    }

    private ContextMenu BuildItemContextMenu(DockItemView item)
    {
        var menu = new ContextMenu();

        if (item.RunningWindows.Count > 0)
        {
            foreach (var win in item.RunningWindows)
            {
                string label = win.Title.Length > 40 ? win.Title[..40] + "…" : win.Title;
                var wMi = new MenuItem { Header = $"Switch to: {label}" };
                wMi.Click += (_, _) => FocusWindow(win.Hwnd);
                menu.Items.Add(wMi);
            }
            menu.Items.Add(new Separator());
        }

        if (!string.IsNullOrEmpty(item.ExePath))
        {
            var newMi = new MenuItem { Header = item.RunningWindows.Count > 0 ? "New Window" : $"Open {item.Title}" };
            newMi.Click += (_, _) => LaunchApp(item.ExePath, item.Arguments);
            menu.Items.Add(newMi);
        }

        menu.Items.Add(new Separator());

        if (item.IsPinned)
        {
            var unpinMi = new MenuItem { Header = "Remove from Dock" };
            unpinMi.Click += (_, _) =>
            {
                AppConfig.Current.PinnedApps.RemoveAll(p =>
                    p.ExecutablePath.Equals(item.ExePath, StringComparison.OrdinalIgnoreCase) ||
                    p.Name.Equals(item.Title, StringComparison.OrdinalIgnoreCase));
                AppConfig.Current.Save();
                RebuildDockItems();
            };
            menu.Items.Add(unpinMi);
        }
        else if (!string.IsNullOrEmpty(item.ExePath))
        {
            var pinMi = new MenuItem { Header = "Keep in Dock" };
            pinMi.Click += (_, _) =>
            {
                AppConfig.Current.PinnedApps.Add(new PinnedAppConfig
                {
                    Name = item.Title,
                    ExecutablePath = item.ExePath
                });
                AppConfig.Current.Save();
                RebuildDockItems();
            };
            menu.Items.Add(pinMi);
        }

        if (item.RunningWindows.Count > 0)
        {
            var closeMi = new MenuItem { Header = item.RunningWindows.Count > 1 ? "Close All Windows" : "Close Window" };
            closeMi.Click += (_, _) =>
            {
                foreach (var win in item.RunningWindows)
                    Win32Interop.PostMessage(win.Hwnd, Win32Interop.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                RebuildDockItems();
            };
            menu.Items.Add(closeMi);
        }

        return menu;
    }

    private static void FocusWindow(IntPtr hwnd)
    {
        if (Win32Interop.IsIconic(hwnd))
            Win32Interop.ShowWindow(hwnd, Win32Interop.SW_RESTORE);
        Win32Interop.SetForegroundWindow(hwnd);
    }

    private void ShowItemPreview(DockItemView item)
    {
        if (item.RunningWindows.Count == 0) return;
        TooltipPill.Visibility = Visibility.Collapsed;
        var pos = item.IconBox.PointToScreen(new Point(item.IconBox.ActualWidth / 2, 0));
        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        _previewPopup.ShowPreviews(item.RunningWindows, item.IconImage, new Point(pos.X / dpiX, pos.Y / dpiY));
    }

    private void OnItemClicked(DockItemView item)
    {
        if (item.CustomAction != null)
        {
            _previewPopup.HidePopup();
            item.CustomAction();
            return;
        }

        if (item.RunningWindows.Count == 1)
        {
            _previewPopup.HidePopup();
            IntPtr hwnd = item.RunningWindows[0].Hwnd;
            if (Win32Interop.GetForegroundWindow() == hwnd && !Win32Interop.IsIconic(hwnd))
                Win32Interop.ShowWindow(hwnd, Win32Interop.SW_MINIMIZE);
            else
                FocusWindow(hwnd);
        }
        else if (item.RunningWindows.Count > 1)
        {
            ShowItemPreview(item);
        }
        else if (!string.IsNullOrEmpty(item.ExePath))
        {
            _previewPopup.HidePopup();
            LaunchApp(item.ExePath, item.Arguments);
        }
    }

    private static void LaunchApp(string exePath, string args)
    {
        try
        {
            if (exePath.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", exePath) { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo(exePath, args) { UseShellExecute = true });
            }
        }
        catch { }
    }

    private void DockPill_MouseMove(object sender, MouseEventArgs e)
    {
        _isHovered = true;
        _mouseX = e.GetPosition(DockPill).X;

        double baseSize = AppConfig.Current.DockIconSize;
        double maxScale = AppConfig.Current.DockMagnification;
        double spread = baseSize * 2.4;

        DockItemView? closest = null;
        double closestDist = double.MaxValue;

        foreach (var item in _itemViews)
        {
            var pt = item.IconBox.TranslatePoint(new Point(item.IconBox.ActualWidth / 2, 0), DockPill);
            double dist = Math.Abs(_mouseX - pt.X);

            if (dist < closestDist)
            {
                closestDist = dist;
                closest = item;
            }

            if (dist < spread)
            {
                double factor = Math.Cos((dist / spread) * (Math.PI / 2));
                item.TargetSize = baseSize * (1.0 + (maxScale - 1.0) * factor * factor);
            }
            else
            {
                item.TargetSize = baseSize;
            }
        }

        if (closest != null && closestDist < baseSize)
        {
            if (_hoveredItem != closest)
            {
                _hoveredItem = closest;
                _hoverPreviewTimer.Stop();
                if (!closest.IsSystem && closest.RunningWindows.Count > 0)
                    _hoverPreviewTimer.Start();
                else
                    _previewPopup.HidePopup();
            }

            if (!_previewPopup.IsVisible)
            {
                TooltipText.Text = closest.Title;
                TooltipPill.Visibility = Visibility.Visible;
                var pos = closest.Container.TranslatePoint(new Point(closest.Container.ActualWidth / 2, 0), this);
                TooltipPill.Margin = new Thickness(Math.Max(0, pos.X - TooltipPill.ActualWidth / 2 - 16), -30, 0, 0);
            }
        }
        else
        {
            _hoveredItem = null;
            _hoverPreviewTimer.Stop();
            TooltipPill.Visibility = Visibility.Collapsed;
        }
    }

    private void DockPill_MouseLeave(object sender, MouseEventArgs e)
    {
        _isHovered = false;
        _hoveredItem = null;
        _hoverPreviewTimer.Stop();
        TooltipPill.Visibility = Visibility.Collapsed;
        double baseSize = AppConfig.Current.DockIconSize;
        foreach (var item in _itemViews)
            item.TargetSize = baseSize;

        // Hide preview popup only if cursor didn't move onto the popup itself
        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(120);
            if (!_isHovered && !_previewPopup.IsMouseOverPopup)
                _previewPopup.HidePopup();
        });
    }

    private void AnimateIcons()
    {
        bool changed = false;
        foreach (var item in _itemViews)
        {
            double diff = item.TargetSize - item.CurrentSize;
            if (Math.Abs(diff) > 0.25)
            {
                item.CurrentSize += diff * 0.25;
                item.IconBox.Width = item.CurrentSize;
                item.IconBox.Height = item.CurrentSize;
                changed = true;
            }
        }
        if (changed) CenterOnScreen();
    }

    public void CenterOnScreen()
    {
        UpdateLayout();
        var screen = SystemParameters.PrimaryScreenWidth;
        var screenH = SystemParameters.PrimaryScreenHeight;
        Left = Math.Round((screen - ActualWidth) / 2.0);
        double targetTop = screenH - ActualHeight - AppConfig.Current.DockBottomMargin;
        if (_isHiddenByAutoHide)
            targetTop = screenH - 4;
        Top = targetTop;
    }

    private bool IsAnyWindowOverlappingDock()
    {
        double screenH = SystemParameters.PrimaryScreenHeight;
        double dockTop = screenH - ActualHeight - AppConfig.Current.DockBottomMargin;
        double dockLeft = Left;
        double dockRight = Left + ActualWidth;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        foreach (var w in _tracker.GetRunningWindows())
        {
            if (Win32Interop.IsIconic(w.Hwnd)) continue;
            if (!Win32Interop.GetWindowRect(w.Hwnd, out var rc)) continue;

            double wLeft = rc.Left / dpiX;
            double wRight = rc.Right / dpiX;
            double wBottom = rc.Bottom / dpiY;

            if (wBottom > dockTop + 4 && wRight > dockLeft && wLeft < dockRight)
                return true;
        }
        return false;
    }

    private void HandleAutoHide()
    {
        if (!AppConfig.Current.DockAutoHide)
        {
            if (_isHiddenByAutoHide)
            {
                _isHiddenByAutoHide = false;
                Opacity = 1;
                CenterOnScreen();
            }
            return;
        }

        if (Win32Interop.GetCursorPos(out var pt))
        {
            var source = PresentationSource.FromVisual(this);
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            double cursorY = pt.Y / dpiY;
            double screenH = SystemParameters.PrimaryScreenHeight;

            bool nearBottom = cursorY >= screenH - 10 || _isHovered || _previewPopup.IsMouseOverPopup;
            bool shouldHide = !nearBottom && IsAnyWindowOverlappingDock();

            if (_isHiddenByAutoHide && !shouldHide)
            {
                _isHiddenByAutoHide = false;
                Opacity = 1;
                CenterOnScreen();
            }
            else if (!_isHiddenByAutoHide && shouldHide)
            {
                _isHiddenByAutoHide = true;
                Opacity = 0;
                CenterOnScreen();
            }
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;

        foreach (var file in files)
        {
            string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".exe" or ".lnk")
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(file);
                if (!AppConfig.Current.PinnedApps.Any(p => p.ExecutablePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
                {
                    AppConfig.Current.PinnedApps.Add(new PinnedAppConfig
                    {
                        Name = name,
                        ExecutablePath = file
                    });
                }
            }
        }
        AppConfig.Current.Save();
        RebuildDockItems();
    }
}
