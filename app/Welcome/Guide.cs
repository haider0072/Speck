using System;
using System.Windows.Forms;

namespace Speck
{
    internal sealed class Guide : WelcomeWindow, IMessageFilter
    {
        readonly Preferences prefs;
        int step;
        internal Guide(Preferences settings) : base("Speck • Quick tour")
        {
            prefs = settings;
            Page("Find the cheese!", "Hold your zoom key and scroll inside this window.",
                "Zoom in", "", false, prefs.KeyName + " + Scroll " + (prefs.Reverse ? "down" : "up"), "Skip tour");
            Illustrate(.18, false, false);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Application.AddMessageFilter(this);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Application.RemoveMessageFilter(this);
            base.Dispose(disposing);
        }
        protected override void OnDeactivate(EventArgs e)
        {
            PressZoomKey(false);
            base.OnDeactivate(e);
        }
        // Preview the gesture only while this form has focus. No system-wide hotkeys or capture.
        public bool PreFilterMessage(ref Message m)
        {
            if (step != 0 || !ContainsFocus) return false;
            if (m.Msg == 0x100 || m.Msg == 0x101 || m.Msg == 0x104 || m.Msg == 0x105)
                PressZoomKey(Shortcuts.Held(prefs.Bindings[0], Native.Down));
            if ((m.Msg != Native.WM_MOUSEWHEEL && m.Msg != Native.WM_POINTERWHEEL)
                || !ClientRectangle.Contains(PointToClient(Cursor.Position))) return false;
            int delta = unchecked((short)(m.WParam.ToInt64() >> 16));
            if ((prefs.Reverse ? delta < 0 : delta > 0) && Shortcuts.Held(prefs.Bindings[0], Native.Down))
                Proceed();
            return true;
        }
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if (step == 1 && key == prefs.Bindings[3]) { Proceed(); return true; }
            return base.ProcessCmdKey(ref m, key);
        }
        protected override void Proceed()
        {
            if (++step == 1) {
                Page("There it is!", "Press your reset shortcut to return to 100%.",
                    "Reset zoom", "", false, Shortcuts.Label(prefs.Bindings[3]), "Skip tour");
                Illustrate(1.16, true, false);
            } else if (step == 2) {
                Page("You’re ready.", "Right-click the little yellow mouse near the clock for settings.",
                    "Got it", "If it’s hidden, open the arrow next to the clock.", false, prefs.KeyName + " + Scroll");
                Illustrate(1, false, true);
            } else Close();
        }
    }
}
