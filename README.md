# Speck for Windows

**Hold Left Ctrl and scroll to zoom your whole desktop.** Works across apps, from a tiny tooltip to the taskbar.

[How to zoom the whole screen on Windows 11](https://haider0072.github.io/Speck/guide/) covers mouse and trackpad gestures, browser zoom, panning and magnified screenshots.

[★ Star on GitHub](https://github.com/haider0072/Speck) · [Download Speck Setup](https://github.com/haider0072/Speck/releases/latest/download/SpeckSetup.exe) · [Portable EXE](https://github.com/haider0072/Speck/releases/latest/download/Speck.exe) · [Try the interactive demo](https://haider0072.github.io/Speck/)

![Speck — Full-screen zoom for Windows](docs/banner.svg)

## Choose your setup

**Install for your Windows account** — Open `SpeckSetup.exe` and choose **Install Speck**. Start with Windows and a desktop shortcut are optional. You can delete the installer afterwards. Look for Speck in Start or right-click the yellow mouse near the clock. If the icon is hidden, open the tray overflow arrow.

The first time you install, a short tour lets you zoom in on a piece of cheese and reset the view. Only the illustration changes. Use your own shortcuts or the on-screen buttons, or choose **Skip tour**. To play again, right-click the tray icon and choose **Quick tour**.

**Run portable** — Save `Speck.exe` somewhere permanent and open it. The app starts directly in the tray. Keep the file there if you enable **Start with Windows**.

Both builds target Windows 11 x64 with .NET Framework 4.8. They run as the current user and are unsigned. You can also [build both from source](#build--test).

## Give it a spin

1. Point at the detail you want to see. Hold **Left Ctrl** and scroll with the mouse wheel or two fingers. Release the key to keep the zoom level.
2. Right-click the mouse in the tray to change the pan speed, reverse scrolling, or choose a different modifier. Left-click while magnified to return to 100%.

## Default shortcuts

| Action | Shortcut |
| --- | --- |
| Zoom in or out | Left Ctrl + scroll |
| Keep using an app's own zoom | Right Ctrl + scroll |
| Hold the view or release it | Ctrl + Alt + H |
| Drag to copy a magnified rectangle | Ctrl + Alt + S |
| Reset to 100% | Ctrl + Alt + 0 (top row) |

Right-click the tray icon and choose **Custom shortcuts** to change the zoom key, hold, capture and reset. Click a shortcut and press the keys you want. Save applies them immediately. Restoring defaults only changes these four bindings.

Opening the shortcut editor resets the view to 100%. For a zoom key that also types a character, Windows still sends that character to the active app. Use a modifier like Ctrl or Shift to avoid typing.

The last three shortcuts activate only while magnified. If another app owns one, use the tray menu. Scrolling to change zoom also releases a hold.

## Keep the detail still

**Gentle** lets your pointer move a little before the screen follows. **Balanced** gives it less slack. **Direct** follows every movement. **Edge only** waits until you get near an edge. These settings change the view, leaving Windows pointer speed alone.

**Auto-hold for Windows snips** watches for Win + Shift + S, Print Screen and supported snipping overlays while zoomed. It keeps the live view steady and leaves capture to Windows. If no overlay appears, the hold expires after about two seconds. Some capture tools get the original desktop pixels. For a predictable magnified crop, use **Ctrl + Alt + S** instead.

**Capture selection** takes an in-memory snapshot of the zoomed area on the pointer's display. Drag to copy the rectangle. Press Esc or right-click to cancel. This mode returns to 100%, including on cancel. The overlay lasts up to 90 seconds. Protected content can appear blank.

## Check for updates

Right-click Speck in the Windows tray and choose **Check for updates**. Speck contacts GitHub only when you ask and compares your version with the latest stable release. If a newer version is available, you can open the release page and choose your download. Nothing downloads or installs automatically.

- **Installed with Speck Setup?** Download `SpeckSetup.exe`, exit Speck from the tray, then open the installer and choose **Update Speck**. Your preferences and shortcut choices carry over.
- **Running portable?** Download `Speck.exe`, exit Speck, and replace your old copy in the same folder.

If your tray menu doesn't have this option yet, get [the latest release](https://github.com/haider0072/Speck/releases/latest) first.

## Setup & privacy

- The app uses the Windows Magnification API and a low-level mouse hook. It checks relevant shortcut states locally. It does not record keystrokes or send analytics.
- Only the built-in rectangle capture reads pixels. No images are written to disk by Speck. Only the selected region goes to the clipboard after you drag. The Windows Snipping Tool has its own save settings.
- Settings live in `%LOCALAPPDATA%\Speck\preferences.ini`. Start with Windows uses a per-user Startup shortcut.
- If two-finger scrolling goes to the app, try **Trackpad support → On** and hold the key before starting the gesture. This uses a tiny nonactivating input surface under the pointer during the gesture. Choose Off for wheel-only use. Driver behavior can vary.
- Avoid running another desktop magnifier at the same time. Elevated windows, secure desktops, some games, touch/pen input and unusual monitor layouts may behave differently.
- To switch from portable, turn off **Start with Windows** in the portable copy and choose **Exit** before running the installer. Versions before 1.2.2 used a separate SmoothZoom settings folder. Setup leaves those files alone.
- To repair an installed copy, exit Speck and run the installer again.
- To remove the installed app, exit Speck and go to **Settings → Apps → Installed apps → Speck → Uninstall**. To remove a portable copy, turn off **Start with Windows**, exit, and delete that copy. Both leave your preferences available for next time.

## Build & test

Run in Windows PowerShell from the repository root.

```powershell
.\app\build.ps1 -Test
```

This builds `app\bin\Speck.exe`. To also make the installer, install [NSIS 3](https://nsis.sourceforge.io/) and run `.\app\build.ps1 -Setup -Test`. Distribute only `SpeckSetup.exe` and `Speck.exe` from `app\bin`. The installer includes everything it needs from this project.

The tests use synthetic images and simulated motion. They do not touch your display or clipboard. The separate optional benchmark in `app/Bench.cs` briefly changes the live desktop zoom when explicitly compiled and run.

Press **?** or choose **[Shortcuts](https://haider0072.github.io/Speck/#shortcuts)** on the landing page to open the key guide.

The page in `docs/` is plain HTML, CSS, JavaScript and local assets. The demo runs in the page and never reads your desktop. Font licenses are included in `docs/fonts/`.

[Report an issue](https://github.com/haider0072/Speck/issues) with your Windows build, display scaling, input device and the shortest steps to reproduce it.
