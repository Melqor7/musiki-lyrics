// The overall flow of the lyrics: the text does not run on a straight line but along a path such as a wave, an arc or a slope.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    // What changes at random with every word; each can be turned on by itself.
    public static class Chance
    {
        public const int Font = 1, Size = 2, Flow = 4, Color = 8, Rim = 16, RimColor = 32, All = 63, Turn = 64; // Turn: part of the motion; which lines come around a corner
        public static int Set; // one bit each
        public static bool Has(int what) { return (Set & what) != 0; }

        public static readonly double[] Sizes = { 1, 0.82, 1.2, 0.9, 1.1 };
        // Outlines that stay readable, alone or together.
        public static readonly int[] Rims = { 1 << Outline.Line, 1 << Outline.Hollow, 1 << Outline.Neon, 1 << Outline.Solid, 1 << Outline.Echo, 1 << Outline.Marker, 1 << Outline.Line | 1 << Outline.Echo, 1 << Outline.Hollow | 1 << Outline.Solid };
        // The first ones bend a single word; the last two also place the words, so they are only for word by word.
        public static readonly int[] Flows = { MusikiLyrics.Flows.Straight, MusikiLyrics.Flows.Wave, MusikiLyrics.Flows.Arc, MusikiLyrics.Flows.Hop, MusikiLyrics.Flows.Hill, MusikiLyrics.Flows.Lens, MusikiLyrics.Flows.Float, MusikiLyrics.Flows.Elastic, MusikiLyrics.Flows.Drum, MusikiLyrics.Flows.Depth };
        public const int Shapes = 8;
    }

    // Random choices for the words of a song. A word always gets the same ones, so seeking does not change them,
    // and never the same one as the word before it.
    public class Dice
    {
        string song;
        readonly Dictionary<int, List<int>> rolled = new Dictionary<int, List<int>>();
        readonly Dictionary<int, Random> hands = new Dictionary<int, Random>();

        public int Roll(string of, int what, int k, int count)
        {
            if (of != song) { song = of; rolled.Clear(); hands.Clear(); }
            int key = what * 100 + count;
            List<int> list;
            if (!rolled.TryGetValue(key, out list))
            {
                rolled[key] = list = new List<int>();
                hands[key] = new Random(Moves.Pick(of, 1000003) ^ key * 7919);
            }
            while (list.Count <= k) list.Add(list.Count == 0 ? hands[key].Next(count) : (list[list.Count - 1] + 1 + hands[key].Next(count - 1)) % count);
            return list[Math.Max(0, k)];
        }
    }

    // Outlines of the letters: work with every flow, and several can be chosen at once.
    public static class Outline
    {
        public const int None = 0, Line = 1, Hollow = 2, Neon = 3, Solid = 4, Echo = 5, Marker = 6, Count = 7;
        public static int Set, Own = -1; // Set: the chosen kinds, one bit each. Own: the chosen color; -1: automatic
        public static double Thick = 1;
        public static bool Any { get { return Set != 0; } }
        public static bool Has(int kind) { return (Set >> kind & 1) != 0; }

        // Automatic color: if the word has its own color (a word with an effect), the outline takes a shade of it; each kind gets its own shade so that they stay distinct when combined.
        // word: sung color of the word.
        public static int ColorOf(int kind, int word)
        {
            if (Own >= 0) return Own;
            bool special = word != Scene.Sung;
            int away = Scene.Light(Scene.Edge) > 0.4 ? 0xFFFFFF : 0x000000; // direction away from the text color
            if (kind == Line) return special ? Effects.Mix(word, away, 0.68) : Scene.Edge;
            if (kind == Hollow) return special ? Effects.Mix(word, Scene.Rest, 0.45) : Scene.Rest;
            if (kind == Solid) return Effects.Mix(word, 0x000000, 0.42);
            if (kind == Echo) return Effects.Mix(word, Scene.Rest, 0.5);
            return word; // neon and highlighter
        }

        // Color shown in the settings: that of the first chosen kind.
        public static int Color
        {
            get
            {
                for (int k = 1; k < Count; k++) if (Has(k)) return ColorOf(k, Scene.Sung);
                return ColorOf(Line, Scene.Sung);
            }
        }
    }

    public static class Flows
    {
        public const int Mixed = -1, Straight = 0, Wave = 1, Arc = 2, Hop = 3, Hill = 4, Lens = 5, Float = 6, Drum = 7, Depth = 8, Corner = 9, Marker = 10, Echo = 11, Elastic = 12, Count = 13, Swell = 100, Ripple = 101; // the last two cannot be chosen. Swell: letters of a held word swell one after another. Ripple: the wave traveling along the line

        // The flow chosen for a song; the same song always gets the same one.
        public static int For(int choice, string song) { if (choice != Mixed) return choice; int k = 1 + Moves.Pick(song, Count - 3); return k >= Marker ? k + 2 : k; } // highlighter and echo are outlines now, no longer flows

        public const double Stretch = 0.22; // how far a stretching word opens to both sides, in units of text size
        public static bool Stacked(int kind) { return kind == Drum || kind == Depth; } // words come on top of each other, not side by side
        public static bool Bends(int kind) { return kind != Straight && kind != Corner && !Stacked(kind); }

        // Place of a word in the stacked layout. step: its order relative to the sung word (-1 previous, 1 next).
        // The drum and depth ideas come from wheel.rs and cuts.rs in digit (github.com/altugcetin/digit, MIT).
        public static void Slot(int kind, int step, out double y, out double wide, out double high, out double seen)
        {
            int far = Math.Min(3, Math.Abs(step)), side = Math.Sign(step);
            if (kind == Drum)
            {
                // Rotating drum: comes from below and turns away over the top; flattens with distance.
                y = side * new[] { 0, 1.02, 1.62, 1.86 }[far];
                wide = new[] { 1.2, 0.8, 0.64, 0.56 }[far]; high = new[] { 1.2, 0.58, 0.27, 0.05 }[far]; seen = new[] { 1, 0.45, 0.2, 0 }[far];
                return;
            }
            // Depth: arrives small from afar, comes close when sung, then passes us while growing.
            y = step > 0 ? new[] { 0, 0.98, 1.42, 1.62 }[far] : step < 0 ? -0.5 : 0;
            wide = high = step > 0 ? new[] { 0, 0.5, 0.28, 0.12 }[far] : step < 0 ? 2.3 : 1.2;
            seen = step == 0 ? 1 : step > 0 ? new[] { 0, 0.45, 0.22, 0 }[far] : 0;
        }

        public static bool PerLetter(int kind) { return kind == Hop || kind == Float || kind == Swell || kind == Ripple || kind == Elastic; } // letters move one by one without bending
        public static bool Still(int kind) { return kind == Arc || kind == Hill || kind == Lens; } // changes only when the text slides

        // Height of the path at x. x: distance from the middle of the area, half: half the width the text spreads over.
        public static double Y(int kind, double x, double size, double half, double t)
        {
            double u = x / half;
            switch (kind)
            {
                case Wave: return 0.38 * size * Math.Sin(x * 2 * Math.PI / (size * 8.5) + t * 2.6);
                case Arc: return 0.9 * size * Math.Min(2, u * u);
                case Hill: return -Math.Min(0.14, 0.9 * size / half) * x;
                default: return 0;
            }
        }

        // Height of the letters: tall in the middle of the lens, short at the edges.
        public static double Tall(int kind, double x, double half, double damp)
        {
            if (kind != Lens) return 1;
            double u = Math.Min(1, Math.Abs(x) / half);
            return 1 + (0.4 * damp - (0.4 * damp + 0.4) * u * u * (3 - 2 * u));
        }
    }

    // Text whose letter points can be moved one by one. Its size equals that of normal text with room for the shadow.
    public class BentText : FrameworkElement
    {
        const double PadX = 10, PadY = 15;
        readonly Pen[] shade; // instead of a soft shadow: computing blur on every frame is expensive

        readonly List<Point[]> shapes = new List<Point[]>();
        readonly List<double> letterX = new List<double>(); // middle of the letter each shape belongs to
        readonly List<int> letterNo = new List<int>();
        readonly DrawingGroup picture = new DrawingGroup();
        readonly Brush fill;
        readonly bool shadow;
        readonly double width, height, size;
        readonly int style;       // chosen outlines, one bit each
        readonly bool top;        // the colored copy on top: the outline belongs to the one below
        readonly Brush[] rims;    // color of each outline
        readonly double thick;
        double part, open;        // sung fraction of the word; how far the echo is open
        readonly BitmapCache kept; // image kept while the text is still
        int calm;                 // how many checks the shape has stayed unchanged
        Geometry shape;           // the last shape drawn
        Func<Point, Point> path;  // moves points onto the path when the text bends along one; the highlighter band follows it too

        // As the word is sung, the echo opens and the highlighter advances. w: where the coloring is. shut: how far it is closed.
        public void Progress(double w, double shut)
        {
            if (shape == null) return;
            double now = Math.Max(0, Math.Min(1, (w - PadX) / Math.Max(1, width - 2 * PadX))) ;
            double wide = now * (1 - shut);
            if (Math.Abs(now - part) * width < 0.5 && Math.Abs(wide - open) * width < 0.5 && (wide > 0 || open == 0) && (now < 1 || part == 1) && (now > 0 || part == 0)) return;
            part = now; open = wide;
            Draw(shape);
        }

        // As if drawn by hand: slightly slanted ends and slightly bulging edges.
        void Band(DrawingContext dc)
        {
            Brush rim = rims[Outline.Marker];
            double inside = width - 2 * PadX, mid = height / 2, pad = size * 0.15, grow = size * 0.09 * (thick - 1);
            double left = PadX - pad, right = left + Math.Min(inside + 2 * pad, (inside + 2 * pad) * part + size * 0.16 * Math.Min(1, part * 6));
            double head = mid - size * 0.47 - grow, foot = mid + size * 0.5 + grow, lean = Math.Min(size * 0.07, (right - left) / 3), sag = size * 0.025;
            int n = Math.Max(2, (int)((right - left) / (size * 0.2)));
            var pts = new List<Point>();
            for (int side = 0; side < 2; side++)
                for (int i = 0; i <= n; i++)
                {
                    double u = side == 0 ? (double)i / n : 1 - (double)i / n, bow = 4 * u * (1 - u) * sag;
                    pts.Add(side == 0 ? new Point(left + lean + (right - left - lean * 0.4) * u, head + sag * (1 - u) - bow) : new Point(left + (right - left - lean * 0.6) * u, foot - sag * u + bow));
                }
            if (path != null) for (int i = 0; i < pts.Count; i++) pts[i] = path(pts[i]);
            var band = new StreamGeometry();
            using (StreamGeometryContext c = band.Open()) { c.BeginFigure(pts[0], true, true); c.PolyLineTo(pts, true, true); }
            band.Freeze();
            var round = new Pen(rim, size * 0.07) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(rim, round, band);
        }

        public bool Outlined { get { return style != 0; } }
        public bool Follows { get { return Is(Outline.Echo) || Is(Outline.Marker); } } // advances as the word is sung
        public bool Is(int kind) { return (style >> kind & 1) != 0; }

        readonly Dictionary<double, Pen> pens = new Dictionary<double, Pen>();

        // The opacity is in the pen color: PushOpacity draws each layer to a separate surface, which is slow.
        Pen Rim(int kind, double w, double seen = 1)
        {
            Pen p;
            double key = kind * 10000 + w * 1000 + seen * 0.5;
            if (pens.TryGetValue(key, out p)) return p;
            Brush paint = rims[kind];
            if (seen < 1) { paint = paint.Clone(); paint.Opacity = seen; paint.Freeze(); }
            // The points are dense, so bevel joins look the same as round ones but are far cheaper to compute.
            pens[key] = p = new Pen(paint, Math.Max(0.8, size * w * thick)) { LineJoin = PenLineJoin.Bevel };
            p.Freeze();
            return p;
        }

        // The letters and the chosen outlines from back to front: highlighter band, depth, echo, line, letter.
        void Letters(DrawingContext dc, Geometry g)
        {
            if (top)
            {
                if (Is(Outline.Neon)) // the light comes on with the coloring; the inside of the letter stays light to keep its shape clear
                    for (int i = 0; i < 5; i++)
                        dc.DrawGeometry(null, Rim(Outline.Neon, new[] { 0.5, 0.38, 0.27, 0.17, 0.065 }[i], new[] { 0.06, 0.09, 0.14, 0.24, 1 }[i]), i < 4 ? halo : g);
                dc.DrawGeometry(fill, Is(Outline.Hollow) && rims[Outline.Hollow] != null && !Is(Outline.Neon) ? Rim(Outline.Hollow, 0.062) : null, g);
                return;
            }
            bool hollow = Is(Outline.Hollow); // fills up as it is sung
            if (Is(Outline.Marker) && part > 0) Band(dc);
            if (Is(Outline.Solid))
                for (int i = 5; i >= 1; i -= hollow ? 2 : 1)
                {
                    double off = size * 0.03 * thick * i;
                    dc.PushTransform(new TranslateTransform(off, off));
                    // No edge line: the steps are dense and lines are expensive. The depth of a hollow letter is hollow too.
                    if (hollow) dc.DrawGeometry(null, Rim(Outline.Solid, 0.035), g); else dc.DrawGeometry(rims[Outline.Solid], null, g);
                    dc.Pop();
                }
            if (Is(Outline.Echo) && open > 0)
            {
                // Thin line copies moving away; the one furthest back is the faintest.
                double wide = 1 - (1 - open) * (1 - open), mid = height / 2;
                for (int i = 3; i >= 1; i--)
                {
                    double far = i * wide, small = 1 - 0.035 * far;
                    dc.PushTransform(new MatrixTransform(small, 0, 0, small, width / 2 * (1 - small) + size * 0.1 * far, mid * (1 - small) - size * 0.15 * far));
                    dc.DrawGeometry(null, Rim(Outline.Echo, 0.034, Math.Round((0.98 - 0.23 * i) * wide, 2)), g);
                    dc.Pop();
                }
            }
            if (Is(Outline.Line)) dc.DrawGeometry(null, Rim(Outline.Line, hollow ? 0.13 : 0.1), g);
            if (Is(Outline.Neon)) dc.DrawGeometry(null, Rim(Outline.Neon, 0.06, 0.75), g);
            if (hollow) dc.DrawGeometry(null, Rim(Outline.Hollow, 0.05), g); else dc.DrawGeometry(fill, null, g);
        }

        bool twinLate; // the colored copy was not bent because it is not visible yet
        double lastX = double.NaN, lastScale, lastT, lastPen, lastCrest = -1e9;

        static Pen Edge(double w, byte a)
        {
            var p = new Pen(new SolidColorBrush(Color.FromArgb(a, (byte)(Scene.Edge >> 16), (byte)(Scene.Edge >> 8), (byte)Scene.Edge)), w) { LineJoin = PenLineJoin.Bevel };
            p.Freeze();
            return p;
        }

        public BentText(string text, FontFamily font, double size, Brush fill, bool shadow, double sharp, int style = 0, Brush[] rims = null, bool top = false, double thick = -1)
        {
            this.thick = thick = thick < 0 ? Outline.Thick : thick;
            this.style = style; this.rims = rims; this.top = top;
            bool plain = (style & ~(1 << Outline.Line)) == 0;
            double more = Is(Outline.Line) ? size * 0.1 * thick : 0; // start the shadow outside the line
            shade = Is(Outline.Neon) ? new Pen[0] : !plain ? new[] { Edge(4, 95) } : new[] { Edge(7 + more, 45), Edge(3 + more, 95) };
            CacheMode = kept = new BitmapCache(sharp); // do not redraw on frames where the shape has not changed
            this.fill = fill; this.shadow = shadow; this.size = size;
            var ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, fill, 1);
            width = ft.WidthIncludingTrailingWhitespace + 2 * PadX;
            height = ft.Height + 2 * PadY;
            var origin = new Point(PadX, PadY);
            var letters = new List<Rect>();
            for (int i = 0; i < text.Length; i++)
            {
                Geometry g = ft.BuildHighlightGeometry(origin, i, 1);
                letters.Add(g == null ? Rect.Empty : g.Bounds);
            }
            double step = size * 0.09; // let long straight edges bend too
            // If there will be an outline, overlapping parts of a letter are merged, otherwise lines would show inside it.
            Geometry built = ft.BuildGeometry(origin);
            foreach (PathFigure f in (!plain ? built.GetOutlinedPathGeometry(0.1, ToleranceType.Absolute).GetFlattenedPathGeometry(0.3, ToleranceType.Absolute) : built.GetFlattenedPathGeometry(0.3, ToleranceType.Absolute)).Figures)
            {
                var pts = new List<Point> { f.StartPoint };
                foreach (PathSegment s in f.Segments)
                {
                    var line = s as LineSegment; var many = s as PolyLineSegment;
                    if (line != null) Add(pts, line.Point, step);
                    else if (many != null) foreach (Point p in many.Points) Add(pts, p, step);
                }
                Add(pts, f.StartPoint, step);
                double lo = double.MaxValue, hi = double.MinValue;
                foreach (Point p in pts) { lo = Math.Min(lo, p.X); hi = Math.Max(hi, p.X); }
                double mid = (lo + hi) / 2, x = mid; int no = 0;
                for (int i = 0; i < letters.Count; i++)
                    if (!letters[i].IsEmpty && mid >= letters[i].Left && mid <= letters[i].Right) { x = (letters[i].Left + letters[i].Right) / 2; no = i; break; }
                shapes.Add(pts.ToArray()); letterX.Add(x); letterNo.Add(no);
            }
            if (shadow) foreach (Point[] s in shapes) rough.Add(Needed(s, 0.45, size * 0.4));
            if (top && Is(Outline.Neon)) halo = Trace(null, 3);
            Draw(Trace(null));
        }

        // The points that matter: those in between lie within the given distance of a straight line. Edges stay short enough to bend.
        static int[] Needed(Point[] all, double near, double longest)
        {
            var keep = new List<int> { 0 };
            for (int from = 0; from < all.Length - 1; )
            {
                int to = from + 1;
                while (to + 1 < all.Length)
                {
                    Vector way = all[to + 1] - all[from];
                    double length = way.Length;
                    if (length > longest || length < 0.01) break;
                    bool straight = true;
                    for (int i = from + 1; i <= to && straight; i++) straight = Math.Abs(Vector.CrossProduct(way, all[i] - all[from])) / length <= near;
                    if (!straight) break;
                    to++;
                }
                keep.Add(from = to);
            }
            return keep.ToArray();
        }
        readonly List<int[]> rough = new List<int[]>();

        static void Add(List<Point> pts, Point to, double step)
        {
            Point from = pts[pts.Count - 1];
            int n = Math.Min(40, (int)(Math.Abs(to.X - from.X) / step));
            for (int i = 1; i <= n; i++) pts.Add(from + (to - from) * i / (n + 1));
            pts.Add(to);
        }

        protected override Size MeasureOverride(Size available) { return new Size(width, height); }
        protected override void OnRender(DrawingContext dc) { dc.DrawDrawing(picture); }

        Func<int, Point, Point> moved; // the mapping that gave the last shape
        Geometry soft;                 // shape for the shadow: no more points than its outline needs
        Geometry halo;                 // shape with fewer points for the neon light: it is blurry, so nobody notices, and it is cheap to draw

        // skip: takes one point in so many; 0: only the points that matter.
        Geometry Trace(Func<int, Point, Point> move, int skip = 1)
        {
            moved = move;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (StreamGeometryContext c = g.Open())
                for (int k = 0; k < shapes.Count; k++)
                {
                    Point[] src = shapes[k];
                    int each = src.Length < 24 ? 1 : skip;
                    int[] some = skip == 0 ? rough[k] : null;
                    var pts = new Point[some != null ? some.Length : (src.Length + each - 1) / each];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Point p = src[some != null ? some[i] : i * each];
                        pts[i] = move == null ? p : move(k, p);
                    }
                    c.BeginFigure(pts[0], true, true);
                    c.PolyLineTo(pts, true, true);
                }
            g.Freeze();
            return g;
        }

        void Draw(Geometry g)
        {
            if (shadow && shade.Length > 0 && (g != shape || soft == null)) soft = Trace(moved, 0);
            shape = g;
            using (DrawingContext dc = picture.Open())
            {
                if (shadow) foreach (Pen p in shade) dc.DrawGeometry(null, p, soft);
                Letters(dc, g);
            }
        }

        void Keep(bool on, BentText twin)
        {
            BitmapCache mode = on ? kept : null;
            if (CacheMode != mode) CacheMode = mode;
            if (twin != null && twin.CacheMode != (on ? twin.kept : null)) twin.CacheMode = on ? twin.kept : null;
        }

        // Sharpness: raised when the word's turn comes.
        public double Sharp { get { return kept.RenderAtScale; } set { kept.RenderAtScale = value; } }

        // The wave traveling along the line: a letter rises and grows on the crest, with a slight dip in front and behind.
        Point Crested(int k, Point p, double crest, double mid, double damp)
        {
            double v = (letterX[k] - crest) / (size * 0.8), u = (p.X - crest) / (size * 0.95);
            if (Math.Abs(u) > 3 && Math.Abs(v) > 3) return p;
            double dip = Math.Abs(u) - 1.55, lift = Math.Exp(-u * u) - 0.2 * Math.Exp(-4 * dip * dip), more = 1 + 0.12 * Math.Exp(-v * v), ground = mid + size * 0.26;
            return new Point(letterX[k] + (p.X - letterX[k]) * more, ground + (p.Y - ground) * more - 0.135 * size * lift * damp);
        }

        // crest: position of the line's wave crest within the text; added on top of any flow.
        // x: distance from the middle of the text to the middle of the area. pen: where the coloring is within the text; negative if it is not running.
        // twin: the colored copy of the same text; takes the same shape.
        public void Bend(int kind, double x, double scale, double half, double t, double pen, double damp, BentText twin, double crest = double.NaN)
        {
            bool rises = kind == Flows.Hop || kind == Flows.Swell || kind == Flows.Ripple || kind == Flows.Elastic;
            if (kind == Flows.Ripple) crest = pen;
            bool crested = !double.IsNaN(crest);
            if (crested) crest = Math.Max(-2.3 * size, Math.Min(width + 2.3 * size, crest)); // a distant wave does not move the word
            if (kind == Flows.Ripple) pen = 0;
            if (!rises) pen = -1; // the coloring position changes the shape only when bouncing
            if ((twin == null || !twinLate) && Math.Abs(x - lastX) < 0.2 && Math.Abs(scale - lastScale) < 0.002 && Math.Abs(pen - lastPen) < 0.3 && (!crested || Math.Abs(crest - lastCrest) < 0.3)
                && (Flows.Still(kind) || rises || Math.Abs(t - lastT) < 0.001))
            {
                if (CacheMode == null && ++calm > 10) Keep(true, twin);
                return;
            }
            // Drawing constantly changing text to an image first and then to the screen is double work. Outlines are expensive, so they keep the image.
            calm = 0;
            if ((style & ~(1 << Outline.Line)) == 0) Keep(false, twin);
            lastX = x; lastScale = scale; lastT = t; lastPen = pen; lastCrest = crest;
            double mid = height / 2, basis = Flows.Y(kind, x, size, half, t);
            Geometry g;
            path = null;
            if (Flows.PerLetter(kind))
            {
                // Bouncing starts and ends softly at the beginning and end of the word.
                double inside = width - 2 * PadX, at = pen - PadX, edge = pen < 0 ? 0 : Math.Max(0, Math.Min(1, Math.Min(at, inside - at) / (size * (kind == Flows.Elastic ? 0.4 : 0.18))));
                g = Trace((k, p) =>
                {
                    if (crested) p = Crested(k, p, crest, mid, kind == Flows.Elastic ? Math.Min(1, damp / 0.3) : damp); // stretching is reduced in line mode, the wave is not
                    if (kind == Flows.Ripple) return p;
                    if (kind == Flows.Elastic)
                    {
                        // The sung letter stretches sideways like rubber and pushes the others; the front edge of the coloring stays put.
                        double off = (p.X - pen) / (size * 0.5), bell = edge * Math.Exp(-off * off);
                        return new Point(p.X + Flows.Stretch * size * damp * edge * Math.Tanh(off), mid + (p.Y - mid) * (1 + 0.2 * damp * bell));
                    }
                    if (!rises)
                    {
                        // As if floating on water: each letter rises and falls in its own time and tilts slightly on the way down.
                        double beat = t * 2.4 + letterNo[k] * 1.9, lean = 0.075 * Math.Cos(beat - 0.6) * damp, dx = p.X - letterX[k], dy = p.Y - mid;
                        return new Point(letterX[k] + dx - lean * dy, mid + dy + lean * dx + 0.12 * size * Math.Sin(beat) * damp);
                    }
                    // The next letter grows a little as it rises; its foot stays on the line.
                    bool hop = kind == Flows.Hop;
                    double far = (letterX[k] - pen) / (size * (hop ? 0.42 : 0.8)), near = edge * Math.Exp(-far * far), foot = mid + size * 0.26;
                    double grow = 1 + (hop ? 0.13 : 0.1) * near;
                    return new Point(letterX[k] + (p.X - letterX[k]) * grow, foot + (p.Y - foot) * grow - (hop ? 0.31 : 0.075) * size * near * damp);
                });
            }
            else
            {
                path = p =>
                {
                    double wx = x + (p.X - width / 2) * scale;
                    double here = Flows.Y(kind, wx, size, half, t), y = (here - basis) * damp / scale, tall = (p.Y - mid) * Flows.Tall(kind, wx, half, damp);
                    if (kind == Flows.Lens) return new Point(p.X, mid + tall + y);
                    // Letters stand perpendicular to the path: shifting them only vertically would skew them.
                    double slope = (Flows.Y(kind, wx + 1, size, half, t) - here) * damp, len = Math.Sqrt(1 + slope * slope);
                    return new Point(p.X - tall * slope / len, mid + tall / len + y);
                };
                Func<Point, Point> along = path;
                g = Trace((k, p) => along(crested ? Crested(k, p, crest, mid, damp) : p));
            }
            Draw(g);
            twinLate = twin == null;
            if (twin != null)
            {
                if (twin.halo != null) twin.halo = Trace(moved, 3);
                twin.Draw(g);
            }
        }
    }
}