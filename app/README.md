# Speck desktop app

[Setup, shortcuts and privacy](../README.md)

The build creates `bin\Speck.exe`. Speck stores preferences in `%LOCALAPPDATA%\Speck\preferences.ini`. When you enable **Start with Windows**, it adds `Speck.lnk` to your Startup folder.

Run `.\build.ps1 -Test` in PowerShell from this directory. The build uses the .NET Framework x64 compiler included on the target Windows machine. The app is portable and the compiled icons are included.

- `App.cs` runs the tray app and dispatches commands.
- `Input.cs` handles the wheel and trackpad input surface.
- `Zoom.cs` and `Viewport.cs` handle animation, pan behavior and Windows magnification.
- `SnipWatch.cs` observes Windows snipping shortcuts while zoomed.
- `Snip.cs` handles the explicit local rectangle capture.
- `Shortcuts.cs` validates key combinations. `ShortcutEditor.cs` records them only while a shortcut field is active.
- `Preferences.cs`, `Menu.cs` and `Flyout.cs` manage settings and the UI.

## Installer and tour

Install NSIS 3 and run `.\build.ps1 -Setup -Test` to package `bin\SpeckSetup.exe`. The portable output `bin\Speck.exe` also works on its own. Setup extracts the files into a temporary directory, shows the native confirmation window, then installs for the current user in `%LOCALAPPDATA%\Programs\Speck`. It creates a Start menu shortcut and registers an uninstaller under HKCU. It never needs to start a service. Existing settings stay separate from program files.

- `Welcome/WelcomeWindow.cs` draws the shared installer and guide. `Welcome/Guide.cs` uses current shortcuts while desktop input is suspended. Artwork is embedded from the checked-in PNGs. To refresh the art after editing the SVGs, run `node Welcome/render.cjs` with `@resvg/resvg-js` available.
- `../setup/Speck.nsi` wraps the installer and uninstaller. `Setup.cs` handles confirmation and launch. `Installation.cs` manages files, shortcuts and registration.
- The Windows setup workflow exercises the packaged UI and runs destructive lifecycle tests only on a disposable GitHub-hosted Windows runner. Local `-Test` runs the app checks and leaves installed copies alone.

## Command line

Run the executable with `/guide` to replay the tour, `/menu` to open settings, `/reset` to clear the current view, or `/exit` to close it. The `/background` switch starts silently. On a fresh launch, the legacy `/install` switch only creates a Startup shortcut pointing at the current executable. Use `SpeckSetup.exe` for installation.

## Additional tools

`PackIcon.cs` is an optional ICO builder. `Bench.cs` is an opt-in desktop benchmark. It uses the actual magnification API and briefly changes the display. Its timings measure Windows transform readback, not hardware input-to-display latency.

```powershell
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /platform:x64 /target:winexe /win32manifest:Speck.manifest /out:bin\Bench.exe Bench.cs Native.cs Zoom.cs Viewport.cs Shortcuts.cs
Start-Process .\bin\Bench.exe -WindowStyle Hidden -Wait
Get-Content .\bin\Bench.log -TotalCount 4
```
