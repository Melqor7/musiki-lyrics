// Honey: it runs off a wooden dipper past the end of the word, spreads under it and drips; a bee comes out of the comb.
using System;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static partial class Effects
    {
        const int Amber = 0xF2A014, AmberLight = 0xFFDA78, AmberDark = 0xB4640A;

        static readonly Geometry Cell = Poly(0, -1, 0.866, -0.5, 0.866, 0.5, 0, 1, -0.866, 0.5, -0.866, -0.5);

        static void Honey(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double left = w.X - s * 0.3, right = w.Right + s * 0.42, top = w.Bottom + s * 0.02, thick = s * 0.2, pour = w.Right + s * 0.27;
            Glow(dc, cx, w.Bottom - s * 0.2, w.Width / 2 + s * 1.3, s * 1.5, 0xFFB52E, on * 0.32 * Ease(C(t / 0.5)));
            Comb(dc, w.X - s * 0.5, w.Y + s * 0.3, s * 0.21, t, on);

            // The pool spreads from where the honey lands.
            double spread = 1 - Math.Pow(1 - C((t - 0.14) / 0.75), 3), from = right - (right - left) * spread;
            if (spread > 0.03)
            {
                int n = Math.Max(4, (int)Math.Round((right - left) / (s * 0.4)));
                double step = (right - left) / n, low = top + thick;
                var pool = new StreamGeometry();
                using (var c = pool.Open())
                {
                    c.BeginFigure(new Point(from + thick * 0.5, top), true, true);
                    c.BezierTo(new Point(from + (right - from) * 0.35, top + s * 0.035 * Math.Sin(t * 2)), new Point(from + (right - from) * 0.7, top - s * 0.05), new Point(right - thick * 0.5, top), true, true);
                    c.BezierTo(new Point(right + thick * 0.15, top), new Point(right + thick * 0.15, low), new Point(right - thick * 0.4, low), true, true);
                    for (int i = n - 1; i >= 0; i--)
                    {
                        double b = Math.Min(right - thick * 0.4, left + step * (i + 1)), a = Math.Max(from + thick * 0.4, left + step * i);
                        if (b - a < step * 0.5) continue;
                        double half = s * (0.05 + 0.025 * Rnd(e.Seed, i, 1)), m = (a + b) / 2, l = Drip(e, i, n, s, t);
                        c.BezierTo(new Point(m + half, low), new Point(m + half, low + l * 0.2), new Point(m + half, low + Math.Max(l - half, 0)), true, true);
                        c.BezierTo(new Point(m + half * 1.5, low + l + half * 0.7), new Point(m - half * 1.5, low + l + half * 0.7), new Point(m - half, low + Math.Max(l - half, 0)), true, true);
                        c.BezierTo(new Point(m - half, low + l * 0.2), new Point(m - half, low), new Point(a, low), true, true);
                    }
                    c.LineTo(new Point(from + thick * 0.4, low), true, true);
                    c.BezierTo(new Point(from - thick * 0.15, low), new Point(from - thick * 0.15, top), new Point(from + thick * 0.5, top), true, true);
                }
                pool.Freeze();
                dc.DrawGeometry(Flat(Amber, on), Round(AmberDark, on, s * 0.028), pool);
                for (int i = 0; i < n; i++) // light on the drips, and drops that let go
                {
                    double m = left + step * (i + 0.5), l = Drip(e, i, n, s, t), cycle = 1.5 + Rnd(e.Seed, i, 3), p = (t - 0.7 - 1.1 * Rnd(e.Seed, i, 2)) / cycle;
                    if (m - step * 0.3 < from) continue;
                    if (l > s * 0.16) dc.DrawLine(Round(AmberLight, on * 0.9, s * 0.022), new Point(m - s * 0.022, low + l * 0.35), new Point(m - s * 0.022, low + l - s * 0.05));
                    p -= Math.Floor(p);
                    if (i % 2 == 0 && t > 0.7 + 1.1 * Rnd(e.Seed, i, 2) && p < 0.5)
                        At(dc, m, low + l + s * (0.04 + 3.4 * p * p), s * 0.13, 0, 1, () => dc.DrawGeometry(Flat(Amber, on * Soft((0.5 - p) / 0.15)), Round(AmberDark, on * Soft((0.5 - p) / 0.15), 0.12), Tear));
                }
                dc.DrawLine(Round(AmberLight, on * 0.95, s * 0.035), new Point(from + thick * 0.7, top + thick * 0.38), new Point(from + (right - from) * 0.45, top + thick * 0.38));
                dc.DrawLine(Round(AmberLight, on * 0.95, s * 0.035), new Point(from + (right - from) * 0.45 + s * 0.13, top + thick * 0.38), new Point(from + (right - from) * 0.45 + s * 0.17, top + thick * 0.38));
            }

            // The thread between the dipper and the pool: wide at the dipper, thin further down, coiling where it lands.
            double tipY = w.Y + s * 0.06, fall = C(t / 0.2), end = tipY + (top + s * 0.03 - tipY) * fall * fall, bend = Math.Sin(t * 3.1) * s * 0.025;
            dc.DrawGeometry(Flat(Amber, on), Round(AmberDark, on, s * 0.02), Path(true,
                pour - s * 0.09, tipY - s * 0.1, pour - s * 0.05, tipY + s * 0.16, pour - s * 0.03 + bend, tipY + (end - tipY) * 0.5, pour - s * 0.022, end,
                pour - s * 0.022, end + s * 0.03, pour + s * 0.022, end + s * 0.03, pour + s * 0.022, end,
                pour + s * 0.03 + bend, tipY + (end - tipY) * 0.5, pour + s * 0.05, tipY + s * 0.16, pour + s * 0.09, tipY - s * 0.1));
            if (fall >= 1) dc.DrawEllipse(Flat(Amber, on), Round(AmberDark, on, s * 0.022), new Point(pour + Math.Sin(t * 7) * s * 0.015, top + s * 0.015), s * (0.1 + 0.012 * Math.Sin(t * 9)), s * 0.045);
            Dipper(dc, pour, tipY, s * Pop(t), 32 + 3 * Math.Sin(t * 1.9), on);
            Bee(dc, e, w, s, t, on);
        }

        // Each drip starts a little later than the one nearer to the pouring end and slows down as it gets longer.
        static double Drip(LiveEffect e, int i, int n, double s, double t)
        {
            double since = Math.Max(0, t - 0.25 - 0.5 * (n - 1 - i) / n - 0.25 * Rnd(e.Seed, i, 5));
            return s * (0.1 + 0.55 * Rnd(e.Seed, i, 0)) * (1 - Math.Exp(-since * 1.7)) + s * 0.02;
        }

        // x, y: the tip. Drawn standing upright, then tilted around the tip.
        static void Dipper(DrawingContext dc, double x, double y, double size, double turn, double on)
        {
            At(dc, x, y, size, turn, 1, () =>
            {
                Pen edge = Round(0x6E3F18, on, 0.025);
                dc.DrawRoundedRectangle(Flat(0xC68A4A, on), edge, new Rect(-0.045, -1.42, 0.09, 1), 0.045, 0.045);
                dc.DrawLine(Round(0xE9BC82, on, 0.018), new Point(-0.015, -1.32), new Point(-0.015, -0.7));
                double[] wide = { 0.13, 0.19, 0.215, 0.2, 0.15 };
                for (int i = 4; i >= 0; i--)
                {
                    double at = -0.08 - i * 0.1;
                    dc.DrawRoundedRectangle(Flat(i < 3 ? Amber : 0xC68A4A, on), i < 3 ? Round(AmberDark, on, 0.025) : edge, new Rect(-wide[i], at - 0.042, wide[i] * 2, 0.084), 0.042, 0.042);
                    dc.DrawLine(Round(i < 3 ? AmberLight : 0xE9BC82, on, 0.02), new Point(-wide[i] * 0.6, at - 0.01), new Point(-wide[i] * 0.1, at - 0.01));
                }
            });
        }

        static readonly int[] CombX = { 0, 2, -2, -1, 1, -1, 1 }, CombY = { 0, 0, 0, -1, -1, 1, 1 };

        // Wax cells that fill with honey one after another.
        static void Comb(DrawingContext dc, double x, double y, double r, double t, double on)
        {
            for (int i = 0; i < CombX.Length; i++)
            {
                double grow = Pop01((t - 0.04 * i) / 0.3), fill = Soft((t - 0.3 - 0.13 * i) / 0.45);
                if (grow <= 0) continue;
                At(dc, x + CombX[i] * r * 0.9, y + CombY[i] * r * 1.56, r * 0.93 * grow, 0, 1, () =>
                {
                    dc.DrawGeometry(Flat(0x7A430C, on), null, Cell);
                    dc.PushClip(Cell);
                    dc.DrawRectangle(Flat(i % 3 == 1 ? 0xE08A10 : Amber, on), null, new Rect(-1, 1 - 2 * fill, 2, 2));
                    if (fill > 0.8) dc.DrawLine(Round(AmberLight, on * (fill - 0.8) * 5, 0.13), new Point(-0.42, -0.3), new Point(-0.05, -0.52));
                    dc.Pop();
                    dc.DrawGeometry(null, Round(0xFFC94F, on, 0.17), Cell);
                });
            }
        }

        // Flies out of the comb and hovers above the word.
        static void Bee(DrawingContext dc, LiveEffect e, Rect w, double s, double t, double on)
        {
            double go = Soft((t - 0.2) / 0.9), x = w.X - s * 0.5 + go * (w.Width * 0.42 + s * 0.5) + Math.Sin(t * 1.7) * s * 0.16 * go, y = w.Y + s * 0.2 - go * s * 0.55 + Math.Sin(t * 3.4) * s * 0.07;
            double seen = on * C((t - 0.15) / 0.15), flap = Math.Abs(Math.Sin(t * 38));
            At(dc, x, y, s * 0.42, -8 + 7 * Math.Sin(t * 2.6), 1, () =>
            {
                Pen edge = Round(0x3A2208, seen, 0.055);
                foreach (double k in new[] { -0.1, 0.12 })
                {
                    dc.PushTransform(new RotateTransform((k < 0 ? -28 : 18) - 22 * flap, k, -0.22));
                    dc.DrawEllipse(Flat(0xEAF6FF, seen * 0.85), Round(0x8FB4CC, seen, 0.035), new Point(k, -0.5), 0.15, 0.3);
                    dc.Pop();
                }
                dc.DrawGeometry(Flat(0x3A2208, seen), null, Poly(-0.44, -0.07, -0.62, 0.02, -0.44, 0.08));
                Geometry body = Ball(0, 0, 0.47, 0.29);
                dc.DrawGeometry(Flat(0xFFC52E, seen), null, body);
                dc.PushClip(body);
                foreach (double k in new[] { -0.32, -0.1, 0.12 }) dc.DrawRectangle(Flat(0x3A2208, seen), null, new Rect(k - 0.05, -0.4, 0.11, 0.8));
                dc.Pop();
                dc.DrawGeometry(null, edge, body);
                dc.DrawEllipse(Flat(0x2A1806, seen), null, new Point(0.31, -0.06), 0.045, 0.055);
                dc.DrawGeometry(null, edge, Path(false, 0.36, -0.2, 0.4, -0.36, 0.48, -0.42, 0.56, -0.42));
            });
        }
    }
}