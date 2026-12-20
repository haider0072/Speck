using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmoothZoom
{
    // All entry points run on the app's STA thread. Only the compositor wait runs
    // off-thread. A cancelled request cannot take a screenshot later.
    internal static class Snip
    {
        static Overlay current;
        internal static bool Open { get { return current != null; } }
        internal static void Cancel() { if (Open) current.Finish(null); }

        internal static void Begin(IntPtr host, Rectangle monitor, float level, int offsetX, int offsetY,
                                   Action<string> finished)
        {
            if (Open) { finished(null); return; }
            try {
                var view = new View(monitor, level, offsetX, offsetY);
                current = new Overlay(view, finished);
                current.Start(host);
            } catch (Exception) {
                const string error = "Could not start the snip. Try again.";
                if (Open) current.Finish(error);
                else finished(error);
            }
        }

        // A display pixel at x represents desktop position offsetX + x / level.
        // Keep the fractional edges when scaling, even on displays left of primary.
        internal sealed class View
        {
            internal readonly Rectangle Monitor, Source;
            internal readonly RectangleF Sample;
            internal View(Rectangle monitor, float level, int ox, int oy)
            {
                if (monitor.Width <= 0 || monitor.Height <= 0 || !(level >= 1 && level <= 4096))
                    throw new ArgumentException("Invalid zoom viewport");
                Monitor = monitor;
                double left = ox + monitor.Left / (double)level, top = oy + monitor.Top / (double)level;
                double width = monitor.Width / (double)level, height = monitor.Height / (double)level;
                Source = Rectangle.FromLTRB((int)Math.Floor(left), (int)Math.Floor(top),
                    (int)Math.Ceiling(ox + monitor.Right / (double)level),
                    (int)Math.Ceiling(oy + monitor.Bottom / (double)level));
                Sample = new RectangleF((float)(left - Source.Left), (float)(top - Source.Top),
                    (float)width, (float)height);
            }
            internal Bitmap Render(Bitmap source)
            {
                if (source.Size != Source.Size) throw new ArgumentException("Unexpected source dimensions");
                var image = new Bitmap(Monitor.Width, Monitor.Height, PixelFormat.Format32bppRgb);
                try {
                    using (var g = Graphics.FromImage(image))
                    using (var edges = new ImageAttributes()) {
                        edges.SetWrapMode(WrapMode.TileFlipXY);
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(source, new Rectangle(Point.Empty, image.Size),
                            Sample.X, Sample.Y, Sample.Width, Sample.Height, GraphicsUnit.Pixel, edges);
                    }
                    return image;
                } catch { image.Dispose(); throw; }
            }
        }

        // Selection is in local physical pixels. Both drag endpoints are included
        // so a selection can contain the very last pixel of an edge monitor.
        internal static Rectangle Selection(Point a, Point b, Size size)
        {
            if (a == b) return Rectangle.Empty;
            int l = Math.Max(0, Math.Min(a.X,b.X)), t = Math.Max(0, Math.Min(a.Y,b.Y));
            int r = Math.Min(size.Width-1, Math.Max(a.X,b.X)), h = Math.Min(size.Height-1, Math.Max(a.Y,b.Y));
            return r < l || h < t ? Rectangle.Empty : Rectangle.FromLTRB(l,t,r+1,h+1);
        }

        internal static void CopyRegion(Bitmap original, Rectangle region, Action<Bitmap> publish)
        {
            var r = Rectangle.Intersect(region, new Rectangle(Point.Empty, original.Size));
            if (r.Width > 0 && r.Height > 0)
                using (var crop = original.Clone(r, PixelFormat.Format32bppRgb)) publish(crop);
        }

        static void CopyToClipboard(Bitmap crop)
        {
            var data = new DataObject();
            using (var marker = new MemoryStream(new byte[4])) {
                data.SetData("ExcludeClipboardContentFromMonitorProcessing", false, marker);
                data.SetImage(crop);
                Clipboard.SetDataObject(data, true, 5, 35);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int dx, int dy, int w, int h,
                                                           IntPtr src, int sx, int sy, uint rop);
        static Bitmap Snapshot(View view)
        {
            // Read only the viewport. Black out gaps in irregular display layouts.
            Rectangle r = view.Source;
            using (var source = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) {
                using (var g = Graphics.FromImage(source)) {
                    g.Clear(Color.Black);
                    IntPtr screen = GetDC(IntPtr.Zero);
                    if (screen == IntPtr.Zero) throw new InvalidOperationException();
                    try {
                        IntPtr target = g.GetHdc();
                        try {
                            foreach (Screen display in Screen.AllScreens) {
                                Rectangle a = Rectangle.Intersect(display.Bounds, r);
                                if (a.Width > 0 && a.Height > 0 && !BitBlt(target, a.X-r.X, a.Y-r.Y,
                                    a.Width, a.Height, screen, a.X, a.Y, 0x40CC0020)) // SRCCOPY | CAPTUREBLT
                                    throw new InvalidOperationException();
                            }
                        } finally { g.ReleaseHdc(target); }
                    } finally { ReleaseDC(IntPtr.Zero, screen); }
                }
                return view.Render(source);
            }
        }

        sealed class Overlay : Form
        {
            readonly View view;
            readonly Action<string> finished;
            readonly Timer timer = new Timer { Interval = 15 };
            readonly Stopwatch age = Stopwatch.StartNew();
            Task<int> wait;
            Bitmap original;
            IntPtr previous;
            bool dragging, shown, copying;
            Point origin;
            Rectangle selected;
            const string Tip = "Drag to copy    ·    Esc to cancel";

            internal Overlay(View viewport, Action<string> callback)
            {
                view = viewport;
                finished = callback;
                Text = ProductInfo.DisplayName + " Snip";
                AccessibleName = Tip;
                AutoScaleMode = AutoScaleMode.None;
                StartPosition = FormStartPosition.Manual;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                TopMost = true;
                Cursor = Cursors.Cross;
                ControlBox = false;
                DoubleBuffered = true;
                Bounds = view.Monitor;
                timer.Tick += Tick;
            }
            internal void Start(IntPtr host)
            {
                previous = GetForegroundWindow();
                if (host == IntPtr.Zero || previous == IntPtr.Zero) { Finish(null); return; }
                wait = Task.Factory.StartNew<int>(Native.DwmFlush);
                timer.Start();
            }
            bool Ready()
            {
                Point cursor;
                float z; int x,y;
                return current == this && Native.GetCursorPos(out cursor) &&
                    Native.MagGetFullscreenTransform(out z, out x, out y) && z == 1f && x == 0 && y == 0 &&
                    GetForegroundWindow() == (shown ? Handle : previous);
            }
            void Tick(object sender, EventArgs args)
            {
                if (current != this || copying) return;
                try {
                    if (!Ready() || age.ElapsedMilliseconds > 90000) { Finish(null); return; }
                    if (shown) return;
                    if (age.ElapsedMilliseconds > 1500) { Finish("The display was not ready. Try again."); return; }
                    if (!wait.IsCompleted) return;
                    if (wait.Result != 0 || Screen.FromRectangle(view.Monitor).Bounds != view.Monitor) {
                        Finish("The display changed. Try again."); return;
                    }
                    timer.Stop();
                    original = Snapshot(view);
                    if (!Ready()) { Finish(null); return; }
                    Show();
                    if (current != this) return;
                    Native.SetForegroundWindow(Handle);
                    Activate();
                    Bounds = view.Monitor;
                    shown = true;
                    if (!Ready() || ClientSize != original.Size || Location != view.Monitor.Location) {
                        Finish("Could not open the selection. Try again."); return;
                    }
                    timer.Interval = 250;
                    timer.Start();
                } catch (Exception) { Finish("Could not capture this display. Try again."); }
            }
            internal void Finish(string error)
            {
                if (current != this) return;
                current = null;
                try { Dispose(); }
                finally { finished(error); }
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing) {
                    timer.Dispose();
                    if (original != null) { original.Dispose(); original = null; }
                }
                base.Dispose(disposing);
            }
            protected override void OnDeactivate(EventArgs e)
            {
                base.OnDeactivate(e);
                if (shown && !copying) Finish(null);
            }
            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                base.OnFormClosed(e);
                if (current == this) { current = null; finished(null); }
            }
            protected override bool ProcessCmdKey(ref Message m, Keys keys)
            {
                if ((keys & Keys.KeyCode) == Keys.Escape) { Finish(null); return true; }
                return base.ProcessCmdKey(ref m, keys);
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (!shown || copying) return;
                if (e.Button == MouseButtons.Right) { Finish(null); return; }
                if (e.Button != MouseButtons.Left) return;
                origin = e.Location;
                selected = Rectangle.Empty;
                dragging = true;
                Capture = true;
                Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (!dragging) return;
                Rectangle next = Selection(origin, e.Location, ClientSize);
                if (next == selected) return;
                // The shade covers the whole monitor when a selection first appears.
                Rectangle dirty = selected.IsEmpty || next.IsEmpty ? ClientRectangle : Rectangle.Union(selected, next);
                selected = next;
                Invalidate(Rectangle.Inflate(dirty, 3, 3));
            }
            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (dragging && !Capture) Finish(null);
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (!dragging || e.Button != MouseButtons.Left) return;
                dragging = false;
                Capture = false;
                selected = Selection(origin, e.Location, ClientSize);
                if (selected.IsEmpty) { Invalidate(); return; }
                if (!Ready()) { Finish(null); return; }
                copying = true;
                try { CopyRegion(original, selected, CopyToClipboard); }
                catch (Exception) { Finish("Could not copy the snip. Try again."); return; }
                Finish(null);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (original == null) return;
                var g = e.Graphics;
                g.DrawImageUnscaled(original, Point.Empty);
                if (dragging && !selected.IsEmpty) {
                    var state = g.Save();
                    g.ExcludeClip(selected);
                    using (var shade = new SolidBrush(Color.FromArgb(95, 28, 20, 35)))
                        g.FillRectangle(shade, ClientRectangle);
                    g.Restore(state);
                    using (var outline = new Pen(Color.FromArgb(255,128,106), 2))
                        g.DrawRectangle(outline, selected.X-1, selected.Y-1, selected.Width+1, selected.Height+1);
                } else if (!dragging) {
                    float scale = g.DpiX / 96f;
                    using (var font = new Font("Segoe UI Semibold", 14*scale, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var bg = new SolidBrush(Color.FromArgb(240,45,35,48)))
                    using (var shape = new GraphicsPath()) {
                        int w = TextRenderer.MeasureText(g, Tip, font).Width + (int)(32*scale);
                        int h = (int)(37*scale), left = (ClientSize.Width-w)/2, top = (int)(22*scale);
                        Rectangle pill = new Rectangle(left,top,w,h);
                        shape.AddArc(left,top,h,h,90,180);
                        shape.AddArc(pill.Right-h,top,h,h,270,180);
                        shape.CloseFigure();
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.FillPath(bg,shape);
                        TextRenderer.DrawText(g,Tip,font,pill,Color.FromArgb(255,250,242),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    }
                }
            }
        }
    }
}
