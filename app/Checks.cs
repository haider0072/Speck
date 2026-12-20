using System;
using Speck;

// Pure checks. No Win32 calls, hooks or desktop changes.
internal static class Checks
{
    static int checks;
    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) throw new Exception(what);
    }
    static void Settle(Motion m)
    {
        int frames = 0;
        while (m.Moving && ++frames <= 500) m.Advance(1.0 / 160);
        Check(!m.Moving, "Animation never settled");
    }
    static void Main()
    {
        Preferences prefs = new Preferences();
        Check(prefs.AutoHold && prefs.Pan==0, "Gentle and auto-hold must be the defaults");
        Check(SnipWatch.IsSnip(true,true,true,false), "Windows + Shift + S");
        Check(SnipWatch.IsSnip(false,false,false,true), "Print Screen");
        Check(!SnipWatch.IsSnip(false,true,true,false), "Shift + S is ordinary input");
        Check(!SnipWatch.IsSnip(true,false,true,false), "Windows Search is ordinary input");
        var held = new Motion();
        held.Scroll(360,1.15,6);
        held.Advance(.016);
        float pinned=held.Level;
        held.StopHere();
        held.Advance(.024);
        Check(!held.Moving && pinned==held.Level, "Pin must stop all momentum");
        held.Scroll(-120,1.15,6);
        Settle(held);
        Check(held.Level==1, "An opposite scroll releases the pin");
        Check(prefs.KeyCode == 0xA2 && prefs.KeyName == "Left Ctrl", "Default key");
        foreach (int hz in new[] {30, 60, 75, 90, 120, 144, 160, 165, 240}) {
            double dt = 1.0 / hz;
            var burst = new Motion();
            burst.Scroll(600, 1.15, 6);
            burst.Advance(dt);
            double previous = burst.Level;
            burst.Scroll(-24, 1.15, 6);
            burst.Advance(dt);
            Check(burst.Level < previous, "Reversal continued in the old direction");
            var stream = new Motion();
            for (int i = 0; i < 120; i++) {
                double before = stream.Level;
                stream.Scroll(1, 1.15, 6);
                stream.Advance(dt);
                Check(stream.Level >= before, "High-resolution packet moved backwards");
            }
            Settle(stream);
            Check(Math.Abs(stream.Level - 1.15) < 1e-6, "Fine stream drift");
            stream.Scroll(2700, 1.15, 6);
            for (int i = 0; i < hz; ++i) {
                double before = stream.Level;
                stream.Advance(dt);
                Check(stream.Level >= before && stream.Level <= 6, "Overshoot");
                Check(stream.Level/before <= Math.Exp(7.2*dt) + 0.00013, "Burst jump");
            }
            Check(stream.Level == 6, "End of fast flick");
            stream.Clear();
            stream.Scroll(120, 1.15, 6);
            stream.Scroll(-120, 1.15, 6);
            stream.Advance(dt);
            Check(!stream.Moving && stream.Level == 1, "Cancelled gesture");
            stream.Scroll(120, 1.15, 6);
            for (int i = 0; i < hz / 3; ++i) stream.Advance(i == 2 ? 2*dt : dt);
            Check(!stream.Moving && Math.Abs(stream.Level-1.15)<1e-6, "Frame skip");
        }
        foreach (double speed in Preferences.Ratios) {
            foreach (int limit in Preferences.Maxima) {
                var m = new Motion();
                m.Scroll(-1, speed, limit);
                Check(m.Level == 1f && !m.Moving, "Lower limit");
                m.Scroll(1, speed, limit);
                Settle(m);
                Check(m.Level > 1f, "Fine scroll lost");
                for (int i = 1; i < 120; ++i) m.Scroll(1, speed, limit);
                Settle(m);
                Check(Math.Abs(m.Level - speed) < 0.000001, "Notch scaling");
                m.Scroll(-120, speed, limit);
                Settle(m);
                Check(m.Level == 1f, "Symmetric return");
                m.Scroll(32767, speed, limit);
                Settle(m);
                Check(m.Level == limit, "Upper limit");
                m.Scroll(-32768, speed, limit);
                Settle(m);
                Check(m.Level == 1f, "Large negative input");
                m.Scroll(120, speed, limit);
                m.Advance(0.01);
                double before = m.Level;
                m.Scroll(-120, speed, limit);
                m.Advance(0.01);
                Check(m.Level < before, "Reversal delayed");
                m.Clear();
                Check(m.Level == 1f && !m.Moving, "Reset");
            }
        }
        foreach(int left in new int[]{0, -3840}) {
            const int right = 3840;
            foreach(float z in new float[]{1f, 1.01f, 1.15f, 1.55f, 2f, 3.125f, 4.5f, 6f, 8f}) {
                int prior = Int32.MinValue;
                for(int p = left; p<right; p+=13) {
                    int x = Motion.Offset(p, left, right, z);
                    Check(x >= prior, "Nonmonotonic panning");
                    Check(x + left / (double)z >= left - 1e-6 &&
                        x + right / (double)z <= right + 1e-6, "Viewport out of desktop bounds");
                    Check(Math.Abs(x - p*(1.0 - 1.0/z)) < 1.00001, "Anchor drift");
                    prior = x;
                }
            }
        }
        checks+=PanChecks.Run();
        SnipChecks.Run();
        ShortcutsChecks.Run();
        Console.WriteLine("{0} motion and shortcut checks passed. Snip tests passed.", checks);
        Console.WriteLine("{0} update checks passed.", UpdatesChecks.Run());
    }
}
