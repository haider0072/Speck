using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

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

        static string Caption(IntPtr window)
        {
            var text = new StringBuilder(500);
            SendMessage(window, 13, text.Capacity, text);
            return text.ToString();
        }

        static void Click(string windowName, string label, string shot)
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
                    Thread.Sleep(850);
                    Rectangle r;
                    if (!GetClientRect(window, out r)) throw new Exception("Missing setup window");
                    using (var bitmap = new Bitmap(r.Width, r.Height)) {
                        using (var g = Graphics.FromImage(bitmap)) {
                            IntPtr dc = g.GetHdc();
                            try { PrintWindow(window, dc, 1); } finally { g.ReleaseHdc(dc); }
                        }
                        bitmap.Save(shot + ".png", ImageFormat.Png);
                    }
                    if (!PostMessage(child, 0xF5, IntPtr.Zero, IntPtr.Zero)) throw new Exception("Button unavailable");
                    return;
                }
            }
            throw new Exception("Could not find " + label + " in " + windowName + seen);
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
