using System.Diagnostics;

namespace MacWin.Core;

public static class TaskbarManager
{
    private static bool _hiddenByUs;

    public static void HideWindowsTaskbar()
    {
        try
        {
            IntPtr main = Win32Interop.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero)
            {
                Win32Interop.ShowWindow(main, Win32Interop.SW_HIDE);
                _hiddenByUs = true;
            }

            // Secondary monitor taskbars
            IntPtr sec = IntPtr.Zero;
            while ((sec = Win32Interop.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                Win32Interop.ShowWindow(sec, Win32Interop.SW_HIDE);
            }
        }
        catch { }
    }

    public static void RestoreWindowsTaskbar(bool force = false)
    {
        if (!_hiddenByUs && !force) return;
        try
        {
            IntPtr main = Win32Interop.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero)
            {
                Win32Interop.ShowWindow(main, Win32Interop.SW_SHOW);
            }

            IntPtr sec = IntPtr.Zero;
            while ((sec = Win32Interop.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                Win32Interop.ShowWindow(sec, Win32Interop.SW_SHOW);
            }
            _hiddenByUs = false;
        }
        catch { }
    }

    public static bool IsWindowsTaskbarVisible()
    {
        IntPtr main = Win32Interop.FindWindow("Shell_TrayWnd", null);
        return main != IntPtr.Zero && Win32Interop.IsWindowVisible(main);
    }

    public static void OpenStartMenu() => Win32Interop.SendKeyCombo(Win32Interop.VK_CONTROL, Win32Interop.VK_ESCAPE);
    public static void OpenSearch() => Win32Interop.SendKeyCombo(Win32Interop.VK_LWIN, Win32Interop.VK_S);
    public static void OpenTaskView() => Win32Interop.SendKeyCombo(Win32Interop.VK_LWIN, Win32Interop.VK_TAB);
    public static void ShowDesktop() => Win32Interop.SendKeyCombo(Win32Interop.VK_LWIN, Win32Interop.VK_D);

    public static void OpenRecycleBin()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true });
        }
        catch { }
    }
}
