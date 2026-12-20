using System;
using System.Drawing;

namespace SmoothZoom
{
    // Exercise the same stateful viewport that the compositor uses. No desktop access.
    internal static class PanChecks
    {
        const int Gentle = 0, Balanced = 1, Direct = 2, Edge = 3;
        static readonly Rectangle Screen = new Rectangle(0, 0, 3840, 2160);
        static readonly Point Center = new Point(1920, 1080);
        static int count;

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Panning: " + message);
            count++;
        }

        static void SmallMoves(double dt)
        {
            var gentle = new Viewport();
            var balanced = new Viewport();
            var edge = new Viewport();
            Point start = gentle.Step(Screen, Center, 3, Gentle, dt);
            balanced.Step(Screen, Center, 3, Balanced, dt);
            edge.Step(Screen, Center, 3, Edge, dt);
            Point near = new Point(2112, 1188);
            Check(gentle.Step(Screen, near, 3, Gentle, dt) == start && !gentle.Moving,
                "Gentle moved during a small adjustment");
            Point followed = balanced.Step(Screen, near, 3, Balanced, dt);
            Check(followed.X > start.X && followed.Y > start.Y && balanced.Moving,
                "Balanced should follow before Gentle");
            Check(edge.Step(Screen, new Point(2400, 1350), 3, Edge, dt) == start && !edge.Moving,
                "Edge only moved inside the viewport");
            Point pushed = edge.Step(Screen, new Point(2640, 1485), 3, Edge, dt);
            Check(pushed.X > start.X && pushed.Y > start.Y && !edge.Moving,
                "Edge only failed to pan at the boundary");
            Check(edge.Step(Screen, new Point(2600, 1445), 3, Edge, dt) == pushed,
                "Edge only recentered after leaving the boundary");
        }

        // Compare fractions of the final distance because the free areas differ.
        static double Progress(int mode, int hz)
        {
            var view = new Viewport();
            double dt = 1.0 / hz;
            int start = view.Step(Screen, Center, 3, mode, dt).X;
            Point target = new Point(2400, Center.Y);
            int last = start, sample = start;
            for (int i = 1; i <= hz; i++) {
                Point p = view.Step(Screen, target, 3, mode, dt);
                Check(p.X >= last && p.Y == 720, "Reversed or moved on the wrong axis");
                last = p.X;
                if (i == hz / 10) sample = last;
            }
            Check(!view.Moving && start < sample && sample < last, "Unexpected settling time");
            return (double)(sample - start) / (last - start);
        }

        static bool Visible(int offset, int p, int first, int end, double z)
        {
            double left = offset + first / z, right = offset + end / z;
            if (left < first - 1e-6 || right > end + 1e-6) return false;
            double screen = (p - offset) * z;
            // On the first pixel of a negative monitor, no integer offset may fit
            // both the pointer and desktop. Allow only the closest in-bounds pixel.
            bool fractionalEdge = first < 0 && p == first && left > first && left < first + 1;
            return (screen >= first - 1e-6 || fractionalEdge) && screen < end;
        }

        static void Sweep(Rectangle desktop, int mode, double dt)
        {
            int l = desktop.Left, t = desktop.Top, r = desktop.Right - 1, b = desktop.Bottom - 1;
            Point[] positions = {
                new Point(l, t), new Point(r, b), new Point(l, b), new Point(r, t),
                new Point(l + 1, t + 1), new Point(r - 1, b - 1),
                new Point(l + desktop.Width / 5, t + desktop.Height / 3), new Point(10, 15)
            };
            var view = new Viewport();
            foreach (float z in new[] { 1f, 1.001f, 1.15f, 2f, 3.125f, 6f, 8f, 4.5f, 1.55f, 1f }) {
                foreach (Point p in positions) {
                    Point o = view.Step(desktop, p, z, mode, dt);
                    bool visible = Visible(o.X, p.X, l, r + 1, z) && Visible(o.Y, p.Y, t, b + 1, z);
                    Check(visible, visible ? null : String.Format(
                        "Out of bounds at {0}x, mode {1}, desktop {2}, pointer {3}, offset {4}",
                        z, mode, desktop, p, o));
                    if (mode == Direct) {
                        double factor = 1 - 1.0 / z;
                        Check(Math.Abs(o.X - p.X * factor) < 1.00001 &&
                              Math.Abs(o.Y - p.Y * factor) < 1.00001 && !view.Moving,
                            "Direct lost its anchor or lagged behind");
                    }
                    if (z == 1) Check(o == Point.Empty && !view.Moving, "Residual offset at 100%");
                }
            }
        }

        static void ScaleChanges(Rectangle desktop, int mode, double dt)
        {
            var view = new Viewport();
            Point anchor = new Point(-913, 641);
            // Fractional scale changes must not feed rounded offsets back into the next frame.
            float[] levels = { 1.125f, 1.55f, 2.25f, 3.125f, 6f, 8f, 4.5f, 2f };
            for (int cycle = 0; cycle < 8; cycle++) {
                foreach (float z in levels) {
                    Point o = view.Step(desktop, anchor, z, mode, dt);
                    double factor = 1 - 1.0 / z;
                    Check(Math.Abs(o.X - anchor.X * factor) <= .50001 &&
                          Math.Abs(o.Y - anchor.Y * factor) <= .50001 && !view.Moving,
                        "A stationary pointer drifted as the scale changed");
                }
            }
        }

        static void Stationary(int mode, int hz)
        {
            var view = new Viewport();
            double dt = 1.0 / hz;
            Point p = new Point(2387, 1324);
            view.Step(Screen, Center, 3, mode, dt);
            Point last = view.Step(Screen, p, 3, mode, dt);
            for (int i = 0; view.Moving && i < hz * 2; i++) last = view.Step(Screen, p, 3, mode, dt);
            Check(!view.Moving, "Never settled");
            for (int i = 0; i < hz; i++)
                Check(view.Step(Screen, p, 3, mode, dt) == last && !view.Moving, "Drift at rest");
            view.Clear();
            Check(!view.Moving && view.Step(Screen, Center, 3, mode, dt) == new Point(1280, 720),
                "Reset retained a previous offset");
        }

        internal static int Run()
        {
            count = 0;
            var dual = Rectangle.FromLTRB(-1920, -1200, 3840, 2160);
            double gentle = Progress(Gentle, 60), balanced = Progress(Balanced, 60);
            Check(gentle < balanced, "Gentle should respond more slowly than Balanced");
            foreach (int hz in new[] { 30, 60, 90, 120, 144, 160, 240 }) {
                double dt = 1.0 / hz;
                SmallMoves(dt);
                // Compare exactly 100 ms of movement on rates with whole frames at that time.
                if (hz % 10 == 0 && hz != 60) {
                    Check(Math.Abs(Progress(Gentle, hz) - gentle) < .03, "Gentle depends on frame rate");
                    Check(Math.Abs(Progress(Balanced, hz) - balanced) < .03, "Balanced depends on frame rate");
                }
                for (int mode = Gentle; mode <= Edge; mode++) {
                    Sweep(Screen, mode, dt);
                    Sweep(dual, mode, dt);
                    ScaleChanges(dual, mode, dt);
                    Stationary(mode, hz);
                }
            }
            return count;
        }
    }
}
