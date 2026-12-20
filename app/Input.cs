using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SmoothZoom
{
    // Some browsers handle precision gestures before Windows creates mouse-wheel input.
    // A nonactivating hit target under the pointer lets normal Windows gesture conversion
    // deliver WM_MOUSEWHEEL here. No screen capture, keyboard hook or input replay.
    internal sealed class PadWindow : NativeWindow, IDisposable
    {
        readonly Func<bool> held;
        readonly Action<int> scroll;
        internal bool Shown { get; private set; }
        Point last;
        internal PadWindow(Func<bool> enabled, Action<int> onScroll)
        {
            held = enabled;
            scroll = onScroll;
            CreateHandle(new CreateParams {
                Caption = "SmoothZoom.Gesture",
                Style = unchecked((int)0x80000000), // popup
                ExStyle = 0x08080088, // no activate, layered, tool, topmost
                Width = 27, Height = 27
            });
            // Alpha 0 would be click-through for the touchpad hit test as well.
            if (!Native.SetLayeredWindowAttributes(Handle, 0, 1, 2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        internal void Track()
        {
            Point p;
            if (!Native.GetCursorPos(out p)) { Hide(); return; }
            if (Shown && Math.Abs(last.X - p.X) < 4 && Math.Abs(last.Y - p.Y) < 4) return;
            last = p;
            Shown = Native.SetWindowPos(Handle, new IntPtr(-1), p.X - 13, p.Y - 13,
                27, 27, 0x0050); // SWP_SHOWWINDOW | SWP_NOACTIVATE
        }
        internal void Hide()
        {
            if (!Shown) return;
            Shown = false;
            Native.ShowWindow(Handle, 0);
        }
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg) {
                case Native.WM_POINTERWHEEL:
                case Native.WM_MOUSEWHEEL:
                    if (Shown && held()) scroll(unchecked((short)(m.WParam.ToInt64() >> 16)));
                    m.Result = IntPtr.Zero;
                    return;
                case 0x020E: case 0x024F: // Ignore horizontal drift during a gesture.
                    m.Result = IntPtr.Zero; return;
                case 0x0021: m.Result = new IntPtr(3); return; // MA_NOACTIVATE
                case 0x0020: m.Result = new IntPtr(1); return; // Preserve current cursor.
                case 0x0084:
                    if (!Shown || !held()) { m.Result = new IntPtr(-1); return; }
                    break;
            }
            base.WndProc(ref m);
        }
        public void Dispose() { Hide(); DestroyHandle(); }
    }

    internal sealed class Input : IDisposable
    {
        readonly IntPtr host;
        readonly Preferences prefs;
        readonly Zoom zoom;
        readonly Native.MouseProc mouse;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly PadWindow pad;
        IntPtr hook;
        bool paused, buttonBlock, blocked;
        internal void Block(bool value) { blocked=value; ClearScroll(); pad.Hide(); }
        internal bool Paused { get { return paused; } }
        internal bool UsesPad { get { return timer.Enabled; } }
        internal int Generation { get; private set; }
        internal void ClearScroll() { Generation = unchecked(Generation + 1); }
        internal Input(IntPtr hwnd, Preferences options, Zoom engine)
        {
            host = hwnd;
            prefs = options;
            zoom = engine;
            pad = new PadWindow(Armed, PostWheel);
            timer.Tick += delegate { Poll(); };
            mouse = OnMouse;
            Refresh();
        }
        internal void Pause(bool value)
        {
            paused = value;
            ClearScroll();
            if (paused) zoom.Reset();
            Refresh();
        }
        internal void Refresh()
        {
            pad.Hide();
            if (paused) {
                timer.Stop();
                StopHook();
                return;
            }
            if (hook == IntPtr.Zero) {
                hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouse, Native.GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            timer.Enabled = prefs.Pad == 1 || (prefs.Pad == 0 && Native.NeedPadWindow());
        }
        bool Armed()
        {
            if (paused || blocked || !Native.Down(prefs.KeyCode)) return false;
            // Other multi-key gestures belong to the foreground app or OS.
            if (Native.Down(0x5B) || Native.Down(0x5C)) return false;
            if (prefs.Key < 3) return !Native.Down(0x12) && !Native.Down(0x10);
            if (prefs.Key == 3) return !Native.Down(0x11) && !Native.Down(0x10);
            return !Native.Down(0x12) && !Native.Down(0x11);
        }
        void Poll()
        {
            if (!Armed()) { buttonBlock = false; pad.Hide(); return; }
            if (buttonBlock) { buttonBlock = false; pad.Hide(); return; }
            if (Native.Down(1) || Native.Down(2) || Native.Down(4) ||
                Native.Down(5) || Native.Down(6)) { pad.Hide(); return; }
            pad.Track();
        }
        void PostWheel(int delta)
        {
            Native.PostMessage(host, Native.WM_APP_SCROLL, new IntPtr(delta), new IntPtr(Generation));
        }
        IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && !paused) {
                int message = (int)wParam;
                if (message == Native.WM_MOUSEWHEEL && Armed()) {
                    // Signed high word of MSLLHOOKSTRUCT.mouseData (after the POINT).
                    int delta = Marshal.ReadInt16(lParam, 10);
                    if (delta != 0) {
                        PostWheel(delta);
                        return new IntPtr(1);
                    }
                } else if (message == Native.WM_MOUSEMOVE) {
                    if (zoom.Active) zoom.PointerMoved();
                } else if (pad.Shown && (message == 0x201 || message == 0x204 ||
                           message == 0x207 || message == 0x20B)) {
                    // Remove the hit target before a real Ctrl+click / drag is routed.
                    buttonBlock = true;
                    pad.Hide();
                }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }
        void StopHook()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }
        public void Dispose()
        {
            paused = true;
            StopHook();
            timer.Dispose();
            pad.Dispose();
        }
    }
}
