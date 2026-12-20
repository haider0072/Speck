using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using BindingKey = System.Windows.Forms.Keys;
using System.Globalization;

namespace Speck
{
    internal sealed class Preferences
    {
        // Keep the indices from the original key= setting.
        static readonly BindingKey[] Presets = {
            BindingKey.RControlKey, BindingKey.LControlKey, BindingKey.Control,
            BindingKey.LMenu, BindingKey.RShiftKey, BindingKey.LShiftKey
        };
        internal static readonly string[] Keys = Array.ConvertAll(Presets, Shortcuts.Label);
        internal static readonly int[] KeyCodes = Array.ConvertAll(Presets, Shortcuts.PrimaryCode);
        internal static readonly string[] Speeds = { "Slow", "Normal", "Fast" };
        internal static readonly double[] Ratios = { 1.075, 1.15, 1.25 };
        internal static readonly int[] Maxima = { 2, 4, 6, 8 };
        internal static readonly string[] PadModes = { "Auto", "On", "Off" };
        internal static readonly string[] PanModes = { "Gentle", "Balanced", "Direct", "Edge only" };
        internal int Pan;
        internal bool AutoHold = true;
        internal BindingKey[] Bindings = Shortcuts.Defaults();
        internal int Key {
            get { return Array.IndexOf(Presets, Bindings[0]); }
            set { if (value >= 0 && value < Presets.Length) Bindings[0] = Presets[value]; }
        }
        internal int Pad, Speed = 1, Limit = 2;
        internal bool Reverse;
        internal string KeyName { get { return Shortcuts.Label(Bindings[0]); } }
        internal int KeyCode { get { return Shortcuts.PrimaryCode(Bindings[0]); } }
        internal static string DirectoryName {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Speck"); }
        }
        static string FileName { get { return Path.Combine(DirectoryName, "preferences.ini"); } }
        internal static Preferences Load()
        {
            try {
                if (File.Exists(FileName)) return Parse(File.ReadAllLines(FileName));
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
            return new Preferences();
        }
        static BindingKey[] ParseBindings(string text)
        {
            string[] fields = text.Split(',');
            if (fields.Length != 4) return null;
            var values = new BindingKey[4];
            for (int i = 0; i < fields.Length; i++) {
                int n;
                if (!int.TryParse(fields[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    return null;
                values[i] = (BindingKey)n;
            }
            return Shortcuts.Validate(values) == null ? values : null;
        }
        internal static Preferences Parse(string[] lines)
        {
            var p = new Preferences();
            BindingKey[] custom = null;
            foreach (string raw in lines) {
                string[] parts = raw.Split('=');
                if (parts.Length != 2) continue;
                if (parts[0] == "shortcuts") {
                    custom = ParseBindings(parts[1]);
                    continue;
                }
                int n;
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0) continue;
                switch (parts[0]) {
                    case "key": if (n < Keys.Length) p.Key = n; break;
                    case "speed": if (n < Ratios.Length) p.Speed = n; break;
                    case "reverse": if (n <= 1) p.Reverse = n == 1; break;
                    case "limit": if (n < Maxima.Length) p.Limit = n; break;
                    case "trackpad": if (n < PadModes.Length) p.Pad = n; break;
                    case "pan": if (n < PanModes.Length) p.Pan = n; break;
                    case "autoHold": if (n <= 1) p.AutoHold = n == 1; break;
                }
            }
            // Apply the complete set together. If damaged, use the preset and defaults.
            if (custom != null) p.Bindings = custom;
            return p;
        }
        internal string[] Serialize()
        {
            string error = Shortcuts.Validate(Bindings);
            if (error != null) throw new InvalidOperationException(error);
            string bindings = string.Join(",", Array.ConvertAll(Bindings,
                value => ((int)value).ToString(CultureInfo.InvariantCulture)));
            return new[] { "key=" + Key, "speed=" + Speed, "limit=" + Limit,
                "reverse=" + (Reverse ? 1 : 0), "trackpad=" + Pad,
                "pan=" + Pan, "autoHold=" + (AutoHold ? 1 : 0), "shortcuts=" + bindings };
        }
        internal void Save()
        {
            string[] lines = Serialize();
            Directory.CreateDirectory(DirectoryName);
            File.WriteAllLines(FileName, lines);
        }
    }

    internal static class StartAtLogin
    {
        internal static string Shortcut {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Speck.lnk"); }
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
                        "Programs", "Speck", "Speck.exe");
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
