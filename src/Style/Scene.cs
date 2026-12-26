// Blends the lyrics with the wallpaper: colors are chosen from the scene's own.
// Only the wallpaper window is read (not other windows), scaled down to 96x60 and discarded at once.
using System;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using SD = System.Drawing;

namespace MusikiLyrics
{
    public static class Scene
    {
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Box r);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int rop);

        const int W = 96, H = 60;
        const int PlainText = 0xFFFFFF, PlainFill = 0xA88BFF;
        static int looking;

        public static bool On { get; private set; }     // colors are taken from the scene
        public static bool Bright { get; private set; }  // the background of the text is bright
        public static int Text = PlainText, Fill = PlainFill, Shadow = 0;

        // Colors chosen by the user; -1: automatic.
        public static int OwnFill = -1, OwnText = -1;
        public static int Sung { get { return OwnFill >= 0 ? OwnFill : Fill; } }
        public static int Rest { get { return OwnText >= 0 ? OwnText : Text; } }
        public static int Edge // shadow: a light edge for hand-picked dark text, a dark one for light text
        {
            get
            {
                if (OwnText < 0) return Shadow;
                if (Light(OwnText) < 0.35) return Light(Shadow) > 0.5 ? Shadow : 0xE8E8EE;
                return Light(Shadow) > 0.5 ? 0x000000 : Shadow;
            }
        }

        public static void Reset() { On = Bright = false; Text = PlainText; Fill = PlainFill; Shadow = 0; }

        // where: place of the text on screen as 0-1 ratios. done(changed) is called on a pool thread.
        public static void Look(Rect where, Action<Action> onUi)
        {
            if (Interlocked.Exchange(ref looking, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int[] px = Read();
                    if (px == null) return;
                    int text, fill, shadow; bool bright = Bright;
                    Choose(px, where, ref bright, out text, out fill, out shadow);
                    onUi(delegate { On = true; Bright = bright; Text = text; Fill = fill; Shadow = shadow; });
                }
                catch (Exception) { } // if it cannot be read, the colors stay as they are
                finally { looking = 0; }
            });
        }

        // A small version of the wallpaper. A live wallpaper is in its own window inside the desktop.
        public static int[] Read()
        {
            IntPtr desk = FindWindow("Progman", null), layer = FindWindowEx(desk, IntPtr.Zero, "WorkerW", null), live = IntPtr.Zero;
            if (layer != IntPtr.Zero) live = FindWindowEx(layer, IntPtr.Zero, null, null);
            foreach (IntPtr h in new[] { live, layer, desk })
            {
                if (h == IntPtr.Zero || IsHungAppWindow(h)) continue;
                int[] px = Grab(h, false);
                if (Flat(px)) px = Grab(h, true);
                if (!Flat(px)) return px;
            }
            return null;
        }

        static bool Flat(int[] px)
        {
            if (px == null) return true;
            foreach (int p in px) if ((p & 0xFFFFFF) != (px[0] & 0xFFFFFF)) return false;
            return true;
        }

        static int[] Grab(IntPtr h, bool print)
        {
            Box r;
            if (!GetClientRect(h, out r) || r.R < 200 || r.B < 200) return null;
            using (var small = new SD.Bitmap(W, H, PixelFormat.Format32bppRgb))
            {
                using (SD.Graphics g = SD.Graphics.FromImage(small))
                {
                    if (print)
                        using (var full = new SD.Bitmap(r.R, r.B, PixelFormat.Format32bppRgb))
                        {
                            using (SD.Graphics f = SD.Graphics.FromImage(full))
                            {
                                IntPtr dc = f.GetHdc();
                                try { if (!PrintWindow(h, dc, 2)) return null; }
                                finally { f.ReleaseHdc(dc); }
                            }
                            g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBilinear;
                            g.DrawImage(full, 0, 0, W, H);
                        }
                    else
                    {
                        IntPtr from = GetDC(h), to = g.GetHdc();
                        try { SetStretchBltMode(to, 4); if (!StretchBlt(to, 0, 0, W, H, from, 0, 0, r.R, r.B, 0xCC0020)) return null; }
                        finally { g.ReleaseHdc(to); ReleaseDC(h, from); }
                    }
                }
                BitmapData data = small.LockBits(new SD.Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                var px = new int[W * H];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                small.UnlockBits(data);
                return px;
            }
        }

        public static void Choose(int[] px, Rect where, ref bool bright, out int text, out int fill, out int shadow)
        {
            const int Bins = 24;
            var weight = new double[Bins]; var x = new double[Bins]; var y = new double[Bins];
            double r = 0, g = 0, b = 0, n = 0, all = 0;
            for (int i = 0; i < px.Length; i++)
            {
                double h, s, v;
                ToHsv(px[i], out h, out s, out v);
                double k = s * s * v * v * v; // vivid, bright spots: fire, sky, neon
                int bin = (int)(h / 360 * Bins) % Bins;
                weight[bin] += k; all += k;
                x[bin] += k * Math.Cos(h * Math.PI / 180); y[bin] += k * Math.Sin(h * Math.PI / 180);
                if (!where.Contains(new Point((i % W + 0.5) / W, (i / W + 0.5) / H))) continue;
                r += px[i] >> 16 & 255; g += px[i] >> 8 & 255; b += px[i] & 255; n++;
            }
            if (n == 0) { n = 1; r = g = b = 40; }
            int local = Rgb(r / n, g / n, b / n);
            double lum = Light(local);
            bright = lum > (bright ? 0.5 : 0.6); // do not flip back and forth at the threshold

            int best = 0; double top = -1;
            for (int i = 0; i < Bins; i++)
            {
                double sum = weight[i] + 0.7 * (weight[(i + 1) % Bins] + weight[(i + Bins - 1) % Bins]);
                if (sum > top) { top = sum; best = i; }
            }
            double lh, ls, lv, hue, sat = 0.68;
            ToHsv(local, out lh, out ls, out lv);
            double cx = 0, cy = 0;
            for (int i = -1; i <= 1; i++) { cx += x[(best + i + Bins) % Bins]; cy += y[(best + i + Bins) % Bins]; }
            hue = (Math.Atan2(cy, cx) * 180 / Math.PI + 360) % 360;
            if (all / px.Length < 0.002) { hue = ls > 0.08 ? lh : 256; sat = 0.4; } // colorless wallpaper

            if (bright)
            {
                double v = 0.6;
                do { fill = FromHsv(hue, 0.85, v); v -= 0.03; } while (Light(fill) > 0.3 && v > 0.2);
                text = Effects.Mix(FromHsv(lh, Math.Min(0.6, ls + 0.15), 0.2), 0x101018, 0.35);
                shadow = Effects.Mix(local, 0xFFFFFF, 0.75);
            }
            else
            {
                do { fill = FromHsv(hue, sat, 1); sat -= 0.03; } while (Light(fill) < 0.6 && sat > 0.1);
                text = FromHsv(lh, Math.Min(0.16, ls * 0.3), 0.97);
                shadow = Effects.Mix(local, 0x000000, 0.8);
            }
        }

        // Colors around the wheel that can be read on the scene: light ones for light text, dark ones for dark text.
        public const int Hues = 12;
        public static int Hue(int i)
        {
            double h = 360.0 * i / Hues, s = 0.72, v = 0.66;
            int c;
            if (Light(Rest) < 0.35) { do { c = FromHsv(h, 0.85, v); v -= 0.03; } while (Light(c) > 0.32 && v > 0.2); return c; }
            do { c = FromHsv(h, s, 1); s -= 0.03; } while (Light(c) < 0.55 && s > 0.1);
            return c;
        }

        public static double Light(int c) { return (0.3 * (c >> 16 & 255) + 0.59 * (c >> 8 & 255) + 0.11 * (c & 255)) / 255; }
        static int Rgb(double r, double g, double b) { return (int)Math.Round(r) << 16 | (int)Math.Round(g) << 8 | (int)Math.Round(b); }

        static void ToHsv(int c, out double h, out double s, out double v)
        {
            double r = (c >> 16 & 255) / 255.0, g = (c >> 8 & 255) / 255.0, b = (c & 255) / 255.0, max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
            v = max; s = max > 0 ? d / max : 0;
            h = d == 0 ? 0 : max == r ? 60 * ((g - b) / d) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }

        static int FromHsv(double h, double s, double v)
        {
            Func<double, double> f = n => { double k = (n + h / 60) % 6; return 255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))); };
            return Rgb(f(5), f(3), f(1));
        }
    }
}