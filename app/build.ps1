param([string]$Destination = "$PSScriptRoot\bin", [switch]$Test, [switch]$Setup)
$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 (x64) first.' }
New-Item -Path $Destination -ItemType Directory -Force | Out-Null
$bin = (Resolve-Path -LiteralPath $Destination).Path
Push-Location $PSScriptRoot
try {
    $options = @('/nologo','/warn:4','/warnaserror+','/platform:x64','/optimize+','/utf8output','/codepage:65001',
                 '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','/r:System.Core.dll')
    $ui = @('/target:winexe','/win32manifest:Speck.manifest','/win32icon:Speck.ico',
            '/resource:Tray.png')
    foreach ($name in 'Scene','TrayScene','Zip','Mimo','Cheese') {
        $ui += "/resource:Welcome\$name.png,$name.png"
    }
    $updates = @('/r:System.Net.Http.dll','/r:System.Runtime.Serialization.dll')
    & $compiler @options @ui @updates /resource:Mark.png /resource:Sleep.png /resource:Look.png /resource:Hold.png "/out:$bin\Speck.exe" Welcome\WelcomeWindow.cs App.cs Updates.cs Flyout.cs Shortcuts.cs ShortcutEditor.cs Native.cs Input.cs Menu.cs Zoom.cs Viewport.cs Preferences.cs Snip.cs SnipWatch.cs Welcome\Guide.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
    Get-Item -LiteralPath "$bin\Speck.exe" | Select-Object FullName,Length
    if ($Test) {
        & $compiler @options @updates /target:exe "/out:$bin\Checks.exe" Checks.cs Shortcuts.cs ShortcutsChecks.cs Native.cs Zoom.cs Viewport.cs Preferences.cs Snip.cs SnipWatch.cs SnipChecks.cs PanChecks.cs Updates.cs UpdatesChecks.cs
        if ($LASTEXITCODE -ne 0) { throw "Check build failed ($LASTEXITCODE)" }
        & "$bin\Checks.exe"
        if ($LASTEXITCODE -ne 0) { throw "Checks failed ($LASTEXITCODE)" }
    }
    if ($Setup) {
        $nsis = Get-Command makensis.exe -ErrorAction SilentlyContinue
        if ($nsis) { $packager = $nsis.Source }
        else { $packager = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
        if (-not (Test-Path -LiteralPath $packager)) { throw 'Install NSIS 3 to build SpeckSetup.exe.' }
        & $compiler @options @ui "/out:$bin\SetupUI.exe" Welcome\WelcomeWindow.cs ..\setup\Setup.cs ..\setup\Installation.cs
        if ($LASTEXITCODE -ne 0) { throw "Setup UI build failed ($LASTEXITCODE)" }
        & $packager /V2 "/DBIN=$bin" ..\setup\Speck.nsi
        if ($LASTEXITCODE -ne 0) { throw "Packaging failed ($LASTEXITCODE)" }
        Get-Item -LiteralPath "$bin\SpeckSetup.exe" | Select-Object FullName,Length
        if ($Test) {
            & $compiler @options /target:exe "/out:$bin\InstallationChecks.exe" ..\setup\Installation.cs ..\setup\InstallationChecks.cs ..\setup\WindowChecks.cs
            if ($LASTEXITCODE -ne 0) { throw "Setup check build failed ($LASTEXITCODE)" }
        }
    }
} finally {
    Pop-Location
}
