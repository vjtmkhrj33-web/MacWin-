# MacWin

A lightweight macOS-inspired **Floating Dock**, **Top Menu Bar**, and **Desktop Widgets** suite for Windows 10 & 11, built with C# / .NET 8 (WPF + Win32/WinRT).

## Features

- **Floating Dock**
  - Smooth hover magnification, running-app dot indicators, and drag-and-drop `.exe`/`.lnk` pinning.
  - Supports classic desktop apps, Microsoft Store / MSIX apps (`shell:AppsFolder`), and Chrome/Edge web apps (PWAs) with clean icons (no shortcut arrow overlay).
  - Custom separators, adjustable icon size, magnification, auto-hide, and distance from bottom/taskbar.
  - Automatic Windows Taskbar restoration on exit or crash (`MacWin.exe --restore`).

- **Top Menu Bar**
  - Live active app name, `⌘` MacWin menu, `Window`, `Go`, and `Widgets` menus.
  - Optional AppBar space reservation so maximized windows sit cleanly below the bar.
  - Interactive status tray: Network speed, Wi-Fi / Quick Settings (`Win+A`), Battery & Power, Volume & Sound Mixer, Control Center (Bluetooth, Display, Theme switcher), Search, and Date & Clock (`Win+N`).

- **10 Customizable Desktop Widgets**
  - Choose from **5 shapes** (`Card`, `Squircle`, `Pill`, `Circle`, `Sharp`) and **3 sizes** (`Compact`, `Standard`, `Large`), draggable and lockable on the desktop:
    1. **Clock & Mini Calendar**
    2. **System Stats** (CPU, RAM, Disk, Network speed)
    3. **Media / Now Playing** (Windows SMTC album art & playback controls)
    4. **Weather Forecast** (Open-Meteo, auto-location or custom city)
    5. **Tasks & Quick Notes**
    6. **Quick Launch & Power**
    7. **Focus / Pomodoro Timer**
    8. **Clipboard History**
    9. **Storage Drives**
    10. **Event Countdown**

## Install (Recommended)

Run the per-user Windows installer (no admin rights required; registers MacWin in **Start Menu**, **Desktop**, and **Uninstall or change a program**):

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

To uninstall cleanly (restores the Windows taskbar automatically):
- Uninstall **MacWin** from Windows **Settings → Apps** or **Control Panel → Uninstall or change a program**.

## Build & Run (Portable)

```powershell
dotnet publish MacWin.csproj -c Release -r win-x64 --self-contained true -o publish
.\publish\MacWin.exe
```

To restore the Windows taskbar manually at any time:
```powershell
.\publish\MacWin.exe --restore
```
