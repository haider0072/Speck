using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Speck
{
    // Shared by the installer and the in-app guide. The illustration never reads the screen.
    internal class WelcomeWindow : Form
    {
        const int W = 576;
        readonly int layoutHeight;
        readonly Bitmap scene = Art("Scene"), trayScene = Art("TrayScene"), zip = Art("Zip"),
                        cheese = Art("Cheese"), mimo = Art("Mimo"), tray = Art("Tray");
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer frames = new Timer { Interval = 24 };
        readonly bool animate, contrast = SystemInformation.HighContrast;
        readonly Color ink, muted, button, onButton;
        readonly Label title = new Label(), hint = new Label(), note = new Label();
        readonly ActionButton primary;
        readonly Button skip = new Button();
        protected readonly CheckBox Startup = new CheckBox(), Desktop = new CheckBox();
        Font heading, body, small, strong;
        float scale;
        double start, from, target = 1;
        bool celebrate, showTray, pressed;
        string chord;

        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr mon, int mode, out uint x, out uint y);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint n, out int value, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);

        static Bitmap Art(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".png"))
            using (var b = new Bitmap(s)) return new Bitmap(b);
        }
        static Color Rgb(int n) { return Color.FromArgb(255, Color.FromArgb(n)); }
        int U(double n) { return (int)Math.Round(n * scale); }
        Rectangle Box(double x, double y, double w, double h) { return new Rectangle(U(x), U(y), U(w), U(h)); }

        protected WelcomeWindow(string caption, bool compact = false)
        {
            layoutHeight = compact ? 454 : 478;
            Text = AccessibleName = caption;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            DoubleBuffered = true;
            bool dark = false;
            try {
                dark = Convert.ToInt32(Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1)) == 0;
            } catch (System.Security.SecurityException) {}
            int motion;
            animate = !contrast && SystemParametersInfo(0x1042, 0, out motion, 0) && motion != 0;
            ForeColor = ink = contrast ? SystemColors.WindowText : Rgb(dark ? 0xFFF9ED : 0x27202A);
            BackColor = contrast ? SystemColors.Window : Rgb(dark ? 0x28222B : 0xFFFCF6);
            muted = contrast ? ink : Rgb(dark ? 0xDED5E0 : 0x625866);
            button = contrast ? SystemColors.Highlight : Rgb(dark ? 0xFFDB63 : 0x302131);
            onButton = contrast ? SystemColors.HighlightText : Rgb(dark ? 0x27202A : 0xFFFCF6);
            primary = new ActionButton(this);
            foreach (Label l in new[] { title, hint, note }) {
                l.TextAlign = ContentAlignment.MiddleCenter;
                l.UseMnemonic = false;
                l.AccessibleRole = AccessibleRole.StaticText;
                Controls.Add(l);
            }
            note.ForeColor = muted;
            Startup.Text = "Start with Windows";
            Desktop.Text = "Add desktop shortcut";
            Startup.TabIndex = 0;
            Desktop.TabIndex = 1;
            foreach (CheckBox check in new[] { Startup, Desktop }) {
                check.Cursor = Cursors.Hand;
                Controls.Add(check);
            }
            primary.TabIndex = 2;
            primary.Click += delegate { Proceed(); };
            skip.FlatStyle = FlatStyle.Flat;
            skip.FlatAppearance.BorderSize = 0;
            skip.Cursor = Cursors.Hand;
            skip.TabIndex = 3;
            skip.ForeColor = muted;
            skip.Click += delegate { Close(); };
            Controls.Add(primary);
            Controls.Add(skip);
            AcceptButton = primary;
            frames.Tick += delegate {
                Invalidate(Box(0, 0, W, 210));
                if (Elapsed > 1.35) frames.Stop();
            };
            Point p = Cursor.Position;
            uint dx, dy;
            Arrange(p, GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy) == 0 ? dx / 96f : 1f);
        }

        protected virtual void Proceed() {}
        protected void Page(string name, string description, string action, string footer,
                            bool options = false, string keys = null, string dismiss = null)
        {
            title.Text = name;
            hint.Text = description;
            pressed = false;
            chord = keys;
            primary.Text = primary.AccessibleName = action;
            primary.AccessibleDescription = name + " " + description + (keys == null ? "" : " " + keys);
            Startup.Visible = Desktop.Visible = options;
            note.Text = footer;
            note.Visible = dismiss == null && !String.IsNullOrEmpty(footer);
            skip.Text = dismiss ?? "";
            skip.Visible = dismiss != null;
            AccessibleDescription = primary.AccessibleDescription;
            primary.Focus();
            primary.Invalidate();
            Invalidate();
        }
        protected void PressZoomKey(bool down)
        {
            if (pressed == down) return;
            pressed = down;
            Invalidate(Box(0, 316, W, 46));
        }

        protected void Illustrate(double size, bool found, bool ready)
        {
            from = Visible ? Factor : size;
            start = clock.Elapsed.TotalSeconds;
            target = size;
            celebrate = found;
            showTray = ready;
            if (animate && Visible) frames.Start();
            Invalidate(Box(0, 0, W, 210));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = BackColor.GetBrightness() < .5f ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            primary.Focus();
            start = clock.Elapsed.TotalSeconds;
            if (animate) frames.Start();
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0 && heading != null) {
                base.WndProc(ref m);
                Arrange(new Point(Left + Width / 2, Top + Height / 2), (m.WParam.ToInt32() & 65535) / 96f);
                return;
            }
            base.WndProc(ref m);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if (key != Keys.Escape) return base.ProcessCmdKey(ref m, key);
            Close();
            return true;
        }
        void Arrange(Point center, float dpi)
        {
            Rectangle area = Screen.FromPoint(center).WorkingArea;
            scale = Math.Max(.5f, Math.Min(dpi, Math.Min((area.Width - 24 * dpi) / W, (area.Height - 58 * dpi) / layoutHeight)));
            SuspendLayout();
            var old = new[] { heading, body, strong, small };
            heading = new Font("Segoe UI Black", U(36), FontStyle.Regular, GraphicsUnit.Pixel);
            body = new Font("Segoe UI", U(16), GraphicsUnit.Pixel);
            small = new Font("Segoe UI", U(14), GraphicsUnit.Pixel);
            strong = new Font("Segoe UI", U(17), FontStyle.Bold, GraphicsUnit.Pixel);
            ClientSize = new Size(U(W), U(layoutHeight));
            title.Bounds = Box(6, 224, W-12, 55);
            title.Font = heading;
            hint.Bounds = Box(8, 280, W-16, 30);
            hint.Font = body;
            Startup.Bounds = Box(117, 321, 174, 36);
            Desktop.Bounds = Box(308, 321, 202, 36);
            Startup.Font = Desktop.Font = small;
            primary.Bounds = Box(153, 374, 270, 56);
            primary.Font = strong;
            skip.Bounds = Box(201, 432, 174, 36);
            note.Bounds = Box(8, 434, W-16, 32);
            skip.Font = note.Font = small;
            foreach (var f in old) if (f != null) f.Dispose();
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            ResumeLayout(false);
            Invalidate(true);
        }

        double Elapsed { get { return animate ? clock.Elapsed.TotalSeconds - start : 2; } }
        static double Ease(double t) { return 1 - Math.Pow(1 - Math.Max(0, Math.Min(1, t)), 3); }
        double Factor { get { return from + (target - from) * Ease(Elapsed / .36); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (e.ClipRectangle.Top < U(210)) {
                var state = g.Save();
                g.SetClip(Box(0, 0, W, 210));
                double t = Elapsed;
                double hop = Math.Sin(Math.PI * Math.Min(1, t / .55));
                g.DrawImage(showTray ? trayScene : scene, Box(0, 0, W, 210));
                if (showTray) {
                    g.DrawImage(tray, Box(173, 106, 70, 70));
                    g.DrawImage(mimo, Box(298, -2 + 110 * (1 - Ease(t / .44)), 121, 121));
                } else {
                    double entry = celebrate ? 0 : 131 * (1 - Ease(t / .42));
                    g.DrawImage(zip, Box(132 - entry - 7 * hop, 34 - 11 * hop, 152, 152));
                    double w = 82 * Factor;
                    g.DrawImage(cheese, Box(358 - w / 2, 91 - w * .45, w, w * .9));
                    if (celebrate) {
                        if (target > 1) Confetti(g, (t - .12) / .68);
                        g.DrawImage(mimo, Box(448, 105 + 117 * (1 - Ease(t / .5)), 122, 122));
                    }
                }
                g.Restore(state);
            }
            if (chord != null) DrawKeys(g);
        }

        // A single burst around Mimo. The timer stops when the scene settles.
        void Confetti(Graphics g, double t)
        {
            if (t <= 0 || t >= 1) return;
            int[] colors = { 0xFF6949, 0x382034, 0xFFFFFF, 0x715ED1 };
            using (var p = new Pen(Color.White, 3 * scale)) {
                p.StartCap = p.EndCap = LineCap.Round;
                for (int i = 0; i < 13; i++) {
                    double a = 3.85 + .155 * i;
                    double radius = 22 + (135 - 18 * (i % 3)) * Ease(t);
                    double x = 510 + radius * Math.Cos(a);
                    double y = 152 + radius * Math.Sin(a) + 80 * t * t;
                    p.Color = Color.FromArgb((int)(255 * Math.Min(1, (1 - t) * 3)), Rgb(colors[i % 4]));
                    double spin = 2 * i + 6 * t;
                    g.DrawLine(p, U(x), U(y), U(x + 7 * Math.Cos(spin)), U(y + 7 * Math.Sin(spin)));
                }
            }
        }

        static void Capsule(Graphics g, Rectangle r, int radius, Color color)
        {
            int d = Math.Max(2, radius * 2);
            using (var b = new SolidBrush(color))
            using (var path = new GraphicsPath()) {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right-d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }
        void DrawKeys(Graphics g)
        {
            string[] keys = chord.Split('+');
            int total = -U(24);
            var widths = new int[keys.Length];
            for (int i = 0; i < keys.Length; ++i) {
                widths[i] = Math.Max(U(38), TextRenderer.MeasureText(g, keys[i].Trim(), body, Size.Empty,
                    TextFormatFlags.NoPadding).Width + U(28));
                total += widths[i] + U(24);
            }
            int x = (ClientSize.Width - total) / 2;
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter |
                                         TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            for (int i = 0; i < keys.Length; ++i) {
                if (i > 0) TextRenderer.DrawText(g, "+", body, new Rectangle(x-U(24), U(320), U(24), U(36)), muted, flags);
                bool down = pressed && i < keys.Length - 1;
                var face = new Rectangle(x, U(down ? 322 : 320), widths[i], U(36));
                Color fill = contrast ? BackColor : Rgb(0xFFDB63), label = contrast ? ink : Rgb(0x27202A);
                Capsule(g, new Rectangle(x, face.Top, widths[i], U(down ? 37 : 39)), U(8), ink);
                Capsule(g, Rectangle.Inflate(face, -U(1.6), -U(1.6)), U(7), down ? label : fill);
                TextRenderer.DrawText(g, keys[i].Trim(), body, face, down ? (contrast ? BackColor : Rgb(0xFFF9ED)) : label, flags);
                x += widths[i] + U(24);
            }
        }

        sealed class ActionButton : Button
        {
            readonly WelcomeWindow owner;
            bool hot;
            internal ActionButton(WelcomeWindow window)
            {
                owner = window;
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(owner.BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = owner.Box(2, hot ? 0 : 2, 264, 50);
                if (!owner.contrast) Capsule(g, owner.Box(5, 6, 264, 50), owner.U(23), Rgb(0xFF6949));
                Capsule(g, r, owner.U(23), owner.button);
                TextRenderer.DrawText(g, Text, Font, r, owner.onButton,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(r, -owner.U(15), -owner.U(7)),
                        owner.onButton, owner.button);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                frames.Dispose();
                foreach (var art in new[] { scene, trayScene, zip, cheese, mimo, tray }) art.Dispose();
                foreach (var f in new[] { heading, body, strong, small }) if (f != null) f.Dispose();
                if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
