$ErrorActionPreference = "SilentlyContinue"

$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\MacWin"
$ExePath = Join-Path $InstallDir "MacWin.exe"

# Restore Windows taskbar safely before removing
if (Test-Path $ExePath) {
    Start-Process -FilePath $ExePath -ArgumentList "--restore" -Wait
}

Stop-Process -Name "MacWin" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

# Remove startup entry if enabled
Remove-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" -Name "MacWin" -ErrorAction SilentlyContinue

# Remove shortcuts
Remove-Item (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\MacWin.lnk") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath("Desktop")) "MacWin.lnk") -Force -ErrorAction SilentlyContinue

# Remove Uninstall registry key
Remove-Item -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MacWin" -Recurse -Force -ErrorAction SilentlyContinue

# Schedule removal of install folder after script exits
Start-Process -FilePath "cmd.exe" -ArgumentList "/c timeout /t 2 /nobreak >nul & rmdir /s /q `"$InstallDir`"" -WindowStyle Hidden
