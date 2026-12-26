// When a city is named, its landmark rises behind the word: Istanbul -> Galata and the Maiden's Tower, Paris -> Eiffel...
// Drawings are on a one-unit canvas: base at y=0, up is positive, top around 1.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static class Cities
    {
        // "en" rows apply to songs in any language; ~ also accepts Turkish suffixes (Paris'te, İstanbul'un).
        public static readonly string[] Table =
        {
            "en/istanbul/istanbul~ i̇stanbul~ galata~ üsküdar~ kadıköy~ beyoğlu~ boğaziçi~ constantinople estambul", "en/city/şehir~ şehr(?!az)\\w* kent~ city cities town ciudad(?:es)? cidades? stadt städte città villes? город\\w* steden kota", "en/ankara/ankara~", "en/izmir/izmir~ i̇zmir~", "en/cappadocia/kapadokya~ cappadocia",
            "en/palms/antalya~ bodrum~ alanya~ miami~ hollywood~ california~ kaliforniya~ hawaii malibu ibiza~ angeles~ havana~", "en/paris/paris~ parigi eiffel eyfel~", "en/london/london~ londra~ londres londen", "en/newyork/york~ manhattan~ brooklyn~ nyc",
            "en/rome/roma(?!n)~ rome rom", "en/pisa/pisa~", "en/athens/atina~ athens", "en/berlin/berlin~", "en/moscow/moskova~ moscow moskau москв\\w*", "en/tokyo/tokyo~ tokio 東京 도쿄", "en/egypt/mısır~ kahire~ cairo egypt egipto", "en/dubai/dubai~",
            "en/sydney/sydney~ sidney~", "en/sanfrancisco/francisco~ frisco", "en/rio/janeiro~ brazil brezilya~ brasil", "en/india/hindistan~ india agra", "en/holland/amsterdam~ hollanda~ holland", "en/barcelona/barselona~ barcelona~", "en/vegas/vegas~", "en/toronto/toronto~",
        };

        const int Stone = 0x56689A, Dark = 0x39476F, Lit = 0xFFD98A, Gold = 0xB8863A;

        // Two flat tones: body and its darker shade. Bright parts such as windows and flags use the light tone of the effect.
        static bool Shining(int rgb) { return rgb >> 16 == 0xFF || rgb == 0xE01828; }
        static Brush Shade(int rgb, double on)
        {
            if (Shining(rgb)) return Effects.Ink(rgb, on);
            double l = (0.3 * (rgb >> 16 & 255) + 0.59 * (rgb >> 8 & 255) + 0.11 * (rgb & 255)) / 255;
            if (Scene.On && Scene.Bright) return Effects.Flat(Effects.Mix(Effects.Lift(Effects.Hue), 0xFFFFFF, l < 0.4 ? 0.2 : 0.5), on); // dark text in front of a light building
            return Effects.Flat(Effects.Deep(l < 0.4 ? 0.78 : 0.58), on);
        }
        static void P(DrawingContext dc, int rgb, double on, params double[] xy) { dc.DrawGeometry(Shade(rgb, on), null, Effects.Poly(xy)); }
        static void R(DrawingContext dc, int rgb, double on, double x, double y, double w, double h) { dc.DrawRectangle(Shade(rgb, on), null, new Rect(x - w / 2, y, w, h)); }
        static void L(DrawingContext dc, int rgb, double on, double width, double x0, double y0, double x1, double y1) { dc.DrawLine(Effects.Line(rgb, on, width), new Point(x0, y0), new Point(x1, y1)); }
        static void O(DrawingContext dc, int rgb, double on, double x, double y, double rx, double ry) { dc.DrawEllipse(Shade(rgb, on), null, new Point(x, y), rx, ry); }

        // Windows are dimmed in the band behind the word to keep the text readable.
        static double Hush(double y) { return y > 0.08 && y < 0.54 ? 0.3 : 1; }

        // An opening with a semicircular top, or a dome.
        static void Dome(DrawingContext dc, int rgb, double on, double x, double y, double r, double h)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x - r, y), true, true);
                c.LineTo(new Point(x - r, y + h), true, true);
                c.ArcTo(new Point(x + r, y + h), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
                c.LineTo(new Point(x + r, y), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(Shade(rgb, rgb == Lit ? on * Hush(y) : on), null, g);
        }

        static void Windows(DrawingContext dc, double on, double x, double y, double w, double h, int cols, int rows, double t)
        {
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                    if ((i * 7 + j * 5) % 4 != 0) // lights come on one by one
                        R(dc, Lit, on * Hush(y + h * (j + 0.3) / rows) * Math.Max(0, Math.Min(1, (t - 0.3 - 0.75 * ((i * 0.618 + j * 0.377 + Math.Abs(x) * 1.7) % 1)) / 0.15)), x - w / 2 + w * (i + 0.5) / cols, y + h * (j + 0.3) / rows, w / cols * 0.45, h / rows * 0.4);
        }

        public static bool Has(string kind) { return Names.Contains(kind); }
        static readonly HashSet<string> Names = Collect();
        static HashSet<string> Collect()
        {
            var set = new HashSet<string>();
            foreach (string row in Table) set.Add(row.Split('/')[1]);
            return set;
        }

        // x, y: middle of the base. k: size of one unit on screen. half: half the width of the word (in units).
        public static void Draw(DrawingContext dc, string kind, double x, double y, double k, double half, double t, double on)
        {
            double up = Math.Min(1, t / 0.45);
            up = 1 - (1 - up) * (1 - up);
            var m = new Matrix();
            m.Scale(k, -k * Math.Max(0.02, up));
            m.Translate(x, y);
            dc.PushTransform(new MatrixTransform(m));
            dc.PushOpacity(on * 0.9);
            on = 1;
            switch (kind)
            {
                case "city": // a night skyline: windows light up one by one, cars pass below
                    double reach = Math.Max(0.55, half + 0.42);
                    int blocks = (int)Math.Ceiling(reach * 2 / 0.2);
                    double gapx = reach * 2 / blocks;
                    for (int layer = 0; layer < 2; layer++) // the back row is taller and darker
                        for (int i = 0; i < blocks + layer - 1; i++)
                        {
                            double r = (i * 0.618 + layer * 0.37 + 0.15) % 1, bx = -reach + gapx * (i + (layer == 0 ? 1 : 0.5)), edge = 1 - 0.45 * Math.Pow(Math.Abs(bx) / reach, 2);
                            double high = (layer == 0 ? 0.68 + 0.42 * r : 0.34 + 0.34 * r) * edge, bw = gapx * (layer == 0 ? 0.8 : 0.9);
                            R(dc, layer == 0 ? Dark : Stone, on, bx, 0, bw, high);
                            if (layer == 0 && i % 3 == 1) { L(dc, Dark, on, 0.014, bx, high, bx, high + 0.13); O(dc, Lit, on * (0.35 + 0.65 * Math.Max(0, Math.Sin(t * 5 + i))), bx, high + 0.14, 0.014, 0.014); }
                            else if (layer == 0 && i % 3 == 2) P(dc, Dark, on, bx - bw / 2, high, bx + bw / 2, high + 0.09, bx + bw / 2, high);
                            else if (layer == 0) R(dc, Dark, on, bx, high, bw * 0.55, 0.05);
                            Windows(dc, on * (layer == 0 ? 0.9 : 1), bx, 0.05, bw * 0.86, high - 0.08, 3, Math.Max(3, (int)(high / 0.085)), t);
                        }
                    for (int i = 0; i < 6; i++)
                    {
                        double go = (t * (0.32 + 0.08 * (i % 3)) + i * 0.37) % 1, car = (i % 2 == 0 ? go : 1 - go) * 2 - 1, seen = Math.Min(1, Math.Min(go, 1 - go) / 0.12);
                        L(dc, Lit, on * seen, 0.022, car * reach, -0.035 - 0.035 * (i % 2), car * reach + 0.05, -0.035 - 0.035 * (i % 2));
                    }
                    break;
                case "istanbul":
                    double gx = -Math.Max(0.28, half * 0.6), kx = -gx; // Galata on the left, the Maiden's Tower on the right
                    R(dc, Stone, on, gx, 0, 0.26, 0.62); R(dc, Dark, on, gx, 0.6, 0.31, 0.04); R(dc, Stone, on, gx, 0.64, 0.23, 0.1); R(dc, Dark, on, gx, 0.73, 0.28, 0.025);
                    P(dc, 0x7A4A5A, on, gx - 0.14, 0.75, gx, 1.05, gx + 0.14, 0.75); L(dc, Gold, on, 0.012, gx, 1.05, gx, 1.12);
                    for (int i = -1; i <= 1; i++) { Dome(dc, Lit, on, gx + i * 0.075, 0.655, 0.018, 0.04); Dome(dc, Lit, on * 0.8, gx + i * 0.075, 0.44, 0.016, 0.04); Dome(dc, Lit, on * 0.6, gx + i * 0.075, 0.2, 0.016, 0.04); }
                    P(dc, Dark, on, kx - 0.32, 0, kx - 0.24, 0.07, kx + 0.24, 0.07, kx + 0.32, 0); R(dc, Stone, on, kx - 0.1, 0.07, 0.24, 0.17); P(dc, 0x7A4A5A, on, kx - 0.24, 0.24, kx - 0.1, 0.31, kx + 0.04, 0.24);
                    R(dc, Stone, on, kx + 0.08, 0.07, 0.14, 0.4); R(dc, Dark, on, kx + 0.08, 0.47, 0.18, 0.025); R(dc, Stone, on, kx + 0.08, 0.49, 0.1, 0.09); Dome(dc, 0x7A4A5A, on, kx + 0.08, 0.58, 0.055, 0.01); L(dc, Gold, on, 0.012, kx + 0.08, 0.64, kx + 0.08, 0.8);
                    Dome(dc, Lit, on, kx + 0.08, 0.51, 0.02, 0.03); Dome(dc, Lit, on * 0.8, kx + 0.08, 0.3, 0.018, 0.04); for (int i = 0; i < 3; i++) Dome(dc, Lit, on * 0.8, kx - 0.17 + i * 0.07, 0.11, 0.015, 0.04);
                    for (int i = 0; i < 3; i++) // seagulls
                    {
                        double sx = -0.12 + i * 0.27 + t * 0.07 + Math.Sin(t * 0.8 + i) * 0.05, sy = 0.96 + 0.1 * (i % 2) + 0.03 * Math.Sin(t * 1.3 + i * 2);
                        dc.PushTransform(new MatrixTransform(1, 0, 0, -1, sx, sy)); // the canvas is upside down
                        Effects.Gull(dc, 0, 0, 0.1 - i * 0.012, Math.Sin(t * 7 + i * 1.9), 0xFFF2DC, on);
                        dc.Pop();
                    }
                    for (int i = 0; i < 5; i++) L(dc, 0x6AB8FF, on * 0.8, 0.014, kx - 0.35 + i * 0.15 + 0.02 * Math.Sin(t * 3), -0.03, kx - 0.27 + i * 0.15 + 0.02 * Math.Sin(t * 3), -0.03);
                    break;
                case "paris":
                    P(dc, Gold, on, -0.34, 0, -0.17, 0, -0.1, 0.27, 0.1, 0.27, 0.17, 0, 0.34, 0, 0.19, 0.3, -0.19, 0.3);
                    P(dc, Gold, on, -0.15, 0.33, -0.07, 0.33, -0.04, 0.55, 0.04, 0.55, 0.07, 0.33, 0.15, 0.33, 0.07, 0.6, -0.07, 0.6);
                    P(dc, Gold, on, -0.055, 0.62, 0.055, 0.62, 0.012, 1.05, -0.012, 1.05); L(dc, Gold, on, 0.014, 0, 1.05, 0, 1.16);
                    R(dc, 0xD8A850, on, 0, 0.28, 0.42, 0.045); R(dc, 0xD8A850, on, 0, 0.58, 0.18, 0.035); R(dc, 0xD8A850, on, 0, 0.98, 0.06, 0.025);
                    for (int i = 0; i < 4; i++) { double a = 0.32 - i * 0.045, b = i * 0.07; L(dc, 0x6E4E1E, on, 0.01, -a, b, -a + 0.1, b + 0.09); L(dc, 0x6E4E1E, on, 0.01, a, b, a - 0.1, b + 0.09); }
                    for (int i = 0; i < 22; i++) { double h = i / 22.0, wide = 0.3 * Math.Pow(1 - h, 1.8) + 0.01; O(dc, 0xFFF6D0, on * Math.Max(0, Math.Sin(t * 5 + i * 2.4)), (i % 2 == 0 ? -1 : 1) * wide * 0.8, h * 1.05, 0.013, 0.013); }
                    break;
                case "london": // Big Ben
                    R(dc, Stone, on, 0, 0, 0.24, 0.68); R(dc, Dark, on, 0, 0.66, 0.29, 0.03); R(dc, 0x7A6A4A, on, 0, 0.69, 0.27, 0.2); R(dc, Dark, on, 0, 0.88, 0.3, 0.025);
                    P(dc, Dark, on, -0.13, 0.9, 0, 1.15, 0.13, 0.9); L(dc, Gold, on, 0.014, 0, 1.15, 0, 1.2);
                    for (int i = -1; i <= 1; i++) L(dc, Dark, on, 0.012, i * 0.06, 0.05, i * 0.06, 0.62);
                    O(dc, 0xFFF4D0, on, 0, 0.79, 0.09, 0.09); L(dc, 0x202030, on, 0.014, 0, 0.79, Math.Sin(t * 3) * 0.07, 0.79 + Math.Cos(t * 3) * 0.07); L(dc, 0x202030, on, 0.018, 0, 0.79, Math.Sin(t * 0.5 + 2) * 0.045, 0.79 + Math.Cos(t * 0.5 + 2) * 0.045);
                    R(dc, Dark, on, 0.48, 0, 0.7, 0.24); for (int i = 0; i < 6; i++) { P(dc, Dark, on, 0.15 + i * 0.12, 0.24, 0.18 + i * 0.12, 0.32, 0.21 + i * 0.12, 0.24); Dome(dc, Lit, on * 0.8, 0.18 + i * 0.12, 0.07, 0.02, 0.07); }
                    break;
                case "newyork":
                    double[] sky = { -0.72, 0.4, -0.55, 0.62, -0.38, 0.5, 0.36, 0.7, 0.54, 0.46, 0.7, 0.58 };
                    for (int i = 0; i < sky.Length; i += 2) { R(dc, i % 4 == 0 ? Dark : Stone, on, sky[i], 0, 0.15, sky[i + 1]); Windows(dc, on * 0.9, sky[i], 0.03, 0.13, sky[i + 1] - 0.06, 3, 8, t); }
                    R(dc, Stone, on, 0, 0, 0.36, 0.45); R(dc, Stone, on, 0, 0.45, 0.24, 0.32); R(dc, Stone, on, 0, 0.77, 0.15, 0.12); P(dc, Dark, on, -0.05, 0.89, 0, 1.02, 0.05, 0.89); L(dc, Stone, on, 0.016, 0, 1, 0, 1.18);
                    Windows(dc, on, 0, 0.03, 0.32, 0.4, 5, 7, t); Windows(dc, on, 0, 0.47, 0.2, 0.28, 3, 5, t);
                    break;
                case "rome": // Colosseum
                    P(dc, 0x9A7A58, on, -0.62, 0, -0.62, 0.52, -0.1, 0.62, 0.12, 0.6, 0.24, 0.44, 0.44, 0.42, 0.6, 0.36, 0.62, 0);
                    for (int row = 0; row < 3; row++) for (int i = 0; i < 9; i++) if (row < 2 || i < 5) Dome(dc, row == 0 ? Lit : 0x4A3626, on * 0.95, -0.54 + i * 0.135, 0.04 + row * 0.175, 0.035, 0.07);
                    break;
                case "pisa":
                    dc.PushTransform(new RotateTransform(-9 + Math.Sin(t * 2)));
                    for (int f = 0; f < 7; f++) { R(dc, f % 2 == 0 ? 0xA8A294 : 0x969082, on, 0, f * 0.14, 0.27, 0.13); for (int i = -2; i <= 2; i++) Dome(dc, 0x4A4438, on, i * 0.05, f * 0.14 + 0.02, 0.015, 0.05); }
                    R(dc, 0xA8A294, on, 0, 0.98, 0.18, 0.1); dc.Pop();
                    break;
                case "athens": case "ankara": // columns; Anıtkabir has a flat roof
                    bool flat = kind == "ankara";
                    int stone = flat ? 0xB09468 : 0xA8A294;
                    R(dc, Dark, on, 0, 0, 1.4, 0.05); R(dc, stone, on, 0, 0.05, 1.28, 0.05); R(dc, 0x453A2C, on * 0.9, 0, 0.1, 1.1, 0.46);
                    for (int i = 0; i < 8; i++) R(dc, stone, on, -0.53 + i * 0.151, 0.1, flat ? 0.075 : 0.065, 0.46);
                    R(dc, stone, on, 0, 0.56, 1.24, flat ? 0.16 : 0.08);
                    if (!flat) P(dc, stone, on, -0.64, 0.64, 0, 0.88, 0.64, 0.64);
                    else // waving flag
                    {
                        L(dc, 0xE0E0E8, on, 0.014, 0, 0.72, 0, 1.12);
                        int keep = Effects.Hue; Effects.Hue = -1; // the flag keeps its own color
                        for (int i = 0; i < 6; i++) { double w0 = Math.Sin(t * 6 - i * 0.7) * 0.012, w1 = Math.Sin(t * 6 - (i + 1) * 0.7) * 0.012; P(dc, 0xE01828, on, i * 0.05, 0.92 + w0, i * 0.05, 1.11 + w0, (i + 1) * 0.05, 1.11 + w1, (i + 1) * 0.05, 0.92 + w1); }
                        O(dc, 0xFFFFFF, on, 0.115, 1.015, 0.052, 0.052); O(dc, 0xE01828, on, 0.13, 1.015, 0.042, 0.042); O(dc, 0xFFFFFF, on, 0.185, 1.015, 0.016, 0.016);
                        Effects.Hue = keep;
                    }
                    break;
                case "izmir": // Clock Tower
                    R(dc, Dark, on, 0, 0, 0.62, 0.05); R(dc, 0xA8A294, on, 0, 0.05, 0.42, 0.22); foreach (int i in new[] { -1, 1 }) { Dome(dc, 0xC4BCA8, on, i * 0.22, 0.05, 0.07, 0.24); Dome(dc, 0x4A4438, on, i * 0.22, 0.07, 0.035, 0.12); }
                    Dome(dc, 0x4A4438, on, 0, 0.05, 0.06, 0.12); R(dc, 0xA8A294, on, 0, 0.27, 0.22, 0.38); R(dc, 0xC4BCA8, on, 0, 0.64, 0.28, 0.03); R(dc, 0xA8A294, on, 0, 0.67, 0.16, 0.18); Dome(dc, 0x6A7A9A, on, 0, 0.85, 0.09, 0.02); L(dc, Gold, on, 0.014, 0, 0.95, 0, 1.06);
                    O(dc, 0xFFF4D0, on, 0, 0.53, 0.075, 0.075); L(dc, 0x202030, on, 0.014, 0, 0.53, Math.Sin(t * 3) * 0.06, 0.53 + Math.Cos(t * 3) * 0.06); Dome(dc, Lit, on, 0, 0.7, 0.035, 0.07);
                    break;
                case "berlin": // TV tower
                    P(dc, Stone, on, -0.07, 0, -0.025, 0.62, 0.025, 0.62, 0.07, 0); O(dc, 0x8A9AC0, on, 0, 0.7, 0.115, 0.115); R(dc, Lit, on, 0, 0.69, 0.2, 0.022);
                    for (int i = 0; i < 6; i++) R(dc, i % 2 == 0 ? 0xE04040 : 0xF0F0F0, on, 0, 0.81 + i * 0.055, 0.028 - i * 0.002, 0.055);
                    O(dc, 0xFF3030, on * (0.5 + 0.5 * Math.Sin(t * 5)), 0, 1.15, 0.025, 0.025); R(dc, Dark, on, -0.4, 0, 0.3, 0.2); R(dc, Dark, on, 0.38, 0, 0.34, 0.26); Windows(dc, on, -0.4, 0.02, 0.27, 0.17, 5, 3, t); Windows(dc, on, 0.38, 0.02, 0.3, 0.22, 5, 4, t);
                    break;
                case "tokyo":
                    double[] block = { -0.66, 0.3, -0.5, 0.46, -0.35, 0.24, 0.36, 0.34, 0.52, 0.5, 0.68, 0.28 }; // buildings in the back
                    for (int i = 0; i < block.Length; i += 2) { R(dc, Dark, on, block[i], 0, 0.14, block[i + 1]); Windows(dc, on * 0.8, block[i], 0.02, 0.12, block[i + 1] - 0.04, 3, 6, t); }
                    P(dc, 0xC8442C, on, -0.3, 0, -0.17, 0, -0.08, 0.25, 0.08, 0.25, 0.17, 0, 0.3, 0, 0.06, 0.62, -0.06, 0.62); P(dc, 0xF0E8E4, on, -0.053, 0.64, 0.053, 0.64, 0.024, 0.86, -0.024, 0.86); P(dc, 0xC8442C, on, -0.024, 0.86, 0.024, 0.86, 0, 1.16);
                    R(dc, 0xF0E8E4, on, 0, 0.42, 0.24, 0.07); R(dc, Lit, on, 0, 0.44, 0.2, 0.025); R(dc, 0xF0E8E4, on, 0, 0.76, 0.1, 0.035);
                    for (int i = 0; i < 9; i++) // tower lights running upward
                    {
                        double h = 0.55 + i * 0.066, wide = h < 0.62 ? 0.06 : h < 0.86 ? 0.045 - (h - 0.64) * 0.11 : 0.012;
                        foreach (int edge in new[] { -1, 1 }) O(dc, 0xFFF6D0, on * Math.Pow(Math.Max(0, Math.Sin(t * 6 - i * 0.7)), 2), edge * wide, h, 0.013, 0.013);
                    }
                    break;
                case "moscow": // colorful onion domes
                    double[] tower = { -0.42, 0.34, -0.22, 0.46, 0.22, 0.46, 0.42, 0.34, 0, 0.68 };
                    int[] cap = { 0x3C9A5A, 0x3870C8, 0xC83C48, 0xD8A030, 0xE0B040 };
                    R(dc, 0x8A4438, on, 0, 0, 1.0, 0.16);
                    for (int i = 0; i < 5; i++)
                    {
                        double ox = tower[i * 2], oy = tower[i * 2 + 1], r = i == 4 ? 0.09 : 0.1;
                        R(dc, 0xA05444, on, ox, 0, 0.13, oy); Dome(dc, Lit, on, ox, oy - 0.14, 0.022, 0.06); O(dc, cap[i], on, ox, oy + r * 0.8, r, r); P(dc, cap[i], on, ox - r * 0.75, oy + r * 1.4, ox, oy + r * 3, ox + r * 0.75, oy + r * 1.4);
                        L(dc, 0xF4F0E0, on * 0.6, 0.014, ox - r * 0.6, oy + r * 0.4, ox + r * 0.6, oy + r * 1.2); L(dc, Gold, on, 0.012, ox, oy + r * 2.9, ox, oy + r * 3.7);
                    }
                    break;
                case "egypt":
                    O(dc, 0xFF9030, on, 0.5, 0.8, 0.11, 0.11);
                    foreach (double[] q in new[] { new[] { 0.52, 0.5 }, new[] { -0.55, 0.42 }, new[] { 0, 0.85 } }) { P(dc, 0xC09450, on, q[0] - q[1] * 0.75, 0, q[0], q[1], q[0] + q[1] * 0.2, 0); P(dc, 0x7E5E30, on, q[0] + q[1] * 0.2, 0, q[0], q[1], q[0] + q[1] * 0.75, 0); }
                    break;
                case "dubai":
                    for (int i = 0; i < 6; i++) R(dc, i % 2 == 0 ? Stone : 0x6C80B4, on, 0, i == 0 ? 0 : 0.1 + i * 0.14, 0.32 - i * 0.05, i == 0 ? 0.26 : 0.16);
                    L(dc, 0x8CA0D0, on, 0.018, 0, 0.9, 0, 1.2); Windows(dc, on, 0, 0.03, 0.26, 0.2, 4, 4, t); Windows(dc, on, 0, 0.26, 0.16, 0.4, 3, 7, t);
                    R(dc, Dark, on, -0.42, 0, 0.16, 0.4); R(dc, Dark, on, 0.42, 0, 0.18, 0.48); Windows(dc, on, -0.42, 0.02, 0.14, 0.36, 3, 6, t); Windows(dc, on, 0.42, 0.02, 0.16, 0.44, 3, 7, t);
                    break;
                case "sydney":
                    R(dc, Dark, on, 0, 0, 1.4, 0.1);
                    for (int i = 0; i < 5; i++) { double sx = -0.6 + i * 0.25, sh = new[] { 0.36, 0.56, 0.72, 0.5, 0.32 }[i]; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(sx, 0.1), true, true); c.QuadraticBezierTo(new Point(sx, sh * 0.8), new Point(sx + 0.3, sh + 0.1), true, true); c.QuadraticBezierTo(new Point(sx + 0.32, sh * 0.4), new Point(sx + 0.24, 0.1), true, true); } g.Freeze(); dc.DrawGeometry(Shade(i % 2 == 0 ? 0xA8B4D0 : Dark, on), null, g); }
                    break;
                case "sanfrancisco":
                    foreach (int i in new[] { -1, 1 }) { foreach (int j in new[] { -1, 1 }) R(dc, 0xC8482C, on, i * 0.42 + j * 0.05, 0, 0.035, 0.9); for (int j = 0; j < 4; j++) R(dc, 0xC8482C, on, i * 0.42, 0.3 + j * 0.18, 0.13, 0.03); }
                    R(dc, 0xA83A24, on, 0, 0.18, 1.9, 0.045);
                    double old = 0; for (int i = 0; i <= 38; i++) { double u = -0.95 + i * 0.05, v = Math.Abs(u) < 0.42 ? 0.24 + 0.64 * u * u / 0.1764 : 0.88 - 0.64 * (Math.Abs(u) - 0.42) / 0.53; if (i > 0) L(dc, 0xE06A48, on, 0.016, u - 0.05, old, u, v); L(dc, 0xE06A48, on * 0.6, 0.007, u, 0.2, u, v); old = v; }
                    break;
                case "rio": // the statue with open arms on the summit
                    P(dc, 0x2E5A44, on, -0.8, 0, -0.3, 0.3, -0.06, 0.42, 0.06, 0.42, 0.35, 0.26, 0.8, 0); R(dc, Stone, on, 0, 0.42, 0.1, 0.1);
                    P(dc, 0xB4BCD0, on, -0.065, 0.52, -0.05, 0.9, 0.05, 0.9, 0.065, 0.52); P(dc, 0xB4BCD0, on, -0.36, 0.84, -0.36, 0.88, 0, 0.94, 0.36, 0.88, 0.36, 0.84, 0, 0.8); O(dc, 0xB4BCD0, on, 0, 0.99, 0.042, 0.052);
                    break;
                case "india": // Taj Mahal
                    R(dc, 0x8890A8, on, 0, 0, 1.5, 0.07); R(dc, 0xB4B8C8, on, 0, 0.07, 0.74, 0.34); foreach (int i in new[] { -1, 1 }) { R(dc, 0xB4B8C8, on, i * 0.62, 0.07, 0.06, 0.58); Dome(dc, 0xB4B8C8, on, i * 0.62, 0.65, 0.045, 0.02); Dome(dc, 0xB4B8C8, on, i * 0.25, 0.41, 0.08, 0.05); Dome(dc, 0x4A5270, on, i * 0.25, 0.11, 0.05, 0.13); }
                    O(dc, 0xC4C8D8, on, 0, 0.6, 0.2, 0.19); P(dc, 0xC4C8D8, on, -0.13, 0.73, 0, 0.92, 0.13, 0.73); L(dc, Gold, on, 0.014, 0, 0.9, 0, 1.02); Dome(dc, 0x4A5270, on, 0, 0.07, 0.09, 0.2);
                    break;
                case "holland": // turning windmill
                    P(dc, 0x7A5A44, on, -0.2, 0, -0.11, 0.6, 0.11, 0.6, 0.2, 0); Dome(dc, 0x4A3A34, on, 0, 0.6, 0.12, 0.01); Dome(dc, Lit, on, 0, 0.25, 0.03, 0.05); Dome(dc, 0x3A2A20, on, 0, 0, 0.045, 0.1);
                    dc.PushTransform(new RotateTransform(-t * 70, 0, 0.64));
                    for (int i = 0; i < 4; i++) { dc.PushTransform(new RotateTransform(i * 90, 0, 0.64)); L(dc, 0xE8E0D0, on, 0.02, 0, 0.64, 0, 1.12); dc.DrawRectangle(Effects.Ink(0xE8E0D0, on * 0.6), null, new Rect(0.01, 0.76, 0.1, 0.36)); dc.Pop(); }
                    dc.Pop();
                    for (int i = 0; i < 8; i++) { double lx = -0.7 + i * 0.2; if (Math.Abs(lx) > 0.22) { L(dc, 0x4CA860, on, 0.014, lx, 0, lx, 0.1); O(dc, new[] { 0xE84860, 0xF0C040, 0xE070C0 }[i % 3], on, lx, 0.13, 0.03, 0.042); } }
                    break;
                case "barcelona": // Sagrada Familia
                    double[] spire = { -0.33, 0.72, -0.14, 0.95, 0.14, 0.95, 0.33, 0.72, 0, 1.15 };
                    R(dc, 0x8A6C4C, on, 0, 0, 0.9, 0.26);
                    for (int i = 0; i < 5; i++) { double sx = spire[i * 2], sh = spire[i * 2 + 1]; P(dc, i == 4 ? 0xA88860 : 0x967650, on, sx - 0.085, 0, sx - 0.06, sh * 0.6, sx, sh, sx + 0.06, sh * 0.6, sx + 0.085, 0); for (int j = 0; j < 5; j++) R(dc, Lit, on * 0.8, sx, sh * 0.2 + j * 0.1, 0.03, 0.045); O(dc, Gold, on, sx, sh, 0.022, 0.022); }
                    break;
                case "vegas": // neon sign
                    foreach (int i in new[] { -1, 1 }) R(dc, 0x8890A8, on, i * 0.2, 0, 0.03, 0.7);
                    P(dc, 0x401848, on, -0.5, 0.66, 0, 0.46, 0.5, 0.66, 0.5, 0.86, 0, 1.06, -0.5, 0.86);
                    for (int i = 0; i < 24; i++) { double u = i / 24.0 * 6, f = u - Math.Floor(u); double[] ex = { -0.5, 0, 0.5, 0.5, 0, -0.5, -0.5 }, ey = { 0.66, 0.46, 0.66, 0.86, 1.06, 0.86, 0.66 }; int e = (int)u; O(dc, i % 3 == 0 ? 0xFFE060 : i % 3 == 1 ? 0xFF50A0 : 0x50D0FF, on * (0.4 + 0.6 * (0.5 + 0.5 * Math.Sin(t * 6 - i * 0.8))), ex[e] + (ex[e + 1] - ex[e]) * f, ey[e] + (ey[e + 1] - ey[e]) * f, 0.024, 0.024); }
                    var star = new List<double>(); for (int i = 0; i < 10; i++) { double a = i * Math.PI / 5, r = i % 2 == 0 ? 0.13 : 0.055; star.Add(Math.Sin(a) * r); star.Add(1.12 + Math.Cos(a) * r); } P(dc, 0xFF4040, on, star.ToArray());
                    break;
                case "toronto":
                    P(dc, Stone, on, -0.065, 0, -0.02, 0.7, 0.02, 0.7, 0.065, 0); P(dc, 0x8A9AC0, on, -0.05, 0.66, -0.12, 0.72, -0.1, 0.77, 0.1, 0.77, 0.12, 0.72, 0.05, 0.66); R(dc, Lit, on, 0, 0.715, 0.2, 0.02); L(dc, 0xD0D8F0, on, 0.018, 0, 0.77, 0, 1.18);
                    foreach (int i in new[] { -2, -1, 1, 2 }) { double h = 0.24 + 0.09 * ((i + 5) % 3); R(dc, Dark, on, i * 0.22, 0, 0.17, h); Windows(dc, on, i * 0.22, 0.02, 0.15, h - 0.04, 3, 5, t); }
                    break;
                case "palms":
                    O(dc, 0x808080, on, 0, 0.42, 0.34, 0.34); R(dc, 0x2E6EA8, on * 0.8, 0, 0, 1.7, 0.09);
                    foreach (int i in new[] { -1, 1 })
                    {
                        double bx = i * Math.Max(0.55, half * 0.8), tx = bx - i * 0.09 + Math.Sin(t * 2 + i) * 0.015, ty = 0.82;
                        dc.DrawGeometry(null, Effects.Line(0x303030, on, 0.045), Effects.Curve(bx, 0, bx + i * 0.05, 0.3, bx, 0.6, tx, ty));
                        for (int f = 0; f < 7; f++) { double a = (f - 3) * 0.55 + Math.Sin(t * 3 + f) * 0.05; double ex2 = tx + Math.Sin(a) * 0.32, ey2 = ty + Math.Cos(a) * 0.2 - 0.05; dc.DrawGeometry(null, Effects.Line(0x3C9A5A, on, 0.036), Effects.Curve(tx, ty, tx + Math.Sin(a) * 0.12, ty + 0.13, ex2 - Math.Sin(a) * 0.05, ey2 + 0.08, ex2, ey2)); }
                    }
                    break;
                case "cappadocia": // fairy chimneys and balloons
                    for (int i = 0; i < 5; i++) { double px = -0.6 + i * 0.3, h = 0.26 + 0.1 * (i * 2 % 3); P(dc, 0x9A7A5C, on, px - 0.11, 0, px - 0.03, h, px + 0.03, h, px + 0.11, 0); P(dc, 0x5A463A, on, px - 0.07, h - 0.01, px, h + 0.12, px + 0.07, h - 0.01); }
                    for (int i = 0; i < 4; i++)
                    {
                        double bx = -0.55 + i * 0.37, by = 0.72 + 0.13 * (i % 2) + 0.03 * Math.Sin(t * 1.5 + i), r = 0.1;
                        int hue = new[] { 0xE84848, 0xF0B030, 0x4AA0F0, 0xB060E0 }[i];
                        P(dc, hue, on, bx - r * 0.85, by - r * 0.5, bx - 0.025, by - r * 1.6, bx + 0.025, by - r * 1.6, bx + r * 0.85, by - r * 0.5); O(dc, hue, on, bx, by, r, r); O(dc, 0xFFFFFF, on * 0.35, bx, by, r * 0.4, r); R(dc, 0x6A4A30, on, bx, by - r * 2.2, 0.045, 0.035);
                    }
                    break;
            }
            dc.Pop();
            dc.Pop();
        }
    }
}
