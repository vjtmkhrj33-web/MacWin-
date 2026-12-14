using System.IO;
using System.Text.Json;

namespace MacWin.Core;

public class PinnedAppConfig
{
    public string Name { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
    public string Arguments { get; set; } = "";
    public bool IsSeparator { get; set; }
}

public class WidgetPlacement
{
    public bool Enabled { get; set; } = true;
    public double Left { get; set; } = 40;
    public double Top { get; set; } = 60;
    public string Shape { get; set; } = "Card"; // Card, Squircle, Pill, Circle, Sharp
    public double Scale { get; set; } = 1.0;    // 0.85, 1.0, 1.2
}

public class TodoItemConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}

public class LocalCalendarEventConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public bool IsAllDay { get; set; }
}

public class AppConfig
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MacWin");
    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    public static AppConfig Current { get; private set; } = Load();

    // General & Taskbar
    public bool HideWindowsTaskbar { get; set; } = false;
    public bool LaunchOnStartup { get; set; } = false;
    public string Theme { get; set; } = "DarkGlass"; // DarkGlass, Midnight, LightGlass

    // Dock
    public bool ShowDock { get; set; } = true;
    public double DockIconSize { get; set; } = 46;
    public double DockMagnification { get; set; } = 1.55;
    public bool DockAutoHide { get; set; } = true;
    public double DockBottomMargin { get; set; } = 10;
    public List<PinnedAppConfig> PinnedApps { get; set; } = GetDefaultPinnedApps();

    // Menu Bar
    public bool ShowMenuBar { get; set; } = true;
    public bool ReserveMenuBarSpace { get; set; } = true;
    public bool MenuBarShowNetSpeed { get; set; } = true;
    public bool MenuBarShowBattery { get; set; } = true;

    // Desktop Widgets
    public bool WidgetsLocked { get; set; } = false;
    public string WeatherCity { get; set; } = "Auto";
    public string HolidayCountryCode { get; set; } = "IN";
    public string WorldClockTimeZoneId { get; set; } = "Eastern Standard Time";
    public string WorldClockLabel { get; set; } = "New York";
    public List<string> GoogleCalendarIcsUrls { get; set; } = new();
    public List<LocalCalendarEventConfig> LocalEvents { get; set; } = new();
    public Dictionary<string, WidgetPlacement> Widgets { get; set; } = GetDefaultWidgets();

    // Notes, Todos & Countdown
    public string QuickNote { get; set; } = "Welcome to MacWin!\n• Drag widgets anywhere on your desktop.\n• Right-click the dock or widgets for options.";
    public string CountdownTitle { get; set; } = "Weekend";
    public string CountdownDate { get; set; } = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd");
    public List<TodoItemConfig> Todos { get; set; } = new()
    {
        new TodoItemConfig { Text = "Pin favorite apps to the Dock", Done = false },
        new TodoItemConfig { Text = "Customize widgets in Settings", Done = false }
    };

    private static List<PinnedAppConfig> GetDefaultPinnedApps()
    {
        var list = new List<PinnedAppConfig>();
        void TryAdd(string name, string path, string args = "")
        {
            if (File.Exists(path))
                list.Add(new PinnedAppConfig { Name = name, ExecutablePath = path, Arguments = args });
        }

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string progFiles86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        TryAdd("Explorer", Path.Combine(winDir, "explorer.exe"));
        TryAdd("Edge", Path.Combine(progFiles86, @"Microsoft\Edge\Application\msedge.exe"));
        TryAdd("Chrome", Path.Combine(progFiles, @"Google\Chrome\Application\chrome.exe"));
        TryAdd("VS Code", Path.Combine(localApp, @"Programs\Microsoft VS Code\Code.exe"));
        TryAdd("Terminal", Path.Combine(localApp, @"Microsoft\WindowsApps\wt.exe"));
        TryAdd("Notepad", Path.Combine(winDir, @"System32\notepad.exe"));
        TryAdd("Calculator", Path.Combine(winDir, @"System32\calc.exe"));

        return list;
    }

    private static Dictionary<string, WidgetPlacement> GetDefaultWidgets() => new()
    {
        ["ClockCalendar"] = new WidgetPlacement { Enabled = true, Left = 36, Top = 56 },
        ["Weather"] = new WidgetPlacement { Enabled = true, Left = 36, Top = 286 },
        ["SystemStats"] = new WidgetPlacement { Enabled = true, Left = 320, Top = 56 },
        ["Media"] = new WidgetPlacement { Enabled = true, Left = 320, Top = 264 },
        ["NotesTodo"] = new WidgetPlacement { Enabled = true, Left = 36, Top = 454 },
        ["ShortcutsPower"] = new WidgetPlacement { Enabled = true, Left = 320, Top = 420 },
        ["FocusTimer"] = new WidgetPlacement { Enabled = false, Left = 604, Top = 56 },
        ["Clipboard"] = new WidgetPlacement { Enabled = false, Left = 604, Top = 224 },
        ["Storage"] = new WidgetPlacement { Enabled = false, Left = 604, Top = 430 },
        ["Countdown"] = new WidgetPlacement { Enabled = false, Left = 890, Top = 56 }
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    // Ensure any newly added default widgets exist
                    foreach (var kv in GetDefaultWidgets())
                    {
                        if (!cfg.Widgets.ContainsKey(kv.Key))
                            cfg.Widgets[kv.Key] = kv.Value;
                    }
                    return cfg;
                }
            }
        }
        catch { }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch { }
    }
}
