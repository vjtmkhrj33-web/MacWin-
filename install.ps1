$ErrorActionPreference = "Stop"

$AppName = "MacWin"
$Publisher = "MacWin"
$Version = "1.0.0"
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\MacWin"
$PublishDir = Join-Path $PSScriptRoot "publish"
$ExePath = Join-Path $InstallDir "MacWin.exe"

if (-not (Test-Path (Join-Path $PublishDir "MacWin.exe"))) {
    Write-Host "Publishing MacWin..." -ForegroundColor Cyan
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
    if (-not $dotnet) { $dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe" }
    & $dotnet publish (Join-Path $PSScriptRoot "MacWin.csproj") -c Release -r win-x64 --self-contained true -o $PublishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
}

# Stop running instance if any
Stop-Process -Name "MacWin" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

# Copy files to %LocalAppData%\Programs\MacWin
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Path "$PublishDir\*" -Destination $InstallDir -Recurse -Force
Copy-Item -Path (Join-Path $PSScriptRoot "uninstall.ps1") -Destination (Join-Path $InstallDir "uninstall.ps1") -Force

# Compute size in KB for Programs and Features
$sizeBytes = (Get-ChildItem -Path $InstallDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
$sizeKB = [int][Math]::Round($sizeBytes / 1024)

# Create Start Menu & Desktop shortcuts
$wsh = New-Object -ComObject WScript.Shell
$startMenuLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\MacWin.lnk"
$desktopLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "MacWin.lnk"

foreach ($lnkPath in @($startMenuLnk, $desktopLnk)) {
    $sc = $wsh.CreateShortcut($lnkPath)
    $sc.TargetPath = $ExePath
    $sc.WorkingDirectory = $InstallDir
    $sc.Description = "MacWin - Dock, Top Menu Bar & Desktop Widgets"
    $sc.Save()
}

# Register in HKCU Uninstall (shows in Control Panel -> Uninstall or change a program & Settings -> Apps)
$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MacWin"
New-Item -Path $regPath -Force | Out-Null
Set-ItemProperty -Path $regPath -Name "DisplayName" -Value $AppName
Set-ItemProperty -Path $regPath -Name "Publisher" -Value $Publisher
Set-ItemProperty -Path $regPath -Name "DisplayVersion" -Value $Version
Set-ItemProperty -Path $regPath -Name "InstallLocation" -Value $InstallDir
Set-ItemProperty -Path $regPath -Name "DisplayIcon" -Value $ExePath
Set-ItemProperty -Path $regPath -Name "InstallDate" -Value (Get-Date -Format "yyyyMMdd")
Set-ItemProperty -Path $regPath -Name "EstimatedSize" -Value $sizeKB -Type DWord
Set-ItemProperty -Path $regPath -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $regPath -Name "NoRepair" -Value 1 -Type DWord
Set-ItemProperty -Path $regPath -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$InstallDir\uninstall.ps1`""

Write-Host "MacWin installed successfully to $InstallDir" -ForegroundColor Green
