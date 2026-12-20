// csc /nologo /optimize+ /platform:x64 /r:System.Drawing.dll PackIcon.cs
// PackIcon logo.png app.ico preview.png [small.png] [--no-trim]
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

internal static class PackIcon
{
    static readonly int[] Sizes = { 16, 20, 24, 28, 32, 40, 48, 64, 96, 128, 256 };

    // Resample each size from the original, using a low-pass Lanczos-2 kernel.
    // Keep the channels associated with alpha until both passes have finished.
    sealed class Filter
    {
        internal int First;
        internal double[] Weight;
        internal Filter(int i, int size, int source)
        {
            double scale = (double)source / size;
            double step = Math.Max(1.0, scale);
            double centre = (i + 0.5) * scale - 0.5;
            First = Math.Max(0, (int)Math.Ceiling(centre - 2 * step));
            int end = Math.Min(source - 1, (int)Math.Floor(centre + 2 * step));
            Weight = new double[end - First + 1];
            double sum = 0;
            for (int k = 0; k < Weight.Length; k++)
            {
                double x = Math.PI * (k + First - centre) / step;
                double w = Math.Abs(x) < 1e-8 ? 1 : Math.Sin(x)*Math.Sin(x/2)*2/(x*x);
                Weight[k] = w;
                sum += w;
            }
            for (int k = 0; k < Weight.Length; k++) Weight[k] /= sum;
        }
    }

    sealed class Source
    {
        readonly byte[] raw;
        readonly int width, padding, span;
        internal Source(string file, bool trim)
        {
            using (Bitmap image = new Bitmap(file))
            {
                width = image.Width;
                if (width != image.Height) throw new ArgumentException("Square input required: " + file);
                raw = new byte[checked(width * width * 4)];
                var bits = image.LockBits(new Rectangle(0,0,width,width),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try {
                    for (int y = 0; y < width; y++)
                        Marshal.Copy(IntPtr.Add(bits.Scan0, y*bits.Stride), raw, y*width*4, width*4);
                } finally { image.UnlockBits(bits); }
            }
            int gap = width;
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                if (raw[4*(y*width+x)+3] == 0) continue;
                gap = Math.Min(gap, Math.Min(Math.Min(x,y),Math.Min(width-1-x,width-1-y)));
            }
            if (gap == width) throw new ArgumentException("Empty artwork: " + file);
            // Symmetric crop only, and only if all four edges have substantial clear space.
            padding = trim && gap > width * 0.055 ? Math.Max(0, gap - (int)Math.Ceiling(width*.018)) : 0;
            span = width - 2 * padding;
            Console.WriteLine("{0}   {1} px   clear space {2} px   trim {3} px per edge",
                              file, width, gap, padding);
        }
        static byte Clip(double x) { return (byte)Math.Min(255, Math.Max(0, Math.Round(x))); }
        internal Bitmap Scale(int n)
        {
            var filters = new Filter[n];
            for (int x = 0; x < n; x++) filters[x] = new Filter(x,n,span);
            var temp = new double[span*n*4];
            for (int y = 0; y < span; y++)
            for (int x = 0; x < n; x++)
            {
                Filter f = filters[x];
                int idx = (y*n + x)*4;
                int p = ((y+padding)*width+padding+f.First)*4;
                foreach (double w in f.Weight)
                {
                    double a = raw[p+3]*w;
                    temp[idx]   += raw[p]*a;
                    temp[idx+1] += raw[p+1]*a;
                    temp[idx+2] += raw[p+2]*a;
                    temp[idx+3] += a;
                    p += 4;
                }
            }
            var result = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Filter f = filters[y];
                int p = (f.First*n+x)*4;
                double a=0, r=0, g=0, b=0;
                foreach (double w in f.Weight)
                {
                    b += temp[p]*w;
                    g += temp[p+1]*w;
                    r += temp[p+2]*w;
                    a += temp[p+3]*w;
                    p += n*4;
                }
                if (a > 0.5) result.SetPixel(x,y, Color.FromArgb(Clip(a),Clip(r/a),Clip(g/a),Clip(b/a)));
            }
            return result;
        }
    }

    static void Build(Source main, Source small, string output, string preview)
    {
        int sheetWidth = 28*(Sizes.Length+1);
        foreach(int n in Sizes) sheetWidth += n;
        using (var sheet = new Bitmap(sheetWidth, 640))
        using (var g = Graphics.FromImage(sheet))
        using (var font = new Font("Segoe UI", 12, GraphicsUnit.Pixel))
        using (var ink = new SolidBrush(Color.FromArgb(35,36,42)))
        using (var page = new SolidBrush(Color.FromArgb(248,249,251)))
        using (var centre = new StringFormat { Alignment = StringAlignment.Center })
        using (var writer = new BinaryWriter(File.Create(output)))
        {
            g.Clear(ink.Color);
            g.FillRectangle(page, 0, 0, sheetWidth, 320);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)Sizes.Length);
            int offset = 6 + Sizes.Length*16, left = 28;
            byte[][] frames = new byte[Sizes.Length][];
            for (int i=0; i<Sizes.Length; i++)
            {
                int n = Sizes[i];
                using (var bmp = (n <= 32 ? small : main).Scale(n))
                using (var png = new MemoryStream())
                {
                    for (int row = 0; row < 2; row++)
                    {
                        g.DrawImageUnscaled(bmp, left, row*320+144-n/2);
                        g.DrawString(n.ToString(), font, row == 0 ? ink : page,
                            new PointF(left+n/2, row*320+285), centre);
                    }
                    left += n + 28;
                    bmp.Save(png, ImageFormat.Png);
                    frames[i] = png.ToArray();
                }
                writer.Write((byte)(n%256));
                writer.Write((byte)(n%256));
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (byte[] frame in frames) writer.Write(frame);
            sheet.Save(preview, ImageFormat.Png);
        }
    }
    static int Main(string[] args)
    {
        try
        {
            bool crop = Array.IndexOf(args, "--no-trim") < 0;
            string[] a = Array.FindAll(args, v => v != "--no-trim");
            if (a.Length < 3 || a.Length > 4)
                throw new ArgumentException("PackIcon logo.png app.ico preview.png [small.png] [--no-trim]");
            for (int i = 1; i < 3; i++)
            for (int j = 0; j < a.Length; j++)
                if (i != j && string.Equals(Path.GetFullPath(a[i]),Path.GetFullPath(a[j]),
                                           StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Output paths must be distinct from each other and all inputs.");
            var main = new Source(a[0],crop);
            var small = a.Length == 4 ? new Source(a[3],false) : main;
            Build(main,small,a[1],a[2]);
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
