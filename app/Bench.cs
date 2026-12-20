using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace SmoothZoom
{
    // Measures accepted Windows transforms, not scanout or physical input latency.
    // A message-only HWND receives the engine's frame requests. No input is injected.
    sealed class Bench : NativeWindow, IDisposable
    {
        readonly int[] at = { 0, 40, 85, 160, 230, 300, 375 };
        readonly int[] delta = { 10, 10, 10, -17, 12, -10, -15 }; // peak target 1.03556
        readonly Stopwatch watch = new Stopwatch();
        readonly Timer timer = new Timer { Interval = 10 };
        readonly List<double> gaps = new List<double>(200);
        readonly List<string> trace = new List<string>(240);
        readonly List<string> notes = new List<string>();
        Zoom zoom;
        int step, callbacks, direction, reversals, anchorSamples;
        double first = -1, previous, peak = 1, anchor, initialisation;
        float last = 1;
        bool finished, passed;
        double Time { get { return watch.Elapsed.TotalMilliseconds; } }

        static bool Identity()
        {
            float z; int x, y;
            return Native.MagGetFullscreenTransform(out z, out x, out y) && z == 1f && x == 0 && y == 0;
        }
        int Run()
        {
            if (!Native.MagInitialize()) { notes.Add("SKIP Magnification API unavailable"); return 2; }
            bool safe;
            try { safe = Identity() && Native.FindWindow("MagUIClass", null) == IntPtr.Zero; }
            finally { Native.MagUninitialize(); }
            if (!safe) { notes.Add("SKIP Desktop already magnified, inaccessible or Magnifier running"); return 2; }
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
            watch.Start();
            zoom = new Zoom(Handle);
            initialisation = Time;
            zoom.Problem += delegate(string warning) { notes.Add(warning); };
            if (!Identity()) { notes.Add("SKIP Desktop transform changed before benchmark"); return 2; }
            timer.Tick += delegate { Tick(); };
            timer.Start();
            Application.Run();
            return passed ? 0 : 1;
        }
        void Tick()
        {
            if (finished) return;
            if (step == 0) watch.Restart();
            if (Time >= 790) { Finish("end"); return; }
            if (step < at.Length && Time >= at[step]) {
                int d = delta[step++];
                Point before;
                bool located = Native.GetCursorPos(out before);
                if (step == 1) watch.Restart();
                double sent = Time;
                zoom.Scroll(d, 1.15, 6);
                Observe(d, sent, before, located);
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_APP_FRAME && zoom != null && !finished) {
                Point before;
                bool located = Native.GetCursorPos(out before);
                double sent = Time;
                callbacks++;
                zoom.Frame();
                Observe(0, sent, before, located);
                return;
            }
            if (m.Msg == 0x312 && zoom != null) { Finish("user reset"); return; }
            base.WndProc(ref m);
        }
        void Observe(int d, double sent, Point before, bool located)
        {
            float z; int x, y;
            if (!Native.MagGetFullscreenTransform(out z, out x, out y)) { Finish("read failed"); return; }
            double now = Time;
            if (Math.Abs(z - zoom.Level) > 0.00001 || z < 1f || z > 1.04) {
                Finish("unexpected transform"); return;
            }
            Point after;
            if (last != z && z > 1 && located && Native.GetCursorPos(out after) && before == after) {
                double e = Math.Max(Math.Abs((before.X - x) * (double)z - before.X),
                                    Math.Abs((before.Y - y) * (double)z - before.Y));
                anchor = Math.Max(anchor, e);
                anchorSamples++;
            }
            double gap = 0;
            if (last != z) {
                if (first < 0) first = now;
                else { gap = now - previous; gaps.Add(gap); }
                int sign = Math.Sign(z - last);
                if (direction != 0 && direction != sign) reversals++;
                direction = sign;
                previous = now;
                peak = Math.Max(peak, z);
                last = z;
            }
            trace.Add(string.Format("{0:F3},{1},{2:F3},{3:R},{4},{5},{6:F3}", sent, d, now, z, x, y, gap));
        }
        void Finish(string reason)
        {
            if (finished) return;
            finished = true;
            timer.Stop();
            bool natural = !zoom.Active && Identity();
            zoom.Reset();
            bool reset = !zoom.Active && Identity();
            passed = reason == "end" && step == at.Length && natural && reset && gaps.Count > 0 &&
                     peak > 1.01 && peak <= 1.04 && reversals >= 3 && anchorSamples > 0 && anchor <= 1.05;
            gaps.Sort();
            notes.Insert(0, string.Format("{0} ({1}) duration_ms={2:F2} init_ms={3:F2} scrolls={4} callbacks={5} changed={6}",
                passed ? "PASS" : "FAIL", reason, Time, initialisation, step, callbacks, first < 0 ? 0 : gaps.Count + 1));
            notes.Add(string.Format("first_ms={0:F2} median_gap_ms={1:F2} p95_gap_ms={2:F2} max_gap_ms={3:F2} last_change_ms={4:F2}",
                first, Quantile(.5), Quantile(.95), Quantile(1), previous));
            notes.Add(string.Format("peak={0:F6} reversals={1} anchor_max_axis_px={2:F4} anchor_samples={3} natural_identity={4} exact_reset={5}",
                peak, reversals, anchor, anchorSamples, natural, reset));
            Application.ExitThread();
        }
        double Quantile(double q) { return gaps.Count == 0 ? double.NaN : gaps[(int)Math.Ceiling(gaps.Count * q) - 1]; }
        public void Dispose()
        {
            timer.Dispose();
            if (zoom != null) zoom.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
        [STAThread] static int Main()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            var test = new Bench();
            int result = 1;
            try { using (test) result = test.Run(); }
            catch (Exception e) { test.notes.Add("FAIL " + e); }
            test.notes.Add("event_ms,delta_or_zero_for_frame,readback_ms,zoom,x,y,changed_gap_ms");
            test.notes.AddRange(test.trace);
            File.WriteAllLines(Path.ChangeExtension(Application.ExecutablePath, ".log"), test.notes);
            return result;
        }
    }
}
