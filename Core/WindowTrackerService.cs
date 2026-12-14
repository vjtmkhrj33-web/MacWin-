using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacWin.Core;

public class RunningWindowInfo
{
    public IntPtr Hwnd { get; set; }
    public string Title { get; set; } = "";
    public string ProcessName { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
    public string AppUserModelId { get; set; } = "";
    public uint ProcessId { get; set; }
}

public static class IconHelper
{
    private static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractAssociatedIcon(IntPtr hInst, string lpIconPath, out ushort lpiIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, int dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly Dictionary<string, string> AumidCache = new(StringComparer.OrdinalIgnoreCase);

    public static string GetShortcutAppUserModelId(string lnkPath)
    {
        if (string.IsNullOrWhiteSpace(lnkPath) || !lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            return "";
        if (AumidCache.TryGetValue(lnkPath, out var cached))
            return cached;

        string aumid = "";
        try
        {
            var link = (IShellLinkW)new ShellLink();
            ((IPersistFile)link).Load(lnkPath, 0);
            if (link is Win32Interop.IPropertyStore store)
            {
                var key = Win32Interop.PKEY_AppUserModel_ID;
                if (store.GetValue(ref key, out var pv) == 0)
                {
                    try
                    {
                        if (pv.vt == 31 && pv.pwszVal != IntPtr.Zero)
                            aumid = Marshal.PtrToStringUni(pv.pwszVal) ?? "";
                    }
                    finally
                    {
                        Win32Interop.PropVariantClear(ref pv);
                    }
                }
            }
        }
        catch { }

        AumidCache[lnkPath] = aumid;
        return aumid;
    }

    public static ImageSource? GetWindowIcon(IntPtr hwnd, string exePath, string aumid = "")
    {
        if (!string.IsNullOrWhiteSpace(aumid))
        {
            var fromAumid = GetAppIcon($"shell:AppsFolder\\{aumid}");
            if (fromAumid != null) return fromAumid;
        }

        if (!string.IsNullOrWhiteSpace(exePath))
        {
            var fromExe = GetAppIcon(exePath);
            if (fromExe != null) return fromExe;
        }

        if (hwnd == IntPtr.Zero) return null;
        try
        {
            Win32Interop.SendMessageTimeout(hwnd, Win32Interop.WM_GETICON, (IntPtr)Win32Interop.ICON_BIG, IntPtr.Zero, 2, 100, out IntPtr hIcon);
            if (hIcon == IntPtr.Zero)
                Win32Interop.SendMessageTimeout(hwnd, Win32Interop.WM_GETICON, (IntPtr)Win32Interop.ICON_SMALL2, IntPtr.Zero, 2, 100, out hIcon);
            if (hIcon == IntPtr.Zero)
                hIcon = Win32Interop.GetClassLongPtr(hwnd, Win32Interop.GCLP_HICON);

            if (hIcon != IntPtr.Zero)
            {
                var bmp = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                bmp.Freeze();
                return bmp;
            }
        }
        catch { }
        return null;
    }

    public static string TryGetProcessExePath(uint pid)
    {
        IntPtr hProc = Win32Interop.OpenProcess(Win32Interop.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == IntPtr.Zero) return "";
        try
        {
            var sb = new System.Text.StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            if (Win32Interop.QueryFullProcessImageName(hProc, 0, sb, ref size))
                return sb.ToString();
        }
        finally
        {
            Win32Interop.CloseHandle(hProc);
        }
        return "";
    }

    public static ImageSource? GetAppIcon(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return null;
        if (Cache.TryGetValue(exePath, out var cached)) return cached;

        if (exePath.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                SHCreateItemFromParsingName(exePath, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory);
                if (factory != null)
                {
                    // Try SIIGBF_ICONONLY (0x04) first, then default (0x00)
                    int hr = factory.GetImage(new SIZE { cx = 64, cy = 64 }, 0x04, out IntPtr hBmp);
                    if (hr != 0 || hBmp == IntPtr.Zero)
                        hr = factory.GetImage(new SIZE { cx = 64, cy = 64 }, 0x00, out hBmp);

                    if (hr == 0 && hBmp != IntPtr.Zero)
                    {
                        try
                        {
                            var bmp = Imaging.CreateBitmapSourceFromHBitmap(
                                hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                            bmp.Freeze();
                            Cache[exePath] = bmp;
                            return bmp;
                        }
                        finally
                        {
                            DeleteObject(hBmp);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        try
        {
            if (!File.Exists(exePath)) return null;

            // For .lnk shortcuts, resolve the underlying icon location directly so there is no shortcut arrow overlay
            if (exePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var cleanBmp = GetCleanShortcutIcon(exePath);
                if (cleanBmp != null)
                {
                    Cache[exePath] = cleanBmp;
                    return cleanBmp;
                }
            }

            using Icon? icon = Icon.ExtractAssociatedIcon(exePath);
            if (icon == null) return null;

            var bmp = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(64, 64));
            bmp.Freeze();
            Cache[exePath] = bmp;
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? GetCleanShortcutIcon(string lnkPath)
    {
        try
        {
            var link = (IShellLinkW)new ShellLink();
            ((IPersistFile)link).Load(lnkPath, 0);

            var iconSb = new System.Text.StringBuilder(1024);
            link.GetIconLocation(iconSb, iconSb.Capacity, out int iconIndex);
            string iconPath = Environment.ExpandEnvironmentVariables(iconSb.ToString());

            if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
            {
                var targetSb = new System.Text.StringBuilder(1024);
                link.GetPath(targetSb, targetSb.Capacity, IntPtr.Zero, 0);
                iconPath = Environment.ExpandEnvironmentVariables(targetSb.ToString());
                iconIndex = 0;
            }

            if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
            {
                if (iconPath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var frame = BitmapFrame.Create(new Uri(iconPath), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        frame.Freeze();
                        return frame;
                    }
                    catch
                    {
                        using var ico = new Icon(iconPath);
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                        bmp.Freeze();
                        return bmp;
                    }
                }

                IntPtr[] large = new IntPtr[1];
                if (ExtractIconEx(iconPath, iconIndex, large, null, 1) > 0 && large[0] != IntPtr.Zero)
                {
                    try
                    {
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(
                            large[0], Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                        bmp.Freeze();
                        return bmp;
                    }
                    finally
                    {
                        DestroyIcon(large[0]);
                    }
                }

                using var assoc = Icon.ExtractAssociatedIcon(iconPath);
                if (assoc != null)
                {
                    var bmp = Imaging.CreateBitmapSourceFromHIcon(
                        assoc.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                    bmp.Freeze();
                    return bmp;
                }
            }

            // Fallback: SHGetFileInfo WITHOUT SHGFI_LINKOVERLAY (no shortcut arrow)
            var shfi = new SHFILEINFO();
            if (SHGetFileInfo(lnkPath, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON) != IntPtr.Zero &&
                shfi.hIcon != IntPtr.Zero)
            {
                try
                {
                    var bmp = Imaging.CreateBitmapSourceFromHIcon(
                        shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
                    bmp.Freeze();
                    return bmp;
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
            }
        }
        catch { }
        return null;
    }
}

public class WindowTrackerService : IDisposable
{
    private IntPtr _foregroundHook;
    private IntPtr _createHook;
    private IntPtr _destroyHook;
    private Win32Interop.WinEventDelegate? _winEventDelegate;
    private readonly int _ownPid = Environment.ProcessId;

    public event Action<string, IntPtr>? ActiveAppChanged;
    public event Action? WindowsChanged;

    public void Start()
    {
        _winEventDelegate = OnWinEvent;
        _foregroundHook = Win32Interop.SetWinEventHook(
            Win32Interop.EVENT_SYSTEM_FOREGROUND, Win32Interop.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _winEventDelegate, 0, 0, Win32Interop.WINEVENT_OUTOFCONTEXT);
        _createHook = Win32Interop.SetWinEventHook(
            Win32Interop.EVENT_OBJECT_CREATE, Win32Interop.EVENT_OBJECT_CREATE,
            IntPtr.Zero, _winEventDelegate, 0, 0, Win32Interop.WINEVENT_OUTOFCONTEXT);
        _destroyHook = Win32Interop.SetWinEventHook(
            Win32Interop.EVENT_OBJECT_DESTROY, Win32Interop.EVENT_OBJECT_DESTROY,
            IntPtr.Zero, _winEventDelegate, 0, 0, Win32Interop.WINEVENT_OUTOFCONTEXT);
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero) return;

        if (eventType == Win32Interop.EVENT_SYSTEM_FOREGROUND)
        {
            var (name, fg) = GetActiveAppInfo();
            ActiveAppChanged?.Invoke(name, fg);
        }
        else if (eventType == Win32Interop.EVENT_OBJECT_CREATE || eventType == Win32Interop.EVENT_OBJECT_DESTROY)
        {
            WindowsChanged?.Invoke();
        }
    }

    public (string AppName, IntPtr Hwnd) GetActiveAppInfo()
    {
        IntPtr hwnd = Win32Interop.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return ("Finder", IntPtr.Zero);

        Win32Interop.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _ownPid) return ("MacWin", hwnd);

        try
        {
            using var proc = Process.GetProcessById((int)pid);
            string name = proc.ProcessName;
            if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                name = "Finder";
            else if (name.Length > 0)
                name = char.ToUpper(name[0]) + name[1..];
            return (name, hwnd);
        }
        catch
        {
            return ("Desktop", hwnd);
        }
    }

    public List<RunningWindowInfo> GetRunningWindows()
    {
        var result = new List<RunningWindowInfo>();
        Win32Interop.EnumWindows((hwnd, _) =>
        {
            if (!Win32Interop.IsWindowVisible(hwnd)) return true;
            if (Win32Interop.GetWindow(hwnd, Win32Interop.GW_OWNER) != IntPtr.Zero) return true;

            int exStyle = Win32Interop.GetWindowLong(hwnd, Win32Interop.GWL_EXSTYLE);
            if ((exStyle & Win32Interop.WS_EX_TOOLWINDOW) != 0) return true;

            string title = Win32Interop.GetWindowTitle(hwnd);
            if (string.IsNullOrWhiteSpace(title)) return true;

            Win32Interop.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == _ownPid) return true;

            try
            {
                using var proc = Process.GetProcessById((int)pid);
                if (proc.ProcessName.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase) ||
                    proc.ProcessName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) && title == "Program Manager")
                    return true;

                string exe = IconHelper.TryGetProcessExePath(pid);
                if (string.IsNullOrEmpty(exe))
                {
                    try { exe = proc.MainModule?.FileName ?? ""; } catch { }
                }

                string aumid = Win32Interop.GetWindowAppUserModelId(hwnd);
                if (string.IsNullOrEmpty(aumid))
                    aumid = Win32Interop.GetProcessAppUserModelId(pid);

                result.Add(new RunningWindowInfo
                {
                    Hwnd = hwnd,
                    Title = title,
                    ProcessName = proc.ProcessName,
                    ExecutablePath = exe,
                    AppUserModelId = aumid,
                    ProcessId = pid
                });
            }
            catch { }
            return true;
        }, IntPtr.Zero);

        return result;
    }

    public void Dispose()
    {
        if (_foregroundHook != IntPtr.Zero) Win32Interop.UnhookWinEvent(_foregroundHook);
        if (_createHook != IntPtr.Zero) Win32Interop.UnhookWinEvent(_createHook);
        if (_destroyHook != IntPtr.Zero) Win32Interop.UnhookWinEvent(_destroyHook);
    }
}
