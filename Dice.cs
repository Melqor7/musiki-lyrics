using System;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static partial class Effects
    {
        // Dice: two red dice with hearts for pips are thrown in from both sides and end up stacked on the word. They are loaded: every face is a six.
        static void Dice(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const double Tilt = 0.5;
            double h = s * 0.33, floor = w.Y + s * 0.3, low = floor - h * 1.54, step = 2 * h * Math.Cos(Tilt);
            Glow(dc, cx, low - step / 2, s * 1.7, s * 1.5, on * 0.3);
            for (int k = 0; k < 2; k++)
            {
                double side = k == 0 ? -1 : 1, p = C((t - k * 0.16) / 0.42), left = 1 - p, since = t - k * 0.16 - 0.42;
                if (t < k * 0.16) continue;
                double fall = p / 0.68, up = p < 0.68 ? (1 - fall * fall) * s * 1.5 : 4 * (p - 0.68) / 0.32 * (1 - (p - 0.68) / 0.32) * s * 0.22;
                double x = cx + (k == 0 ? -0.1 : 0.08) * s + side * left * s * 1.9, y = low - k * step - up;
                double rock = since > 0 ? Math.Exp(-since * 5) * Math.Sin(since * 22) * 0.09 : 0;
                double roll = side * (left * left * 7 + rock), yaw = (k == 0 ? 0.52 : -0.62) + left * 4 + 0.07 * Math.Sin(t * 1.6 + k * 2);
                if (k == 0) dc.DrawEllipse(Flat(0x000000, on * 0.22 * p), null, new Point(x, floor - h * 0.2), h * 1.5, h * 0.32);
                Die(dc, x, y, h, yaw, roll, left * left * 5, Tilt, on * C((t - k * 0.16) / 0.08));
                if (since <= 0 || since >= 0.7) continue;
                for (int i = 0; i < 6; i++) // little hearts jump out where it lands
                {
                    double q = since / 0.7, a = Math.PI * (1.08 + 0.84 * (i + 0.5) / 6), far = s * (0.5 + 0.9 * Ease(q)) * (0.8 + 0.4 * Rnd(e.Seed, i, k));
                    int color = i % 2 == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.75);
                    At(dc, x + Math.Cos(a) * far, y + Math.Sin(a) * far * 0.8 + q * q * s * 0.5, s * 0.15 * (1 - 0.5 * q), (Rnd(e.Seed, i, 3) - 0.5) * 60, 1, () => dc.DrawGeometry(Flat(color, on * (1 - q)), null, Heart));
                }
            }
        }

        // One die as a real cube: turned in space, and only the faces toward the viewer are drawn. h: half of its edge.
        static void Die(DrawingContext dc, double x, double y, double h, double yaw, double roll, double tumble, double tilt, double on)
        {
            Func<Axis, Axis> turn = v =>
            {
                v = new Axis(v.X * Math.Cos(yaw) + v.Z * Math.Sin(yaw), v.Y, -v.X * Math.Sin(yaw) + v.Z * Math.Cos(yaw));
                v = new Axis(v.X * Math.Cos(roll) + v.Y * Math.Sin(roll), -v.X * Math.Sin(roll) + v.Y * Math.Cos(roll), v.Z);
                double a = tilt + tumble;
                return new Axis(v.X, v.Y * Math.Cos(a) - v.Z * Math.Sin(a), v.Y * Math.Sin(a) + v.Z * Math.Cos(a));
            };
            Axis ax = turn(new Axis(1, 0, 0)), ay = turn(new Axis(0, 1, 0)), az = turn(new Axis(0, 0, 1));
            const double Inner = 0.84; // the faces are drawn smaller with a round pen of the same color, which rounds the corners
            for (int pass = 0; pass < 2; pass++)
                for (int f = 0; f < 6; f++)
                {
                    Axis n = (f < 2 ? ax : f < 4 ? ay : az).Times(f % 2 == 0 ? 1 : -1), a = f < 2 ? az : ax, b = f / 2 == 1 ? az : ay.Times(-1);
                    if (n.Z <= 0.02) continue;
                    Func<double, double, double, Point> at = (i, j, k) => new Point(x + h * (n.X * k + a.X * i + b.X * j), y - h * (n.Y * k + a.Y * i + b.Y * j));
                    Point c0 = at(-Inner, -Inner, 0.97), c1 = at(Inner, -Inner, 0.97), c2 = at(Inner, Inner, 0.97), c3 = at(-Inner, Inner, 0.97);
                    Geometry face = Poly(c0.X, c0.Y, c1.X, c1.Y, c2.X, c2.Y, c3.X, c3.Y);
                    if (pass == 0) { dc.DrawGeometry(Flat(0x2A050B, on), Round(0x2A050B, on, h * 0.42), face); continue; }
                    double light = C(0.42 + 0.62 * (n.Y * 0.72 - n.X * 0.3 + n.Z * 0.3));
                    int red = light < 0.6 ? Mix(0x7A0E1E, 0xDE2338, light / 0.6) : Mix(0xDE2338, 0xFF6472, (light - 0.6) / 0.4 * 0.7);
                    dc.DrawGeometry(Flat(red, on), Round(red, on, h * 0.27), face);
                    dc.DrawLine(Round(Mix(red, 0xFFFFFF, 0.5), on * 0.55, h * 0.05), at(-Inner, -0.95, 1), at(Inner * 0.5, -0.95, 1)); // worn, shining edge
                    for (int k = 0; k < 6; k++)
                    {
                        Point o = at(k % 2 == 0 ? -0.42 : 0.42, (k / 2 - 1) * 0.58, 1);
                        const double Size = 0.5;
                        dc.PushTransform(new MatrixTransform(h * a.X * Size, -h * a.Y * Size, h * b.X * Size, -h * b.Y * Size, o.X, o.Y));
                        dc.DrawGeometry(Flat(Mix(0xFFF4E4, red, 0.22 * (1 - light)), on), null, Heart);
                        dc.Pop();
                    }
                }
        }

        struct Axis
        {
            public readonly double X, Y, Z;
            public Axis(double x, double y, double z) { X = x; Y = y; Z = z; }
            public Axis Times(double k) { return new Axis(X * k, Y * k, Z * k); }
        }

        // Snap: a gloved hand presses the middle finger on the thumb and snaps; sound lines fly off. It repeats while the word is held.
        static void Snap(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            const double Press = 0.2, Round1 = 0.85;
            int times = t < Press ? 0 : (int)((t - Press) / Round1);
            double since = t - Press - times * Round1, back = Soft((since - 0.45) / 0.3); // after the snap the finger returns for the next one
            double k = since < 0 ? 0 : C(since / 0.05) * (1 - back), hit = since < 0 ? 0 : Math.Exp(-since * 9);
            double size = s * 1.35 * Pop(t), x = cx + s * 0.1, y = w.Y - s * 0.42 - hit * s * 0.06;
            Glow(dc, cx, y, s * 1.7, s * 1.4, on * (0.22 + 0.4 * hit));
            Point burst = new Point(x - size * 0.27, y - size * 0.2);
            if (since >= 0 && since < 0.4)
            {
                double p = since / 0.4, a = on * (1 - p);
                dc.DrawEllipse(null, Round(Hue, a * 0.7, s * 0.05 * (1 - p) + 0.5), burst, s * (0.15 + 0.85 * Math.Sqrt(p)), s * (0.15 + 0.85 * Math.Sqrt(p)));
                for (int i = 0; i < 7; i++)
                {
                    double angle = Math.PI * (0.8 + i * 0.145), near = s * (0.22 + 0.45 * Math.Sqrt(p)), far = near + s * (i % 2 == 0 ? 0.3 : 0.18) * (1 - p * 0.6);
                    dc.DrawLine(Round(i % 2 == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.6), a, s * 0.065), new Point(burst.X + Math.Cos(angle) * near, burst.Y + Math.Sin(angle) * near), new Point(burst.X + Math.Cos(angle) * far, burst.Y + Math.Sin(angle) * far));
                }
            }
            At(dc, x, y, size, -6 + 9 * k - 4 * (1 - C(t / Press)), 1, () =>
            {
                Func<double, double, double> to = (from, end) => from + (end - from) * k;
                double[][] parts = // width, then the joints from the knuckle to the tip
                {
                    new[] { 0.19, 0.33, 0.08, 0.38, 0.2, 0.22, 0.25 }, // little finger, folded
                    new[] { 0.2, 0.26, -0.03, 0.3, 0.13, 0.12, 0.19 }, // ring finger, folded
                    new[] { 0.31, 0.03, 0.1, 0.22, 0.08, 0.24, 0.24, 0.19, 0.42, 0.13, 0.42, 0.05, 0.25 }, // palm and wrist
                    new[] { 0.2, 0.2, -0.02, to(0.13, 0.17), to(-0.32, -0.33), to(0.0, 0.08), to(-0.5, -0.58) }, // forefinger
                    new[] { 0.2, 0.09, 0.02, to(-0.08, 0.0), to(-0.27, -0.12), to(-0.27, 0.0), to(-0.17, 0.16) }, // middle finger: from the thumb down to the palm
                    new[] { 0.21, 0.0, 0.24, to(-0.2, -0.22), to(0.13, 0.1), to(-0.28, -0.37), to(-0.05, -0.1) }, // thumb
                };
                int glove = Mix(Hue, 0xFFFFFF, 0.92), line = 0x2A2230;
                for (int f = 0; f < parts.Length; f++)
                {
                    double[] part = parts[f];
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(part[1], part[2]), f == 2, f == 2);
                        if (f == 2 || f < 2) for (int i = 3; i < part.Length; i += 2) c.LineTo(new Point(part[i], part[i + 1]), true, true);
                        else c.QuadraticBezierTo(new Point(part[3], part[4]), new Point(part[5], part[6]), true, true); // softly bent
                    }
                    g.Freeze();
                    dc.DrawGeometry(null, Round(line, on, part[0] + 0.06), g);
                    dc.DrawGeometry(f == 2 ? Flat(glove, on) : null, Round(glove, on, part[0]), g);
                    if (f > 2) dc.DrawEllipse(Flat(glove, on), null, new Point(part[1] + (f == 5 ? 0.04 : 0), part[2] + (f == 5 ? 0 : 0.05)), part[0] * 0.5 + 0.02, part[0] * 0.5 + 0.02); // the finger grows out of the palm, without a line between them
                }
                dc.DrawRoundedRectangle(Flat(Hue, on), Round(line, on, 0.03), new Rect(-0.05, 0.47, 0.42, 0.16), 0.07, 0.07); // cuff
            });
        }

        // Message: a chat on a phone. Someone is typing, the text arrives, and a heart is sent back with two check marks.
        static void Chat(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            Glow(dc, cx, w.Y - s * 0.4, s * 1.9, s * 1.2, on * 0.3);
            double bob = Math.Sin(t * 2.2) * s * 0.02;
            int paper = Mix(Hue, 0xFFFFFF, 0.88), ink = Mix(Hue, 0x101828, 0.72);
            At(dc, cx - s * 0.42, w.Y - s * 0.74 + bob, s * Pop(t), 0, 1, () =>
            {
                double a = on * C(t / 0.08);
                dc.DrawGeometry(Flat(paper, a), null, Poly(-0.62, 0.02, -0.8, 0.34, -0.36, 0.22));
                dc.DrawRoundedRectangle(Flat(paper, a), null, new Rect(-0.68, -0.27, 1.36, 0.54), 0.24, 0.24);
                double read = Soft((t - 0.42) / 0.14);
                for (int i = 0; i < 3 && read < 1; i++) Dot(dc, -0.24 + i * 0.24, -Math.Max(0, Math.Sin(t * 13 - i * 0.9)) * 0.09, 0.066, ink, a * (1 - read) * 0.85);
                if (read <= 0) return;
                dc.DrawLine(Round(ink, a * read * 0.8, 0.075), new Point(-0.46, -0.09), new Point(-0.46 + 0.92 * read, -0.09));
                dc.DrawLine(Round(ink, a * read * 0.8, 0.075), new Point(-0.46, 0.1), new Point(-0.46 + 0.56 * read, 0.1));
            });
            double sent = t - 0.3;
            if (sent <= 0) return;
            At(dc, cx + s * 0.62, w.Y - s * 0.1 - bob, s * Pop(sent), 0, 1, () =>
            {
                double a = on * C(sent / 0.08);
                dc.DrawGeometry(Flat(Hue, a), null, Poly(0.42, 0.02, 0.62, 0.34, 0.18, 0.22));
                dc.DrawRoundedRectangle(Flat(Hue, a), null, new Rect(-0.5, -0.26, 1.0, 0.52), 0.24, 0.24);
                At(dc, -0.18, 0.01, 0.34 * (1 + 0.12 * Math.Sin(sent * 9)), 0, 1, () => dc.DrawGeometry(Flat(0xFFFFFF, a), null, Heart));
                double seen = C((sent - 0.2) / 0.12);
                for (int i = 0; i < 2 && seen > 0; i++)
                {
                    double x = 0.1 + i * 0.11;
                    Pen tick = Round(0xFFFFFF, a * seen, 0.045);
                    dc.DrawLine(tick, new Point(x, 0.04), new Point(x + 0.07, 0.11));
                    dc.DrawLine(tick, new Point(x + 0.07, 0.11), new Point(x + 0.21, -0.07));
                }
            });
        }
    }
}
