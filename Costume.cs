// What the character wears: the hat and stage light of its dance (see Nod.Dance), and costumes for certain artists.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static partial class Effects
    {
        const int Warmth = 0xFFE7AE;

        // A cone of light from above with a bright spot on the floor.
        internal static void Spotlight(DrawingContext dc, double cx, double top, double floor, double half, double s, double lit)
        {
            if (lit <= 0.01) return;
            Color c = Color.FromRgb((byte)(Warmth >> 16 & 255), (byte)(Warmth >> 8 & 255), (byte)(Warmth & 255));
            var beam = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            beam.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0));
            beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(58 * C(lit)), c.R, c.G, c.B), 0.55));
            beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(30 * C(lit)), c.R, c.G, c.B), 1));
            beam.Freeze();
            dc.DrawGeometry(beam, null, Poly(cx - s * 0.3, top, cx + s * 0.3, top, cx + half, floor, cx - half, floor));
            dc.DrawEllipse(Flat(Warmth, lit * 0.2), null, new Point(cx, floor), half, s * 0.17);
            dc.DrawEllipse(Flat(Warmth, lit * 0.18), null, new Point(cx, floor), half * 0.8, s * 0.11);
        }

        // x, y: the middle of the brim. gleam: 0-1 while a glint runs along the brim.
        internal static void Fedora(DrawingContext dc, double x, double y, double size, double turn, double tall, double gleam, double on)
        {
            if (on <= 0.01) return;
            const int Felt = 0x17161B, Sheen = 0x3E3C48, Edge = 0xC9C3B6, Band = 0xEDE8DC;
            double a = turn * Math.PI / 180;
            At(dc, x, y, size, turn, 1, () =>
            {
                dc.PushTransform(new ScaleTransform(1, tall));
                Pen rim = Round(Edge, on * 0.85, 0.022); // a light edge keeps the black hat visible on a dark wallpaper
                // crown with a pinched top
                Geometry crown = Path(true, -0.31, -0.06, -0.34, -0.2, -0.33, -0.38, -0.25, -0.47, -0.17, -0.54, -0.08, -0.47, 0.0, -0.46, 0.1, -0.45, 0.2, -0.52, 0.27, -0.42, 0.34, -0.33, 0.33, -0.18, 0.31, -0.06, 0.15, 0.0, -0.15, 0.0, -0.31, -0.06);
                dc.DrawGeometry(Flat(Felt, on), rim, crown);
                dc.PushClip(crown);
                dc.DrawGeometry(null, Round(Sheen, on * 0.9, 0.07), Path(false, -0.2, -0.2, -0.24, -0.3, -0.2, -0.4, -0.13, -0.44));
                dc.DrawGeometry(null, Round(Sheen, on * 0.7, 0.03), Path(false, -0.02, -0.44, 0.0, -0.38, 0.05, -0.34, 0.12, -0.33)); // the crease
                dc.DrawGeometry(null, Round(Band, on, 0.1), Path(false, -0.36, -0.14, -0.16, -0.06, 0.16, -0.06, 0.36, -0.14));
                dc.Pop();
                // brim, snapped down in front
                Geometry brim = Path(true, -0.6, -0.1, -0.44, -0.12, -0.36, -0.06, -0.26, -0.04, -0.1, 0.02, 0.12, 0.02, 0.28, -0.04, 0.4, -0.08, 0.52, -0.06, 0.66, 0.03, 0.5, 0.12, 0.2, 0.14, -0.04, 0.12, -0.3, 0.1, -0.54, 0.02, -0.6, -0.1);
                dc.DrawGeometry(Flat(Felt, on), rim, brim);
                dc.DrawGeometry(null, Round(Sheen, on, 0.028), Path(false, -0.38, 0.02, -0.16, 0.08, 0.2, 0.09, 0.5, 0.04));
                dc.Pop();
            });
            if (gleam <= 0 || gleam >= 1) return;
            double along = (gleam - 0.5) * size;
            Glint(dc, x + Math.Cos(a) * along, y + Math.Sin(a) * along, size * 0.18, on * Math.Sin(gleam * Math.PI));
        }

        // A small body for the character: black suit, white shirt and socks, one glittering glove. x, y: the shoes. grown: 0-1. steps: >0 while gliding backwards.
        internal static void Dancer(DrawingContext dc, double x, double y, double s, double grown, double steps, double lean)
        {
            if (grown <= 0.02) return;
            const int Cloth = 0x17161B, Fold = 0x45434F, Edge = 0xC9C3B6, White = 0xF6F3EA;
            double on = C(grown * 2);
            var place = new TransformGroup { Children = { new ScaleTransform(s, s * grown), new TranslateTransform(x, y) } };
            place.Freeze();
            dc.PushTransform(place);
            for (int leg = 0; leg < 2; leg++) // the flat foot slides back while the other one stands on its toes with a bent knee
            {
                double at = steps > 0 ? (steps + leg) % 2 : leg == 0 ? 0.9 : 0, reach = steps > 0 ? 0.32 : 0.11, fade = steps > 0 ? 1 : 0;
                bool flat = at < 1;
                double foot = steps > 0 ? (flat ? reach - 2 * reach * at : -reach + 2 * reach * (at - 1)) : leg == 0 ? -reach : reach;
                double heel = flat ? 0 : Math.Sin(Math.Min(1, (at - 1) * 1.3) * Math.PI) * 0.2 * fade + 0.03;
                double tilt = lean * Math.PI / 180, side = leg == 0 ? -0.1 : 0.1, hip = side * Math.Cos(tilt) + 0.8 * Math.Sin(tilt), top = side * Math.Sin(tilt) - 0.8 * Math.Cos(tilt); // the shoes stay flat on the floor
                double ankle = foot - 0.06, up = -0.12 - heel, knee = (hip + ankle) / 2 + 0.02 + heel * 0.9;
                Geometry limb = steps <= 0 ? Path(false, hip, top, hip, top, ankle, up - 0.17, ankle, up - 0.17) : Path(false, hip, top, hip * 0.8 + knee * 0.2, top * 0.85, knee, -0.62, knee, -0.48, knee, -0.38, ankle, -0.38, ankle, up - 0.17);
                dc.DrawGeometry(null, Round(Edge, on * 0.85, 0.25), limb);
                dc.DrawGeometry(null, Round(Cloth, on, 0.21), limb);
                dc.DrawGeometry(Flat(White, on), null, Poly(ankle - 0.075, up - 0.16, ankle + 0.075, up - 0.16, ankle + 0.075, up + 0.03, ankle - 0.075, up + 0.03));
                Geometry shoe = Path(true, ankle - 0.1, up + 0.01, ankle - 0.13, up + 0.08, ankle - 0.12, -heel, ankle - 0.08, -heel, ankle + 0.06, -heel * 0.5, foot + 0.12, 0, foot + 0.24, 0, foot + 0.3, -0.07, foot + 0.14, -0.1, ankle + 0.08, up + 0.01);
                dc.DrawGeometry(Flat(Cloth, on), Round(Edge, on * 0.85, 0.022), shoe);
            }
            dc.PushTransform(new RotateTransform(lean));
            double sway = steps > 0 ? Math.Sin(steps * Math.PI) * 0.12 : 0;
            Action<double, double> arm = (side, hand) =>
            {
                Geometry sleeve = Path(false, side * 0.3, -1.4, side * 0.46, -1.3, side * 0.5 + hand * 0.4, -1.1, side * 0.46 + hand, -0.92);
                dc.DrawGeometry(null, Round(Edge, on * 0.85, 0.215), sleeve);
                dc.DrawGeometry(null, Round(Cloth, on, 0.175), sleeve);
            };
            arm(-1, -sway);
            dc.DrawEllipse(Flat(0xE8C3A0, on), Round(Edge, on * 0.6, 0.015), new Point(-0.46 - sway, -0.8), 0.075, 0.085);
            // jacket, open over a white shirt
            Geometry coat = Path(true, -0.16, -1.56, -0.36, -1.54, -0.42, -1.44, -0.38, -1.3, -0.32, -1.1, -0.34, -0.9, -0.36, -0.7, -0.12, -0.66, 0.12, -0.66, 0.36, -0.7, 0.34, -0.9, 0.32, -1.1, 0.38, -1.3, 0.42, -1.44, 0.36, -1.54, 0.16, -1.56);
            dc.DrawGeometry(Flat(Cloth, on), Round(Edge, on * 0.85, 0.024), coat);
            dc.DrawGeometry(Flat(White, on), null, Poly(-0.13, -1.56, 0.13, -1.56, 0.03, -1.02, -0.03, -1.02));
            dc.DrawGeometry(Flat(Cloth, on), null, Poly(-0.035, -1.54, 0.035, -1.54, 0.045, -1.2, 0, -1.12, -0.045, -1.2));
            dc.DrawGeometry(null, Round(Fold, on, 0.022), Path(false, -0.15, -1.54, -0.2, -1.4, -0.12, -1.2, -0.03, -1.0, -0.03, -0.9, -0.03, -0.8, -0.03, -0.7));
            dc.DrawGeometry(null, Round(Fold, on, 0.022), Path(false, 0.15, -1.54, 0.2, -1.4, 0.12, -1.2, 0.03, -1.0));
            arm(1, sway);
            Point glove = new Point(0.46 + sway, -0.8);
            dc.DrawEllipse(Flat(White, on), Round(0xB9B4A8, on, 0.018), glove, 0.1, 0.115);
            Glint(dc, glove.X + 0.03, glove.Y - 0.03, 0.16, on * (0.5 + 0.5 * Math.Sin(steps * 5 + x * 0.1)));
            dc.Pop(); dc.Pop();
        }

        internal static double Ramp(double x) { return Soft(x); }

        // ---- Costumes. To add one: name the artist here (lowercase letters without accents) and draw it in Wear. ----

        static string costumeOf, costume = "";

        public static string CostumeOf(string artist)
        {
            artist = artist ?? "";
            if (artist == costumeOf) return costume;
            costumeOf = artist; costume = "";
            foreach (string one in Regex.Split(artist, "[,;&/]|\\b(?:feat|ft|ve|and|x)\\b\\.?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Concat(new[] { artist }))
                switch (LyricsService.Norm(LyricsService.CleanArtist(one)))
                {
                    case "manifest": costume = "blue hair"; break;
                    case "barismanco": costume = "moustache"; break;
                    case "michaeljackson": costume = "fedora"; break;
                }
            return costume;
        }

        // x, y: the middle of the head. front: on top of the face or behind it?
        internal static void Wear(DrawingContext dc, string what, bool front, double x, double y, double s)
        {
            if (what.Length == 0) return;
            dc.PushTransform(new MatrixTransform(s, 0, 0, s, x, y));
            if (what == "blue hair")
                if (front) Fringe(dc); else { Hair(dc, Night, 0x5F7CC8, 0x4F86EE, 2.0, 2.3, 0.95, 0, 1); Sides(dc); }
            if (what == "moustache")
                if (front) Parting(dc); else { Hair(dc, Brown, 0x9C8068, 0x8A6850, 1.62, 2.75, 1.12, 1, 1); Necklace(dc); }
            if (what == "fedora")
                if (front) Curl(dc); else Hair(dc, Raven, 0x8D8A99, 0x55525F, 1.2, 2.2, 0.5, 0.7, 0.5); // the hat covers the crown
            dc.Pop();
        }

        // From the roots to the ends, in units of the text size.
        static Brush Dye(double from, double to, params int[] colors)
        {
            var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, from), EndPoint = new Point(0, to) };
            for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(colors[i] >> 16), (byte)(colors[i] >> 8 & 255), (byte)(colors[i] & 255)), i / (colors.Length - 1.0)));
            b.Freeze();
            return b;
        }
        static readonly Brush Night = Dye(-1.6, 1.95, 0x101118, 0x12172A, 0x182C62, 0x2654B4, 0x3F7DE2), Brown = Dye(-1.6, 1.6, 0x1C120F, 0x33221A, 0x4E3528, 0x5E4232),
            Raven = Dye(-1.2, 1.1, 0x0B0A0F, 0x17161D, 0x24222C), FringeDye = Dye(-1.6, -0.25, 0x101118, 0x16203F, 0x234A9E, 0x3A74D8);

        // Long hair around the face, both halves alike. wide: how far it flares out. open: how high the forehead is. curl: 0 straight, 1 wavy with round ends.
        static void Hair(DrawingContext dc, Brush dye, int edge, int shine, double length, double wide, double open, double curl, double crown)
        {
            double[] outer = { 0, -1.66 * crown, 0.95, -1.76 * crown, 1.8, -1.45 * crown, 1.98, -0.7 * crown, 2.12 + curl * 0.15, -0.1, wide + curl * 0.32, length * 0.42, wide - curl * 0.12, length };
            double[] inner = { 0, -open, 0.65, -open + 0.02, 1.38, -0.28 - open * 0.3, 1.52, -0.05, 1.68, 0.3, 1.72 + curl * 0.1, length * 0.55, 1.42 - curl * 0.1, length * 0.92 };
            Func<double, int, double> mid = (q, k) => outer[k] + (inner[k] - outer[k]) * q;
            var all = new List<double>(outer);
            double px = outer[12], py = outer[13];
            const int Locks = 10;
            for (int k = 1; k <= Locks; k++) // ends in pointed locks of different lengths
            {
                double q = k / (double)Locks, nx = mid(q, 12), ny = mid(q, 13) + (k == Locks ? 0 : k % 2 == 1 ? -0.34 + 0.2 * curl : 0.1 * Math.Sin(k * 2.1) + curl * 0.1 * Math.Sin(q * Math.PI));
                all.AddRange(new[] { px + (nx - px) * 0.15, py + (ny - py) * 0.6, px + (nx - px) * 0.75, py + (ny - py) * 0.5, nx, ny });
                px = nx; py = ny;
            }
            for (int k = 5; k >= 0; k--) all.AddRange(new[] { inner[k * 2], inner[k * 2 + 1] });
            Geometry half = Path(true, all.ToArray());
            for (int pass = 0; pass < 2; pass++) // outlines first, then the fill of both halves, so that no seam shows in the middle
                for (int d = -1; d <= 1; d += 2)
                {
                    dc.PushTransform(new ScaleTransform(d, 1));
                    if (pass == 0) dc.DrawGeometry(null, Round(edge, 0.6, 0.045), half);
                    else
                    {
                        dc.DrawGeometry(dye, null, half);
                        dc.PushClip(half);
                        for (int k = 1; k < 22; k++) // strands
                        {
                            double q = k / 22.0, wave = curl * 0.09 * Math.Sin(k * 1.7);
                            var line = new double[14];
                            for (int m = 0; m < 14; m++) line[m] = mid(q, m);
                            line[0] = 0.02 * k; line[8] += wave; line[10] -= wave * 2; line[12] += 0.05 * Math.Sin(k * 2.3); line[13] -= 0.1 + 0.12 * Math.Abs(Math.Sin(k * 1.3));
                            bool lit = k % 3 == 0;
                            dc.DrawGeometry(null, Round(lit ? shine : 0x07070A, lit ? 0.5 : 0.33, lit ? 0.022 : 0.03), Path(false, line));
                        }
                        if (crown == 1) dc.DrawGeometry(null, Round(shine, 0.3, 0.13), Path(false, 0.4, -1.5, 0.95, -1.56, 1.5, -1.35, 1.74, -0.8)); // soft shine on the crown
                        if (crown == 1) dc.DrawGeometry(null, Round(0xFFFFFF, 0.22, 0.035), Path(false, 0.55, -1.52, 1.0, -1.54, 1.45, -1.34, 1.66, -0.95));
                        dc.Pop();
                    }
                    dc.Pop();
                }
        }

        static void Lock(DrawingContext dc, Brush dye, int edge, int shine, double x0, double y0, double x1, double y1, double x2, double y2, double w)
        {
            // from the root, bending through the second point, to a pointed end
            Geometry g = Path(true, x0 - w * 0.4, y0, x1 - w, y0 + (y1 - y0) * 0.5, x1 - w * 0.8, y1, x2, y2, x1 + w * 0.8, y1 + (y2 - y1) * 0.25, x1 + w, y0 + (y1 - y0) * 0.5, x0 + w * 0.4, y0);
            dc.DrawGeometry(dye, Round(edge, 0.5, 0.018), g);
            dc.DrawGeometry(null, Round(shine, 0.5, 0.02), Path(false, x0, y0 + 0.12, x1, y0 + (y1 - y0) * 0.5, x1 + w * 0.1, y1 - 0.05, x2, y2 - (y2 - y1) * 0.35));
        }

        // Longer locks at both sides of the face.
        static void Sides(DrawingContext dc)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                Lock(dc, Night, 0x5F7CC8, 0x4F86EE, d * 0.85, -1.55, d * 2.02, -0.2, d * 1.96, 1.15, 0.14);
                Lock(dc, FringeDye, 0x0C0E18, 0x5F96F2, d * 0.75, -1.58, d * 1.7, -0.75, d * 1.8, -0.12, 0.15);
            }
        }

        // Uneven straight bangs ending right above the eyes.
        static void Fringe(DrawingContext dc)
        {
            foreach (int k in new[] { -7, 7, -5, 5, -3, 3, -6, 6, -1, 1, -4, 4, -2, 2, 0 })
            {
                double tip = k * 0.185 + 0.05 * Math.Sin(k * 5.3 + 1), end = -0.33 - 0.13 * Math.Abs(Math.Sin(k * 2.7 + 0.6));
                Lock(dc, FringeDye, 0x0C0E18, 0x5F96F2, k * 0.085, -1.62, k * 0.19, -0.82, tip, end, 0.14 + 0.03 * Math.Sin(k * 3.1));
            }
        }

        // Two locks swept back from the parting.
        static void Parting(DrawingContext dc)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                Lock(dc, Brown, 0x120B08, 0x8A6850, d * 0.06, -1.6, d * 0.9, -1.22, d * 1.5, -0.5, 0.16);
                Lock(dc, Brown, 0x120B08, 0x8A6850, d * 0.25, -1.63, d * 1.35, -1.12, d * 1.72, 0.05, 0.13);
            }
        }

        // The lock that always escapes from under the hat.
        static void Curl(DrawingContext dc)
        {
            Geometry g = Path(false, 0.2, -0.5, 0.42, -0.42, 0.44, -0.3, 0.32, -0.26, 0.22, -0.23, 0.2, -0.13, 0.3, -0.12);
            dc.DrawGeometry(null, Round(0x8D8A99, 0.6, 0.085), g);
            dc.DrawGeometry(null, Round(0x121117, 1, 0.055), g);
        }

        // Thick brows over both eyes, and a moustache that follows the upper lip and runs down past the corners of the mouth.
        internal static void Lip(DrawingContext dc, double eyeL, double mouth, double eyeR, double y, double s, bool cross)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                dc.PushTransform(new MatrixTransform(d * s, 0, 0, s, d < 0 ? eyeL : eyeR, y - s * 0.36));
                double tilt = cross ? 0.12 : 0;
                Geometry brow = Path(true, -0.27, 0.06 + tilt, -0.2, -0.07 + tilt, 0.08, -0.13, 0.32, 0.05, 0.12, -0.02, -0.08, 0.02 + tilt, -0.25, 0.12 + tilt, -0.27, 0.1 + tilt, -0.28, 0.08 + tilt, -0.27, 0.06 + tilt);
                dc.DrawGeometry(Flat(0x2B1B14, 1), Round(0xA88A72, 0.7, 0.02), brow);
                dc.Pop();
            }
            Geometry half = Path(true, 0, -0.08, 0.1, -0.2, 0.32, -0.17, 0.48, -0.05, 0.64, 0.05, 0.7, 0.26, 0.64, 0.66, 0.58, 0.56, 0.55, 0.34, 0.42, 0.22, 0.3, 0.13, 0.14, 0.14, 0, 0.07, 0, 0.03, 0, -0.04, 0, -0.08);
            for (int pass = 0; pass < 2; pass++)
                for (int d = -1; d <= 1; d += 2)
                {
                    dc.PushTransform(new MatrixTransform(d * s, 0, 0, s, mouth, y + s * 0.29));
                    if (pass == 0) dc.DrawGeometry(null, Round(0xA88A72, 0.75, 0.045), half);
                    else
                    {
                        dc.DrawGeometry(Flat(0x2B1B14, 1), null, half);
                        dc.PushClip(half);
                        for (int k = 0; k < 5; k++) // hairs
                            dc.DrawGeometry(null, Round(k % 2 == 0 ? 0x8A6850 : 0x120B08, 0.7, 0.016), Path(false, 0.03, -0.09 + k * 0.035, 0.2, -0.16 + k * 0.05, 0.4, -0.06 + k * 0.05, 0.52 - k * 0.01, 0.12 + k * 0.04, 0.63 - k * 0.02, 0.26, 0.66 - k * 0.02, 0.4, 0.63 - k * 0.01, 0.6));
                        dc.Pop();
                    }
                    dc.Pop();
                }
        }

        // Beads with red stones.
        static void Necklace(DrawingContext dc)
        {
            for (int k = -7; k <= 7; k++)
            {
                double q = k / 7.0, px = q * 0.85, py = 1.4 - 0.42 * q * q;
                dc.DrawEllipse(Flat(k % 2 == 0 ? 0xD8D2C4 : 0x9A6A44, 1), Round(0x2A1C16, 0.6, 0.012), new Point(px, py), 0.05, 0.05);
            }
            dc.DrawEllipse(Flat(0xB81826, 1), Round(0xE6DDC8, 1, 0.045), new Point(0, 1.45), 0.14, 0.12);
            dc.DrawEllipse(Flat(0xB81826, 1), Round(0xE6DDC8, 1, 0.035), new Point(0, 1.69), 0.08, 0.09);
            dc.DrawEllipse(Flat(0xFFC0C0, 0.9), null, new Point(-0.045, 1.41), 0.035, 0.028);
        }
    }
}