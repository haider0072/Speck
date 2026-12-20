using System;
using System.Windows.Forms;

namespace Speck
{
    // In-memory only. No physical key state, hotkey registration or preferences file.
    internal static class ShortcutsChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Shortcuts: " + message);
        }

        static bool Held(Keys binding, params Keys[] pressed)
        {
            return Shortcuts.Held(binding, code => Array.IndexOf(pressed, (Keys)code) >= 0);
        }

        internal static void Run()
        {
            Keys[] defaults = Shortcuts.Defaults();
            Check(Shortcuts.Validate(defaults) == null && defaults.Length == 4, "Defaults");
            Check(!Object.ReferenceEquals(defaults, Shortcuts.Defaults()), "Shared defaults");
            Check(Shortcuts.Label(defaults[0]) == "Left Ctrl" &&
                  Shortcuts.Label(defaults[1]) == "Ctrl + Alt + H" &&
                  Shortcuts.Label(defaults[2]) == "Ctrl + Alt + S" &&
                  Shortcuts.Label(defaults[3]) == "Ctrl + Alt + 0", "Default labels");
            Check(Shortcuts.Modifiers(Keys.Alt | Keys.F1) == 1 &&
                  Shortcuts.Modifiers(Keys.Control | Keys.J) == 2 &&
                  Shortcuts.Modifiers(Keys.Shift | Keys.F7) == 4 &&
                  Shortcuts.Modifiers(Keys.Alt | Keys.Control | Keys.Shift | Keys.D5) == 7 &&
                  Shortcuts.Modifiers(Keys.F24) == 0, "Win32 modifier bits");
            Check(Shortcuts.Validate(null) != null && Shortcuts.Validate(new Keys[3]) != null, "Array length");
            foreach (Keys side in new[] { Keys.LControlKey, Keys.RControlKey, Keys.LMenu, Keys.RMenu,
                                         Keys.LShiftKey, Keys.RShiftKey }) {
                Check(Shortcuts.Valid(side,true) && !Shortcuts.Valid(side,false), "Side-specific modifier");
                Check(Held(side,side) && !Held(side,side,Keys.LWin), "Modifier side and Windows key");
                Check(!Shortcuts.Valid(Keys.Alt | side,true), "Ambiguous modifier");
            }
            Check(!Held(Keys.LControlKey,Keys.ControlKey,Keys.RControlKey), "Wrong Ctrl side");
            foreach (Keys key in new[] { Keys.Control, Keys.Alt, Keys.Shift, Keys.Control|Keys.Alt,
                                     Keys.Control|Keys.Shift, Keys.Alt|Keys.Shift, Keys.Control|Keys.Alt|Keys.Shift }) {
                Check(Shortcuts.Valid(key,true) && !Shortcuts.Valid(key,false), "Modifier-only zoom");
                for (int mask=0;mask<8;mask++) {
                    int simulated=mask;
                    bool active=Shortcuts.Held(key, code =>
                        (code==(int)Keys.Menu && (simulated&1)!=0) ||
                        (code==(int)Keys.ControlKey && (simulated&2)!=0) ||
                        (code==(int)Keys.ShiftKey && (simulated&4)!=0));
                    Check(active==(Shortcuts.Modifiers(key)==(uint)mask),"Exact modifier matching");
                }
            }
            foreach (Keys key in new[] { Keys.A, Keys.Z, Keys.D0, Keys.D9, Keys.NumPad1 }) {
                Check(Shortcuts.Valid(key,true) && !Shortcuts.Valid(key,false), "Plain zoom key");
                Check(Shortcuts.Valid(Keys.Alt|key,false) && !Shortcuts.Valid(Keys.Shift|key,false), "Action modifiers");
            }
            for (int code=(int)Keys.F1;code<=(int)Keys.F24;code++) {
                Check(Shortcuts.Valid((Keys)code,true), "Function-key zoom");
                Check(Shortcuts.Valid((Keys)code,false)==(code!=(int)Keys.F12), "Registered function key");
            }
            Check(Held(Keys.Control|Keys.K, Keys.ControlKey,Keys.K), "Exact custom shortcut");
            Check(!Held(Keys.Control|Keys.K, Keys.ControlKey,Keys.K,Keys.ShiftKey), "Unexpected Shift");
            Check(!Held(Keys.Control|Keys.K, Keys.K), "Missing Ctrl");
            Check(!Held(Keys.F6, Keys.F6,Keys.RWin), "Windows shortcut");
            foreach (Keys bad in new[] { Keys.None, Keys.Alt|Keys.F4, Keys.Control|Keys.F4,
                    Keys.Control|Keys.Alt|Keys.Delete, Keys.LWin, Keys.Escape, Keys.Tab, (Keys)0x100041, (Keys)(-1) })
                Check(!Shortcuts.Valid(bad,true) && !Shortcuts.Valid(bad,false), "Invalid key");
            Check(!Shortcuts.Valid(Keys.Control|Keys.C,false), "Clipboard shortcut");
            var custom = new[] { Keys.Shift|Keys.Alt|Keys.K, Keys.F8, Keys.Control|Keys.D3, Keys.Alt|Keys.F9 };
            Check(Shortcuts.Validate(custom)==null, "Custom set rejected");
            for (int i=0;i<4;i++) {
                var duplicate=(Keys[])custom.Clone();
                duplicate[i]=duplicate[i==1?2:1];
                Check(Shortcuts.Validate(duplicate)!=null,"Duplicate accepted");
            }
            var p = new Preferences();
            int[] codes = { 0xA3,0xA2,0x11,0xA4,0xA1,0xA0 };
            for (int i=0;i<codes.Length;i++) {
                p = Preferences.Parse(new[] { "key="+i, "speed=2", "limit=3", "reverse=1",
                    "trackpad=1", "pan=2", "autoHold=0" });
                Check(p.Key==i && p.KeyCode==codes[i] && p.KeyName==Preferences.Keys[i], "Legacy preset "+i);
                Check(p.Pad==1 && p.Speed==2 && p.Limit==3 && p.Reverse && !p.AutoHold && p.Pan==2, "Legacy settings");
            }
            p.Bindings=custom;
            Check(p.Key==-1 && p.KeyName=="Alt + Shift + K", "Custom zoom label");
            string[] lines=p.Serialize();
            Array.Reverse(lines);
            var saved=Preferences.Parse(lines);
            for (int i=0;i<4;i++) Check(saved.Bindings[i]==custom[i], "Binding round-trip "+i);
            saved.Key=2;
            Check(saved.Bindings[0]==Keys.Control && saved.Bindings[1]==custom[1],"Select preset");
            foreach (string invalid in new[] { "", "123", "0,0,0,0", "162,no,112,114", "162,112,112,115",
                                               "162,112,-1,115", "162,112,113,999999999999" }) {
                var restored=Preferences.Parse(new[] { "key=3", "autoHold=62", "shortcuts="+invalid });
                Check(restored.Key==3 && restored.AutoHold, "Damaged settings");
                for (int i=1;i<4;i++) Check(restored.Bindings[i]==defaults[i],"Incomplete set");
            }
        }
    }
}
