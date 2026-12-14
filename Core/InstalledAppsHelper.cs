using System.IO;
using Windows.Management.Deployment;

namespace MacWin.Core;

public class InstalledAppEntry
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
}

public static class InstalledAppsHelper
{
    public static List<InstalledAppEntry> GetStartMenuApps()
    {
        var list = new List<InstalledAppEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Classic Start Menu & Desktop .lnk shortcuts
        string[] roots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (name.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Readme", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Help", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (seen.Add(name))
                        list.Add(new InstalledAppEntry { Name = name, Path = file });
                }
            }
            catch { }
        }

        // 2. Microsoft Store / MSIX packaged apps (e.g. Claude, WhatsApp, Terminal, etc.)
        try
        {
            var pm = new PackageManager();
            foreach (var pkg in pm.FindPackagesForUser(""))
            {
                if (pkg.IsFramework || pkg.IsResourcePackage) continue;
                try
                {
                    var entries = pkg.GetAppListEntriesAsync().AsTask().GetAwaiter().GetResult();
                    foreach (var entry in entries)
                    {
                        string name = entry.DisplayInfo.DisplayName;
                        string aumid = entry.AppUserModelId;
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(aumid)) continue;
                        if (seen.Add(name))
                        {
                            list.Add(new InstalledAppEntry
                            {
                                Name = name,
                                Path = $"shell:AppsFolder\\{aumid}"
                            });
                        }
                    }
                }
                catch { }
            }
        }
        catch { }

        return list.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static Dictionary<string, string>? _nameToAumid;

    public static string FindAumidByName(string appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return "";
        if (_nameToAumid == null)
        {
            _nameToAumid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var pm = new PackageManager();
                foreach (var pkg in pm.FindPackagesForUser(""))
                {
                    if (pkg.IsFramework || pkg.IsResourcePackage) continue;
                    try
                    {
                        foreach (var entry in pkg.GetAppListEntriesAsync().AsTask().GetAwaiter().GetResult())
                        {
                            string name = entry.DisplayInfo.DisplayName;
                            string aumid = entry.AppUserModelId;
                            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(aumid))
                                _nameToAumid.TryAdd(name, aumid);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }
        return _nameToAumid.TryGetValue(appName, out var found) ? found : "";
    }
}
