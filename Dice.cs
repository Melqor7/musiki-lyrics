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

        // Nazar: a blue glass bead against the evil eye drops down on its cord and swings, small beads hang at both ends of the word, and rings of protection spread from it.
        static void Nazar(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double beadY = w.Y - s * 0.42, r = s * 0.44;
            Glow(dc, cx, beadY, s * 1.5, s * 1.3, on * 0.45);
            for (int k = 0; k < 3; k++) // rings of protection around the word
            {
                double p = t * 0.75 - 0.3 - k * 0.33;
                if (p < 0) continue;
                p %= 1;
                double grow = 0.35 + 0.85 * Ease(p);
                dc.DrawEllipse(null, Round(Mix(Hue, 0xFFFFFF, 0.35), on * Soft(p / 0.2) * (1 - Soft((p - 0.3) / 0.7)) * 0.6, s * (0.07 - 0.045 * p)), new Point(cx, cy - s * 0.1), (w.Width / 2 + s * 0.55) * grow, s * 1.05 * grow);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                double late = t - 0.18 - (side > 0 ? 0.08 : 0), x = cx + side * (w.Width / 2 + s * 0.3);
                Hang(dc, x, w.Y - s * 0.55, s * 0.62, s * 0.17, late, side * 1.3 + e.Seed, on, 0);
            }
            double look = 0.55 * Math.Sin(t * 1.9 + e.Seed) * Soft((t - 0.7) / 0.3); // the eye looks around, on guard
            Hang(dc, cx, beadY - s * 0.95, s * 0.95, r, t, e.Seed, on, look);
            for (int k = 0; k < 6; k++) // sparkles where the evil eye is turned away
            {
                double p = (t * 0.9 + Rnd(e.Seed, k, 7)) % 1, turn = k * Math.PI / 3 + Rnd(e.Seed, k, 8);
                Glint(dc, cx + Math.Cos(turn) * (w.Width / 2 + s * 0.55), cy - s * 0.1 + Math.Sin(turn) * s * 0.95, s * 0.17, on * Math.Pow(Math.Sin(p * Math.PI), 3) * Soft((t - 0.35) / 0.2));
            }
        }

        // A bead on a cord. x, y: where the cord is held.
        static void Hang(DrawingContext dc, double x, double y, double cord, double r, double t, double seed, double on, double look)
        {
            if (t <= 0) return;
            double fall = Bounce(C(t / 0.5)), swing = (16 * Math.Exp(-t * 1.1) + 4) * Math.Sin(t * 4.2 + seed) * Soft(t / 0.3), seen = on * Soft(t / 0.12);
            dc.PushTransform(new RotateTransform(swing, x, y));
            double by = y + cord * fall, top = by - r;
            dc.DrawLine(Round(0x173A8C, seen, r * 0.16), new Point(x, y), new Point(x, top - r * 0.2));
            dc.DrawLine(Round(0x7FB6FF, seen * 0.8, r * 0.05), new Point(x - r * 0.03, y), new Point(x - r * 0.03, top - r * 0.2));
            dc.DrawEllipse(null, Round(0xF2C14E, seen, r * 0.13), new Point(x, top - r * 0.06), r * 0.17, r * 0.17); // gold ring
            dc.DrawEllipse(Flat(0xF2C14E, seen), null, new Point(x, top - r * 0.36), r * 0.13, r * 0.13);
            var glass = new RadialGradientBrush { GradientOrigin = new Point(0.36, 0.3), Center = new Point(0.5, 0.5), RadiusX = 0.58, RadiusY = 0.58 };
            glass.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(seen)), 0x3F, 0x7C, 0xF5), 0));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(seen)), 0x14, 0x3F, 0xC0), 0.6));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(seen)), 0x0A, 0x1F, 0x78), 1));
            glass.Freeze();
            dc.DrawEllipse(glass, Round(0x9CC4FF, seen * 0.7, r * 0.05), new Point(x, by), r, r);
            double ex = x + look * r * 0.13;
            dc.DrawEllipse(Flat(0xF7FBFF, seen), null, new Point(x + look * r * 0.05, by), r * 0.66, r * 0.66);
            dc.DrawEllipse(Flat(0x5EC3F5, seen), null, new Point(ex, by), r * 0.44, r * 0.44);
            dc.DrawEllipse(Flat(0x0B1230, seen), null, new Point(ex + look * r * 0.06, by), r * 0.21, r * 0.21);
            dc.DrawEllipse(Flat(0xFFFFFF, seen * 0.9), null, new Point(ex - r * 0.1, by - r * 0.1), r * 0.06, r * 0.06);
            Geometry shine = Path(false, x - r * 0.8, by - r * 0.12, x - r * 0.74, by - r * 0.5, x - r * 0.45, by - r * 0.77, x - r * 0.1, by - r * 0.82);
            dc.DrawGeometry(null, Round(0xFFFFFF, seen * 0.65, r * 0.1), shine);
            dc.Pop();
        }

        // Voice: a waveform dances above the word like someone speaking, and sound travels away from both of its ends.
        static void Voice(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double y = w.Y - s * 0.3, half = Math.Max(w.Width / 2, s * 0.75) + s * 0.2, gap = s * 0.145;
            Glow(dc, cx, y, half + s * 0.9, s * 1.1, on * 0.3);
            int side = (int)(half / gap);
            double grow = Ease(C(t / 0.25)), syllable = 0.55 + 0.45 * Math.Abs(Math.Sin(t * 5.2 + e.Seed)); // louder and softer, as in speech
            for (int i = -side; i <= side; i++)
            {
                double far = Math.Abs(i) / (side + 1.0), open = C(grow * 1.4 - far * 0.4);
                double wave = 0.5 + 0.5 * Math.Sin(t * 15 - Math.Abs(i) * 0.95 + Rnd(e.Seed, i + 60, 0) * 2.4), other = 0.5 + 0.5 * Math.Sin(t * 8.3 + i * 1.7);
                double high = s * (0.045 + 0.4 * (1 - far * far) * syllable * (0.25 + 0.5 * wave + 0.25 * other)) * open;
                dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.55 * wave * (1 - far)), on * (1 - 0.5 * far), s * 0.075), new Point(cx + i * gap, y - high), new Point(cx + i * gap, y + high));
            }
            for (int k = 0; k < 4; k++) // sound waves, one after another
            {
                double p = (t * 1.15 - k * 0.25) % 1;
                if (p < 0 || t * 1.15 < k * 0.25) continue;
                double r = s * (0.3 + 0.62 * p), a = on * Soft(p / 0.15) * (1 - Soft((p - 0.35) / 0.65)) * 0.85, sweep = 0.72;
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    double x0 = cx + dir * (w.Width / 2 - s * 0.12);
                    var arc = new StreamGeometry();
                    using (var c = arc.Open())
                    {
                        c.BeginFigure(new Point(x0 + dir * r * Math.Cos(sweep), cy - r * Math.Sin(sweep)), false, false);
                        c.ArcTo(new Point(x0 + dir * r * Math.Cos(sweep), cy + r * Math.Sin(sweep)), new Size(r, r), 0, false, dir > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
                    }
                    arc.Freeze();
                    dc.DrawGeometry(null, Round(Hue, a, s * (0.075 - 0.035 * p)), arc);
                }
            }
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
