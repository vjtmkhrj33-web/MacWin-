using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MacWin.Core;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBox = System.Windows.Controls.TextBox;

namespace MacWin.UI.Widgets;

public class NotesTodoWidget : DesktopWidgetWindow
{
    private readonly TextBlock _header;
    private readonly StackPanel _todoPanel;
    private readonly TextBox _newTodoBox;
    private readonly TextBox _notesBox;

    public NotesTodoWidget(Action openSettings, Action<string> onHide)
        : base("NotesTodo", 268, 250, openSettings, onHide)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _header = new TextBlock { Text = "TASKS & NOTES", FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };

        var addRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _newTodoBox = new TextBox
        {
            FontSize = 11.5,
            Padding = new Thickness(6, 3, 6, 3),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
            BorderThickness = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _newTodoBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) AddTodo(); };

        var addBtn = new Button
        {
            Content = "+",
            Width = 26,
            Height = 24,
            Margin = new Thickness(6, 0, 0, 0),
            Background = ThemeManager.Current.AccentBrush,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.Bold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        addBtn.Click += (_, _) => AddTodo();

        Grid.SetColumn(_newTodoBox, 0);
        Grid.SetColumn(addBtn, 1);
        addRow.Children.Add(_newTodoBox);
        addRow.Children.Add(addBtn);

        _todoPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _todoPanel, MaxHeight = 105 };

        _notesBox = new TextBox
        {
            Text = AppConfig.Current.QuickNote,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5,
            Height = 62,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(6),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(0)
        };
        _notesBox.TextChanged += (_, _) =>
        {
            AppConfig.Current.QuickNote = _notesBox.Text;
            AppConfig.Current.Save();
        };

        Grid.SetRow(_header, 0);
        Grid.SetRow(addRow, 1);
        Grid.SetRow(scroll, 2);
        Grid.SetRow(_notesBox, 3);
        root.Children.Add(_header);
        root.Children.Add(addRow);
        root.Children.Add(scroll);
        root.Children.Add(_notesBox);

        CardBorder.Child = root;
        RebuildTodos();
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        var p = ThemeManager.Current;
        _header.Foreground = p.AccentBrush;
        _newTodoBox.Foreground = p.TextPrimary;
        _notesBox.Foreground = p.TextPrimary;
        RebuildTodos();
    }

    private void AddTodo()
    {
        string text = _newTodoBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        AppConfig.Current.Todos.Add(new TodoItemConfig { Text = text, Done = false });
        AppConfig.Current.Save();
        _newTodoBox.Clear();
        RebuildTodos();
    }

    private void RebuildTodos()
    {
        _todoPanel.Children.Clear();
        var p = ThemeManager.Current;
        foreach (var item in AppConfig.Current.Todos.ToList())
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cb = new CheckBox
            {
                IsChecked = item.Done,
                Content = new TextBlock
                {
                    Text = item.Text,
                    FontSize = 11.5,
                    Foreground = item.Done ? p.TextSecondary : p.TextPrimary,
                    TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
            cb.Checked += (_, _) => { item.Done = true; AppConfig.Current.Save(); RebuildTodos(); };
            cb.Unchecked += (_, _) => { item.Done = false; AppConfig.Current.Save(); RebuildTodos(); };

            var del = new Button
            {
                Content = "×",
                Background = Brushes.Transparent,
                Foreground = p.TextSecondary,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            del.Click += (_, _) =>
            {
                AppConfig.Current.Todos.RemoveAll(t => t.Id == item.Id);
                AppConfig.Current.Save();
                RebuildTodos();
            };

            Grid.SetColumn(cb, 0);
            Grid.SetColumn(del, 1);
            row.Children.Add(cb);
            row.Children.Add(del);
            _todoPanel.Children.Add(row);
        }
    }
}
