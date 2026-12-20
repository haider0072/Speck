# Speck for Windows

**Hold Left Ctrl and scroll to zoom your whole desktop.** Works across apps, from a tiny tooltip to the taskbar.

[★ Star on GitHub](https://github.com/haider0072/SmoothZoom) · [Download for Windows](https://github.com/haider0072/SmoothZoom/releases/latest/download/Speck.exe) · [Try the interactive demo](https://haider0072.github.io/SmoothZoom/)

![Speck — Full-screen zoom for Windows](docs/banner.svg)

## Give it a spin

1. Save `Speck.exe` in a permanent folder and run it. Look for the little yellow mouse in the system tray.
2. Point at the detail you want to see. Hold **Left Ctrl** and use the mouse wheel or scroll with two fingers. Release the key to keep the zoom level.
3. Right-click Zip to set pan speed, reverse the scroll direction, choose a different modifier, or start with Windows. Left-click while magnified to go back to 100%.

**Coming from SmoothZoom?** Speck is its new name. Your existing preferences and startup shortcut still work. Both download filenames contain the same build. You only need one copy.

The portable build targets **Windows 11 x64** with .NET Framework 4.8. It runs as the current user. The binary is unsigned. You can download the source and build it locally.

## Shortcuts

| Action | Shortcut |
| --- | --- |
| Zoom in or out | Left Ctrl + scroll |
| Keep using an app's own zoom | Right Ctrl + scroll |
| Hold the view or release it | Ctrl + Alt + H |
| Drag to copy a magnified rectangle | Ctrl + Alt + S |
| Reset to 100% | Ctrl + Alt + 0 (top row) |

The last three shortcuts activate only while magnified. If another app owns one, use the tray menu. Scrolling to change zoom also releases a hold.

## Keep the detail still

**Gentle** lets your pointer move a little before the screen follows. **Balanced** gives it less slack. **Direct** follows every movement. **Edge only** waits until you get near an edge. These settings change the view, leaving Windows pointer speed alone.

**Auto-hold for Windows snips** watches for Win + Shift + S, Print Screen and supported snipping overlays while zoomed. It keeps the live view steady and leaves capture to Windows. If no overlay appears, the hold expires after about two seconds. Some capture tools get the original desktop pixels. For a predictable magnified crop, use **Ctrl + Alt + S** instead.

**Capture selection** takes an in-memory snapshot of the zoomed area on the pointer's display. Drag to copy the rectangle. Press Esc or right-click to cancel. This mode returns to 100%, including on cancel. The overlay lasts up to 90 seconds. Protected content can appear blank.

## Setup & privacy

- The app uses the Windows Magnification API and a low-level mouse hook. It checks relevant shortcut states locally. It does not record keystrokes or send analytics.
- Only the built-in rectangle capture reads pixels. No images are written to disk by Speck. Only the selected region goes to the clipboard after you drag. The Windows Snipping Tool has its own save settings.
- Settings live in `%LOCALAPPDATA%\SmoothZoom\preferences.ini`. Start with Windows uses a per-user Startup shortcut.
- If two-finger scrolling goes to the app, try **Trackpad support → On** and hold the key before starting the gesture. This uses a tiny nonactivating input surface under the pointer during the gesture. Choose Off for wheel-only use. Driver behavior can vary.
- Avoid running another desktop magnifier at the same time. Elevated windows, secure desktops, some games, touch/pen input and unusual monitor layouts may behave differently.
- To remove the portable app, turn off **Start with Windows**, choose **Exit**, and delete the executable. You can also remove the preferences file.

## Build & test

Run in Windows PowerShell from the repository root.

```powershell
.\app\build.ps1 -Test
```

The output is `app\bin\SmoothZoom.exe`. The tests use synthetic images and simulated motion. They do not touch your display or clipboard. The separate optional benchmark in `app/Bench.cs` briefly changes the live desktop zoom when explicitly compiled and run.

Press **?** or choose **[Shortcuts](https://haider0072.github.io/SmoothZoom/#shortcuts)** on the landing page to open the key guide.

The page in `docs/` is plain HTML, CSS, JavaScript and local assets. The demo runs in the page and never reads your desktop. Font licenses are included in `docs/fonts/`.

[Report an issue](https://github.com/haider0072/SmoothZoom/issues) with your Windows build, display scaling, input device and the shortest steps to reproduce it.
