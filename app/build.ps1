param([string]$Destination = "$PSScriptRoot\bin", [switch]$Test)
$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 (x64) first.' }
New-Item -Path $Destination -ItemType Directory -Force | Out-Null
$destinationPath = (Resolve-Path -LiteralPath $Destination).Path
Push-Location $PSScriptRoot
try {
    & $compiler /nologo /warn:4 /warnaserror+ /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32manifest:Speck.manifest /win32icon:Speck.ico /resource:Mark.png /resource:Tray.png /resource:Sleep.png /resource:Look.png /resource:Hold.png "/out:$destinationPath\Speck.exe" App.cs Flyout.cs Shortcuts.cs ShortcutEditor.cs Native.cs Input.cs Menu.cs Zoom.cs Viewport.cs Preferences.cs Snip.cs SnipWatch.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
    Get-Item -LiteralPath "$destinationPath\Speck.exe" | Select-Object FullName,Length
    if ($Test) {
        & $compiler /nologo /warn:4 /warnaserror+ /target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$destinationPath\Checks.exe" Checks.cs Shortcuts.cs ShortcutsChecks.cs Native.cs Zoom.cs Viewport.cs Preferences.cs Snip.cs SnipWatch.cs SnipChecks.cs PanChecks.cs
        if ($LASTEXITCODE -ne 0) { throw "Check build failed ($LASTEXITCODE)" }
        & "$destinationPath\Checks.exe"
        if ($LASTEXITCODE -ne 0) { throw "Checks failed ($LASTEXITCODE)" }
    }
} finally {
    Pop-Location
}
