using System;
using System.Globalization;
using System.Windows.Forms;

namespace Speck
{
    internal static class Shortcuts
    {
        const Keys ModifierBits = Keys.Control | Keys.Alt | Keys.Shift;
        static readonly string[] Actions = { "Zoom", "Hold view", "Capture selection", "Reset zoom" };

        // The order is also used in preferences.ini. Always give editors their own array.
        internal static Keys[] Defaults()
        {
            const Keys chord = Keys.Control | Keys.Alt;
            return new[] { Keys.LControlKey, chord | Keys.H, chord | Keys.S, chord | Keys.D0 };
        }

        static Keys SideModifier(Keys code)
        {
            switch (code) {
                case Keys.LControlKey: case Keys.RControlKey: return Keys.Control;
                case Keys.LMenu: case Keys.RMenu: return Keys.Alt;
                case Keys.LShiftKey: case Keys.RShiftKey: return Keys.Shift;
                default: return Keys.None;
            }
        }

        internal static int PrimaryCode(Keys key)
        {
            Keys code = key & Keys.KeyCode;
            if (code != Keys.None) return (int)code;
            if ((key & Keys.Control) != 0) return (int)Keys.ControlKey;
            if ((key & Keys.Alt) != 0) return (int)Keys.Menu;
            if ((key & Keys.Shift) != 0) return (int)Keys.ShiftKey;
            return 0;
        }

        internal static uint Modifiers(Keys key)
        {
            Keys mods = (key & ModifierBits) | SideModifier(key & Keys.KeyCode);
            return ((mods & Keys.Alt) != 0 ? 1u : 0u) |
                   ((mods & Keys.Control) != 0 ? 2u : 0u) |
                   ((mods & Keys.Shift) != 0 ? 4u : 0u);
        }

        // Called from the wheel hook and pad timer. The caller reuses one delegate.
        // Require the chosen side, then match other modifiers exactly.
        internal static bool Held(Keys key, Func<int,bool> down)
        {
            int primary = PrimaryCode(key);
            if (primary == 0 || !down(primary)) return false;
            if (down((int)Keys.LWin) || down((int)Keys.RWin)) return false;
            Keys side = SideModifier(key & Keys.KeyCode);
            if (side != Keys.Control && primary != (int)Keys.ControlKey &&
                down((int)Keys.ControlKey) != ((key & Keys.Control) != 0)) return false;
            if (side != Keys.Alt && primary != (int)Keys.Menu &&
                down((int)Keys.Menu) != ((key & Keys.Alt) != 0)) return false;
            if (side != Keys.Shift && primary != (int)Keys.ShiftKey &&
                down((int)Keys.ShiftKey) != ((key & Keys.Shift) != 0)) return false;
            return true;
        }

        internal static string Label(Keys key)
        {
            switch (key) {
                case Keys.None: return "None";
                case Keys.LControlKey: return "Left Ctrl";
                case Keys.RControlKey: return "Right Ctrl";
                case Keys.LMenu: return "Left Alt";
                case Keys.RMenu: return "Right Alt";
                case Keys.LShiftKey: return "Left Shift";
                case Keys.RShiftKey: return "Right Shift";
                case Keys.Control: return "Either Ctrl";
                case Keys.Alt: return "Either Alt";
                case Keys.Shift: return "Either Shift";
            }
            string text = "";
            if ((key & Keys.Control) != 0) text = "Ctrl";
            if ((key & Keys.Alt) != 0) text += (text.Length == 0 ? "" : " + ") + "Alt";
            if ((key & Keys.Shift) != 0) text += (text.Length == 0 ? "" : " + ") + "Shift";
            Keys code = key & Keys.KeyCode;
            if (code == Keys.None) return text;
            string name;
            if (code >= Keys.D0 && code <= Keys.D9)
                name = (code - Keys.D0).ToString(CultureInfo.InvariantCulture);
            else if (code >= Keys.NumPad0 && code <= Keys.NumPad9)
                name = "Num " + (code - Keys.NumPad0).ToString(CultureInfo.InvariantCulture);
            else name = code.ToString();
            return text.Length == 0 ? name : text + " + " + name;
        }

        static bool Reserved(Keys key, bool zoom)
        {
            if (key == (Keys.Alt | Keys.F4) || key == (Keys.Control | Keys.F4)
                || key == (Keys.Shift | Keys.F10)) return true;
            if (zoom) return false;
            // F12 is reserved by Windows for the debugger in RegisterHotKey.
            if ((key & Keys.KeyCode) == Keys.F12) return true;
            if ((key & ModifierBits) != Keys.Control) return false;
            switch (key & Keys.KeyCode) {
                case Keys.A: case Keys.C: case Keys.V: case Keys.X:
                case Keys.Y: case Keys.Z: case Keys.S: case Keys.W: return true;
                default: return false;
            }
        }

        internal static bool Valid(Keys key, bool zoom)
        {
            if (key == Keys.None || (key & ~(Keys.KeyCode | ModifierBits)) != 0) return false;
            Keys code = key & Keys.KeyCode;
            Keys mods = key & ModifierBits;
            if (code == Keys.None) return zoom;
            if (SideModifier(code) != Keys.None) return zoom && mods == Keys.None;
            if (Reserved(key, zoom)) return false;
            if (code >= Keys.F1 && code <= Keys.F24) return true;
            bool alphanumeric = (code >= Keys.A && code <= Keys.Z) ||
                (code >= Keys.D0 && code <= Keys.D9) || (code >= Keys.NumPad0 && code <= Keys.NumPad9);
            return alphanumeric && (zoom || (mods & (Keys.Control | Keys.Alt)) != 0);
        }

        internal static string Validate(Keys[] list)
        {
            if (list == null || list.Length != Actions.Length) return "Choose all four shortcuts.";
            for (int i = 0; i < list.Length; i++) {
                if (Reserved(list[i], i == 0))
                    return Label(list[i]) + " is reserved. Choose a different shortcut.";
                if (!Valid(list[i], i == 0))
                    return i == 0 ? "For zoom, choose modifiers, a letter, a number or a function key."
                        : Actions[i] + " needs Ctrl or Alt with a letter or number, or a function key.";
                for (int j = 0; j < i; j++)
                    if (list[i] == list[j])
                        return Actions[j] + " and " + Actions[i] + " need different shortcuts.";
            }
            return null;
        }
    }
}
