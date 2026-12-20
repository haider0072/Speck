using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Speck
{
    internal sealed class ShortcutEditor : Form
    {
        const int W = 464, H = 402;
        const int Defaults = 4, Cancel = 5, Save = 6;
        const string Hint = "Hold, capture and reset work while zoomed in.";
        static readonly string[] Labels = {
            "Zoom", "Hold or release view", "Capture selection", "Reset zoom",
            "Restore defaults", "Cancel", "Save"
        };
        readonly Func<Keys[], string> save;
        readonly Keys[] draft;
        readonly ActionButton[] buttons = new ActionButton[7];
        readonly Label status = new Label();
        readonly Bitmap mark;
        readonly Color background, ink, muted, header, highlight, line, key, keyBorder, primary, onPrimary, warning;
        Font heading, body, medium, small;
        float scale;
        int recording = -1;
        Keys held, single;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        static Color Hex(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
        int U(float n) { return (int)Math.Round(n * scale); }
        Rectangle Box(int x, int y, int w, int h) { return new Rectangle(U(x), U(y), U(w), U(h)); }

        internal ShortcutEditor(Keys[] initial, Func<Keys[], string> save)
            : this(initial, save, Cursor.Position, Flyout.IsDark()) { }

        internal ShortcutEditor(Keys[] initial, Func<Keys[], string> save, Point anchor, bool dark)
        {
            this.save = save;
            draft = (Keys[])initial.Clone();
            bool hc = SystemInformation.HighContrast;
            background = BackColor = hc ? SystemColors.Window : Hex(dark ? 0x252227 : 0xFFFCF6);
            ink = ForeColor = hc ? SystemColors.WindowText : Hex(dark ? 0xFFFBF2 : 0x252227);
            muted = hc ? ink : Hex(dark ? 0xCCC7CF : 0x625D66);
            header = hc ? background : Hex(dark ? 0x302D32 : 0xFFDB63);
            highlight = hc ? background : Hex(dark ? 0x403B42 : 0xFFF1BE);
            line = hc ? ink : Hex(dark ? 0x49444B : 0xE9E3D8);
            key = hc ? background : Hex(dark ? 0x353138 : 0xFFFFFF);
            keyBorder = hc ? ink : Hex(dark ? 0x726A76 : 0xCFC9BD);
            primary = hc ? SystemColors.Highlight : Hex(dark ? 0xFFDB63 : 0x252227);
            onPrimary = hc ? SystemColors.HighlightText : Hex(dark ? 0x252227 : 0xFFDB63);
            warning = hc ? ink : Hex(dark ? 0xFFAD97 : 0xAB341B);
            mark = Brand.Art("Mark.png");
            Text = ProductInfo.DisplayName + " shortcuts";
            AccessibleName = Text;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowIcon = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = KeyPreview = true;
            for (int i = 0; i < buttons.Length; ++i) {
                buttons[i] = new ActionButton(this, i);
                Controls.Add(buttons[i]);
            }
            status.BackColor = background;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.UseMnemonic = false;
            status.AutoEllipsis = true;
            status.AccessibleRole = AccessibleRole.StaticText;
            Controls.Add(status);
            AcceptButton = buttons[Save];
            CancelButton = buttons[Cancel];
            Arrange(anchor, Flyout.ScaleAt(anchor));
            RefreshDraft(Hint, false);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = background.GetBrightness() < .5f ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        }

        void Arrange(Point anchor, float dpi)
        {
            Rectangle area = Screen.FromPoint(anchor).WorkingArea;
            scale = Math.Min(dpi, Math.Min((area.Width - 24 * dpi) / W, (area.Height - 56 * dpi) / H));
            scale = Math.Max(.75f, scale);
            SuspendLayout();
            var old = new[] { heading, body, medium, small };
            heading = new Font("Segoe UI Black", U(20), FontStyle.Italic, GraphicsUnit.Pixel);
            body = new Font("Segoe UI", U(14), GraphicsUnit.Pixel);
            medium = new Font("Segoe UI Semibold", U(14), GraphicsUnit.Pixel);
            small = new Font("Segoe UI", U(13), GraphicsUnit.Pixel);
            ClientSize = new Size(U(W), U(H));
            for (int i = 0; i < buttons.Length; i++) {
                buttons[i].Font = i < Defaults ? body : medium;
                if (i < Defaults) buttons[i].Bounds = Box(12, 91 + i * 49, W - 24, 47);
            }
            status.Bounds = Box(24, 288, W - 48, 44);
            status.Font = small;
            buttons[Defaults].Bounds = Box(12, 346, 132, 38);
            buttons[Cancel].Bounds = Box(242, 346, 94, 38);
            buttons[Save].Bounds = Box(346, 346, 96, 38);
            foreach (var font in old) if (font != null) font.Dispose();
            Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, anchor.X - Width / 2)),
                Math.Max(area.Top, Math.Min(area.Bottom - Height, anchor.Y - Height / 2)));
            ResumeLayout(false);
            Invalidate(true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0 && heading != null) { // WM_DPICHANGED
                base.WndProc(ref m);
                Arrange(new Point(Left + Width / 2, Top + Height / 2), (m.WParam.ToInt32() & 65535) / 96f);
                return;
            }
            base.WndProc(ref m);
        }

        string Value(int index)
        {
            if (index == recording && held == Keys.None) return "Press keys…";
            Keys value = index == recording ? (single == Keys.None ? held : single) : draft[index];
            return Shortcuts.Label(value) + (index == 0 ? " + Scroll" : "");
        }

        void RefreshDraft(string message, bool error)
        {
            status.ForeColor = error ? warning : muted;
            status.Text = message;
            for (int i = 0; i < Defaults; i++) {
                buttons[i].AccessibleName = Labels[i] + ", " + Value(i);
                buttons[i].AccessibleDescription = recording == i ? message : "Press Enter to change this shortcut.";
                buttons[i].Invalidate();
            }
        }

        void StopRecording()
        {
            recording = -1;
            held = single = Keys.None;
            RefreshDraft(Hint, false);
        }

        void Choose(int action)
        {
            if (recording == action) { StopRecording(); return; }
            StopRecording();
            if (action < Defaults) {
                buttons[action].Focus();
                recording = action;
                RefreshDraft(action == 0
                    ? "Press and release your zoom key or combination. Esc cancels."
                    : "Use Ctrl or Alt with a letter or number, or a function key.\nPress Esc to cancel.", false);
            } else if (action == Defaults) {
                Shortcuts.Defaults().CopyTo(draft, 0);
                RefreshDraft("Default shortcuts restored. Choose Save to apply them.", false);
            } else if (action == Cancel) {
                DialogResult = DialogResult.Cancel;
                Close();
            } else {
                string error;
                try { error = save((Keys[])draft.Clone()); }
                catch (Exception ex) { error = "Could not save shortcuts. " + ex.Message; }
                if (error != null) { RefreshDraft(error, true); return; }
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (recording >= 0) StopRecording();
            base.OnDeactivate(e);
        }

        // Only messages addressed to the focused recording button reach this method.
        // A zoom modifier commits on release so Ctrl+K doesn't become Left Ctrl.
        bool Record(ref Message m)
        {
            if (recording < 0 || !buttons[recording].Focused) return false;
            return RecordKey(ref m);
        }

        bool RecordKey(ref Message m)
        {
            bool down = m.Msg == 0x100 || m.Msg == 0x104;
            if (!down && m.Msg != 0x101 && m.Msg != 0x105) return false;
            Keys keyCode = (Keys)m.WParam.ToInt32() & Keys.KeyCode;
            if (down && keyCode == Keys.Tab) { StopRecording(); return false; }
            if (down && keyCode == Keys.Escape) { StopRecording(); return true; }
            long flags = m.LParam.ToInt64();
            if (down && (flags & 0x40000000L) != 0) return true;
            bool right = (flags & (1 << 24)) != 0;
            Keys modifier = Keys.None, side = Keys.None;
            switch (keyCode) {
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey:
                    modifier = Keys.Control;
                    side = right || keyCode == Keys.RControlKey ? Keys.RControlKey : Keys.LControlKey;
                    break;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu:
                    modifier = Keys.Alt;
                    side = right || keyCode == Keys.RMenu ? Keys.RMenu : Keys.LMenu;
                    break;
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey:
                    modifier = Keys.Shift;
                    side = ((flags >> 16) & 255) == 0x36 || keyCode == Keys.RShiftKey
                        ? Keys.RShiftKey : Keys.LShiftKey;
                    break;
            }
            Keys candidate;
            if (modifier != Keys.None) {
                if (down) {
                    single = held == Keys.None && recording == 0 ? side : Keys.None;
                    held |= modifier;
                    buttons[recording].Invalidate();
                    return true;
                }
                if ((held & modifier) == 0) return true;
                candidate = single == Keys.None ? held : single;
            } else {
                if (!down) return true;
                candidate = keyCode | held | ModifierKeys;
            }
            if (!Shortcuts.Valid(candidate, recording == 0)) {
                held = single = Keys.None;
                RefreshDraft(recording == 0 ? "Try a modifier, letter, number or function key. Esc cancels."
                    : "That shortcut is unavailable. Try Ctrl + Shift + K or F8.\nPress Esc to cancel.", true);
                return true;
            }
            draft[recording] = candidate;
            StopRecording();
            return true;
        }

        protected override bool ProcessCmdKey(ref Message m, Keys keyData)
        {
            return Record(ref m) || base.ProcessCmdKey(ref m, keyData);
        }
        protected override bool ProcessKeyPreview(ref Message m)
        {
            return Record(ref m) || base.ProcessKeyPreview(ref m);
        }

        static void DrawText(Graphics g, string text, Font font, Color color, Rectangle r, bool center)
        {
            TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
        void Round(Graphics g, Rectangle r, int radius, Color fill, Color border)
        {
            int d = 2 * U(radius);
            r.Width--; r.Height--;
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(fill)) {
                p.AddArc(r.Left, r.Top, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                g.FillPath(b, p);
                if (border != Color.Empty) using (var pen = new Pen(border)) g.DrawPath(pen, p);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var b = new SolidBrush(header)) g.FillRectangle(b, Box(0, 0, W, 78));
            g.DrawImage(mark, Box(17, 12, 54, 54));
            DrawText(g, "Keyboard shortcuts", heading, ink, Box(83, 12, 350, 29), false);
            DrawText(g, "Choose an action, then press your new shortcut.", small, ink, Box(84, 41, 370, 23), false);
            using (var p = new Pen(line)) {
                for (int i = 0; i < 3; i++) g.DrawLine(p, U(24), U(139+i*49), U(W-24), U(139+i*49));
                g.DrawLine(p, U(24), U(333), U(W-24), U(333));
            }
        }

        void DrawButton(ActionButton button, Graphics g)
        {
            int i = button.TabIndex;
            bool focus = button.KeyboardFocus, active = i == recording, hot = button.Hot || focus;
            Rectangle r = button.ClientRectangle;
            g.Clear(background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (i < Defaults) {
                if (active || hot) Round(g, r, 8, highlight, active ? primary : Color.Empty);
                DrawText(g, Labels[i], active ? medium : body, ink, Box(12, 0, 155, 47), false);
                int x = r.Width - U(12);
                string[] caps = Value(i).Split('+');
                for (int n = caps.Length - 1; n >= 0; --n) {
                    string label = caps[n].Trim();
                    int w = TextRenderer.MeasureText(g, label, small, Size.Empty, TextFormatFlags.NoPadding).Width;
                    w = Math.Max(U(27), w + U(15));
                    x -= w;
                    var cap = new Rectangle(x, U(10), w, U(27));
                    Round(g, cap, 6, active ? primary : key, active ? Color.Empty : keyBorder);
                    DrawText(g, label, small, active ? onPrimary : ink, cap, true);
                    if (n > 0) {
                        x -= U(17);
                        DrawText(g, "+", small, muted, new Rectangle(x, 0, U(17), r.Height), true);
                    }
                }
            } else {
                bool main = i == Save;
                if (main || i == Cancel || hot)
                    Round(g, r, 8, main ? primary : hot ? highlight : background, i == Cancel ? keyBorder : Color.Empty);
                DrawText(g, Labels[i], medium, main ? onPrimary : ink, r, true);
            }
            if (focus) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(r, -U(4), -U(4)),
                i == Save ? onPrimary : ink, i == Save ? primary : background);
        }

        sealed class ActionButton : Button
        {
            readonly ShortcutEditor owner;
            internal bool Hot;
            internal bool KeyboardFocus { get { return Focused && ShowFocusCues; } }
            internal ActionButton(ShortcutEditor owner, int index)
            {
                this.owner = owner;
                TabIndex = index;
                Text = AccessibleName = Labels[index];
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hot = false; Invalidate(); }
            protected override void OnLostFocus(EventArgs e)
            {
                if (owner.recording == TabIndex) owner.StopRecording();
                base.OnLostFocus(e);
            }
            protected override void OnClick(EventArgs e) { base.OnClick(e); owner.Choose(TabIndex); }
            protected override void OnPaint(PaintEventArgs e) { owner.DrawButton(this, e.Graphics); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                mark.Dispose();
                heading.Dispose(); body.Dispose(); medium.Dispose(); small.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
