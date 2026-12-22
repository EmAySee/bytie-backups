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

Write-Host "Publishing PeytonVault ($Runtime self-contained)..."
if (Test-Path $PublishDir) { Remove-Item -Recurse -Force $PublishDir }
if (Test-Path $InstallerStage) { Remove-Item -Recurse -Force $InstallerStage }
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }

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
Write-Host ""
Write-Host "Done! Windows installer bundle created:"
Write-Host "  Folder: $InstallerStage"
Write-Host "  Zip:    $ZipPath"
