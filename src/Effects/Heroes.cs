// Word effects for heroes and myths: never the characters themselves, only the things they are known for.
using System;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static partial class Effects
    {
        const int Ink0 = 0x18202C; // outline of the drawn objects

        // How bright a strike is, p seconds after it hit.
        static double Struck(double p) { return p < 0 ? 0 : C(p / 0.04) * (0.72 + 0.28 * Math.Cos(p * 38)) * (1 - Soft((p - 0.2) / 0.4)); }

        // A thick bolt that gets thinner toward its end. grow: how far it has come down, 0 to 1.
        static void Strike(DrawingContext dc, int seed, double x0, double y0, double x1, double y1, double s, double grow, int fill, int edge, double alpha)
        {
            const int n = 7;
            if (alpha < 0.02) return;
            var at = new Point[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double u = i / (double)n, bend = i == 0 || i == n ? 0 : (i % 2 == 0 ? 1 : -1) * (0.13 + 0.14 * Rnd(seed, i, 1));
                at[i] = new Point(x0 + (x1 - x0) * u + bend * s, y0 + (y1 - y0) * (u + (i == 0 || i == n ? 0 : 0.07 * (Rnd(seed, i, 2) - 0.5))));
            }
            int seen = Math.Max(2, (int)Math.Round(n * grow));
            Func<int, int, double, Geometry> taper = (from, to, wide) =>
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(at[from], true, true);
                    for (int i = from + 1; i < to; i++) c.LineTo(new Point(at[i].X + wide * (1 - (i - from) / (double)(to - from)), at[i].Y), true, true);
                    c.LineTo(at[to], true, true);
                    for (int i = to - 1; i > from; i--) c.LineTo(new Point(at[i].X - wide * (1 - (i - from) / (double)(to - from)), at[i].Y), true, true);
                }
                g.Freeze();
                return g;
            };
            Geometry bolt = taper(0, seen, s * 0.11);
            dc.DrawGeometry(null, Round(Mix(edge, fill, Scene.Bright ? 0.8 : 0.3), alpha * 0.35, s * 0.2), bolt);
            for (int k = 0; k < 2; k++) // branches
            {
                int from = 2 + k * 2;
                if (from >= seen) continue;
                double side = at[from].X > at[from + 1].X ? 1 : -1;
                Point a = at[from], b = new Point(a.X + side * s * (0.2 + 0.1 * Rnd(seed, k, 4)), a.Y + s * 0.16), z = new Point(b.X + side * s * 0.05, b.Y + s * 0.24);
                var twig = new StreamGeometry();
                using (var c = twig.Open()) { c.BeginFigure(a, false, false); c.LineTo(b, true, true); c.LineTo(z, true, true); }
                twig.Freeze();
                dc.DrawGeometry(null, Round(edge, alpha, s * 0.075), twig);
                dc.DrawGeometry(null, Round(fill, alpha, s * 0.035), twig);
            }
            dc.DrawGeometry(Flat(fill, alpha), Round(edge, alpha, s * 0.04), bolt);
        }

        // Thor: the hammer falls from the sky, lands on the word and calls the lightning.
        static void Hammer(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const int Ray = 0x2F62C8;
            double fall = C(t / 0.3), hit = t - 0.3, size = s * 1.12, y = w.Y + s * 0.3 - 0.29 * size - (1 - fall * fall) * s * 2.2;
            double tilt = (1 - fall) * -200 + (hit > 0 ? 5 * Math.Exp(-hit * 6) * Math.Sin(hit * 24) : 0), top = y - size * 0.98;
            Glow(dc, cx, w.Y - s * 0.3, w.Width / 2 + s * 1.1, s * 1.5, on * (0.22 + 0.3 * Struck(hit)));
            if (hit > 0)
            {
                double p = C(hit / 0.45);
                if (p < 1) dc.DrawEllipse(null, Line(Mix(Hue, 0xFFFFFF, 0.5), on * (1 - p), s * 0.07 * (1 - p) + 0.5), new Point(cx, w.Y + s * 0.42), (w.Width / 2 + s) * Ease(p), s * 0.4 * Ease(p));
                for (int i = 0; i < 3; i++) // the first strike goes into the hammer, the others beside the word
                {
                    double since = hit - (i == 0 ? 0 : 0.12 + i * 0.3);
                    if (since < 0) continue;
                    int round = (int)(since / 1.05);
                    double lit = Struck(since - round * 1.05), side = i == 1 ? 1 : -1;
                    if (lit < 0.01) continue;
                    if (i == 0) Strike(dc, e.Seed + round * 5, cx + s * 0.55, top - s * 1.3, cx, top + s * 0.06, s, C((since - round * 1.05) / 0.08), 0xEAF4FF, Ray, on * lit);
                    else Strike(dc, e.Seed + round * 7 + i, cx + side * (w.Width / 2 + s * 0.8), w.Y - s * 1.35, cx + side * (w.Width / 2 + s * 0.45), w.Bottom, s * 1.15, C((since - round * 1.05) / 0.09), 0xEAF4FF, Ray, on * lit);
                }
            }
            int steel = Mix(Hue, 0xA9B4C2, 0.8), pale = Mix(steel, 0xFFFFFF, 0.45), shade = Mix(steel, 0x26303E, 0.45), leather = 0x7A4E30;
            At(dc, cx, y, size, tilt, 1, () =>
            {
                Pen edge = Round(Ink0, on, 0.04);
                dc.DrawRoundedRectangle(Flat(leather, on), edge, new Rect(-0.075, -0.92, 0.15, 0.68), 0.04, 0.04);
                for (int k = 0; k < 6; k++) dc.DrawLine(Round(Mix(leather, 0x000000, 0.4), on, 0.03), new Point(-0.06, -0.36 - k * 0.085), new Point(0.06, -0.41 - k * 0.085));
                dc.DrawEllipse(null, Round(shade, on, 0.045), new Point(0, -1.0), 0.07, 0.08);
                dc.DrawRoundedRectangle(Flat(steel, on), edge, new Rect(-0.1, -0.96, 0.2, 0.09), 0.03, 0.03);
                dc.DrawGeometry(Flat(steel, on), edge, Poly(-0.56, -0.19, -0.46, -0.29, 0.46, -0.29, 0.56, -0.19, 0.56, 0.19, 0.46, 0.29, -0.46, 0.29, -0.56, 0.19));
                dc.DrawGeometry(Flat(pale, on), null, Poly(-0.44, -0.265, 0.44, -0.265, 0.36, -0.17, -0.36, -0.17));
                dc.DrawGeometry(Flat(shade, on), null, Poly(-0.44, 0.265, 0.44, 0.265, 0.36, 0.17, -0.36, 0.17));
                foreach (int side in new[] { -1, 1 }) dc.DrawLine(Round(Ink0, on * 0.55, 0.025), new Point(side * 0.36, -0.17), new Point(side * 0.36, 0.17));
                double lit = hit < 0 ? 0.3 : 0.55 + 0.45 * Math.Sin(hit * 9); // the engraved knot glows
                Pen rune = Round(Mix(shade, Mix(Hue, 0xFFFFFF, 0.4), lit), on, 0.028);
                for (int k = 0; k < 3; k++)
                {
                    dc.PushTransform(new RotateTransform(k * 120));
                    dc.DrawGeometry(null, rune, Path(true, 0, 0.03, -0.12, -0.02, -0.09, -0.12, 0, -0.145, 0.09, -0.12, 0.12, -0.02, 0, 0.03));
                    dc.Pop();
                }
                foreach (int side in new[] { -1, 1 }) dc.DrawGeometry(null, rune, Curve(side * 0.3, -0.12, side * 0.2, -0.04, side * 0.2, 0.04, side * 0.3, 0.12));
            });
        }

        // Loki: a horned golden helmet with green eyes in its shadow; its illusions slip out to both sides and vanish.
        static void Trickster(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double rise = Ease(C(t / 0.4)), y = w.Y + s * (0.6 - 0.86 * rise) + Math.Sin(t * 2.1) * s * 0.03, size = s * 1.08;
            Glow(dc, cx, y - s * 0.2, w.Width / 2 + s * 1.2, s * 1.5, on * 0.4);
            for (int k = 0; k < 2; k++)
            {
                double p = (t - 0.3 - k * 0.12) / 1.5;
                if (p <= 0) continue;
                p %= 1;
                double x = cx + (k == 0 ? -1 : 1) * Ease(p) * (w.Width / 2 + s * 0.7), blink = 0.75 + 0.25 * Math.Sin(t * 31 + k);
                Helmet(dc, x, y, size * (1 - 0.12 * p), t, on * rise * Fade(p) * 0.5 * blink, true);
            }
            Helmet(dc, cx, y, size, t, on * Soft(t / 0.2), false);
            Emit(e, 9, 1.4, (i, p) => // green sparks of magic winding upward
            {
                double a = i * 2.4 + p * 5, r = (w.Width * 0.4 + s * 0.6) * (1 - 0.45 * p);
                Glint(dc, cx + Math.Cos(a) * r, w.Bottom - s * 0.3 - p * s * 2.1 + Math.Sin(a) * s * 0.18, s * (0.06 + 0.06 * Rnd(e.Seed, i, 1)), Fade(p) * on);
            });
        }

        static void Helmet(DrawingContext dc, double x, double y, double size, double t, double alpha, bool ghost)
        {
            if (alpha < 0.02) return;
            int gold = ghost ? Hue : 0xE2AE3C, light = ghost ? Mix(Hue, 0xFFFFFF, 0.4) : 0xFFE08A, deep = ghost ? Deep(0.4) : 0x96661A;
            At(dc, x, y, size, Math.Sin(t * 1.6) * 3, 1, () =>
            {
                Pen edge = Round(ghost ? Deep(0.5) : Ink0, alpha, 0.035);
                foreach (int side in new[] { -1, 1 })
                {
                    dc.PushTransform(new ScaleTransform(side, 1));
                    dc.DrawGeometry(Flat(gold, alpha), edge, Path(true, 0.12, -0.3, 0.52, -0.36, 0.72, -0.72, 0.4, -1.28, 1.02, -0.86, 0.84, -0.12, 0.34, -0.06, 0.24, -0.1, 0.16, -0.2, 0.12, -0.3));
                    dc.DrawGeometry(null, Round(light, alpha * 0.9, 0.03), Curve(0.4, -0.2, 0.7, -0.3, 0.84, -0.72, 0.58, -1.08));
                    for (int k = 0; k < 3; k++) dc.DrawLine(Round(deep, alpha, 0.022), new Point(0.4 + k * 0.1, -0.32 - k * 0.085), new Point(0.46 + k * 0.115, -0.13 - k * 0.12));
                    dc.Pop();
                }
                dc.DrawGeometry(Flat(ghost ? Deep(0.6) : 0x101810, alpha), null, Path(true, -0.34, -0.12, -0.34, 0.3, -0.16, 0.42, 0, 0.42, 0.16, 0.42, 0.34, 0.3, 0.34, -0.12, 0.2, -0.2, -0.2, -0.2, -0.34, -0.12));
                double shut = t % 2.1 > 1.95 ? 0.15 : 1;
                foreach (int side in new[] { -1, 1 }) // sly eyes
                {
                    dc.DrawEllipse(Flat(Hue, alpha * 0.35), null, new Point(side * 0.15, 0.06), 0.12, 0.08);
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.45), alpha), null, Path(true, side * 0.06, 0.09, side * 0.11, 0.09 - 0.09 * shut, side * 0.2, -0.01, side * 0.25, -0.01, side * 0.22, 0.09, side * 0.12, 0.12, side * 0.06, 0.09));
                }
                dc.DrawGeometry(Flat(gold, alpha), edge, Path(true, 0, -0.52, 0.3, -0.52, 0.46, -0.3, 0.44, 0.02, 0.44, 0.2, 0.38, 0.34, 0.27, 0.46, 0.3, 0.3, 0.32, 0.14, 0.3, 0, 0.2, -0.06, 0.08, -0.06, 0, 0.12, -0.08, -0.06, -0.2, -0.06, -0.3, 0, -0.32, 0.14, -0.3, 0.3, -0.27, 0.46, -0.38, 0.34, -0.44, 0.2, -0.44, 0.02, -0.46, -0.3, -0.3, -0.52, 0, -0.52));
                dc.DrawGeometry(Flat(deep, alpha), null, Path(true, 0, -0.42, 0.07, -0.3, 0.07, -0.2, 0, -0.04, -0.07, -0.2, -0.07, -0.3, 0, -0.42));
                dc.DrawGeometry(null, Round(light, alpha, 0.03), Curve(-0.3, -0.34, -0.2, -0.44, -0.12, -0.46, -0.04, -0.47));
            });
        }

        // Zeus: a golden thunderbolt flares in the clouds between two marble columns.
        static void Olympus(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double come = Ease(C(t / 0.35)), y = w.Y - s * 0.42, flare = 0.5 + 0.5 * Math.Sin(t * 8) * Math.Sin(t * 3.3 + 1), post = Math.Max(w.Width / 2 + s * 0.62, s * 1.5);
            Glow(dc, cx, y, w.Width / 2 + s * 1.2, s * 1.6, on * (0.34 + 0.16 * flare));
            for (int i = 0; i < 2; i++) // strikes from the clouds down to the columns
            {
                double since = t - 0.3 - i * 0.45;
                if (since < 0) continue;
                int round = (int)(since / 0.95);
                double p = since - round * 0.95, lit = Struck(p), side = i == 0 ? 1 : -1;
                if (lit > 0.01) Strike(dc, e.Seed + round * 7 + i * 3, cx + side * (post - s * 0.15), w.Y - s * 1.5, cx + side * post, w.Bottom - s * 1.42, s * 0.9, C(p / 0.09), 0xFFE98A, 0x8A5408, on * lit);
            }
            int marble = 0xECE6DA, vein = 0xB4AB9A;
            Pen edge = Round(Mix(vein, Ink0, 0.6), on, s * 0.035);
            foreach (int side in new[] { -1, 1 })
            {
                double x = cx + side * post, foot = w.Bottom + s * 0.02, tall = s * 1.42 * come;
                if (tall < s * 0.3) continue;
                dc.DrawRectangle(Flat(marble, on), edge, new Rect(x - s * 0.19, foot - tall + s * 0.12, s * 0.38, tall - s * 0.22));
                for (int k = 0; k < 3; k++) dc.DrawLine(Round(vein, on, s * 0.04), new Point(x + (k - 1) * s * 0.105, foot - tall + s * 0.24), new Point(x + (k - 1) * s * 0.105, foot - s * 0.18));
                foreach (int end in new[] { 0, 1 }) dc.DrawRoundedRectangle(Flat(marble, on), edge, new Rect(x - s * 0.29, end == 0 ? foot - s * 0.13 : foot - tall, s * 0.58, s * 0.14), s * 0.03, s * 0.03);
                foreach (int curl in new[] { -1, 1 }) // scrolls of the capital
                {
                    dc.DrawEllipse(Flat(marble, on), edge, new Point(x + curl * s * 0.24, foot - tall + s * 0.19), s * 0.085, s * 0.085);
                    dc.DrawEllipse(Flat(vein, on), null, new Point(x + curl * s * 0.24, foot - tall + s * 0.19), s * 0.03, s * 0.03);
                }
            }
            for (int i = 0; i < 5; i++) Puff(dc, cx + (i - 2) * s * 0.5 + Math.Sin(t * 0.9 + i) * s * 0.05, y - s * (0.1 + (i % 2) * 0.16), s * (1.2 - 0.16 * Math.Abs(i - 2)) * come, Mix(0x8D97AB, 0xFFFFFF, i % 2 == 0 ? 0.35 : 0.6), on * 0.92);
            At(dc, cx, y + s * 0.1, s * 1.35 * Pop(t - 0.08) * C(t / 0.1), Math.Sin(t * 2.4) * 4, 1, () =>
            {
                Geometry bolt = Poly(0.06, -0.6, -0.3, 0.08, -0.05, 0.08, -0.17, 0.6, 0.32, -0.14, 0.06, -0.14, 0.27, -0.6);
                dc.DrawGeometry(null, Round(0xFFF0B8, on * (0.2 + 0.3 * flare), 0.2), bolt);
                dc.DrawGeometry(Flat(0xFFC832, on), Round(0x7A4A08, on, 0.045), bolt);
                dc.DrawGeometry(Flat(0xFFF3C4, on), null, Poly(0.09, -0.53, -0.2, 0.02, -0.12, 0.02, 0.16, -0.53));
            });
        }

        // Iron man: an armored glove rises behind the word, opens its palm and fires its repulsor.
        static void Reactor(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const int Light = 0x7FE9FF, Gold = 0xF0B640;
            double rise = Ease(C(t / 0.3)), beat = t < 0.42 ? -1 : (t - 0.42) % 1.0, fire = beat < 0 ? 0 : Math.Exp(-beat * 5), charge = beat < 0 ? Soft((t - 0.15) / 0.27) : 0.55 + 0.45 * Math.Max(fire, Soft((beat - 0.45) / 0.55));
            double k0 = s * 1.02, y = w.Y - s * 0.52 + (1 - rise) * s * 1.6 + fire * s * 0.07, open = Soft((t - 0.12) / 0.25);
            int red = Mix(Hue, 0xA81818, 0.35), dark = Mix(red, 0x200408, 0.5), shine = Mix(red, 0xFFFFFF, 0.3);
            Glow(dc, cx, y, s * 2.2, s * 1.8, Light, on * (0.25 * charge + 0.35 * fire));
            if (beat >= 0 && beat < 0.55) // the shot: rays and a ring behind the hand
            {
                double p = beat / 0.55;
                for (int i = 0; i < 12; i++)
                {
                    double a = i * Math.PI / 6 + 0.26, r0 = s * (0.75 + 0.9 * Ease(p)), r1 = r0 + s * (i % 2 == 0 ? 0.42 : 0.24) * (1 - p);
                    dc.DrawLine(Round(Mix(Light, 0x1E9BC4, 0.35), on * (1 - p), s * 0.055), new Point(cx + Math.Cos(a) * r0, y + Math.Sin(a) * r0 * 0.85), new Point(cx + Math.Cos(a) * r1, y + Math.Sin(a) * r1 * 0.85));
                }
                dc.DrawEllipse(null, Line(Light, on * (1 - p), s * 0.1 * (1 - p) + 0.5), new Point(cx, y), s * (0.5 + 1.3 * Ease(p)), s * (0.5 + 1.1 * Ease(p)));
            }
            At(dc, cx, y, k0 * (1 + 0.05 * fire), Math.Sin(t * 1.7) * 2, 1, () =>
            {
                Pen edge = Round(Ink0, on, 0.045);
                dc.DrawGeometry(Flat(red, on), edge, Poly(-0.27, 0.46, 0.27, 0.46, 0.32, 0.8, -0.32, 0.8)); // sleeve
                dc.DrawGeometry(Flat(shine, on), null, Poly(-0.2, 0.63, -0.12, 0.63, -0.14, 0.76, -0.23, 0.76));
                double[] bases = { -0.31, -0.105, 0.105, 0.31 }, tall = { 0.44, 0.58, 0.62, 0.53 }, lean = { -17, -5, 5, 15 };
                for (int i = 0; i < 4; i++)
                {
                    double length = tall[i] * (0.45 + 0.55 * open);
                    dc.PushTransform(new TranslateTransform(bases[i], -0.27)); dc.PushTransform(new RotateTransform(lean[i] * open));
                    Finger(dc, length, 0.185, red, Gold, shine, edge, on);
                    dc.Pop(); dc.Pop();
                }
                dc.PushTransform(new TranslateTransform(0.32, 0.2)); dc.PushTransform(new RotateTransform(28 + 30 * open)); // thumb
                Finger(dc, 0.5, 0.21, red, Gold, shine, edge, on);
                dc.Pop(); dc.Pop();
                dc.DrawGeometry(Flat(red, on), edge, Path(true, -0.3, -0.38, -0.12, -0.42, 0.12, -0.42, 0.3, -0.38, 0.45, -0.34, 0.46, -0.1, 0.43, 0.1, 0.4, 0.34, 0.3, 0.5, 0.2, 0.52, 0.08, 0.55, -0.08, 0.55, -0.2, 0.52, -0.34, 0.48, -0.42, 0.3, -0.43, 0.1, -0.46, -0.1, -0.45, -0.34, -0.3, -0.38)); // palm
                dc.DrawRoundedRectangle(Flat(Gold, on), edge, new Rect(-0.31, 0.47, 0.62, 0.13), 0.05, 0.05);
                dc.DrawGeometry(null, Round(shine, on, 0.035), Curve(-0.36, 0.05, -0.38, -0.1, -0.37, -0.24, -0.29, -0.31));
                foreach (int side in new[] { -1, 1 }) dc.DrawLine(Round(dark, on, 0.028), new Point(side * 0.25, 0.27), new Point(side * 0.34, 0.37));
                var o = new Point(0, 0.03);
                dc.DrawEllipse(Flat(0x2A3340, on), Round(Ink0, on, 0.035), o, 0.27, 0.27);
                dc.DrawEllipse(null, Round(0xAEBBC8, on, 0.045), o, 0.235, 0.235);
                dc.DrawEllipse(Flat(Mix(0x35506A, Light, charge), on), null, o, 0.185, 0.185);
                dc.DrawEllipse(Flat(0xFFFFFF, on * charge), null, o, 0.09 + 0.06 * Math.Max(fire, charge * charge), 0.09 + 0.06 * Math.Max(fire, charge * charge));
            });
            if (fire > 0.03) Glow(dc, cx, y + s * 0.03, s * (0.5 + 0.7 * fire), s * (0.5 + 0.7 * fire), 0xE6FBFF, on * fire);
        }

        // One armored finger pointing up from the origin: two red plates with a golden joint.
        static void Finger(DrawingContext dc, double length, double wide, int red, int gold, int shine, Pen edge, double on)
        {
            double half = wide / 2, r = wide * 0.42;
            dc.DrawRoundedRectangle(Flat(red, on), edge, new Rect(-half, -length * 0.55, wide, length * 0.55 + 0.12), 0.04, 0.04);
            dc.DrawRoundedRectangle(Flat(red, on), edge, new Rect(-half * 0.94, -length - 0.04, wide * 0.94, length * 0.48), r, r);
            dc.DrawRoundedRectangle(Flat(gold, on), edge, new Rect(-half * 1.04, -length * 0.62, wide * 1.04, 0.085), 0.03, 0.03);
            dc.DrawLine(Round(shine, on, 0.03), new Point(-half * 0.45, -length * 0.93), new Point(-half * 0.45, -length * 0.76));
        }

        static readonly double[] SpiderLegs = { 0.27, -0.2, 0.34, -0.56, 0.36, -0.03, 0.56, -0.24, 0.35, 0.16, 0.54, 0.36, 0.21, 0.28, 0.24, 0.6 }; // knee and foot of each leg on one side, from the back to the front

        // Spider: a web is spun behind the word; a spider lets itself down on its thread and climbs back up.
        static void Web(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const int spokes = 14, rings = 5;
            double rx = w.Width / 2 + s * 1.15, ry = s * 1.5, y = w.Y + w.Height * 0.42, spun = Ease(C(t / 0.7));
            Glow(dc, cx, y, rx, ry, on * 0.22);
            Func<int, double, Point> at = (i, r) =>
            {
                double a = (i + 0.5) * 2 * Math.PI / spokes, far = r * (0.9 + 0.1 * Rnd(e.Seed, i % spokes, 0));
                return new Point(cx + Math.Cos(a) * rx * far, y + Math.Sin(a) * ry * far + Math.Sin(t * 2.2 + i) * s * 0.02);
            };
            int silk = Scene.Bright ? Mix(Hue, 0x303848, 0.7) : Mix(Hue, 0xFFFFFF, 0.8);
            var web = new StreamGeometry();
            using (var c = web.Open())
            {
                for (int i = 0; i < spokes; i++) { c.BeginFigure(new Point(cx, y), false, false); c.LineTo(at(i, spun), true, false); }
                for (int k = 1; k <= rings; k++)
                {
                    double r = k / (double)rings * 0.94;
                    if (r > spun) break;
                    c.BeginFigure(at(0, r), false, false);
                    for (int i = 0; i < spokes; i++) // each thread sags toward the center
                    {
                        Point p = at(i, r), q = at((i + 1) % spokes, r);
                        c.QuadraticBezierTo(new Point((p.X + q.X) / 2 + (cx - (p.X + q.X) / 2) * 0.16, (p.Y + q.Y) / 2 + (y - (p.Y + q.Y) / 2) * 0.16), q, true, false);
                    }
                }
            }
            web.Freeze();
            dc.DrawGeometry(null, Line(silk, on * 0.5, Math.Max(1, s * 0.025)), web);

            double down = Ease(C((t - 0.15) / 0.55)), swing = Math.Sin(t * 1.9) * 7, topX = cx + Math.Min(w.Width * 0.32, s * 1.2), topY = w.Y - s * 1.6, length = s * (0.2 + 1.15 * down + 0.1 * Math.Sin(t * 2.6));
            dc.PushTransform(new RotateTransform(swing, topX, topY));
            dc.DrawLine(Line(silk, on * 0.9, Math.Max(1, s * 0.03)), new Point(topX, topY), new Point(topX, topY + length - s * 0.2));
            At(dc, topX, topY + length, s * 0.95, 0, 1, () => // hanging head down
            {
                int body = Mix(Hue, 0x14141C, 0.8);
                Pen rim = Round(Mix(Hue, 0xFFFFFF, 0.2), on, 0.03);
                foreach (int side in new[] { -1, 1 })
                    for (int k = 0; k < 4; k++)
                    {
                        double step = Math.Sin(t * 7 + k * 1.6 + side) * 0.03;
                        Point hip = new Point(side * 0.08, 0.05 + k * 0.035), knee = new Point(side * SpiderLegs[k * 4], SpiderLegs[k * 4 + 1] + step), foot = new Point(side * SpiderLegs[k * 4 + 2], SpiderLegs[k * 4 + 3] - step);
                        var leg = new StreamGeometry();
                        using (var c = leg.Open()) { c.BeginFigure(hip, false, false); c.LineTo(knee, true, true); c.QuadraticBezierTo(new Point(foot.X, (knee.Y + foot.Y) / 2), foot, true, true); }
                        leg.Freeze();
                        dc.DrawGeometry(null, Round(Mix(Hue, 0xFFFFFF, 0.2), on, 0.075), leg);
                        dc.DrawGeometry(null, Round(body, on, 0.045), leg);
                    }
                dc.DrawEllipse(Flat(body, on), rim, new Point(0, -0.12), 0.17, 0.21);
                dc.DrawEllipse(Flat(body, on), rim, new Point(0, 0.14), 0.115, 0.11);
                dc.DrawGeometry(Flat(Hue, on), null, Poly(-0.07, -0.22, 0.07, -0.22, 0.02, -0.12, 0.07, -0.02, -0.07, -0.02, -0.02, -0.12)); // the mark on its back
                foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Flat(0xFFFFFF, on), null, new Point(side * 0.045, 0.185), 0.024, 0.028);
            });
            dc.Pop();
        }

        // Batman: a searchlight throws a bat onto the clouds; a colony bursts out from behind the word.
        static void NightSignal(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double open = Ease(C(t / 0.35)), flick = t < 0.35 ? 0.6 + 0.4 * Math.Sin(t * 70) : 1, x = cx + Math.Sin(t * 0.9) * s * 0.16, y = w.Y - s * 0.62, rx = s * 1.2 * open, ry = s * 0.72 * open;
            int light = 0xFFEBA6, night = 0x12151F;
            Glow(dc, x, y, rx * 1.9 + 1, ry * 1.9 + 1, on * flick * 0.5);
            for (int i = 0; i < 6; i++) Puff(dc, cx + (i - 2.5) * s * 0.52 + Math.Sin(t * 0.7 + i) * s * 0.06, y + s * 0.12 * (i % 2 == 0 ? 1 : -1), s * 1.05 * open, Mix(0x5B647A, 0x7C869C, i % 2), on);
            dc.DrawGeometry(Flat(light, on * flick * 0.2), null, Path(true, cx - s * 0.16, w.Bottom, cx - s * 0.16, w.Bottom, x - rx, y, x - rx, y, x - rx * 0.4, y + ry * 0.7, x + rx * 0.4, y + ry * 0.7, x + rx, y, x + rx, y, cx + s * 0.16, w.Bottom, cx + s * 0.16, w.Bottom));
            dc.DrawEllipse(Flat(light, on * flick * 0.92), null, new Point(x, y), rx, ry);
            Bat(dc, x, y + s * 0.02, s * 1.75 * open, Math.Sin(t * 1.4) * 2, 1, night, on * flick);
            Emit(e, 9, 1.3, (i, p) =>
            {
                double side = i % 2 == 0 ? 1 : -1, far = 0.4 + 0.6 * Rnd(e.Seed, i, 0), go = 1 - (1 - p) * (1 - p);
                Bat(dc, cx + side * (s * 0.3 + go * far * (w.Width / 2 + s * 1.25)), w.Y + s * (0.45 - go * (0.5 + 1.2 * Rnd(e.Seed, i, 1))) + Math.Sin(p * 11 + i) * s * 0.07, s * (0.34 + 0.24 * Rnd(e.Seed, i, 2)) * (0.6 + 0.4 * p), side * 12 * Math.Sin(p * 6 + i), 0.55 + 0.45 * Math.Abs(Math.Sin(t * 13 + i * 1.7)), Scene.Bright ? night : Mix(Hue, 0x2A2E40, 0.72), Fade(p) * on);
            });
        }

        // A bat with spread wings, one unit wide. open: how far the wings are spread.
        static void Bat(DrawingContext dc, double x, double y, double size, double turn, double open, int rgb, double alpha)
        {
            if (alpha < 0.02 || size < 1) return;
            At(dc, x, y, size, turn, 1, () =>
            {
                foreach (int side in new[] { -1, 1 })
                {
                    dc.PushTransform(new MatrixTransform(side * open, (1 - open) * -0.5, 0, 1, 0, 0)); // the wings rise as they fold
                    dc.DrawGeometry(Flat(rgb, alpha), null, BatWing);
                    dc.Pop();
                }
                dc.DrawGeometry(Flat(rgb, alpha), null, BatBody);
            });
        }
        static readonly Geometry
            BatWing = Path(true, 0, -0.05, 0.04, -0.05, 0.08, -0.06, 0.1, -0.1, 0.12, -0.16, 0.15, -0.21, 0.2, -0.25, 0.33, -0.21, 0.46, -0.1, 0.5, 0.1, 0.46, 0.03, 0.38, 0.01, 0.345, 0.1, 0.3, 0.03, 0.23, 0.04, 0.205, 0.145, 0.16, 0.07, 0.06, 0.09, 0, 0.23, 0, 0.12, 0, 0.02, 0, -0.05),
            BatBody = Path(true, 0, -0.105, -0.015, -0.11, -0.025, -0.115, -0.045, -0.175, -0.06, -0.12, -0.07, -0.06, -0.06, 0, -0.05, 0.09, -0.02, 0.17, 0, 0.23, 0.02, 0.17, 0.05, 0.09, 0.06, 0, 0.07, -0.06, 0.06, -0.12, 0.045, -0.175, 0.025, -0.115, 0.015, -0.11, 0, -0.105);

        // Poseidon: his trident rises out of the sea, dripping, and the waves swell around the word.
        static void Trident(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double rise = Ease(C(t / 0.5)), y = w.Y + s * (1.5 - 1.55 * rise) + Math.Sin(t * 2) * s * 0.03;
            Glow(dc, cx, w.Y - s * 0.4, w.Width / 2 + s * 1.1, s * 1.5, on * 0.4);
            for (int i = 0; i < 10; i++) // water thrown up as it breaks the surface
            {
                double p = (t - 0.18 - 0.12 * Rnd(e.Seed, i, 0)) / 0.9;
                if (p <= 0 || p >= 1) continue;
                double side = i % 2 == 0 ? 1 : -1, far = 0.3 + 0.9 * Rnd(e.Seed, i, 1), up = 1.2 + 1.3 * Rnd(e.Seed, i, 2);
                dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.6), on * (1 - p * p)), null, new Point(cx + side * far * p * s * 1.5, w.Y + s * 0.4 - s * up * 4 * p * (1 - p) * 0.8), s * 0.045, s * 0.06);
            }
            int gold = 0xF2C14E, light = 0xFFE9A6;
            dc.PushClip(new RectangleGeometry(new Rect(cx - s * 2, w.Y - s * 4, s * 4, w.Bottom + s * 0.3 - w.Y + s * 4)));
            At(dc, cx, y, s * 1.35, Math.Sin(t * 1.5) * 1.5, 1, () =>
            {
                var prongs = new[] { // shaft, crossbar with the outer prongs, middle prong
                    Path(false, 0, 1.25, 0, 0.8, 0, 0.3, 0, -0.2), Path(false, -0.36, -0.72, -0.4, -0.3, -0.32, -0.16, 0, -0.16, 0.32, -0.16, 0.4, -0.3, 0.36, -0.72), Path(false, 0, -0.1, 0, -0.4, 0, -0.6, 0, -0.8) };
                foreach (Geometry g in prongs) dc.DrawGeometry(null, Round(Ink0, on, 0.15), g);
                for (int k = -1; k <= 1; k++) dc.DrawGeometry(Flat(gold, on), Round(Ink0, on, 0.04), Poly(k * 0.36, k == 0 ? -1.08 : -0.96, k * 0.36 + 0.12, k == 0 ? -0.8 : -0.7, k * 0.36 + 0.035, k == 0 ? -0.82 : -0.72, k * 0.36 - 0.035, k == 0 ? -0.82 : -0.72, k * 0.36 - 0.12, k == 0 ? -0.8 : -0.7));
                foreach (Geometry g in prongs) dc.DrawGeometry(null, Round(gold, on, 0.085), g);
                dc.DrawLine(Round(light, on, 0.022), new Point(-0.018, 1.2), new Point(-0.018, -0.78));
                dc.DrawEllipse(Flat(Hue, on), Round(Ink0, on, 0.035), new Point(0, -0.14), 0.095, 0.095);
                dc.DrawEllipse(Flat(0xFFFFFF, on * 0.8), null, new Point(-0.03, -0.17), 0.025, 0.025);
            });
            dc.Pop();
            Sea(dc, w, cx, s, t, on);
        }

        // Medusa: her hair, a nest of snakes, rears up behind the word; they sway, hiss and flick their tongues.
        static void Serpents(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const int points = 16;
            int n = Math.Max(5, Math.Min(9, (int)(w.Width / (s * 0.55)) + 2)) | 1;
            Glow(dc, cx, w.Y - s * 0.2, w.Width / 2 + s * 1.2, s * 1.6, on * 0.38);
            for (int order = 0; order < n; order++)
            {
                int i = order % 2 == 0 ? order / 2 : n - 1 - order / 2; // from the outside in: the tallest ones stand in front
                double u = n == 1 ? 0 : i / (n - 1.0) * 2 - 1, up = Ease(C((t - 0.05 * Math.Abs(u) - 0.06 * Rnd(e.Seed, i, 0)) / 0.5));
                if (up < 0.05) continue;
                double length = s * (1.75 - 0.5 * u * u + 0.2 * Rnd(e.Seed, i, 1)) * up, thick = s * 0.17, phase = i * 1.9;
                var at = new Point[points + 1];
                double x = cx + u * w.Width * 0.44, y = w.Y + s * 0.46, turn = 0;
                for (int k = 0; k <= points; k++)
                {
                    at[k] = new Point(x, y);
                    double q = k / (double)points;
                    turn = u * 0.75 + Math.Sin(q * 6.2 - t * 2.4 + phase) * (0.35 + 0.65 * q) * 0.95 - u * q * 0.5;
                    x += Math.Sin(turn) * length / points; y -= Math.Cos(turn) * length / points;
                }
                var body = new StreamGeometry();
                using (var c = body.Open()) { c.BeginFigure(at[0], false, false); c.PolyLineTo(at, true, true); }
                body.Freeze();
                int skin = i % 2 == 0 ? Hue : Mix(Hue, 0x1E6A54, 0.4), deep = Mix(skin, 0x10201A, 0.7);
                dc.DrawGeometry(null, Round(deep, on, thick + s * 0.07), body);
                dc.DrawGeometry(null, Round(skin, on, thick), body);
                for (int k = 2; k < points - 1; k += 2) dc.DrawEllipse(Flat(deep, on * 0.6), null, at[k], thick * 0.24, thick * 0.24); // pattern on the back
                Point tip = at[points];
                double strike = Math.Pow(Math.Max(0, Math.Sin(t * 3.1 + phase)), 8), hiss = Math.Sin(t * 8 + phase) > 0.1 ? 1 : 0;
                At(dc, tip.X, tip.Y, s * (0.5 + 0.06 * strike), turn * 180 / Math.PI, 1, () =>
                {
                    if (hiss > 0)
                    {
                        Pen tongue = Round(0xE8304A, on, 0.045);
                        dc.DrawLine(tongue, new Point(0, -0.4), new Point(0, -0.62));
                        foreach (int side in new[] { -1, 1 }) dc.DrawLine(tongue, new Point(0, -0.62), new Point(side * 0.08, -0.74));
                    }
                    dc.DrawGeometry(Flat(skin, on), Round(deep, on, 0.07), Path(true, 0, -0.46, 0.14, -0.44, 0.27, -0.2, 0.26, -0.04, 0.24, 0.1, 0.12, 0.16, 0, 0.16, -0.12, 0.16, -0.24, 0.1, -0.26, -0.04, -0.27, -0.2, -0.14, -0.44, 0, -0.46));
                    foreach (int side in new[] { -1, 1 })
                    {
                        dc.DrawEllipse(Flat(0xFFE45C, on), null, new Point(side * 0.13, -0.14), 0.07, 0.085);
                        dc.DrawEllipse(Flat(0x101010, on), null, new Point(side * 0.13, -0.15), 0.022, 0.07);
                    }
                });
            }
        }

        // The One Ring: it turns around the word, the back half above and the near half below it; letters of fire run along the gold.
        // It is drawn behind the text and tall enough to hold it, so that neither the word nor its neighbors are ever covered.
        static void OneRing(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double end, double on)
        {
            double leave = 1 - Soft((t - end + 0.22) / 0.26); // gone before the next word takes its place
            if (leave <= 0.01) return;
            on *= leave;
            double come = Ease(C(t / 0.32)), wide = 1.25 - 0.25 * come + 0.12 * (1 - leave), rx = (w.Width / 2 + s * 0.42) * wide, ry = s * (1.2 + 0.04 * Math.Sin(t * 1.3)) * wide, high = s * 0.4, tilt = -3 + 2.5 * Math.Sin(t * 0.9);
            double heat = Soft((t - 0.12) / 0.35) * (0.85 + 0.15 * Math.Sin(t * 9) * Math.Sin(t * 5.3)), spin = t * 0.75;
            cy += s * 0.1;
            Func<double, double, Point> at = (a, v) => new Point(cx + Math.Cos(a) * rx * (1 - 0.015 * Math.Abs(v)), cy + Math.Sin(a) * ry + v * high / 2);
            Glow(dc, cx, cy, rx + s * 0.9, ry + s * 0.8, 0xFF7A1E, on * (0.2 + 0.2 * heat));
            dc.PushTransform(new RotateTransform(tilt, cx, cy));
            for (int half = 1; half >= 0; half--) // 1: the far half, seen from inside; 0: the near half
            {
                bool near = half == 0;
                double from = near ? 0 : Math.PI;
                const int n = 48;
                var band = new StreamGeometry(); var upper = new StreamGeometry(); var lower = new StreamGeometry();
                using (var c = band.Open()) using (var hi = upper.Open()) using (var lo = lower.Open())
                {
                    c.BeginFigure(at(from, -1), true, true); hi.BeginFigure(at(from, -0.78), false, false); lo.BeginFigure(at(from, 0.78), false, false);
                    for (int i = 1; i <= n; i++) { double a = from + Math.PI * i / n; c.LineTo(at(a, -1), true, true); hi.LineTo(at(a, -0.78), true, true); lo.LineTo(at(a, 0.78), true, true); }
                    for (int i = n; i >= 0; i--) c.LineTo(at(from + Math.PI * i / n, 1), true, true);
                }
                band.Freeze(); upper.Freeze(); lower.Freeze();
                var gold = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; // polished metal: light and dark patches that slide as it turns
                for (int i = 0; i <= 8; i++)
                {
                    double shine = 0.5 + 0.5 * Math.Sin(i * 1.7 + spin * 2.2);
                    int tone = near ? Mix(0xB9791C, 0xFFE39A, shine) : Mix(0x6E420E, 0xB9822A, shine);
                    gold.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(on)), (byte)(tone >> 16), (byte)(tone >> 8), (byte)tone), i / 8.0));
                }
                gold.Freeze();
                dc.DrawGeometry(gold, Round(0x4A2A06, on, s * 0.035), band);
                dc.DrawGeometry(null, Round(near ? 0xFFF1C2 : 0xE0AE52, on * 0.8, s * 0.026), upper);
                dc.DrawGeometry(null, Round(0x8A5510, on * 0.8, s * 0.026), lower);
                if (heat < 0.02) continue;
                Geometry script = Script(at, near, spin, Math.Max(16, (int)(Math.PI * (rx + ry) / (s * 0.3))));
                double seen = on * heat * (near ? 1 : 0.55);
                dc.DrawGeometry(null, Round(0xFF4A00, seen * 0.4, s * 0.075), script);
                dc.DrawGeometry(null, Round(near ? 0xB01E00 : 0xFFB04A, seen, s * 0.03), script);
            }
            dc.Pop();
            Emit(e, 8, 1.2, (i, p) => Dot(dc, cx + (Rnd(e.Seed, i, 0) - 0.5) * 2 * rx + Math.Sin(p * 8 + i) * s * 0.1, cy + ry * 0.8 - p * s * 1.9, s * (0.02 + 0.022 * Rnd(e.Seed, i, 2)) * (1 - 0.5 * p), 0xFFA040, Fade(p) * on));
        }

        // Invented flowing letters: slanted stems, double bows, long tails and marks above. at: point on the band by angle and height.
        static Geometry Script(Func<double, double, Point> at, bool near, double spin, int count)
        {
            double step = 2 * Math.PI / count;
            var g = new StreamGeometry();
            using (var c = g.Open())
                for (int i = 0; i < count; i++)
                {
                    double a0 = (i * step - spin) % (2 * Math.PI); if (a0 < 0) a0 += 2 * Math.PI;
                    if (near ? a0 > Math.PI - step || a0 < step * 0.1 : a0 < Math.PI + step * 0.1 || a0 > 2 * Math.PI - step) continue;
                    // The text reads from left to right on the near side, where the angle runs from right to left.
                    Func<double, double, Point> p = (h, v) => at(a0 + step * (0.95 - h + v * 0.16), v);
                    int look = (int)(Rnd(7, i, 0) * 5);
                    if (look == 4) // a curl
                    {
                        c.BeginFigure(p(0.82, -0.2), false, false);
                        c.BezierTo(p(0.55, -0.45), p(0.1, -0.2), p(0.18, 0.08), true, true);
                        c.BezierTo(p(0.26, 0.4), p(0.85, 0.34), p(0.78, 0.06), true, true);
                        c.BezierTo(p(0.72, -0.1), p(0.45, -0.06), p(0.48, 0.1), true, true);
                    }
                    else
                    {
                        c.BeginFigure(p(0.1, look == 1 ? -0.62 : -0.24), false, false); // the stem, reaching up or down
                        c.LineTo(p(0.12, look == 0 || look == 3 ? 0.64 : 0.26), true, true);
                        c.BeginFigure(p(0.12, 0), false, false);
                        c.BezierTo(p(0.2, -0.3), p(0.46, -0.34), p(0.48, 0), true, true);
                        c.LineTo(p(0.48, 0.26), true, true);
                        if (look < 3)
                        {
                            c.BeginFigure(p(0.48, 0), false, false);
                            c.BezierTo(p(0.56, -0.3), p(0.84, -0.34), p(0.84, 0), true, true);
                            c.BezierTo(p(0.84, 0.2), p(0.88, 0.3), p(1, 0.2), true, true);
                        }
                        else { c.BeginFigure(p(0.48, 0.26), false, false); c.BezierTo(p(0.7, 0.36), p(0.95, 0.1), p(0.98, -0.14), true, true); }
                    }
                    if (look == 1) continue;
                    double mark = Rnd(7, i, 1);
                    if (mark < 0.4) { c.BeginFigure(p(0.38, -0.46), false, false); c.LineTo(p(0.58, -0.62), true, true); }
                    else if (mark < 0.7) for (int k = 0; k < 3; k++) { c.BeginFigure(p(0.3 + k * 0.16, k == 1 ? -0.6 : -0.48), false, false); c.LineTo(p(0.32 + k * 0.16, k == 1 ? -0.6 : -0.48), true, true); }
                    else { c.BeginFigure(p(0.3, -0.5), false, false); c.BezierTo(p(0.38, -0.66), p(0.5, -0.4), p(0.62, -0.56), true, true); }
                }
            g.Freeze();
            return g;
        }
        // Superman: the word takes off with a red cape streaming behind it and breaks the sound barrier.
        static void Cape(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            const int Blue = 0x2F6BE0;
            double open = Ease(C(t / 0.45)), half = Math.Max(w.Width * 0.42, s * 0.8);
            Glow(dc, cx, cy, w.Width / 2 + s * 1.3, s * 1.6, on * 0.3);
            for (int i = 0; i < 2; i++) // shock rings of the start
            {
                double p = (t - 0.1 - i * 0.16) / 0.6;
                if (p > 0 && p < 1) dc.DrawEllipse(null, Line(0xFFFFFF, on * (1 - p) * 0.8, s * 0.08 * (1 - p) + 0.5), new Point(cx, w.Bottom - s * 0.1 + p * s * 0.5), half * (0.5 + 1.1 * Ease(p)), s * 0.34 * (0.5 + Ease(p)));
            }
            for (int i = 0; i < 9; i++) // air rushing past
            {
                double p = (t * (1.5 + 0.7 * Rnd(e.Seed, i, 0)) + Rnd(e.Seed, i, 1)) % 1, side = i % 2 == 0 ? 1 : -1, x = cx + side * (half + s * (0.35 + 0.85 * Rnd(e.Seed, i, 2)));
                dc.DrawLine(Round(i % 3 == 0 ? Blue : 0xE8474C, on * Fade(p) * 0.85, s * 0.045), new Point(x, w.Y - s * 1.1 + p * s * 2.6), new Point(x, w.Y - s * 1.1 + p * s * 2.6 + s * 0.42));
            }
            // The cape hangs from the word: the upper edge is fixed, the rest streams to one side in the wind.
            const int n = 28;
            half = Math.Max(s * 0.7, Math.Min(half, s * 1.5));
            double top = w.Bottom - s * 0.14, length = s * 1.05 * open; // below the letters, which stay easy to read
            Func<double, double, Point> at = (u, v) => new Point(cx + u * half * (0.72 + 0.5 * v * open) + s * (0.3 * v * v * open + Math.Sin(t * 4.2 + v * 3.2) * 0.12 * v), top + length * v * (1 - 0.16 * u * u + 0.1 * u) + Math.Sin(u * 5.5 + t * 6 - v * 2) * s * 0.1 * v - (1 - v) * s * 0.07 * (1 - u * u));
            var cloth = new StreamGeometry();
            using (var c = cloth.Open())
            {
                c.BeginFigure(at(-1, 0), true, true);
                for (int k = 1; k <= n; k++) c.LineTo(at(-1, k / (double)n), true, true);
                for (int k = 1; k <= n; k++) c.LineTo(at(-1 + 2.0 * k / n, 1), true, true);
                for (int k = n; k >= 0; k--) c.LineTo(at(1, k / (double)n), true, true);
                for (int k = n - 1; k > 0; k--) c.LineTo(at(-1 + 2.0 * k / n, 0), true, true);
            }
            cloth.Freeze();
            dc.DrawGeometry(Flat(0xD3262B, on), Round(0x4A060A, on, s * 0.05), cloth);
            for (int fold = 0; fold < 5; fold++) // soft folds: narrow at the shoulders, wider at the hem
            {
                double u = -0.72 + fold * 0.36 + 0.05 * Math.Sin(t * 3 + fold * 2);
                bool lit = fold % 2 == 1;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(at(u, 0.1), true, true);
                    for (int k = 1; k <= 14; k++) c.LineTo(at(u - 0.1 * k / 14, 0.1 + 0.87 * k / 14), true, true);
                    for (int k = 14; k >= 1; k--) c.LineTo(at(u + 0.1 * k / 14, 0.1 + 0.87 * k / 14), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(Flat(lit ? 0xEE5A55 : 0x971218, on * (lit ? 0.75 : 0.9)), null, g);
            }
            foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Flat(0xFFCB3A, on), Round(Ink0, on, s * 0.035), at(side * 0.97, 0.02), s * 0.1, s * 0.1); // clasps
            // A crest of our own above the word: red and gold, with a rising star.
            At(dc, cx, w.Y - s * 0.42, s * 1.3 * Math.Max(0.02, Pop(t - 0.15) * C((t - 0.1) / 0.1)), Math.Sin(t * 2) * 3, 1, () =>
            {
                dc.DrawGeometry(Flat(0xFFCB3A, on), Round(Ink0, on, 0.045), Poly(-0.38, -0.42, 0.38, -0.42, 0.58, -0.14, 0, 0.5, -0.58, -0.14));
                dc.DrawGeometry(Flat(0xD92A2E, on), null, Poly(-0.33, -0.34, 0.33, -0.34, 0.47, -0.13, 0, 0.38, -0.47, -0.13));
                dc.PushClip(Poly(-0.33, -0.34, 0.33, -0.34, 0.47, -0.13, 0, 0.38, -0.47, -0.13));
                foreach (int side in new[] { -1, 0, 1 }) dc.DrawGeometry(Flat(0xFFCB3A, on), null, Poly(side * 0.17 - 0.035, 0.4, side * 0.17 + 0.035, 0.4, side * 0.05 + 0.012, -0.05, side * 0.05 - 0.012, -0.05));
                dc.Pop();
                var star = new double[20];
                for (int k = 0; k < 10; k++) { double r = k % 2 == 0 ? 0.2 : 0.085, a = -Math.PI / 2 + k * Math.PI / 5; star[k * 2] = Math.Cos(a) * r; star[k * 2 + 1] = -0.11 + Math.Sin(a) * r; }
                dc.DrawGeometry(Flat(0xFFF0B8, on), Round(0x8E1016, on, 0.025), Poly(star));
            });
        }

        static readonly Geometry LaurelLeaf = Path(true, 0, 0, 0.16, -0.26, 0.6, -0.3, 1, 0, 0.6, 0.3, 0.16, 0.26, 0, 0);

        // Hero: a golden star lands above the word in a fan of light and a laurel wreath grows around it, leaf by leaf.
        static void Honor(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double land = t - 0.26, sy = w.Y - s * 0.38, open = Soft(land / 0.3), breath = 0.85 + 0.15 * Math.Sin(t * 3);
            Glow(dc, cx, cy - s * 0.3, w.Width / 2 + s * 1.4, s * 1.6, on * (0.2 + 0.2 * open));
            // The fan of light turns slowly behind the star.
            var beam = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, sy), GradientOrigin = new Point(cx, sy), RadiusX = s * 1.85, RadiusY = s * 1.85 };
            foreach (double r in new[] { 0, 0.5, 1 }) beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(120 * C(on * open) * (1 - r)), 0xFF, 0xE0, 0x8A), r));
            beam.Freeze();
            if (open > 0)
                for (int i = 0; i < 12; i++)
                {
                    double a = i * Math.PI / 6 + t * 0.22, half = 0.1, far = s * (i % 2 == 0 ? 1.85 : 1.45) * open * breath;
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx, sy), true, true);
                        c.LineTo(new Point(cx + Math.Cos(a - half) * far, sy + Math.Sin(a - half) * far), true, true);
                        c.LineTo(new Point(cx + Math.Cos(a + half) * far, sy + Math.Sin(a + half) * far), true, true);
                    }
                    g.Freeze();
                    dc.DrawGeometry(beam, null, g);
                }
            // The wreath: two branches start below the word and reach up beside it.
            double rx = w.Width / 2 + s * 0.52, ry = s * 0.98, oy = cy + s * 0.02;
            foreach (int side in new[] { -1, 1 })
            {
                int n = Math.Max(9, Math.Min(18, (int)(1.05 * (rx + ry) / (s * 0.24))));
                double grown = C((t - 0.15) / 0.65);
                Func<double, Point> at = v => { double a = Math.PI / 2 - side * (0.12 + 1.98 * v); return new Point(cx + Math.Cos(a) * rx, oy + Math.Sin(a) * ry); };
                var stem = new StreamGeometry();
                using (var c = stem.Open())
                {
                    c.BeginFigure(at(0), false, false);
                    for (int k = 1; k <= 24; k++) c.LineTo(at(grown * k / 24.0), true, true);
                }
                stem.Freeze();
                dc.DrawGeometry(null, Round(0x9A6A14, on, s * 0.045), stem);
                for (int k = 0; k <= n; k++)
                {
                    double v = k / (double)n, since = grown - v * 0.85, size = Pop(since * 1.6);
                    if (since <= 0) continue;
                    Point p = at(v), q = at(v + 0.02);
                    double way = Math.Atan2(q.Y - p.Y, q.X - p.X) * 180 / Math.PI, sway = Math.Sin(t * 2.2 + k * 0.7) * 3;
                    int gold = Mix(0xD9971F, 0xFFD667, 0.5 + 0.5 * Math.Sin(t * 2.6 - k * 0.55)); // a shine runs along the branch
                    foreach (int turn in k == n ? new[] { 0 } : new[] { -38, 38 })
                        At(dc, p.X, p.Y, s * 0.33 * size, way + turn + sway, 1, () => dc.DrawGeometry(Flat(turn * side > 0 ? gold : Mix(gold, 0x9A6A14, 0.25), on), Round(0x7A4E0C, on, 0.06), LaurelLeaf));
                }
            }
            // The landing: a ring of light and small stars flying off.
            double burst = C(land / 0.6);
            if (land > 0 && burst < 1)
            {
                dc.DrawEllipse(null, Line(0xFFF3C4, on * (1 - burst), s * 0.09 * (1 - burst) + 0.5), new Point(cx, sy), s * (0.4 + 1.5 * Ease(burst)), s * (0.4 + 1.1 * Ease(burst)));
                for (int k = 0; k < 9; k++)
                {
                    double a = -Math.PI * (0.02 + 0.96 * k / 8.0), far = s * (0.5 + (1.1 + 0.6 * Rnd(e.Seed, k, 4)) * Math.Sqrt(burst));
                    At(dc, cx + Math.Cos(a) * far * 1.25, sy + Math.Sin(a) * far * 0.8 + s * 0.6 * burst * burst, s * 0.2, burst * 240, 1, () => dc.DrawGeometry(Flat(k % 2 == 0 ? 0xFFE08A : 0xFFFFFF, on * (1 - burst * burst)), null, StarShape));
                }
            }
            // The star falls, spins once around itself and settles.
            double fall = C(t / 0.26), drop = (1 - fall * fall) * s * 1.9, squash = land > 0 ? 1 + 0.22 * Math.Exp(-land * 7) * Math.Cos(land * 22) : 1;
            var star = new double[20]; var core = new double[20];
            for (int k = 0; k < 10; k++)
            {
                double r = k % 2 == 0 ? 0.5 : 0.225, a = -Math.PI / 2 + k * Math.PI / 5;
                star[k * 2] = Math.Cos(a) * r; star[k * 2 + 1] = Math.Sin(a) * r;
                core[k * 2] = Math.Cos(a) * r * 0.62; core[k * 2 + 1] = Math.Sin(a) * r * 0.62;
            }
            At(dc, cx, sy - drop, s * 1.02 * squash * (0.6 + 0.4 * fall), (1 - fall) * -180 + Math.Sin(t * 2) * 4 * open, 1, () =>
            {
                dc.DrawGeometry(Flat(0xF2A922, on), Round(Ink0, on, 0.06), Poly(star));
                for (int k = 0; k < 5; k++) // each point has a bright and a dark side
                {
                    double a = -Math.PI / 2 + k * Math.PI * 2 / 5, b = a - Math.PI / 5;
                    dc.DrawGeometry(Flat(0xFFE79A, on), null, Poly(0, 0, Math.Cos(a) * 0.47, Math.Sin(a) * 0.47, Math.Cos(b) * 0.21, Math.Sin(b) * 0.21));
                }
                double flash = (t * 0.8 + 0.4) % 1.6;
                if (flash < 0.5 && open > 0) dc.DrawGeometry(Flat(0xFFFFFF, on * 0.7 * Math.Sin(flash / 0.5 * Math.PI)), null, Poly(core));
            });
        }

        // Hulk: two green fists take turns punching up through the ground and the word jumps with every blow.
        static void Smash(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            int skin = 0x67B545, light = 0x98DC6C, deep = 0x24521C;
            Glow(dc, cx, cy - s * 0.2, w.Width / 2 + s * 1.3, s * 1.5, on * 0.4);
            double beat = t % 0.75, p = C((beat - 0.12) / 0.5);
            int round = (int)(t / 0.75), side0 = round % 2 == 0 ? -1 : 1;
            foreach (int side in new[] { -1, 1 })
            {
                double x = cx + side * (w.Width / 2 + s * 0.85), ground = w.Bottom + s * 0.08;
                double since = side == side0 ? beat : beat + 0.75;
                if (side != side0 && round == 0) since = -1; // the second fist has not come out yet
                double up = since < 0 ? 0 : side == side0 ? Bounce(C(since / 0.2)) : round > 0 ? 1 - 0.3 * Ease(C((since - 0.75) / 0.5)) : 0;
                if (round > 1 && side == side0) up = 0.7 + 0.3 * up;
                if (side == side0 || round > 0) // cracks in the ground
                    for (int k = 0; k < 7; k++)
                    {
                        double a = (k - 3) * 0.42 + 0.2 * (Rnd(e.Seed, k, side + 1) - 0.5), far = s * (0.5 + 0.5 * Rnd(e.Seed, k, side + 3)) * Ease(C(t / 0.25));
                        Point o = new Point(x + Math.Sin(a) * s * 0.3, ground), m = new Point(x + Math.Sin(a) * far * 0.8 + s * 0.05, ground + Math.Cos(a) * far * 0.16 + s * 0.05), z = new Point(x + Math.Sin(a) * far * 1.35, ground + Math.Cos(a) * far * 0.3);
                        int crack = Scene.Bright ? Ink0 : Mix(Hue, 0x000000, 0.25); dc.DrawLine(Round(crack, on, s * 0.045), o, m); dc.DrawLine(Round(crack, on, s * 0.025), m, z);
                    }
                dc.PushClip(new RectangleGeometry(new Rect(x - s * 1.4, ground - s * 3.2, s * 2.8, s * 3.2)));
                At(dc, x, ground + s * 1.75 * (1 - up), s * 1.42, side * 5, side, () =>
                {
                    Pen edge = Round(deep, on, 0.045);
                    int shade = Mix(skin, deep, 0.35);
                    dc.DrawGeometry(Flat(skin, on), edge, Path(true, -0.4, 0.3, -0.42, 0.05, -0.36, -0.2, -0.3, -0.46, -0.1, -0.52, 0.12, -0.52, 0.3, -0.46, 0.38, -0.2, 0.44, 0.05, 0.42, 0.3, 0.14, 0.32, -0.14, 0.32, -0.4, 0.3)); // forearm
                    dc.DrawGeometry(Flat(shade, on), null, Path(true, 0.27, -0.44, 0.35, -0.2, 0.41, 0.05, 0.4, 0.28, 0.32, 0.28, 0.28, 0.28, 0.24, 0.28, 0.27, 0.05, 0.24, -0.2, 0.27, -0.44));
                    dc.DrawGeometry(null, Round(deep, on * 0.65, 0.028), Curve(-0.12, 0.02, -0.2, -0.1, -0.08, -0.2, -0.16, -0.36));
                    dc.DrawGeometry(null, Round(deep, on * 0.65, 0.028), Curve(-0.13, -0.15, -0.04, -0.2, 0.0, -0.26, 0.02, -0.34));
                    dc.DrawGeometry(Flat(0x6A3FA0, on), Round(0x2C1748, on, 0.045), Poly(-0.47, 0.3, -0.45, -0.1, -0.33, 0.0, -0.24, -0.13, -0.12, 0.01, 0.0, -0.1, 0.12, 0.02, 0.25, -0.12, 0.34, 0.01, 0.46, -0.08, 0.49, 0.3)); // torn sleeve
                    dc.DrawGeometry(Flat(skin, on), edge, Path(true, -0.4, -0.94, -0.2, -1.0, 0.2, -1.0, 0.42, -0.92, 0.5, -0.8, 0.48, -0.55, 0.38, -0.43, 0.2, -0.36, -0.2, -0.36, -0.36, -0.42, -0.5, -0.54, -0.5, -0.8, -0.4, -0.94)); // back of the fist
                    for (int k = 0; k < 4; k++) // curled fingers: knuckle, crease, shaded side
                    {
                        double fx = -0.45 + k * 0.225, drop = k == 0 ? 0.05 : k == 3 ? 0.07 : 0;
                        dc.DrawRoundedRectangle(Flat(skin, on), edge, new Rect(fx, -1.08 + drop, 0.225, 0.52 - drop), 0.1, 0.1);
                        dc.DrawLine(Round(shade, on, 0.035), new Point(fx + 0.175, -0.92 + drop), new Point(fx + 0.175, -0.68));
                        dc.DrawGeometry(null, Round(deep, on * 0.7, 0.025), Curve(fx + 0.05, -0.83 + drop, fx + 0.09, -0.8 + drop, fx + 0.13, -0.8 + drop, fx + 0.17, -0.83 + drop));
                        dc.DrawEllipse(Flat(light, on), null, new Point(fx + 0.1, -0.985 + drop), 0.055, 0.035);
                    }
                    dc.DrawGeometry(Flat(Mix(skin, light, 0.3), on), edge, Path(true, -0.5, -0.62, -0.42, -0.74, -0.2, -0.7, 0.08, -0.62, 0.22, -0.58, 0.22, -0.4, 0.08, -0.38, -0.12, -0.35, -0.34, -0.34, -0.44, -0.42, -0.54, -0.48, -0.54, -0.56, -0.5, -0.62)); // the thumb across them
                    dc.DrawGeometry(Flat(light, on), Round(deep, on * 0.6, 0.02), Path(true, 0.0, -0.58, 0.08, -0.57, 0.15, -0.55, 0.15, -0.49, 0.15, -0.44, 0.08, -0.43, 0.0, -0.44, -0.03, -0.49, -0.03, -0.54, 0.0, -0.58)); // its nail
                });
                dc.Pop();
                if (side == side0 && p > 0 && p < 1)
                {
                    for (int k = 0; k < 8; k++) // rubble
                    {
                        double go = (k - 3.5) * s * 0.36 * p, fly = s * (2.6 + 2.4 * Rnd(e.Seed + round, k, 6)) * p * (1 - p);
                        At(dc, x + go, ground - fly, s * (0.12 + 0.1 * Rnd(e.Seed, k, 7)), p * 300 * (k % 2 == 0 ? 1 : -1), 1, () => dc.DrawGeometry(Flat(k % 2 == 0 ? 0x7D7468 : 0x57504A, on * (1 - p * p)), null, Poly(-0.5, -0.1, -0.1, -0.5, 0.45, -0.25, 0.4, 0.3, -0.2, 0.45)));
                    }
                    for (int k = 0; k < 8; k++) // lines of the blow above the fist
                    {
                        double a = (k - 3.5) * 0.36 - Math.PI / 2;
                        dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.55), on * (1 - p), s * 0.055), new Point(x + Math.Cos(a) * s * (0.85 + 0.5 * p), ground - s * 1.05 + Math.Sin(a) * s * (0.75 + 0.5 * p)), new Point(x + Math.Cos(a) * s * (1.0 + 0.8 * p), ground - s * 1.05 + Math.Sin(a) * s * (0.9 + 0.8 * p)));
                    }
                }
            }
        }
    }
}