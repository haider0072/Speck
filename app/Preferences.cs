using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;

namespace SmoothZoom
{
    internal sealed class Preferences
    {
        internal static readonly string[] Keys = { "Right Ctrl", "Left Ctrl", "Either Ctrl", "Left Alt", "Right Shift", "Left Shift" };
        internal static readonly int[] KeyCodes = { 0xA3, 0xA2, 0x11, 0xA4, 0xA1, 0xA0 };
        internal static readonly string[] Speeds = { "Slow", "Normal", "Fast" };
        internal static readonly double[] Ratios = { 1.075, 1.15, 1.25 };
        internal static readonly int[] Maxima = { 2, 4, 6, 8 };
        internal static readonly string[] PadModes = { "Auto", "On", "Off" };
        internal static readonly string[] PanModes = { "Gentle", "Balanced", "Direct", "Edge only" };
        internal int Pan;
        internal bool AutoHold = true;
        internal int Key = 1, Pad, Speed = 1, Limit = 2;
        internal bool Reverse;
        internal string KeyName { get { return Keys[Key]; } }
        internal int KeyCode { get { return KeyCodes[Key]; } }
        internal static string DirectoryName {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmoothZoom"); }
        }
        static string FileName { get { return Path.Combine(DirectoryName, "preferences.ini"); } }
        internal static Preferences Load()
        {
            var p = new Preferences();
            try {
                if (!File.Exists(FileName)) return p;
                foreach (string raw in File.ReadAllLines(FileName)) {
                    string[] parts = raw.Split('=');
                    int n;
                    if (parts.Length != 2 || !int.TryParse(parts[1], out n) || n < 0) continue;
                    switch (parts[0]) {
                        case "key": if (n < Keys.Length) p.Key = n; break;
                        case "speed": if (n < Ratios.Length) p.Speed = n; break;
                        case "reverse": p.Reverse = n == 1; break;
                        case "limit": if (n < Maxima.Length) p.Limit = n; break;
                        case "trackpad": if (n < PadModes.Length) p.Pad = n; break;
                        case "pan": if (n < PanModes.Length) p.Pan = n; break;
                        case "autoHold": p.AutoHold = n == 1; break;
                    }
                }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
            return p;
        }
        internal void Save()
        {
            Directory.CreateDirectory(DirectoryName);
            File.WriteAllLines(FileName, new[] { "key=" + Key, "speed=" + Speed, "limit=" + Limit,
                "reverse=" + (Reverse ? 1 : 0), "trackpad=" + Pad,
                "pan=" + Pan, "autoHold=" + (AutoHold ? 1 : 0) });
        }
    }

    internal static class StartAtLogin
    {
        internal static string Shortcut {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "SmoothZoom.lnk"); }
        }
        internal static bool Enabled { get { return File.Exists(Shortcut); } }
        internal static void Change(bool enable)
        {
            if (enable == Enabled) return;
            object shell = null, link = null;
            try {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod,
                    null, shell, new object[]{ Shortcut });
                if (enable) {
                    Set(link, "TargetPath", Application.ExecutablePath);
                    Set(link, "Arguments", "/background");
                    Set(link, "WorkingDirectory", Application.StartupPath);
                    Set(link, "Description", ProductInfo.DisplayName);
                    link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
                } else {
                    string target = (string)link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null);
                    string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Programs", "SmoothZoom", "SmoothZoom.exe");
                    if (!string.Equals(target, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(target, installed, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("A different copy owns this startup shortcut.");
                    File.Delete(Shortcut);
                }
            } finally {
                if (link != null) Marshal.ReleaseComObject(link);
                if (shell != null) Marshal.ReleaseComObject(shell);
            }
        }
        static void Set(object target, string prop, string value)
        {
            target.GetType().InvokeMember(prop, BindingFlags.SetProperty, null, target, new object[]{value});
        }
    }
}
