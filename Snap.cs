using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static partial class Effects
    {
        // Finger snap, seen from the thumb's side. Every finger is given by its joints (knuckle, two joints, tip) and gets thinner toward the tip.
        // Press: the thumb pushes against the middle finger. Slip: the middle finger has just come off the thumb. Slap: it has hit the base of the thumb.
        static readonly double[]
            IndexPress = { 322, 124, 205, 172, 146, 222, 100, 284 }, IndexSlap = { 322, 124, 212, 128, 142, 140, 74, 168 },
            MiddlePress = { 328, 152, 236, 212, 190, 292, 160, 366 }, MiddleSlip = { 328, 152, 232, 206, 212, 306, 240, 392 }, MiddleSlap = { 328, 152, 242, 200, 258, 286, 342, 322 },
            ThumbPress = { 424, 284, 346, 300, 278, 322, 206, 338 }, ThumbSlap = { 424, 284, 348, 276, 276, 254, 204, 222 },
            RingFold = { 338, 172, 262, 226, 264, 296, 330, 318 }, LittleFold = { 346, 194, 288, 246, 294, 300, 344, 312 };
        static readonly double[] IndexThick = { 34, 28, 24, 19 }, MiddleThick = { 33, 28, 24, 19 }, ThumbThick = { 46, 36, 30, 23 }, FoldThick = { 30, 27, 24, 20 };
        static readonly Geometry PalmShape = Path(true, 300, 104, 340, 74, 384, 104, 420, 140, 462, 178, 500, 200, 556, 224, 566, 262, 552, 312, 532, 330, 498, 330, 470, 334, 430, 352, 386, 344, 344, 330, 316, 290, 322, 236, 306, 196, 288, 158, 282, 122, 300, 104);

        static double[] Between(double[] a, double[] b, double k)
        {
            var r = new double[a.Length];
            for (int i = 0; i < r.Length; i++) r[i] = a[i] + (b[i] - a[i]) * k;
            return r;
        }

        // The outline of a finger along its joints; the joints are bent, not sharp.
        static Geometry Limb(double[] at, double[] thick)
        {
            var mid = new List<Point>(); var wide = new List<double>();
            Func<int, Point> joint = i => new Point(at[i * 2], at[i * 2 + 1]);
            Func<Point, Point, double, Point> on = (a, b, k) => new Point(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k);
            const double Bend = 0.36;
            mid.Add(joint(0)); wide.Add(thick[0]);
            for (int i = 1; i < 3; i++)
            {
                Point a = on(joint(i), joint(i - 1), Bend), b = on(joint(i), joint(i + 1), Bend);
                double ta = thick[i] + (thick[i - 1] - thick[i]) * Bend, tb = thick[i] + (thick[i + 1] - thick[i]) * Bend;
                for (int k = 0; k <= 6; k++) { double u = k / 6.0; mid.Add(on(on(a, joint(i), u), on(joint(i), b, u), u)); wide.Add(ta + (tb - ta) * u); }
            }
            mid.Add(joint(3)); wide.Add(thick[3]);
            int n = mid.Count;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var c = g.Open())
            {
                var left = new Point[n]; var right = new Point[n];
                for (int i = 0; i < n; i++)
                {
                    Vector way = mid[Math.Min(n - 1, i + 1)] - mid[Math.Max(0, i - 1)]; way.Normalize();
                    left[i] = new Point(mid[i].X + way.Y * wide[i], mid[i].Y - way.X * wide[i]);
                    right[i] = new Point(mid[i].X - way.Y * wide[i], mid[i].Y + way.X * wide[i]);
                }
                c.BeginFigure(left[0], true, true);
                for (int i = 1; i < n; i++) c.LineTo(left[i], true, true);
                c.ArcTo(right[n - 1], new Size(wide[n - 1], wide[n - 1]), 0, false, SweepDirection.Clockwise, true, true);
                for (int i = n - 2; i >= 0; i--) c.LineTo(right[i], true, true);
                c.ArcTo(left[0], new Size(wide[0], wide[0]), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }

        // Colored with a soft shadow along the lower right edge.
        static void Skin(DrawingContext dc, Geometry g, int light, int dark)
        {
            dc.DrawGeometry(Flat(dark, 1), null, g);
            dc.PushClip(g);
            dc.PushTransform(new TranslateTransform(-6, -9));
            dc.DrawGeometry(Flat(light, 1), null, g);
            dc.Pop(); dc.Pop();
        }

        static void Snap(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            const double Press = 0.24, Every = 1.0;
            int times = t < Press ? 0 : (int)((t - Press) / Every);
            double since = t - Press - times * Every; // time from the last snap
            double back = Soft((since - 0.5) / 0.24), squeeze = since < 0 ? Soft(t / Press) : Soft((since - 0.74) / 0.24);
            double k = since < 0 ? 0 : Soft(since / 0.1) * (1 - back), spring = since < 0 ? 0 : (1 - back) * (1 - Math.Exp(-since * 16) * Math.Cos(since * 34));
            double hit = since < 0 ? 0 : Math.Exp(-since * 10), scale = s / 268 * Pop(t), x = cx + s * 0.06, y = w.Y - s * 0.5;

            Glow(dc, cx, y, s * 1.8, s * 1.5, on * (0.2 + 0.45 * hit));
            double turn = 34 + 9 * spring - 5 * squeeze * (1 - k), angle = turn * Math.PI / 180;
            Func<double, double, Point> place = (px, py) => new Point(x + ((px - 330) * Math.Cos(angle) - (py - 236) * Math.Sin(angle)) * scale, y + ((px - 330) * Math.Sin(angle) + (py - 236) * Math.Cos(angle)) * scale);
            if (since >= 0 && since < 0.42) // the sound: short lines away from where the finger slipped, and a ring
            {
                Point from = place(176, 330);
                double p = since / 0.42, a = on * (1 - p), open = 1 - (1 - p) * (1 - p), way = Math.PI + angle - 0.55;
                dc.DrawEllipse(null, Round(Hue, a * 0.5, s * 0.04 * (1 - p) + 0.5), from, s * (0.1 + 0.62 * open), s * (0.1 + 0.62 * open));
                for (int i = 0; i < 7; i++)
                {
                    double at = way + (i - 3) * 0.36, near = s * (0.2 + 0.34 * open), far = near + s * (i % 2 == 0 ? 0.32 : 0.19) * (1 - 0.7 * p);
                    dc.DrawLine(Round(i % 2 == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.6), a, s * 0.065), new Point(from.X + Math.Cos(at) * near, from.Y + Math.Sin(at) * near), new Point(from.X + Math.Cos(at) * far, from.Y + Math.Sin(at) * far));
                }
            }

            int skin = 0xFFCB4C, shade = 0xE9A02B, line = 0x5A3410;
            double[] middle = k < 0.5 ? Between(MiddlePress, MiddleSlip, k * 2) : Between(MiddleSlip, MiddleSlap, k * 2 - 1);
            double[] index = Between(IndexPress, IndexSlap, spring), thumb = Between(ThumbPress, ThumbSlap, k);
            double push = 5 * squeeze * (1 - k); // the thumb presses, the middle finger gives way a little
            thumb[5] += push; thumb[6] -= push; middle[4] -= push; middle[6] -= push * 1.4;
            Geometry little = Limb(LittleFold, FoldThick), ring = Limb(RingFold, FoldThick), mid = Limb(middle, MiddleThick), fore = Limb(index, IndexThick), pad = Limb(thumb, ThumbThick);
            Pen edge = Round(line, 1, 15);

            dc.PushOpacity(C(on)); // fades as one piece, so that what lies behind does not show through
            dc.PushTransform(new MatrixTransform(Math.Cos(angle) * scale, Math.Sin(angle) * scale, -Math.Sin(angle) * scale, Math.Cos(angle) * scale, x - (330 * Math.Cos(angle) - 236 * Math.Sin(angle)) * scale, y - (330 * Math.Sin(angle) + 236 * Math.Cos(angle)) * scale));
            dc.DrawGeometry(Flat(line, 1), edge, little); Skin(dc, little, Mix(shade, line, 0.3), Mix(shade, line, 0.45));
            dc.DrawGeometry(Flat(line, 1), edge, ring); Skin(dc, ring, Mix(shade, line, 0.12), Mix(shade, line, 0.3));
            if (since > 0 && since < 0.16) // blur of the finger that has just passed
            {
                var trail = new StreamGeometry();
                using (var c = trail.Open()) { c.BeginFigure(new Point(150, 372), true, true); c.QuadraticBezierTo(new Point(226, 452), new Point(338, 350), true, true); c.QuadraticBezierTo(new Point(236, 404), new Point(176, 340), true, true); }
                trail.Freeze();
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.55), 0.75 * (1 - since / 0.16)), null, trail);
            }
            dc.DrawGeometry(Flat(line, 1), edge, mid); Skin(dc, mid, Mix(skin, shade, 0.45), Mix(shade, line, 0.12));
            dc.DrawGeometry(Flat(line, 1), edge, PalmShape); dc.DrawGeometry(Flat(line, 1), edge, fore); // the hand and the forefinger are one piece
            Skin(dc, PalmShape, skin, shade); Skin(dc, fore, skin, shade);
            dc.DrawEllipse(Flat(skin, 1), null, new Point(330, 128), 34, 34);
            dc.DrawGeometry(Flat(line, 1), edge, pad); Skin(dc, pad, skin, shade);
            dc.DrawEllipse(Flat(skin, 1), null, new Point(428, 280), 52, 50);
            // thumbnail
            Vector tip = new Vector(thumb[6] - thumb[4], thumb[7] - thumb[5]); tip.Normalize();
            dc.PushTransform(new MatrixTransform(tip.X, tip.Y, -tip.Y, tip.X, thumb[6] - tip.X * 2 - tip.Y * 3, thumb[7] - tip.Y * 2 + tip.X * 3));
            dc.DrawRoundedRectangle(Flat(Mix(skin, 0xFFFFFF, 0.62), 1), Round(shade, 1, 4), new Rect(-17, -13, 32, 24), 12, 12);
            dc.Pop();
            Pen crease = Round(Mix(shade, line, 0.35), 0.8, 5); // folds over the bent joints
            Fold(dc, crease, index, 1, 28); Fold(dc, crease, thumb, 2, 30);
            // sleeve
            dc.DrawGeometry(Flat(Hue, 1), edge, Poly(536, 196, 594, 212, 578, 352, 520, 340));
            dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.55), 1, 9), new Point(552, 214), new Point(538, 328));
            dc.Pop(); dc.Pop();
        }

        static void Fold(DrawingContext dc, Pen pen, double[] at, int joint, double thick)
        {
            Vector way = new Vector(at[joint * 2 + 2] - at[joint * 2 - 2], at[joint * 2 + 3] - at[joint * 2 - 1]); way.Normalize();
            for (int i = -1; i <= 1; i += 2)
            {
                double x = at[joint * 2] + way.X * i * 6, y = at[joint * 2 + 1] + way.Y * i * 6;
                dc.DrawLine(pen, new Point(x + way.Y * thick * -0.75, y - way.X * thick * -0.75), new Point(x + way.Y * thick * -0.2, y - way.X * thick * -0.2));
            }
        }
    }
}
