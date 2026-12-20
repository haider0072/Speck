using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Speck
{
    // Run only after the pristine hosted-runner checks in InstallationChecks.
    // Capture individual app windows, never the desktop or clipboard.
    internal static class WindowChecks
    {
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr hwnd, IntPtr after, string cls, string name);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd, int msg, int count, StringBuilder text);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Rectangle bounds);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint options);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
        [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

        static string Caption(IntPtr window)
        {
            var text = new StringBuilder(500);
            SendMessage(window, 13, text.Capacity, text);
            return text.ToString();
        }

        static IntPtr WaitForButton(string windowName, string label, string shot = null, bool click = false)
        {
            Console.WriteLine("Checking " + windowName + " — " + label);
            var timer = Stopwatch.StartNew();
            string seen = "";
            while (timer.Elapsed.TotalSeconds < 15) {
                Thread.Sleep(150);
                IntPtr window = FindWindow(null, windowName);
                if (window == IntPtr.Zero) continue;
                seen = "";
                IntPtr child = IntPtr.Zero;
                while ((child = FindWindowEx(window, child, null, null)) != IntPtr.Zero) {
                    if (!IsWindowVisible(child)) continue;
                    string name = Caption(child);
                    seen += " [" + name + "]";
                    if (name != label) continue;
                    if (shot == null && !click) return window;
                    Thread.Sleep(850);
                    Rectangle r;
                    if (!GetClientRect(window, out r)) throw new Exception("Missing setup window");
                    if (shot != null) using (var bitmap = new Bitmap(r.Width, r.Height)) {
                        using (var g = Graphics.FromImage(bitmap)) {
                            IntPtr dc = g.GetHdc();
                            try { PrintWindow(window, dc, 1); } finally { g.ReleaseHdc(dc); }
                        }
                        bitmap.Save(shot + ".png", ImageFormat.Png);
                    }
                    if (click && !PostMessage(child, 0xF5, IntPtr.Zero, IntPtr.Zero)) throw new Exception("Button unavailable");
                    return window;
                }
            }
            throw new Exception("Could not find " + label + " in " + windowName + seen);
        }

        static void Click(string windowName, string label, string shot = null)
        {
            WaitForButton(windowName, label, shot, true);
        }

        static void Replay(string exe, string tour)
        {
            using (var replay = Process.Start(exe, "/guide")) {
                if (!replay.WaitForExit(5000) || replay.ExitCode != 0) throw new Exception("Replay failed");
            }
            var window = WaitForButton(tour, "Zoom in");
            var point = new Point(140, 100);
            if (!ClientToScreen(window, ref point) || GetForegroundWindow() != window)
                throw new Exception("Replayed guide does not have focus");
            Cursor.Position = point;
            try {
                keybd_event(0xA2, 0x1D, 0, UIntPtr.Zero); // Left Ctrl
                Thread.Sleep(150);
                PostMessage(window, 0x020A, new IntPtr(120 << 16), IntPtr.Zero); // One wheel notch
                WaitForButton(tour, "Reset zoom");
            } finally { keybd_event(0xA2, 0x1D, 2, UIntPtr.Zero); }
            if (GetForegroundWindow() != window) throw new Exception("Guide lost focus");
            SendKeys.SendWait("^%0");
            Click(tour, "Got it");
            Console.WriteLine("Replay, Left Ctrl + wheel message and Ctrl + Alt + 0 passed.");
        }

        internal static void Run(string exe, string uninstaller)
        {
            string package = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SpeckSetup.exe");
            using (var setup = Process.Start(package)) {
                Click("Speck Setup", "Install Speck", "01-setup");
                if (!setup.WaitForExit(15000) || setup.ExitCode != 0)
                    throw new Exception("Setup did not complete.");
            }
            const string tour = "Speck • Quick tour";
            Click(tour, "Zoom in", "02-guide");
            Click(tour, "Reset zoom", "03-found");
            Click(tour, "Got it", "04-tray");
            Thread.Sleep(250);
            Replay(exe, tour);
            using (var close = Process.Start(exe, "/exit")) {
                if (!close.WaitForExit(5000) || close.ExitCode != 0) throw new Exception("Exit failed");
            }
            Thread.Sleep(1000);
            using (Process.Start(uninstaller)) {
                Click("Uninstall Speck", "Uninstall Speck", "05-remove");
                Click("Uninstall Speck", "Done", "06-done");
            }
            if (File.Exists(exe) || File.Exists(uninstaller)) throw new Exception("Uninstall did not remove files");
            Console.WriteLine("Packaged installer, guide, tray exit and uninstaller passed.");
        }
    }
}
