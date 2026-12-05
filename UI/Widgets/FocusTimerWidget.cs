using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;

namespace MacWin.UI.Widgets;

public class FocusTimerWidget : DesktopWidgetWindow
{
    private readonly TextBlock _header, _timerText, _sessionText;
    private readonly Button _startPauseBtn;
    private readonly DispatcherTimer _timer;
    private int _remainingSeconds = 25 * 60;
    private int _completedSessions;
    private bool _running;

    public FocusTimerWidget(Action openSettings, Action<string> onHide)
        : base("FocusTimer", 220, 150, openSettings, onHide)
    {
        var root = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };

        _header = new TextBlock { Text = "FOCUS TIMER", FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        _timerText = new TextBlock { Text = "25:00", FontSize = 34, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 4) };

        var btnRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        _startPauseBtn = new Button
        {
            Content = "Start",
            Width = 72,
            Height = 28,
            Margin = new Thickness(0, 0, 6, 0),
            Background = ThemeManager.Current.AccentBrush,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        _startPauseBtn.Click += (_, _) => Toggle();

        var resetBtn = new Button
        {
            Content = "Reset",
            Width = 60,
            Height = 28,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
            Foreground = ThemeManager.Current.TextPrimary,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        resetBtn.Click += (_, _) => Reset();

        btnRow.Children.Add(_startPauseBtn);
        btnRow.Children.Add(resetBtn);

        _sessionText = new TextBlock { Text = "Sessions today: 0", FontSize = 11, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };

        root.Children.Add(_header);
        root.Children.Add(_timerText);
        root.Children.Add(btnRow);
        root.Children.Add(_sessionText);

        CardBorder.Child = root;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _header.Foreground = p.AccentBrush;
        _timerText.Foreground = p.TextPrimary;
        _sessionText.Foreground = p.TextSecondary;
        _startPauseBtn.Background = p.AccentBrush;
    }

    private void Toggle()
    {
        _running = !_running;
        if (_running) _timer.Start(); else _timer.Stop();
        _startPauseBtn.Content = _running ? "Pause" : "Start";
    }

    private void Reset()
    {
        _running = false;
        _timer.Stop();
        _remainingSeconds = 25 * 60;
        _startPauseBtn.Content = "Start";
        UpdateDisplay();
    }

    private void Tick()
    {
        if (_remainingSeconds > 0)
        {
            _remainingSeconds--;
            UpdateDisplay();
        }
        else
        {
            _running = false;
            _timer.Stop();
            _completedSessions++;
            _remainingSeconds = 25 * 60;
            _startPauseBtn.Content = "Start";
            _sessionText.Text = $"Sessions today: {_completedSessions}";
            System.Media.SystemSounds.Asterisk.Play();
            UpdateDisplay();
        }
    }

    private void UpdateDisplay()
    {
        int m = _remainingSeconds / 60;
        int s = _remainingSeconds % 60;
        _timerText.Text = $"{m:D2}:{s:D2}";
    }
}
