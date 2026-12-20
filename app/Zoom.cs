using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace Speck
{
    // Logarithmic motion makes a wheel notch feel the same at 1.2x and 4x.
    internal sealed class Motion
    {
        internal double Target, Current;
        double velocity, origin, net;
        double frequency = 55;
        internal bool Moving { get { return Target != Current; } }
        internal float Level { get { return (float)Math.Exp(Current); } }
        internal void Scroll(int delta, double ratio, int limit)
        {
            if (delta == 0) return;
            // Combine high-resolution packets until the next display tick.
            // Equal and opposite packets within one frame cancel exactly.
            net += Math.Log(ratio) * delta / 120.0;
            double desired = origin + net;
            // If a reversal wouldn't immediately move the displayed image back,
            // discard the unrendered tail of the earlier gesture.
            if (net * (origin - Current) < 0 && net * (desired - Current) < 0)
                desired = Current + net;
            Target = Math.Max(0, Math.Min(Math.Log(limit), desired));
            if (Target == Current && Target == origin) net = 0;
            frequency = delta % 120 == 0 ? 55.0 : 78.0;
            // Ignore cancellation noise without rounding real high-resolution input away.
            if (Target < 0.000001) Target = 0;
        }
        internal void Advance(double seconds)
        {
            origin = Target;
            net = 0;
            if (Current == Target) { velocity = 0; return; }
            double dt = Math.Max(0, Math.Min(0.04, seconds));
            // Closed-form critically damped spring in log space. Use elapsed time
            // so the curve stays consistent across refresh rates and missed ticks.
            double error = Current - Target;
            if (error * velocity > 0) velocity = 0;
            double b = velocity + frequency * error;
            double decay = Math.Exp(-frequency * dt);
            double next = (error + b * dt) * decay;
            velocity = (velocity - frequency * b * dt) * decay;
            // Trackpad flicks can submit many notches at once. Bound the
            // log-speed, rather than throwing away any of the requested distance.
            const double maxSpeed = 7.2;
            if (Math.Abs(next - error) > maxSpeed * dt) {
                velocity = Math.Sign(next - error) * maxSpeed;
                next = error + velocity * dt;
            }
            if (next * error <= 0 || Math.Abs(next) < 0.00012) {
                Current = Target;
                velocity = 0;
            } else Current = Target + next;
        }
        internal void Clear() { Target = Current = velocity = origin = net = 0; }
        internal void StopHere() { origin = Target = Current; velocity = net = 0; }

        internal static int Offset(int pointer, int first, int end, float zoom)
        {
            // Keep the pixel beneath the cursor stationary, including left-side monitors.
            double shrink = 1.0 - 1.0 / zoom;
            int low = (int)Math.Ceiling(first * shrink);
            int high = (int)Math.Floor(end * shrink);
            return Math.Max(low, Math.Min(high, (int)Math.Round(pointer * shrink)));
        }
    }

    // Wait for Windows' compositor on its own thread, never on the input pump.
    // One request at a time. When idle the thread sleeps indefinitely.
    internal sealed class FrameClock : IDisposable
    {
        readonly AutoResetEvent request = new AutoResetEvent(false);
        readonly IntPtr hwnd;
        readonly Thread thread;
        volatile bool done;
        bool pending;
        internal FrameClock(IntPtr target)
        {
            hwnd = target;
            thread = new Thread(Wait) { IsBackground = true, Name = ProductInfo.DisplayName + " frames" };
            thread.Start();
        }
        internal void Next()
        {
            if (pending || done) return;
            pending = true;
            request.Set();
        }
        internal void Received() { pending = false; }
        void Wait()
        {
            bool compositor = true;
            while (request.WaitOne() && !done) {
                if (compositor) {
                    try {
                        uint status = Native.DCompositionWaitForCompositorClock(0, IntPtr.Zero, 50);
                        if (status != 0) Thread.Sleep(12);
                    } catch (EntryPointNotFoundException) { compositor = false; }
                    catch (DllNotFoundException) { compositor = false; }
                }
                if (!compositor && Native.DwmFlush() != 0) Thread.Sleep(12);
                if (!done) Native.PostMessage(hwnd, Native.WM_APP_FRAME, IntPtr.Zero, IntPtr.Zero);
            }
        }
        public void Dispose()
        {
            done = true;
            request.Set();
            if (thread.Join(200)) request.Dispose();
        }
    }

    internal sealed class Zoom : IDisposable
    {
        readonly Motion motion = new Motion();
        readonly Viewport viewport = new Viewport();
        readonly FrameClock frames;
        readonly IntPtr hwnd;
        Rectangle desktop;
        long lastTick;
        float lastLevel = 1;
        int lastX, lastY;
        bool active, registered, disposed, pendingReset, holdKey, captureKey;
        internal int Pan { get; set; }
        internal bool Held { get; private set; }
        internal int OffsetX { get { return lastX; } }
        internal int OffsetY { get { return lastY; } }
        enum Ownership { Ours, Other, Unavailable }
        internal bool Active { get { return active; } }
        internal float Level { get { return lastLevel; } }
        internal bool HasResetKey { get { return registered; } }
        internal Keys[] Bindings = Shortcuts.Defaults();
        internal static bool Register(IntPtr window, int id, Keys chord)
        {
            return Native.RegisterHotKey(window, id, Shortcuts.Modifiers(chord) | 0x4000u,
                                         (uint)(chord & Keys.KeyCode));
        }
        internal event Action<string> Problem;

        internal Zoom(IntPtr window)
        {
            hwnd = window;
            if (!Native.MagInitialize()) throw new InvalidOperationException("Windows couldn't start the magnification service.");
            WarmUp();
            frames = new FrameClock(hwnd);
            desktop = Native.Desktop();
        }
        // The first non-identity call can take 200-300 ms on some video drivers.
        // Allocate that state before the input hook is installed. One float ULP
        // shifts even an 8K desktop by less than 0.001 px. Restore immediately.
        void WarmUp()
        {
            const float almostOne = 1.00000012f;
            if (Owner() != Ownership.Ours || Native.FindWindow("MagUIClass", null) != IntPtr.Zero) return;
            if (!Native.MagSetFullscreenTransform(almostOne, 0, 0)) return;
            float z; int x, y;
            if (Native.MagGetFullscreenTransform(out z, out x, out y) &&
                z == almostOne && x == 0 && y == 0)
                Native.MagSetFullscreenTransform(1f, 0, 0);
        }
        Ownership Owner()
        {
            float z; int x, y;
            if (!Native.MagGetFullscreenTransform(out z, out x, out y)) return Ownership.Unavailable;
            return Math.Abs(z - lastLevel) < 0.00001 && x == lastX && y == lastY
                ? Ownership.Ours : Ownership.Other;
        }
        void Warn(string message) { if (Problem != null) Problem(message); }
        internal void Scroll(int delta, double ratio, int limit)
        {
            if (delta == 0 || disposed) return;
            if (pendingReset) { Reset(); if (pendingReset) return; }
            if (!active) {
                if (delta < 0) return;
                if (Owner() != Ownership.Ours) {
                    Warn("Another magnifier is running. Close it to use " + ProductInfo.DisplayName + ".");
                    return;
                }
                active = true;
                desktop = Native.Desktop();
                registered = Register(hwnd, Native.ResetId, Bindings[3]);
                holdKey = Register(hwnd, Native.HoldId, Bindings[1]);
                captureKey = Register(hwnd, Native.SnipId, Bindings[2]);
                if (!registered || !holdKey || !captureKey)
                    Warn("Another app uses a zoom shortcut. The same actions are available in the tray menu.");
            }
            if (Held) SetHold(false);
            if (!motion.Moving) lastTick = Stopwatch.GetTimestamp();
            motion.Scroll(delta, ratio, limit);
            frames.Next();
        }
        internal void SetHold(bool value)
        {
            if (!active || value == Held || pendingReset) return;
            if (value && lastLevel <= 1) { Reset(); return; }
            motion.StopHere();
            Held = value;
            lastTick = Stopwatch.GetTimestamp();
            if (!Held) frames.Next();
        }
        internal void PointerMoved() { if (active && !Held) frames.Next(); }
        internal void Frame()
        {
            frames.Received();
            if (!active || disposed) return;
            if (pendingReset) { Reset(); return; }
            if (Held) return;
            long now = Stopwatch.GetTimestamp();
            double dt = (double)(now - lastTick) / Stopwatch.Frequency;
            motion.Advance(dt);
            lastTick = now;
            if (motion.Current == 0 && !motion.Moving) { Reset(); return; }
            Point p;
            if (!Native.GetCursorPos(out p)) { Reset(); return; }
            float level = motion.Level;
            Point offset = viewport.Step(desktop, p, level, Pan, dt);
            int x = offset.X, y = offset.Y;
            if (level != lastLevel || x != lastX || y != lastY) {
                // A different magnifier may have taken over since the previous frame.
                Ownership owner = Owner();
                if (owner == Ownership.Other) { Release(); return; }
                if (owner == Ownership.Unavailable) { pendingReset = true; return; }
                if (!Native.MagSetFullscreenTransform(level, x, y)) {
                    Reset();
                    Warn("Windows couldn't apply zoom. Please try again.");
                    return;
                }
                lastLevel = level;
                lastX = x;
                lastY = y;
            }
            if (motion.Moving || viewport.Moving) frames.Next();
        }
        void Release()
        {
            active = false;
            Held = false;
            viewport.Clear();
            pendingReset = false;
            motion.Clear();
            lastLevel = 1;
            lastX = lastY = 0;
            if (registered) Native.UnregisterHotKey(hwnd, Native.ResetId);
            if (holdKey) Native.UnregisterHotKey(hwnd, Native.HoldId);
            if (captureKey) Native.UnregisterHotKey(hwnd, Native.SnipId);
            registered = holdKey = captureKey = false;
        }
        internal void Reset()
        {
            if (!active) return;
            Ownership owner = Owner();
            if (owner == Ownership.Unavailable) {
                // The input desktop may be inaccessible during lock or suspend.
                // Keep the last known transform for a safe retry on resume.
                pendingReset = true;
                return;
            }
            if (owner == Ownership.Ours) {
                if (!Native.MagSetFullscreenTransform(1f, 0, 0)) {
                    // Keep ownership so the tray and the hotkey can retry a failed reset.
                    pendingReset = true;
                    Warn("Reset failed. Click the tray icon to retry.");
                    return;
                }
            }
            Release();
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            frames.Dispose();
            Reset();
            Native.MagUninitialize();
        }
    }
}
