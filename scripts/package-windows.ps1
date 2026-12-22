param(
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Split-Path -Parent $ScriptDir
$Project = Join-Path $RepoRoot "src\PeytonVault\PeytonVault.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\$Runtime"
$InstallerStage = Join-Path $RepoRoot "artifacts\installer\$Runtime"
$PayloadDir = Join-Path $InstallerStage "App"
$ZipPath = Join-Path $RepoRoot "artifacts\PeytonVault-$Runtime-Setup.zip"
$DriveKitRoot = Join-Path $RepoRoot "artifacts\Install PeytonVault"
$DriveKitWin = Join-Path $DriveKitRoot "Windows"
$DriveKitMac = Join-Path $DriveKitRoot "Mac"

Write-Host "Publishing PeytonVault ($Runtime self-contained)..."
if (Test-Path $PublishDir) { Remove-Item -Recurse -Force $PublishDir }
if (Test-Path $InstallerStage) { Remove-Item -Recurse -Force $InstallerStage }
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
if (Test-Path $DriveKitRoot) { Remove-Item -Recurse -Force $DriveKitRoot }

dotnet publish $Project `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=false `
    -o $PublishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

New-Item -ItemType Directory -Path $PayloadDir -Force | Out-Null
Copy-Item -Path (Join-Path $PublishDir "*") -Destination $PayloadDir -Recurse -Force

$InstallCmd = @'
@echo off
setlocal
echo Installing PeytonVault...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-PeytonVault.ps1"
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Installation encountered an error.
    pause
)
'@
Set-Content -Path (Join-Path $InstallerStage "Install PeytonVault.cmd") -Value $InstallCmd -Encoding ASCII

$InstallPs1 = @'
$ErrorActionPreference = "Stop"
$SourceApp = Join-Path $PSScriptRoot "App"
$InstallDir = Join-Path $env:LocalAppData "Programs\PeytonVault"
$ExePath = Join-Path $InstallDir "PeytonVault.exe"

Write-Host "Stopping any running PeytonVault instance..."
Get-Process -Name "PeytonVault" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

Write-Host "Installing files to $InstallDir..."
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item -Path (Join-Path $SourceApp "*") -Destination $InstallDir -Recurse -Force

$WshShell = New-Object -ComObject WScript.Shell
$DesktopLink = Join-Path ([Environment]::GetFolderPath("Desktop")) "PeytonVault.lnk"
$StartMenuDir = Join-Path ([Environment]::GetFolderPath("StartMenu")) "Programs"
$StartMenuLink = Join-Path $StartMenuDir "PeytonVault.lnk"

foreach ($LinkPath in @($DesktopLink, $StartMenuLink)) {
    $Shortcut = $WshShell.CreateShortcut($LinkPath)
    $Shortcut.TargetPath = $ExePath
    $Shortcut.WorkingDirectory = $InstallDir
    $Shortcut.IconLocation = "$ExePath,0"
    $Shortcut.Description = "PeytonVault Personal Backup Vault"
    $Shortcut.Save()
}

Write-Host "Installed! Launching PeytonVault..."
Start-Process -FilePath $ExePath
'@
Set-Content -Path (Join-Path $InstallerStage "Install-PeytonVault.ps1") -Value $InstallPs1 -Encoding UTF8

Compress-Archive -Path (Join-Path $InstallerStage "*") -DestinationPath $ZipPath -Force

# Populate ready-to-copy "Install PeytonVault" gift drive folder (preserved by BackupEngine)
New-Item -ItemType Directory -Path $DriveKitWin -Force | Out-Null
New-Item -ItemType Directory -Path $DriveKitMac -Force | Out-Null
Copy-Item -Path (Join-Path $InstallerStage "*") -Destination $DriveKitWin -Recurse -Force

$ReadMeTxt = @'
MERRY CHRISTMAS, PEYTON!
========================
This drive is your personal PeytonVault 4 TB backup vault.
It works on BOTH your Windows PC and your MacBook (keeping one shared backup history!).

HOW TO INSTALL:
- On Windows: Open the "Windows" folder and double-click "Install PeytonVault.cmd".
- On MacBook: Open the "Mac" folder and open the .dmg (drag PeytonVault.app to Applications)
              or double-click the .pkg installer (Right-click -> Open on first run).

FIRST-TIME DRIVE SETUP (1 MINUTE):
1. Plug in BOTH your Portable Travel Drive AND this 4 TB Backup Drive.
2. Open PeytonVault and click the "Drive Setup" tab at the bottom.
3. Click "Refresh Drives".
4. Click "Select Source" on your Portable Travel Drive -> "Save & Lock Source Drive".
5. Click "Select Dest" on this 4 TB drive -> "Save & Lock Destination Drive".
6. On the "Status" tab, turn ON "Start at Login" so PeytonVault guards quietly in the
   background and pops open automatically whenever you plug your drives in!

(Safe to leave this "Install PeytonVault" folder right here on the drive — backups skip it automatically!)
'@
Set-Content -Path (Join-Path $DriveKitRoot "READ ME FIRST.txt") -Value $ReadMeTxt -Encoding UTF8

Write-Host ""
Write-Host "Done! Windows installer and gift-drive folder created:"
Write-Host "  Drive Kit: $DriveKitRoot   <-- Copy this folder to the root of her 4 TB backup drive (plus Mac DMG/PKG in \Mac)"
Write-Host "  Zip:       $ZipPath"
