using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Win32;

namespace Speck
{
    internal static class Brand
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        internal static Bitmap Art(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var bitmap = new Bitmap(stream)) return new Bitmap(bitmap);
        }
        internal static Icon Tray(string art)
        {
            int n = SystemInformation.SmallIconSize.Width;
            using (var png = Art(art))
            using (var b = new Bitmap(n, n)) {
                using (var g = Graphics.FromImage(b)) {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(png, new Rectangle(0, 0, n, n));
                }
                IntPtr h = b.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }
    }

    // Open only on request. Button controls retain UI Automation, keyboard focus and access.
    internal sealed class Flyout : Form
    {
        const int MainTop=82, MainRows=14, MainRowHeight=32, GroupGap=12;
        const int FooterTop=MainTop+MainRows*MainRowHeight+2*GroupGap;
        const int PanelWidth=328, PanelHeight=FooterTop+56;
        internal const int MinimumAreaWidth=PanelWidth+8, MinimumAreaHeight=PanelHeight+8;
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr mon, int mode, out uint x, out uint y);
        internal static float ScaleAt(Point point)
        {
            uint x,y;
            return GetDpiForMonitor(MonitorFromPoint(point,2),0,out x,out y)==0 ? x/96f : 1f;
        }
        internal static bool IsDark()
        {
            try { return Convert.ToInt32(Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",1))==0; } catch { return false; }
        }
        readonly float scale;
        readonly bool dark;
        readonly Preferences prefs;
        readonly Action<int> command;
        readonly Bitmap awake, asleep, look, hold;
        readonly Font title, normal, bold, small;
        readonly Color ink, subtle, hover, divider, accent, bg, tag;
        readonly Row[] rows = new Row[MainRows+2];
        readonly Rectangle area;
        readonly Point anchor;
        bool paused, startup, holding;
        int page, percent;
        bool anchored;
        int U(float n) { return (int)Math.Round(n*scale); }
        Rectangle Box(float x, float y, float w, float h) { return new Rectangle(U(x),U(y),U(w),U(h)); }
        static Color Hex(int rgb) { return Color.FromArgb(255,Color.FromArgb(rgb)); }

        internal Flyout(Preferences p, bool pause, bool starts, int level, Action<int> apply,
            Point point, float scaling, bool night, bool held=false)
        {
            prefs=p; paused=pause; startup=starts; percent=level; command=apply;
            holding=held && !pause && level>100;
            anchor=point; area=Screen.FromPoint(anchor).WorkingArea;
            scale=scaling; dark=night;
            AutoScaleMode=AutoScaleMode.None; FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual; ShowInTaskbar=false; KeyPreview=true;
            MaximizeBox=MinimizeBox=false;
            Text=ProductInfo.DisplayName; AccessibleName=Text;
            DoubleBuffered=true;
            ink=Hex(dark?0xFFFBF2:0x252227);
            subtle=Hex(dark?0xCCC7CF:0x625D66);
            hover=Hex(dark?0x403B42:0xFFF1BE);
            bg=BackColor=Hex(dark?0x252227:0xFFFCF6);
            divider=Hex(dark?0x49444B:0xE9E3D8);
            accent=Hex(0xF35D38); tag=Hex(0xFFDB63);
            awake=Brand.Art("Mark.png"); asleep=Brand.Art("Sleep.png"); look=Brand.Art("Look.png");
            hold=Brand.Art("Hold.png");
            title=new Font("Segoe UI Black",U(19),FontStyle.Italic,GraphicsUnit.Pixel);
            normal=new Font("Segoe UI",U(14),FontStyle.Regular,GraphicsUnit.Pixel);
            bold=new Font("Segoe UI Semibold",U(14),FontStyle.Regular,GraphicsUnit.Pixel);
            small=new Font("Segoe UI",U(12),FontStyle.Regular,GraphicsUnit.Pixel);
            for(int i=0;i<rows.Length;i++){
                rows[i]=new Row(this) { TabIndex=i, Font=normal, BackColor=bg, ForeColor=ink };
                Controls.Add(rows[i]);
            }
            LayoutPage(0);
        }
        protected override CreateParams CreateParams {
            get { var cp=base.CreateParams; cp.ExStyle |= 0x80; cp.ClassStyle |= 0x20000; return cp; }
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round=2, mode=dark?1:0;
            DwmSetWindowAttribute(Handle,33,ref round,4);
            DwmSetWindowAttribute(Handle,20,ref mode,4);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetForegroundWindow(Handle);
            Activate();
            anchored=true;
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (anchored && !IsDisposed && !Disposing) Close();
        }
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if(key==Keys.Escape || (key==Keys.Left && page!=0)) {
                if (page==0) Close(); else LayoutPage(0);
                return true;
            }
            if(key==Keys.Down || key==Keys.Up) {
                SelectNextControl(ActiveControl,key==Keys.Down,true,true,true);return true;
            }
            if(key==Keys.Right && ActiveControl is Row && ((Row)ActiveControl).NextPage) {
                ((Row)ActiveControl).PerformClick();return true;
            }
            return base.ProcessCmdKey(ref m,key);
        }
        internal void RefreshState(bool pause, bool starts, int level, bool held=false)
        {
            if(IsDisposed) return;
            paused=pause; startup=starts; percent=level;
            holding=held && !pause && level>100;
            LayoutPage(0);
        }
        internal void UpdateLevel(int level, bool held=false)
        {
            held=held && !paused && level>100;
            if(IsDisposed || (level==percent && held==holding)) return;
            bool stateChanged=(percent>100)!=(level>100) || held!=holding;
            percent=level;
            holding=held;
            Invalidate(stateChanged?Box(0,0,PanelWidth,74):Box(232,15,90,52));
            if(page==0 && stateChanged) SetZoomActions();
        }
        void Place()
        {
            int x=anchor.X-Width+U(20), y=anchor.Y-Height-U(8);
            if(y<area.Top) y=anchor.Y+U(8);
            Location=new Point(Math.Max(area.Left+4,Math.Min(x,area.Right-Width-4)),
                Math.Max(area.Top+4,Math.Min(y,area.Bottom-Height-4)));
        }
        static bool IsSwitch(int id) { return id==5 || id==6 || id==9; }
        void Set(int index,int id,string label,string value,int y,bool on=false,bool enabled=true,int height=34)
        {
            var r=rows[index];
            r.ActionId=id; r.Text=label; r.Value=value; r.Selected=on;
            r.AccessibleName=(id==0?"Back from ":"")+label + (value.Length==0?"":" "+value) +
                (IsSwitch(id) ? (on?" On":" Off") : (on?" Selected":""));
            r.Enabled=enabled;
            r.Bounds=new Rectangle(U(8),U(y),U(PanelWidth-16),U(y+height)-U(y));
            r.Visible=true; r.Invalidate();
        }
        void SetMain(int index,int id,string label,string value,bool on=false,bool enabled=true)
        {
            int top=MainTop+index*MainRowHeight+(index>=4?GroupGap:0);
            Set(index,id,label,value,top,on,enabled,MainRowHeight);
        }
        void SetZoomActions()
        {
            bool zoomed=!paused && percent>100;
            SetMain(0,3,"Reset zoom",Shortcuts.Label(prefs.Bindings[3]),false,zoomed);
            SetMain(1,8,holding?"Release view":"Hold view",Shortcuts.Label(prefs.Bindings[1]),false,zoomed);
            SetMain(2,60,"Capture selection",Shortcuts.Label(prefs.Bindings[2]),false,zoomed);
        }
        string[] Options(int section)
        {
            switch(section){
                case 10: return Preferences.Keys;
                case 20: return Preferences.Speeds;
                case 30: return Array.ConvertAll(Preferences.Maxima, n=>n+"\u00d7");
                case 40: return Preferences.PadModes;
                default: return Preferences.PanModes;
            }
        }
        int Selected(int section)
        {
            return section==10 ? prefs.Key : section==20 ? prefs.Speed :
                section==30 ? prefs.Limit : section==40 ? prefs.Pad : prefs.Pan;
        }
        static readonly string[] headings={"Zoom key","Zoom speed","Maximum zoom","Trackpad support","Pan speed"};
        static readonly int[] sections={10,20,30,50,40};
        static readonly string[] panHints={
            "Ignores small moves and follows slowly.",
            "Gives the pointer a little room to move.",
            "Follows every pointer movement.",
            "Pans near the edge of the screen."
        };
        void LayoutPage(int next)
        {
            int prior=page; page=next;
            SuspendLayout();
            int used=0;
            if(page==0){
                ClientSize=new Size(U(PanelWidth),U(PanelHeight));
                SetZoomActions();
                used=3;
                SetMain(used++,9,"Auto-hold for Windows snips","",prefs.AutoHold);
                foreach (int section in sections){
                    SetMain(used++,-section,headings[section/10-1],section==10?prefs.KeyName:Options(section)[Selected(section)]);
                    if (section==10) SetMain(used++,61,"Custom shortcuts…","");
                }
                SetMain(used++,5,"Reverse scroll","",prefs.Reverse);
                SetMain(used++,6,"Start with Windows","",startup);
                SetMain(used++,62,"Quick tour…","");
                SetMain(used++,63,"Check for updates","");
                Set(used++,4,paused?"Resume":"Pause","",FooterTop);
                Set(used++,7,"Exit","",FooterTop);
                rows[used-2].Bounds=Box(10,FooterTop,150,44);
                rows[used-1].Bounds=Box(168,FooterTop,150,44);
            }else{
                string[] values=Options(page);
                int h=page==50?54:36;
                ClientSize=new Size(U(PanelWidth),U(138+values.Length*h));
                Set(used++,0,headings[page/10-1],"",82);
                for(int i=0;i<values.Length;i++)
                    Set(used++,page+i,values[i],page==50?panHints[i]:"",126+i*h,Selected(page)==i,true,h);
            }
            for(int k=used;k<rows.Length;k++) rows[k].Visible=false;
            if (page==0) Place();
            ResumeLayout(false);
            if (prior!=page && anchored) {
                int focus=page==0?Array.IndexOf(sections,prior)+(prior==10?4:5):Selected(page)+1;
                rows[focus].Focus();
            }
            Invalidate(true);
        }
        internal void Act(int id)
        {
            if(id<=0){LayoutPage(-id);return;}
            if(id==7){Close();command(id);return;}
            command(id);
        }
        static void TextLine(Graphics g,string str,Font font,Color color,Rectangle rect, bool right=false)
        {
            TextRenderer.DrawText(g,str,font,rect,color,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|
                TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|(right?TextFormatFlags.Right:TextFormatFlags.Left));
        }
        static void Pill(Graphics g,Rectangle r,int radius,Color c)
        {
            int d=radius*2;
            using(var path=new GraphicsPath())
            using(var b=new SolidBrush(c)){
                path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                path.CloseFigure();g.FillPath(b,path);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
            Color headerInk=Hex(0x252227);
            using(var b=new SolidBrush(dark?Hex(0x302D32):tag)) g.FillRectangle(b,Box(0,0,PanelWidth,74));
            g.DrawImage(paused?asleep:holding?hold:percent>100?look:awake,Box(14,11,52,52));
            TextLine(g,ProductInfo.DisplayName,title,ink,Box(76,12,158,29));
            string shortcut=holding?"View held":prefs.KeyName+" + Scroll";
            if (shortcut.Length>22) shortcut=shortcut.Replace(" + ","+");
            TextLine(g,shortcut,small,dark?subtle:headerInk,Box(77,39,155,19));
            Pill(g,Box(239,23,70,28),U(14),paused?(dark?hover:Hex(0xFFF1BE)):holding?accent:dark?tag:headerInk);
            TextRenderer.DrawText(g,paused?"Paused":percent+"%",bold,Box(239,23,70,28),
                paused?subtle:(holding||dark)?headerInk:tag,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
            using(var b=new SolidBrush(divider)){
                if(page==0){
                    g.FillRectangle(b,U(20),U(MainTop+4*MainRowHeight+GroupGap/2),U(288),1);
                    g.FillRectangle(b,U(20),U(FooterTop-GroupGap/2),U(288),1);
                    g.FillRectangle(b,U(164),U(FooterTop+10),1,U(24));
                }else{
                    g.FillRectangle(b,U(20),U(121),U(288),1);
                }
            }
        }
        void DrawRow(Row row, Graphics g)
        {
            g.Clear(bg);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Rectangle r=row.ClientRectangle;
            int id=row.ActionId;
            bool focus=row.KeyFocus;
            if((row.Hot&&row.Enabled)||focus) Pill(g,r,U(7),hover);
            Color color=row.Enabled?ink:Hex(dark?0xA59FA7:0x827D83);
            using(var pen=new Pen(color,Math.Max(1,scale*1.6f))){
                pen.StartCap=pen.EndCap=LineCap.Round;
                if(id==4 || id==7){
                    int x=id==7?55:paused?38:42;
                    if(id==7){
                        g.DrawLine(pen,U(x),U(18),U(x+9),U(27));g.DrawLine(pen,U(x+9),U(18),U(x),U(27));
                    }else if(paused){
                        using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{new Point(U(x),U(16)),new Point(U(x+10),U(22)),new Point(U(x),U(29))});
                    }else{
                        pen.Width=scale*2.8f;
                        g.DrawLine(pen,U(x),U(17),U(x),U(27));g.DrawLine(pen,U(x+6),U(17),U(x+6),U(27));
                    }
                    TextLine(g,row.Text,bold,color,Box(x+18,0,76,44));
                }else{
                    int height=page==0?MainRowHeight:34, mid=height/2;
                    if(id==0){
                        g.DrawLines(pen,new[]{new Point(U(19),U(12)),new Point(U(14),U(17)),new Point(U(19),U(22))});
                    }
                    if(id>=50 && id<=53){
                        TextLine(g,row.Text,bold,color,Box(12,5,250,22));
                        TextLine(g,row.Value,small,subtle,Box(12,27,258,20));
                    }else{
                        bool action=id==3 || id==8 || id==60;
                        TextLine(g,row.Text,id==0?bold:normal,color,Box(id==0?32:12,0,IsSwitch(id)?245:170,height));
                        if(row.Value!="") {
                            var value=row.Value;
                            if (action || id==-10) {
                                if (value.Length>16) value=value.Replace(" + ","+");
                                TextLine(g,value,action || value.Length>12?small:normal,row.Enabled?subtle:color,
                                    action ? Box(148,0,152,height):Box(104,0,178,height),true);
                            } else TextLine(g,value,normal,row.Enabled?subtle:color,Box(182,0,100,height),true);
                        }
                    }
                    if(id<0 || id==61 || id==62){
                        pen.Color=subtle;
                        g.DrawLines(pen,new[]{new Point(U(294),U(mid-4)),new Point(U(298),U(mid)),new Point(U(294),U(mid+4))});
                    }else if(id==63){
                        pen.Color=subtle;
                        g.DrawArc(pen,Box(289,mid-6,12,12),16,311);
                        g.DrawLines(pen,new[]{new Point(U(296),U(mid-3)),new Point(U(300),U(mid-3)),new Point(U(300),U(mid-7))});
                    }
                    if(IsSwitch(id)){
                        Pill(g,Box(266,mid-10,34,20),U(10),row.Selected?(dark?tag:Hex(0x252227)):Hex(dark?0x69646A:0xBFBCC0));
                        using(var b=new SolidBrush(row.Selected?(dark?Hex(0x252227):tag):Color.White))
                            g.FillEllipse(b,Box(row.Selected?283:269,mid-7,14,14));
                    }else if(row.Selected){
                        int y=r.Height/2;
                        pen.Width=scale*2; pen.Color=dark?tag:Hex(0xB03516);
                        g.DrawLines(pen,new[]{new Point(U(286),y),new Point(U(290),y+U(4)),new Point(U(298),y-U(4))});
                    }
                }
            }
            if(focus)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-3,-3),ink,hover);
        }
        sealed class Row : Button
        {
            readonly Flyout owner;
            internal int ActionId;
            internal bool Selected,Hot;
            internal bool NextPage {get{return ActionId<0;}}
            internal bool KeyFocus {get{return Focused && ShowFocusCues;}}
            internal string Value="";
            public Row(Flyout panel)
            {
                owner=panel;FlatStyle=FlatStyle.Flat;
                SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
                UseVisualStyleBackColor=false;FlatAppearance.BorderSize=0;
            }
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Hot=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Hot=false;Invalidate();}
            protected override void OnClick(EventArgs e){base.OnClick(e);owner.Act(ActionId);}
            protected override void OnPaint(PaintEventArgs e){owner.DrawRow(this,e.Graphics);}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){
                awake.Dispose(); asleep.Dispose(); look.Dispose(); hold.Dispose();
                title.Dispose();normal.Dispose();bold.Dispose();small.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
