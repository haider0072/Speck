using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace SmoothZoom
{
    // Only runs while magnified. Windows still receives its normal shortcuts.
    // Never touches clipboard content, window titles or screen pixels.
    internal sealed class SnipWatch : IDisposable
    {
        readonly Timer timer = new Timer { Interval = 20 };
        readonly Action<bool> change;
        readonly Stopwatch elapsed = new Stopwatch();
        IntPtr previousWindow;
        bool clipWindow, chord, ignore, automatic, sawOverlay;
        int refresh;
        internal SnipWatch(Action<bool> onChange)
        {
            change = onChange;
            timer.Tick += delegate { Poll(); };
        }
        internal void Enable(bool enabled)
        {
            if (enabled==timer.Enabled) return;
            timer.Enabled = enabled;
            automatic = sawOverlay = clipWindow = chord = ignore = false;
            previousWindow = IntPtr.Zero;
            refresh = 0;
        }
        internal void Manual()
        {
            automatic = sawOverlay = false;
            ignore = chord || clipWindow;
        }
        internal static bool IsSnip(bool win, bool shift, bool s, bool print)
        {
            return print || (win && shift && s);
        }
        static bool IsClipWindow(IntPtr handle)
        {
            uint id;
            if (handle==IntPtr.Zero || Native.GetWindowThreadProcessId(handle,out id)==0) return false;
            try {
                using (var p=Process.GetProcessById((int)id)) {
                    string name=p.ProcessName;
                    if (string.Equals(name,"ScreenClippingHost",StringComparison.OrdinalIgnoreCase)) return true;
                    if (!string.Equals(name,"SnippingTool",StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(name,"ScreenSketch",StringComparison.OrdinalIgnoreCase)) return false;
                    Native.Rect r;
                    var screen=Screen.FromHandle(handle).Bounds;
                    return Native.GetWindowRect(handle,out r) && r.left<=screen.Left && r.top<=screen.Top &&
                           r.right>=screen.Right && r.bottom>=screen.Bottom;
                }
            } catch (ArgumentException) {} catch (InvalidOperationException) {}
            catch (System.ComponentModel.Win32Exception) {}
            return false;
        }
        void Poll()
        {
            bool win = Native.Down(0x5B) || Native.Down(0x5C);
            bool shift=win && Native.Down(0x10);
            bool current = IsSnip(win,shift,shift && Native.Down(0x53),Native.Down(0x2C));
            bool onset = current && !chord;
            chord = current;
            if (--refresh<=0 || onset) {
                refresh=4;
                IntPtr f=Native.GetForegroundWindow();
                if(f!=previousWindow) {
                    previousWindow=f;
                    clipWindow=IsClipWindow(f);
                }
            }
            if(ignore) {
                if (!chord && !clipWindow) ignore=false;
                return;
            }
            if(!automatic && (onset || clipWindow)) {
                automatic=true;
                elapsed.Restart();
                change(true);
            }
            if(!automatic) return;
            sawOverlay |= clipWindow;
            if (Native.Down(0x1B) ||
                (!clipWindow && !chord && (sawOverlay || elapsed.ElapsedMilliseconds>2200))) {
                Manual();
                change(false);
            }
        }
        public void Dispose() { timer.Dispose(); }
    }
}
