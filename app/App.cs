using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle(Speck.ProductInfo.DisplayName)]
[assembly: AssemblyProduct(Speck.ProductInfo.DisplayName)]
[assembly: AssemblyDescription("Cursor-following desktop zoom for Windows")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]

namespace Speck
{
    internal sealed class App : NativeWindow, IDisposable
    {
        const string WindowName = "Speck.{829C59C3-5F41-4FB0-BDB6-61493C489A5D}";
        const int ShowMenuMessage = 0x8110, ResetMessage = 0x8111, ExitMessage = 0x8112, GuideMessage = 0x8113;
        Preferences prefs;
        NotifyIcon tray;
        Icon icon, sleeping, looking, holding;
        bool showingZoom, showingHold, manualHold;
        SnipWatch watch;
        Flyout panel;
        ShortcutEditor editor;
        Guide guide;
        UpdateWindow updates;
        int Percent { get { return zoom.Active ? Math.Max(101,(int)Math.Round(zoom.Level*100)) : 100; } }
        Zoom zoom;
        Input input;
        bool closing, menuOpen, ready;
        DateTime lastWarning;

        [STAThread]
        internal static int Main(string[] args)
        {
            string command = args.Length == 0 ? "" : args[0].ToLowerInvariant();
            bool created;
            using (var single = new Mutex(true, @"Local\" + WindowName, out created)) {
                if (!created) {
                    if (command == "/background") return 0;
                    IntPtr handle = Native.FindWindow(null, WindowName);
                    if (handle == IntPtr.Zero) return 2;
                    int action = command == "/reset" ? ResetMessage :
                        command == "/exit" ? ExitMessage : command == "/guide" ? GuideMessage : ShowMenuMessage;
                    return Native.PostMessage(handle, action, IntPtr.Zero, IntPtr.Zero) ? 0 : 3;
                }
                if (command == "/reset" || command == "/exit") return 0;
                try {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    Application.EnableVisualStyles();
                    using (var app = new App()) {
                        app.Start(command);
                        Application.Run();
                    }
                    return 0;
                } catch (Exception ex) {
                    if (command != "/background")
                        MessageBox.Show(ex.Message, ProductInfo.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 1;
                }
            }
        }
        void Start(string command)
        {
            prefs = Preferences.Load();
            CreateHandle(new CreateParams {
                Caption = WindowName, ExStyle = 0x80,
                Style = unchecked((int)0x80000000)
            });
            zoom = new Zoom(Handle) { Bindings = prefs.Bindings };
            zoom.Pan = prefs.Pan;
            zoom.Problem += Notify;
            input = new Input(Handle, prefs, zoom);
            watch = new SnipWatch(delegate(bool hold) {
                if (manualHold || !zoom.Active || !prefs.AutoHold || Snip.Open) return;
                SetHeld(hold, false);
            });
            Native.WTSRegisterSessionNotification(Handle, 0);
            icon = Brand.Tray("Tray.png");
            sleeping = Brand.Tray("Sleep.png");
            looking = Brand.Tray("Look.png");
            holding = Brand.Tray("Hold.png");
            tray = new NotifyIcon { Icon = icon };
            tray.MouseClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left && zoom.Active) ResetZoom();
                else Native.PostMessage(Handle, ShowMenuMessage, IntPtr.Zero, IntPtr.Zero);
            };
            if (command == "/install") StartAtLogin.Change(true);
            UpdateTip();
            tray.Visible = true;
            ready = true;
            if (command == "/guide") Native.PostMessage(Handle, GuideMessage, IntPtr.Zero, IntPtr.Zero);
            if (command == "/menu") Native.PostMessage(Handle, ShowMenuMessage, IntPtr.Zero, IntPtr.Zero);
        }
        void UpdateTip()
        {
            showingZoom = zoom.Active;
            showingHold = zoom.Held;
            if (!showingZoom) manualHold = false;
            watch.Enable(showingZoom && prefs.AutoHold && !input.Paused);
            tray.Icon = input.Paused ? sleeping : showingHold ? holding : showingZoom ? looking : icon;
            string tip = input.Paused ? ProductInfo.DisplayName + "  |  Paused" :
                showingHold ? "View held  |  " + Shortcuts.Label(prefs.Bindings[1]) + " to release" :
                ProductInfo.DisplayName + "  |  " + prefs.KeyName + " + scroll\nReset  " + Shortcuts.Label(prefs.Bindings[3]);
            if (tip.Length>63) tip=tip.Replace(" + ","+");
            tray.Text = tip.Length<=63 ? tip : tip.Substring(0,62)+"…";
        }
        void SetHeld(bool held, bool manual)
        {
            if (!zoom.Active) return;
            input.ClearScroll();
            if (manual) watch.Manual();
            zoom.SetHold(held);
            manualHold = manual && zoom.Held;
            UpdateTip();
            if (panel!=null) panel.UpdateLevel(Percent,zoom.Held);
        }
        void Capture()
        {
            if (Snip.Open || !zoom.Active || zoom.Level<=1 || closing) return;
            if (panel!=null) panel.Close();
            float level=zoom.Level;
            int x=zoom.OffsetX, y=zoom.OffsetY;
            Point pointer=Cursor.Position;
            Point displayed=new Point((int)Math.Floor((pointer.X-x)*level),(int)Math.Floor((pointer.Y-y)*level));
            var monitor=Screen.FromPoint(displayed).Bounds;
            input.Block(true);
            ResetZoom();
            float current; int a,b;
            if (zoom.Active || !Native.MagGetFullscreenTransform(out current,out a,out b) ||
                current!=1 || a!=0 || b!=0) {
                input.Block(false);
                Notify("The view changed. Zoom in and try that snip again.");
                return;
            }
            try {
                Snip.Begin(Handle,monitor,level,x,y,delegate(string error) {
                    if (!ready || closing) return;
                    input.Block(false);
                    if (!String.IsNullOrEmpty(error)) Notify(error);
                });
            } catch (Exception ex) {
                input.Block(false);
                Notify("Couldn't start the snip. "+ex.Message);
            }
        }
        void ResetZoom()
        {
            if (Snip.Open) Snip.Cancel();
            input.ClearScroll();
            zoom.Reset();
            if (showingZoom != zoom.Active || showingHold!=zoom.Held) UpdateTip();
            if (panel != null) panel.UpdateLevel(Percent,zoom.Held);
        }
        void Notify(string text)
        {
            if (tray == null || (DateTime.UtcNow - lastWarning).TotalSeconds < 5) return;
            lastWarning = DateTime.UtcNow;
            tray.ShowBalloonTip(4000, ProductInfo.DisplayName, text, ToolTipIcon.Info);
        }
        void Settings()
        {
            if (menuOpen || closing || Snip.Open) return;
            if (guide!=null) { guide.Activate(); return; }
            if (editor!=null) { editor.Activate(); return; }
            if (panel != null && !panel.IsDisposed) { panel.Activate(); return; }
            if (!SystemInformation.HighContrast) {
                Point p;
                if (!Native.GetCursorPos(out p)) return;
                float scale=Flyout.ScaleAt(p);
                var area=Screen.FromPoint(p).WorkingArea;
                if (area.Height>=Flyout.MinimumAreaHeight*scale && area.Width>=Flyout.MinimumAreaWidth*scale) {
                    panel = new Flyout(prefs,input.Paused,StartAtLogin.Enabled,Percent,
                        Command,p,scale,Flyout.IsDark(),zoom.Held);
                    panel.FormClosed += delegate { panel = null; };
                    panel.Show();
                    return;
                }
            }
            menuOpen = true;
            try {
                int id;
                using (var menu = new Menu()) id = menu.Open(Handle, prefs, input, zoom,zoom.Held);
                Command(id);
            } finally { menuOpen = false; }
        }
        void CheckForUpdates()
        {
            if (panel != null) panel.Close();
            if (updates == null) {
                try {
                    updates = new UpdateWindow();
                    updates.FormClosed += delegate { updates = null; };
                    updates.Show();
                } catch {
                    if (updates != null) updates.Dispose();
                    updates = null;
                    Notify("Couldn't open the update window. Try again.");
                    return;
                }
            }
            if (updates != null) {
                Native.SetForegroundWindow(updates.Handle);
                updates.Activate();
            }
        }
        void ShowGuide()
        {
            if (closing || Snip.Open || editor != null) return;
            if (guide != null) { guide.Activate(); return; }
            if (panel != null) panel.Close();
            if (zoom.Active) ResetZoom();
            if (zoom.Active) { Notify("Finish zooming out before opening the tour."); return; }
            input.Block(true);
            try {
                guide = new Guide(prefs);
                guide.FormClosed += delegate {
                    guide = null;
                    if (ready && !closing) input.Block(false);
                };
                guide.Show();
                if (guide != null) { Native.SetForegroundWindow(guide.Handle); guide.Activate(); }
            } catch {
                if (guide != null) guide.Dispose();
                guide = null;
                input.Block(false);
                Notify("Could not open the tour. Try again from the tray menu.");
            }
        }
        void EditShortcuts()
        {
            if (editor!=null || Snip.Open) return;
            if (panel!=null) panel.Close();
            // Release active hotkeys before listening for a replacement in the editor.
            if (zoom.Active) ResetZoom();
            if (zoom.Active) { Notify("Finish zooming out before editing shortcuts."); return; }
            input.Block(true);
            try {
                editor = new ShortcutEditor(prefs.Bindings,SaveShortcuts);
                editor.FormClosed += delegate {
                    editor=null;
                    if (ready && !closing) { input.Block(false); UpdateTip(); }
                };
                editor.Show();
                if (editor!=null) { Native.SetForegroundWindow(editor.Handle); editor.Activate(); }
            } catch {
                if (editor!=null) editor.Dispose();
                editor=null;
                input.Block(false);
                throw;
            }
        }
        string SaveShortcuts(Keys[] proposed)
        {
            string problem = Shortcuts.Validate(proposed);
            if (problem!=null) return problem;
            Keys[] previous = prefs.Bindings;
            // Check changed commands for conflicts. Do not keep any key registered at 100%.
            for (int i=1;i<4;i++) {
                if (proposed[i]==previous[i]) continue;
                int testId=0x4640+i;
                if (!Zoom.Register(Handle,testId,proposed[i]))
                    return Shortcuts.Label(proposed[i]) + " is unavailable. Try a different combination.";
                Native.UnregisterHotKey(Handle,testId);
            }
            prefs.Bindings=(Keys[])proposed.Clone();
            try { prefs.Save(); }
            catch (Exception) {
                prefs.Bindings=previous;
                return "Couldn't save your shortcuts. Check that your settings folder is writable.";
            }
            zoom.Bindings=prefs.Bindings;
            return null;
        }
        void Command(int id)
        {
            try {
                if (closing || id == 0) return;
                if (id >= 10 && id < 10 + Preferences.Keys.Length) prefs.Key = id - 10;
                else if (id >= 20 && id < 20 + Preferences.Ratios.Length) prefs.Speed = id - 20;
                else if (id >= 30 && id < 30 + Preferences.Maxima.Length) {
                    prefs.Limit = id - 30;
                    ResetZoom();
                } else if (id >= 40 && id < 40 + Preferences.PadModes.Length) prefs.Pad = id - 40;
                else if (id>=50 && id<50+Preferences.PanModes.Length) zoom.Pan=prefs.Pan=id-50;
                else switch (id) {
                    case 1:
                        MessageBox.Show("Hold " + prefs.KeyName + " and scroll to zoom your desktop.\n\n" +
                            Shortcuts.Label(prefs.Bindings[1]) + " holds the view. " +
                            Shortcuts.Label(prefs.Bindings[2]) + " lets you drag to copy a selection.\n\n" +
                            "Press " + Shortcuts.Label(prefs.Bindings[3]) + " to reset. Trackpad support is " + (input.UsesPad ? "on." : "off."),
                            ProductInfo.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Information); return;
                    case 3: ResetZoom(); return;
                    case 4: input.Pause(!input.Paused); UpdateTip(); return;
                    case 5: prefs.Reverse = !prefs.Reverse; break;
                    case 6: StartAtLogin.Change(!StartAtLogin.Enabled); return;
                    case 7: Exit(); return;
                    case 8: SetHeld(!zoom.Held,true); return;
                    case 9:
                        prefs.AutoHold=!prefs.AutoHold;
                        if(!prefs.AutoHold && zoom.Held && !manualHold) SetHeld(false,false);
                        break;
                    case 60: Capture(); return;
                    case 61: EditShortcuts(); return;
                    case 62: ShowGuide(); return;
                    case 63: CheckForUpdates(); return;
                    default: return;
                }
                input.Refresh();
                UpdateTip();
                prefs.Save();
            } catch (Exception ex) {
                Notify("Couldn't save your setting. " + ex.Message);
            } finally {
                if (panel != null && !closing)
                    panel.RefreshState(input.Paused,StartAtLogin.Enabled,Percent,zoom.Held);
            }
        }
        void Exit()
        {
            if (closing) return;
            closing = true;
            Snip.Cancel();
            input.Pause(true);
            tray.Visible = false;
            Application.ExitThread();
        }

        protected override void WndProc(ref Message m)
        {
            if (!ready || closing) { base.WndProc(ref m); return; }
            switch (m.Msg) {
                case Native.WM_APP_SCROLL:
                    if (!input.Paused && editor==null && guide==null && !Snip.Open && m.LParam.ToInt64() == input.Generation) {
                        if(zoom.Held) { manualHold=false; watch.Manual(); }
                        zoom.Scroll((int)m.WParam * (prefs.Reverse ? -1 : 1),
                            Preferences.Ratios[prefs.Speed], Preferences.Maxima[prefs.Limit]);
                    }
                    return;
                case Native.WM_APP_FRAME:
                    zoom.Frame();
                    if (showingZoom != zoom.Active || showingHold!=zoom.Held) UpdateTip();
                    if(panel != null) panel.UpdateLevel(Percent,zoom.Held);
                    return;
                case GuideMessage: ShowGuide(); return;
                case ShowMenuMessage: Settings(); return;
                case ResetMessage: ResetZoom(); return;
                case ExitMessage: case 0x10: Exit(); return;
                case 0x0312: // WM_HOTKEY
                    if ((int)m.WParam == Native.ResetId) ResetZoom();
                    else if ((int)m.WParam==Native.HoldId) SetHeld(!zoom.Held,true);
                    else if ((int)m.WParam==Native.SnipId) Capture();
                    return;
                case 0x007E: // display change
                    ResetZoom(); input.Refresh(); break;
                case 0x0219: // device change
                case 0x001A: // setting change
                    if (prefs.Pad == 0) input.Refresh();
                    break;
                case 0x02B1: // lock, unlock, console or remote session reconnect
                    int code = (int)m.WParam;
                    if (code == 7 || code == 8 || (code >= 1 && code <= 4)) ResetZoom();
                    if (code == 8 || code == 1 || code == 3) input.Refresh();
                    break;
                case 0x0218: // suspend, resume
                    if ((int)m.WParam == 4 || (int)m.WParam == 18 || (int)m.WParam == 7) ResetZoom();
                    if ((int)m.WParam == 18 || (int)m.WParam == 7) input.Refresh();
                    break;
                case 0x0011: // query end session
                    ResetZoom();
                    m.Result = new IntPtr(1);
                    return;
                case 0x0016: // end session
                    if (m.WParam != IntPtr.Zero) Exit();
                    return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            ready = false;
            Snip.Cancel();
            if(watch!=null) watch.Dispose();
            if (panel != null) panel.Dispose();
            if (guide != null) guide.Dispose();
            if (editor != null) editor.Dispose();
            if (updates != null) updates.Dispose();
            if (input != null) input.Dispose();
            if (zoom != null) zoom.Dispose();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (icon != null) icon.Dispose();
            if (sleeping != null) sleeping.Dispose();
            if (looking != null) looking.Dispose();
            if (holding != null) holding.Dispose();
            if (Handle != IntPtr.Zero) {
                Native.WTSUnRegisterSessionNotification(Handle);
                DestroyHandle();
            }
        }
    }

    // A single modeless window shows progress and results without interrupting zoom.
    internal sealed class UpdateWindow : Form
    {
        readonly Version current = Assembly.GetExecutingAssembly().GetName().Version;
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        readonly Label heading = new Label(), detail = new Label(), version = new Label();
        readonly Button open = new Button(), close = new Button();
        readonly PictureBox mark = new PictureBox();
        readonly Font titleFont, bodyFont;
        bool available;

        internal UpdateWindow()
        {
            Text = AccessibleName = "Speck updates";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowIcon = false;
            StartPosition = FormStartPosition.Manual;
            Point p = Cursor.Position;
            Rectangle area = Screen.FromPoint(p).WorkingArea;
            float scale = Math.Min(Flyout.ScaleAt(p), Math.Min((area.Width-16)/420f, (area.Height-56)/224f));
            Func<int,int> u = n => (int)Math.Round(n * scale);
            bool hc = SystemInformation.HighContrast, dark = Flyout.IsDark();
            Color ink = Color.FromArgb(37,34,39), paper = Color.FromArgb(255,252,246);
            Color yellow = Color.FromArgb(255,219,99);
            ForeColor = hc ? SystemColors.WindowText : dark ? paper : ink;
            BackColor = hc ? SystemColors.Window : dark ? ink : paper;
            ClientSize = new Size(u(420),u(224));
            Location = new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            bodyFont = new Font("Segoe UI",u(14),GraphicsUnit.Pixel);
            titleFont = new Font("Segoe UI",u(19),FontStyle.Bold,GraphicsUnit.Pixel);
            Font = bodyFont;
            mark.Image = Brand.Art("Mark.png");
            mark.SizeMode = PictureBoxSizeMode.Zoom;
            mark.SetBounds(u(20),u(19),u(50),u(50));
            heading.SetBounds(u(82),u(17),u(327),u(29));
            heading.Font = titleFont;
            heading.Text = "Checking for updates…";
            version.SetBounds(u(83),u(45),u(318),u(25));
            version.Text = "You're running Speck " + current.ToString(3) + ".";
            detail.SetBounds(u(22),u(85),u(376),u(77));
            detail.Text = "Looking for the latest stable release on GitHub.";
            close.SetBounds(u(303),u(170),u(95),u(36));
            close.Text = "Cancel";
            close.Click += delegate { Close(); };
            open.SetBounds(u(101),u(170),u(192),u(36));
            open.Text = "Open GitHub Releases";
            open.Visible = false;
            open.Click += OpenReleases;
            foreach (var button in new[] { close, open }) {
                button.FlatStyle = hc ? FlatStyle.System : FlatStyle.Flat;
                button.FlatAppearance.BorderColor = ForeColor;
            }
            if (!hc) {
                open.FlatAppearance.BorderSize = 0;
                open.BackColor = yellow;
                open.ForeColor = ink;
            }
            Controls.AddRange(new Control[] {mark, heading, version, detail, close, open});
            AcceptButton = CancelButton = close;
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Updates.Result result;
            try { result = await Updates.CheckAsync(current, cancel.Token); }
            catch (Exception) { result = new Updates.Result(Updates.State.Unavailable); }
            if (IsDisposed || Disposing || cancel.IsCancellationRequested) return;
            ShowResult(result);
        }
        void ShowResult(Updates.Result result)
        {
            heading.Text = result.Title;
            detail.Text = result.Details;
            close.Text = "Close";
            open.Visible = available = result.Status == Updates.State.Available;
            AccessibleDescription = heading.Text + ". " + version.Text + " " + detail.Text;
            AccessibilityNotifyClients(AccessibleEvents.DescriptionChange,-1);
        }
        void OpenReleases(object sender, EventArgs e)
        {
            if (!available) return;
            try {
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    Updates.ReleasePage) { UseShellExecute = true })) {}
                Close();
            } catch (Exception) {
                detail.Text = "Couldn't open your browser. Visit\n" + Updates.ReleasePage;
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed) {
                cancel.Cancel();
                cancel.Dispose();
                if (mark.Image != null) mark.Image.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
