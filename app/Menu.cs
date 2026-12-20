using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Speck
{
    // Use system menus for keyboard navigation, DPI and accessibility support.
    internal sealed class Menu : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string label);
        [DllImport("user32.dll")] static extern bool SetMenuDefaultItem(IntPtr menu, uint id, bool byPosition);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr owner, IntPtr opt);

        readonly IntPtr menu = CreatePopupMenu();
        static void Line(IntPtr parent, string title, int id, bool tick, bool enabled)
        {
            uint flags = (tick ? 8u : 0) | (enabled ? 0u : 1u);
            AppendMenu(parent, flags, new IntPtr(id), title);
        }
        void Bar() { AppendMenu(menu, 0x800, IntPtr.Zero, null); }
        void Choices(string name, string[] options, int selected, int first)
        {
            IntPtr sub = CreatePopupMenu();
            for (int i = 0; i < options.Length; i++)
                Line(sub, options[i], first + i, i == selected, true);
            AppendMenu(menu, 0x10, sub, name + "\t" + (selected<0?"Custom":options[selected]));
        }
        void Populate(Preferences prefs, bool paused, bool starts, bool zoomed, string percent, bool held)
        {
            zoomed=zoomed && !paused;
            held=held && zoomed;
            Line(menu, ProductInfo.DisplayName + "\t" + (paused ? "Paused" : held ? "View held  " + percent : percent), 1, false, true);
            SetMenuDefaultItem(menu, 1, false);
            Line(menu, prefs.KeyName + " + Scroll", 2, false, false);
            Bar();
            Line(menu, "Reset zoom\t"+Shortcuts.Label(prefs.Bindings[3]), 3, false, zoomed);
            Line(menu, (held ? "Release view" : "Hold view") + "\t"+Shortcuts.Label(prefs.Bindings[1]), 8, false, zoomed);
            Line(menu, "Capture selection\t"+Shortcuts.Label(prefs.Bindings[2]), 60, false, zoomed);
            Line(menu, "Auto-hold for Windows snips", 9, prefs.AutoHold, true);
            Bar();
            Choices("Zoom key", Preferences.Keys, prefs.Key, 10);
            Line(menu, "Custom shortcuts…", 61, false, true);
            Choices("Zoom speed", Preferences.Speeds, prefs.Speed, 20);
            Choices("Maximum zoom", Array.ConvertAll(Preferences.Maxima, x => x + "\u00d7"), prefs.Limit, 30);
            Choices("Pan speed", Preferences.PanModes, prefs.Pan, 50);
            Choices("Trackpad support", Preferences.PadModes, prefs.Pad, 40);
            Line(menu, "Reverse scroll", 5, prefs.Reverse, true);
            Line(menu, "Start with Windows", 6, starts, true);
            Bar();
            Line(menu, "Quick tour…", 62, false, true);
            Line(menu, "Check for updates", 63, false, true);
            Line(menu, paused ? "Resume" : "Pause", 4, false, true);
            Line(menu, "Exit " + ProductInfo.DisplayName, 7, false, true);
        }
        internal int Open(IntPtr owner, Preferences prefs, Input input, Zoom zoom, bool held=false)
        {
            string percent = (zoom.Level * 100).ToString("0") + "%";
            Populate(prefs,input.Paused,StartAtLogin.Enabled,zoom.Active,percent,held);
            Point p;
            if (!Native.GetCursorPos(out p)) return 0;
            Native.SetForegroundWindow(owner);
            int result = TrackPopupMenuEx(menu, 0x102, p.X, p.Y, owner, IntPtr.Zero);
            Native.PostMessage(owner, 0, IntPtr.Zero, IntPtr.Zero);
            return result;
        }
        public void Dispose() { DestroyMenu(menu); }
    }
}
