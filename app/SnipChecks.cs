using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SmoothZoom
{
    // Generated images and a fake destination only. No desktop, HWND or clipboard access.
    public static class SnipChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Snip: " + message);
        }
        static void TestView(Rectangle monitor, float level, int ox, int oy)
        {
            var view = new Snip.View(monitor, level, ox, oy);
            Rectangle r = view.Source;
            Check(r.Left == Math.Floor(ox+monitor.Left/(double)level) &&
                r.Top == Math.Floor(oy+monitor.Top/(double)level) &&
                r.Right == Math.Ceiling(ox+monitor.Right/(double)level) &&
                r.Bottom == Math.Ceiling(oy+monitor.Bottom/(double)level), "Wrong viewport bounds");
            using (var grid = new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb)) {
                // The red and green channels encode position. Blue provides sharp edges.
                for (int y=0; y<r.Height; ++y)
                    for (int x=0; x<r.Width; ++x)
                        grid.SetPixel(x,y, Color.FromArgb(x*8, y*8, ((x+y)&1)*255));
                using (Bitmap output = view.Render(grid)) {
                    Check(output.Size == monitor.Size, "Output dimensions");
                    for (int y=0; y<output.Height; ++y) {
                        for (int x=0; x<output.Width; ++x) {
                            double sx = ox + (monitor.Left+x+.5)/level - r.Left - .5;
                            double sy = oy + (monitor.Top+y+.5)/level - r.Top - .5;
                            double expectedR = Math.Max(0,Math.Min(sx,r.Width-1))*8;
                            double expectedG = Math.Max(0,Math.Min(sy,r.Height-1))*8;
                            Color actual = output.GetPixel(x,y);
                            Check(Math.Abs(expectedR-actual.R) <= 1.2 && Math.Abs(expectedG-actual.G) <= 1.2,
                                "Incorrect source pixel at " + x + "," + y + " at " + level + "x");
                            if (level == 1)
                                Check(actual.ToArgb() == grid.GetPixel(x,y).ToArgb(), "Identity changed pixels");
                        }
                    }
                    Rectangle selected = Snip.Selection(new Point(15,10), new Point(4,3), output.Size);
                    Check(selected == new Rectangle(4,3,12,8), "Reverse drag");
                    Check(selected == Snip.Selection(new Point(4,3),new Point(15,10),output.Size), "Forward drag");
                    int copies = 0;
                    Snip.CopyRegion(output, selected, delegate(Bitmap crop) {
                        copies++;
                        Check(crop.Size == selected.Size, "Crop dimensions");
                        for (int y=0; y<crop.Height; ++y)
                            for (int x=0; x<crop.Width; ++x)
                                Check(crop.GetPixel(x,y).ToArgb() == output.GetPixel(x+4,y+3).ToArgb(),
                                    "Unexpected crop content");
                    });
                    Snip.CopyRegion(output, Rectangle.Empty, delegate { copies++; });
                    Snip.CopyRegion(output, new Rectangle(-8,-8,4,4), delegate { copies++; });
                    Check(copies == 1, "Cancelled or out-of-bounds selection was copied");
                }
            }
        }
        public static void Run()
        {
            var screen = new Size(40,30);
            Check(Snip.Selection(new Point(-2,-2),new Point(65,44),screen) == new Rectangle(0,0,40,30), "Clipping");
            Check(Snip.Selection(new Point(39,29),Point.Empty,screen) == new Rectangle(0,0,40,30), "Edge pixels");
            Check(Snip.Selection(new Point(37,9),new Point(37,9),screen).IsEmpty, "Click must not copy");
            Check(Snip.Selection(new Point(-1,8),new Point(-5,18),screen).IsEmpty, "Outside selection");
            var left = new Snip.View(new Rectangle(-1920,-140,1920,1080),2,-170,65);
            Check(left.Source == new Rectangle(-1130,-5,960,540), "Negative monitor origin");
            foreach (float z in new [] { 1f, 1.15f, 1.5f, 2f, 2.5f, 3.125f, 6f, 8f }) {
                TestView(new Rectangle(0,0,30,22),z,2,5);
                TestView(new Rectangle(-73,-27,29,21),z,-40,-10);
                TestView(new Rectangle(13,81,31,17),z,100,65);
            }
        }
    }
}
