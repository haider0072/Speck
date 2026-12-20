using System;
using System.Drawing;

namespace SmoothZoom
{
    // The offset is in source pixels. Keep sub-pixel state here so that rounding
    // for the Win32 call never feeds back into pursuit or zoom interpolation.
    internal sealed class Viewport
    {
        double x, y;
        float previous = 1;
        internal bool Moving { get; private set; }

        internal void Clear()
        {
            previous = 1;
            x = y = 0;
            Moving = false;
        }
        internal Point Step(Rectangle desktop, Point pointer, float level, int mode, double seconds)
        {
            Moving = false;
            x = Axis(x, pointer.X, desktop.Left, desktop.Right, level, mode, seconds);
            y = Axis(y, pointer.Y, desktop.Top, desktop.Bottom, level, mode, seconds);
            previous = level;
            return new Point(Quantize(x,pointer.X,desktop.Left,desktop.Right,level),
                             Quantize(y,pointer.Y,desktop.Top,desktop.Bottom,level));
        }
        static int Quantize(double v, int p, int start, int end, double zoom)
        {
            double lo = Math.Ceiling(start-start/zoom), hi = Math.Floor(end-end/zoom);
            double visible = Clamp(Math.Round(v),Math.Ceiling(p-(end-1)/zoom),Math.Floor(p-start/zoom));
            return (int)Clamp(visible,lo,hi);
        }
        static double Clamp(double v,double a,double b) { return Math.Max(a, Math.Min(b,v)); }
        double Axis(double value, int p, int first, int end, double z, int mode, double seconds)
        {
            if (z <= 1) return 0;
            double span = end - first;
            double shrink = 1 - 1/z;
            double min = Math.Ceiling(first-first/z), max = Math.Floor(end-end/z);
            double ideal = p*shrink;
            if (mode == 2) return Clamp(ideal,min,max);
            // Place the same point under the visible cursor through a scale change.
            value += p * (1.0/previous - 1.0/z);
            // Keep the pointer reachable, including a fast jump to the taskbar.
            double margin = span * (mode==3 ? .035 : .06);
            double lower = Math.Max(min, p - (end - margin)/z);
            double upper = Math.Min(max, p - (first + margin)/z);
            lower = Math.Min(lower,ideal);
            upper = Math.Max(upper,ideal);
            if (mode == 3) return Clamp(Clamp(value,lower,upper),min,max);

            // At rest small hand movements don't translate the entire desktop.
            // Scale the free area in on-screen pixels, even at 6x or 8x.
            double slack = span/z * Math.Min(mode==0 ? .22 : .075, (z-1)*.38);
            double target = Clamp(value, ideal-slack, ideal+slack);
            target = Clamp(Clamp(target,lower,upper),min,max);
            double tau = mode==0 ? .105 : .048;
            double response = 1-Math.Exp(-Clamp(seconds,.001,.035)/tau);
            value = Clamp(Clamp(value+(target-value)*response,lower,upper),min,max);
            if (Math.Abs(value-target) < .25) return target;
            Moving = true;
            return value;
        }
    }
}
