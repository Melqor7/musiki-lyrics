// The character that nods to the rhythm in wordless parts, and the beat finder that drives it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MusikiLyrics
{
    // Finds the tempo and the beat from the onsets of the last 10 seconds.
    class Tempo{
            const int N=1000;readonly List<double> env=new List<double>();readonly List<double> at=new List<double>();readonly Queue<double[]> old=new Queue<double[]>();readonly double[] top=new double[24];double lastT=-1;
            public double Period,Beat;int odd;double oddL;
            public void Reset(){env.Clear();at.Clear();old.Clear();Period=0;odd=0;}
            public int Count{get{return env.Count;}}public double Time(int i){return at[i];}
            public void Add(double t,float[] f){if(lastT>=0&&(t<lastT-0.05||t-lastT>0.4))Reset();lastT=t;var x=new double[24];
             for(int b=0;b<24;b++){double v=Math.Max(0,f[b]);top[b]=Math.Max(1e-9,Math.Max(v,top[b]*0.9995));x[b]=Math.Log(1+40*v/top[b]);}
             double e=0;if(old.Count>=2){double[] p=old.Dequeue();for(int b=0;b<24;b++)e+=Math.Max(0,x[b]-p[b])*(b<7?2:1);}old.Enqueue(x);env.Add(e);at.Add(t);if(env.Count>N+200){env.RemoveRange(0,200);at.RemoveRange(0,200);}}
            static double Lerp(double[] a,double i){int k=(int)i;return k+1<a.Length?a[k]+(a[k+1]-a[k])*(i-k):0;}
            public bool Estimate(){int n=Math.Min(N,env.Count);if(n<450)return false;int s0=env.Count-n;var raw=new double[n];for(int i=0;i<n;i++)raw[i]=env[s0+i];
             var cum=new double[n+1];for(int i=0;i<n;i++)cum[i+1]=cum[i]+raw[i];var x=new double[n];double en=0;
             for(int i=0;i<n;i++){int a=Math.Max(0,i-25),b=Math.Min(n,i+26);x[i]=Math.Max(0,raw[i]-(cum[b]-cum[a])/(b-a));}
             var y=new double[n];for(int i=0;i<n;i++){y[i]=(x[i]*2+(i>0?x[i-1]:0)+(i<n-1?x[i+1]:0))/4;en+=y[i]*y[i];}if(en<1e-6)return false;
             var ac=new double[345];for(int l=0;l<345;l++){double q=0;for(int i=l;i<n;i++)q+=y[i]*y[i-l];ac[l]=q/(n-l)*n/en;}
             double best=-1,L=0;for(double l=40;l<=85;l+=0.25){double g=Math.Log(l/56)/0.5,q=(Lerp(ac,l)+Lerp(ac,2*l)+0.6*Lerp(ac,3*l)+Lerp(ac,4*l))*Math.Exp(-g*g/2);if(q>best){best=q;L=l;}}
             double P=L*0.01;if(Period<=0)Period=P;else if(Math.Abs(P/Period-1)<0.05){Period+=(P-Period)*0.4;odd=0;}else{if(odd>0&&Math.Abs(P/oddL-1)<0.05)odd++;else odd=1;oddL=P;if(odd>=4){Period=P;odd=0;}}
             L=Period*100;double top1=-1,ph=0;for(double p=0;p<L;p+=0.5){double q=0,w=1;for(double i=n-1-p;i>=1;i-=L){q+=w*Lerp(y,i);w*=0.94;}if(q>top1){top1=q;ph=p;}}
             double end=0;for(int i=0;i<n;i++)end+=at[s0+i]+(n-1-i)*0.01;end/=n;Beat=end-ph*0.01;return true;}}

    // Starts listening to Spotify once and does not let go until the program closes: quickly turning it on and off had crashed
    // the Windows Audio service. The audio is never written anywhere; 100 times a second it is reduced to 24 power values and thrown away.
    public static class BeatFinder
    {
        const int Size = 512, Hop = 80;
        public static bool Allowed; // enabled only in the real program, not in tests
        static readonly Stopwatch Watch = Stopwatch.StartNew();
        static readonly object Gate = new object();
        static readonly Tempo tempo = new Tempo();
        static readonly double[] ring = new double[Size], re = new double[Size], im = new double[Size];
        static readonly float[] bands = new float[24];
        static Listener ear;
        static string song = "";
        static int head, fresh, frames;
        static double period, beat, heard = -9;
        static bool known;

        public static string Error { get { return ear != null ? ear.Error : null; } }

        public static void Listen(string key)
        {
            if (key != song) lock (Gate) { song = key; tempo.Reset(); known = false; }
            if (ear != null && ear.Error != told) Tell("hata: " + (told = ear.Error));
            if (!Allowed || ear != null) return;
            ear = new Listener();
            ear.Heard = (chunk, n) => Hear(chunk, n, Watch.Elapsed.TotalSeconds);
            ear.Want(true);
        }

        // beats: number of beats since the last known one.
        public static bool Now(out double length, out double beats) { return Now(Watch.Elapsed.TotalSeconds, out length, out beats); }

        public static bool Now(double now, out double length, out double beats)
        {
            lock (Gate)
            {
                length = period;
                beats = known ? (now - beat) / period : 0;
                return known && now - heard < 1.5;
            }
        }

        // Nobody sees the character: listening goes on, since starting and stopping it is risky, but nothing is computed.
        public static volatile bool Quiet;
        static bool missed;

        public static void Hear(short[] chunk, int n, double now)
        {
            if (Quiet) { missed = true; return; }
            lock (Gate)
            {
                if (missed) { missed = false; tempo.Reset(); known = false; }
                for (int i = 0; i < n; i++)
                {
                    ring[head] = chunk[i] / 32768.0;
                    head = (head + 1) % Size;
                    if (++fresh < Hop) continue;
                    fresh = 0;
                    Spectrum();
                    heard = now - (n - 1 - i) / 8000.0;
                    tempo.Add(heard, bands);
                    if (++frames % 50 == 0 && tempo.Estimate()) { period = tempo.Period; beat = tempo.Beat; if (!known) Tell("tempo: " + (int)Math.Round(60 / period)); known = true; }
                }
            }
        }

        static string told;

        // Latest state: was a rhythm found, did listening fail. A single line that is overwritten.
        static void Tell(string what)
        {
            if (!Allowed) return;
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Musiki-Lyrics", "ritim.txt"), DateTime.Now.ToString("HH:mm:ss ") + what); }
            catch (Exception) { }
        }

        static void Spectrum()
        {
            for (int i = 0; i < Size; i++)
            {
                int r = 0;
                for (int b = 1, v = i; b < Size; b <<= 1, v >>= 1) r = r << 1 | v & 1;
                re[r] = ring[(head + i) % Size] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Size));
                im[i] = 0;
            }
            for (int half = 1; half < Size; half <<= 1)
                for (int k = 0; k < half; k++)
                {
                    double c = Math.Cos(Math.PI * k / half), s = -Math.Sin(Math.PI * k / half);
                    for (int i = k; i < Size; i += half * 2)
                    {
                        int j = i + half;
                        double x = re[j] * c - im[j] * s, y = re[j] * s + im[j] * c;
                        re[j] = re[i] - x; im[j] = im[i] - y; re[i] += x; im[i] += y;
                    }
                }
            double lo = 3;
            for (int b = 0; b < 24; b++)
            {
                double hi = 3 * Math.Pow(80, (b + 1) / 24.0), sum = 0;
                int from = (int)lo, to = Math.Max(from + 1, (int)hi);
                for (int i = from; i < to; i++) sum += Math.Sqrt(re[i] * re[i] + im[i] * im[i]);
                bands[b] = (float)(sum / (to - from));
                lo = hi;
            }
        }
    }

    // (ᴗ_ᴗ。) Nods only by swapping characters: to the side and lowest on every beat, up in between. It never stops in the middle:
    // that pose was on screen for a single moment and its second drop looked like a flicker.
    // Its coloring shows the time left until the next lyrics. Now and then a note rises from around it.
    public class Nod : FrameworkElement
    {
        class Flying { public double Age, Side, Lean; public int Shape; }

        static readonly string[][] Poses = { new[] { "˘", "¯", "˘", "°" }, new[] { "˘", "-", "˘", "°" }, new[] { "ᴗ", "-", "ᴗ", "。" }, new[] { "ᴗ", "_", "ᴗ", "。" }, new[] { "ᴗ", "_", "ᴗ", "." } };
        static readonly string[] Shapes = { "♪", "♫", "♩" };
        const double Life = 2.4;
        const int Most = 3; // at most this many notes at once

        readonly DrawingVisual face = new DrawingVisual(), air = new DrawingVisual(), stage = new DrawingVisual(), body = new DrawingVisual(), back = new DrawingVisual(), top = new DrawingVisual();
        readonly ContainerVisual head = new ContainerVisual(); // what is behind the face, the face, and what is on top of it
        readonly Dictionary<string, KeyValuePair<Geometry, double>> glyphs = new Dictionary<string, KeyValuePair<Geometry, double>>();
        readonly List<Flying> flying = new List<Flying>();
        readonly Brush rest, sung, still;
        readonly double size;
        double phase, swing, last = -1, drawnFill = -1;
        int drawn = 99, count, lastBeat;
        bool empty = true;

        public Nod(double size, Brush rest, Brush sung, Brush still, Effect shadow)
        {
            this.size = size; this.rest = rest; this.sung = sung; this.still = still;
            Width = size * 4.9; Height = size * 1.4;
            IsHitTestVisible = false; // only on while the mouse is on the resting character
            Cursor = System.Windows.Input.Cursors.Hand;
            face.Effect = body.Effect = shadow;
            head.Children.Add(back); head.Children.Add(face); head.Children.Add(top);
            AddVisualChild(stage); AddVisualChild(air); AddVisualChild(body); AddVisualChild(head);
        }

        // An invisible surface, so that the gaps between the characters can be clicked too.
        protected override void OnRender(DrawingContext dc) { dc.DrawRectangle(Surface, null, new Rect(0, 0, Width, Height)); }
        static readonly Brush Surface = MakeSurface();
        static Brush MakeSurface()
        {
            var b = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            b.Freeze(); // Warm may create it on its own thread; only frozen objects can be shared between threads
            return b;
        }

        protected override int VisualChildrenCount { get { return 4; } }
        protected override Visual GetVisualChild(int i) { return i == 0 ? stage : i == 1 ? air : i == 2 ? (Visual)body : head; }

        // While no music plays the eyes open and follow the mouse; they blink now and then and close if it rests for long.
        const double Sleepy = 30;
        double lookX, lookY, stirred, blinkAt = 2;
        Point seen;
        bool centered;
        Vector lean; // the whole character drifts slightly toward the mouse
        public bool Moving { get; private set; }
        double tint = 1, drawnTint = 1; // fades to 0 when the music stops: the character is then entirely in the color of sung text
        // When clicked it gets cross for a moment: frowns and trembles. More clicks make it worse.
        double crossAt = -9, crossUntil = -9;
        int pokes;

        public void Poke()
        {
            pokes = last < crossUntil ? Math.Min(4, pokes + 1) : 1;
            crossAt = last; crossUntil = last + 1.5 + 0.4 * pokes;
            stirred = last; // also wakes it up
        }

        // While nodding with the black hat on, on any beat, it may stand up on two legs in a stage light, glide backwards and then lean
        // forward as stiff as a board, like a dancer whose shoes are nailed to the floor.
        const double DanceChance = 0.03, DanceTime = 5.6, Lean = 28, Floor = 1.08, Rise = 0.3;
        static readonly Random Luck = new Random();
        double danceAt = -9, lastDone = -1, stand, bow, glide;
        bool dancing;

        public string Outfit = ""; // costume for the artist of the song, see Effects.CostumeOf

        public void Dance() { danceAt = last; dancing = true; }

        void Pose(double age)
        {
            stand = Effects.Ramp((age - 0.15) / 0.4) * (1 - Effects.Ramp((age - DanceTime + 0.5) / 0.4)) * tint;
            bow = Effects.Ramp((age - 2.6) / 0.6) * (1 - Effects.Ramp((age - 4.1) / 0.5)) * tint;
            glide = -1.25 * (Math.Max(0, Math.Min(1, (age - 0.7) / 1.7)) - Effects.Ramp((age - 4.6) / 0.6)) * tint;
            double lit = Math.Min(Effects.Ramp(age / 0.3), 1 - Effects.Ramp((age - DanceTime + 0.4) / 0.4)) * tint, floor = Height / 2 + size * Floor;
            using (DrawingContext dc = stage.RenderOpen())
                Effects.Spotlight(dc, Width / 2, floor - size * 5, floor + size * 0.02, size * 2.1, size, 0.75 * lit * (0.92 + 0.08 * Math.Sin(age * 23) * Math.Sin(age * 9)));
        }

        void Figure(double age)
        {
            double x = Width / 2 + glide * size, floor = Height / 2 + size * Floor;
            var m = new Matrix();
            m.ScaleAt(1 - 0.24 * stand, 1 - 0.24 * stand, Width / 2, Height / 2);
            m.Translate(glide * size, -Rise * stand * size);
            m.RotateAt(Lean * bow, x, floor); // around the feet
            head.Transform = Fixed(m);
            Legs(age, m, x, floor);
        }

        // Two letters U under the face, like the feet in ( ᴗ-ᴗ ) drawings. While gliding, one slides back flat on the floor as the other one is lifted.
        void Legs(double age, Matrix m, double x, double floor)
        {
            bool back = age < 3.5;
            double begin = back ? 0.6 : 4.5, end = back ? 2.6 : 5.3, steps = Math.Max(0, age - begin) / (back ? 0.4 : 0.27);
            double stride = Effects.Ramp((age - begin) / 0.2) * (1 - Effects.Ramp((age - end + 0.2) / 0.2));
            Geometry letter = Glyph("U").Key;
            Rect b = letter.Bounds;
            var all = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int leg = 0; leg < 2; leg++)
            {
                double side = leg == 0 ? -0.46 : 0.46, at = (steps + leg) % 2, way = back ? 1 : -1;
                double swing = at < 1 ? 1 - 2 * at : 2 * at - 3, lift = at < 1 ? 0 : Math.Sin((at - 1) * Math.PI);
                Point hip = m.Transform(new Point(Width / 2 + side * size, Height / 2 + size * 0.7));
                Point foot = new Point(x + (side * 0.76 + swing * 0.13 * way * stride) * size, floor - lift * 0.2 * stride * size);
                foot = hip + (foot - hip) * stand;
                double wide = 0.38 * size / b.Width;
                Vector up = (hip - foot) / b.Height; // only slanted, not turned: the soles stay flat
                Geometry one = letter.Clone();
                one.Transform = new MatrixTransform(wide, 0, -up.X, -up.Y, foot.X - wide * (b.X + b.Width / 2) + up.X * b.Bottom, foot.Y + up.Y * b.Bottom);
                all.Children.Add(one);
            }
            all.Freeze();
            using (DrawingContext dc = body.RenderOpen())
            {
                if (stand < 0.05) return;
                dc.PushOpacity(Math.Min(1, stand * 2));
                Paint(dc, all, lastDone, x + (lastDone - 0.5) * size * 2.8);
                dc.Pop();
            }
        }

        static Transform Fixed(Matrix m) { var t = new MatrixTransform(m); t.Freeze(); return t; }

        void Hat(DrawingContext dc, double age)
        {
            double y = Height / 2 - size * 0.6, gleam = dancing ? (age - 3.2) / 0.7 : 0;
            if (Outfit == "fedora") { Effects.Fedora(dc, Width / 2, y, size * 2.05, 3, 0.8, gleam, 1); return; } // never takes it off
            double fall = Math.Min(1, age / 0.3), off = Effects.Ramp((age - DanceTime + 0.4) / 0.4), landed = age - 0.3; // drops onto the head and at the end flies off upwards
            double tall = landed > 0 ? 1 + Math.Exp(-landed * 13) * Math.Sin(landed * 30) * 0.14 : 1;
            Effects.Fedora(dc, Width / 2, y - size * (1.1 * (1 - fall * fall) + 0.7 * off), size * 2.05, 3 - 8 * (1 - fall) - 10 * off, 0.8 * tall, gleam, Math.Min(1, age / 0.15) * (1 - off) * tint);
        }

        // Hats and hair are drawn once and only moved: they follow the nodding head smoothly, and the ends of the hair swing after it.
        string worn = "";
        double aimSide, aimUp, side, up, ends, speed;

        void Follow(double dt, double age, bool ended)
        {
            bool changed = worn != Outfit || ended;
            if (changed)
            {
                worn = Outfit;
                using (DrawingContext dc = back.RenderOpen()) Effects.Wear(dc, worn, false, Width / 2, Height / 2, size);
            }
            if (changed || dancing)
                using (DrawingContext dc = top.RenderOpen())
                {
                    Effects.Wear(dc, worn, true, Width / 2, Height / 2, size);
                    if (dancing || worn == "fedora") Hat(dc, age);
                }
            if (worn.Length == 0 && !dancing) return;
            double ease = 1 - Math.Exp(-dt / 0.055);
            side += (aimSide - side) * ease; up += (aimUp - up) * ease;
            for (double left = dt; left > 0; left -= 0.02) { double d = Math.Min(left, 0.02); speed += ((side - ends) * 150 - speed * 8) * d; ends += speed * d; }
            double x = Width / 2, y = Height / 2, dx = side * size * 0.11, dy = up * size * 0.75, lag = Math.Max(-0.3, Math.Min(0.3, (ends - side) * 0.1));
            var m = new Matrix();
            m.RotateAt(side * 2.4, x, y + size * 0.5);
            m.Translate(dx, dy);
            top.Transform = Fixed(m);
            m = new Matrix(1, 0, lag, 1, -lag * (y - size), 0);
            m.RotateAt(side * 1.5, x, y);
            m.Translate(dx, dy);
            back.Transform = Fixed(m);
        }
        bool Swinging { get { return worn.Length > 0 && (Math.Abs(aimSide - side) + Math.Abs(aimUp - up) + Math.Abs(ends - side) + Math.Abs(speed) * 0.1 > 0.02); } }
        // Circling the mouse very quickly, six times in a row, makes it dizzy, wherever on the screen the circles are.
        const double Dazed = 3.8, Window = 2.2, Enough = 6 * 2 * Math.PI, Least = 2; // Least: the least radius of the circles, in units of the size
        readonly Queue<Stroke> turns = new Queue<Stroke>();
        struct Stroke { public double Time, Change, Length; }
        double dizzyAt = -9, heading, turned, path;
        Point? before;
        int spin = 1;

        void Circles(double now, Point look)
        {
            while (turns.Count > 0 && now - turns.Peek().Time > Window) { var old = turns.Dequeue(); turned -= old.Change; path -= old.Length; }
            if (!before.HasValue) { before = look; heading = double.NaN; return; }
            Vector v = look - before.Value;
            if (v.Length < 0.12) return;
            before = look;
            double way = Math.Atan2(v.Y, v.X), change = way - heading;
            heading = way;
            if (double.IsNaN(change)) return;
            change -= 2 * Math.PI * Math.Round(change / (2 * Math.PI));
            if (Math.Abs(change) > 2.6) { turns.Clear(); turned = path = 0; return; } // going back and forth is not a circle
            turns.Enqueue(new Stroke { Time = now, Change = change, Length = v.Length });
            turned += change; path += v.Length;
            if (Math.Abs(turned) < Enough || path < Math.Abs(turned) * Least || now < dizzyAt + Dazed) return;
            dizzyAt = now; spin = Math.Sign(turned);
            turns.Clear(); turned = path = 0;
        }

        int Watch(double now, double dt, Point look)
        {
            if (stirred == 0 || (look - seen).Length > 0.05) { seen = look; stirred = now; }
            double far = Math.Sqrt(look.X * look.X + look.Y * look.Y), pull = far / (far + 1.6) / Math.Max(0.001, far), ease = 1 - Math.Exp(-dt / 0.08);
            lookX += (look.X * pull - lookX) * ease; lookY += (look.Y * pull - lookY) * ease;
            if (now > blinkAt + 0.13) blinkAt = now + 2.5 + 3.5 * (now * 0.618 % 1);
            Circles(now, look);
            if (now < dizzyAt + Dazed) return Dizzy;
            if (now < crossUntil) return Cross;
            if (now - stirred > Sleepy) return 0;
            if (Math.Abs(look.X) < 1.9 && Math.Abs(look.Y) < 0.6) return 3; // the mouse is on the face: smiles
            return now >= blinkAt ? 2 : 1;
        }

        // The limits are uneven so that the pose at the turning point does not stay much longer than the others.
        static int Side(double x)
        {
            double far = Math.Abs(x);
            return (far > 0.87 ? 4 : far > 0.6 ? 3 : far > 0.3 ? 2 : 1) * (x < 0 ? -1 : 1);
        }

        // done: colored fraction 0-1. now: seconds. look: the mouse relative to the face, in units of its size; null while music plays.
        public void Step(double now, bool playing, double done, Point? look = null)
        {
            double dt = last < 0 ? 0 : Math.Max(0, Math.Min(0.1, now - last)), length, beats;
            last = now;
            bool heard = BeatFinder.Now(out length, out beats);
            if (heard)
            {
                double off = beats - phase;
                off -= Math.Round(off);
                phase += dt / length * (1 + Math.Max(-0.4, Math.Min(0.4, off * 2.5))); // catches up with the beat smoothly
            }
            else phase += dt / 0.6; // rhythm not found yet: calm steady tempo
            swing += ((playing ? 1 : 0) - swing) * (1 - Math.Exp(-dt / 0.25));

            int eyes = look.HasValue && swing < 0.12 ? Watch(now, dt, look.Value) : 0;
            if (!look.HasValue) { stirred = 0; before = null; dizzyAt = crossUntil = -9; turns.Clear(); turned = path = 0; }
            Vector goal = look.HasValue ? new Vector(lookX * size * 0.26, lookY * size * 0.2) : new Vector();
            lean += (goal - lean) * (1 - Math.Exp(-dt / 0.16));
            tint += ((playing ? 1 : 0) - tint) * (1 - Math.Exp(-dt / 0.14));
            if (!playing && tint < 0.01) tint = 0;
            double age = now - danceAt, rate = dt > 0 ? (done - lastDone) / dt : 0;
            lastDone = done;
            bool ended = dancing && (age > DanceTime || tint <= 0);
            if (ended) { dancing = false; stand = bow = glide = 0; head.Transform = null; using (stage.RenderOpen()) { } using (body.RenderOpen()) { } }
            if (dancing) { Pose(age); Figure(age); }
            bool cross = eyes == Cross, dizzy = eyes == Dizzy;
            Moving = (goal - lean).Length > 0.15 || !playing && tint > 0 || cross || dizzy || turns.Count > 3 || Swinging;
            Vector at = lean;
            if (cross) at.X += Math.Sin((now - crossAt) * 58) * size * (0.025 + 0.02 * pokes) * Math.Max(0.12, 1 - (now - crossAt) / 0.7);
            if ((head.Offset - at).Length > 0.05 || !cross && head.Offset != at && at == new Vector()) head.Offset = at;
            // Eight evenly spaced poses, four on each side: 1 is nearest to the middle.
            double sway = 4 * swing * (1 - stand), across = Math.Cos(Math.PI * phase);
            int turn = sway < 0.6 ? 0 : Side(across * sway / 4), key = eyes > 0 ? 1000 + (int)Math.Round(lookX * 30) + 100 * (int)Math.Round(lookY * 30) + 10000 * eyes : swing < 0.12 ? 50 : turn;
            if (dancing || ended || worn != Outfit || cross || dizzy || key != drawn || Math.Abs(done - drawnFill) > 0.002 || tint != drawnTint && (tint == 0 || Math.Abs(tint - drawnTint) > 0.02))
            {
                drawn = key; drawnFill = done; drawnTint = tint;
                using (DrawingContext dc = face.RenderOpen())
                {
                    if (dancing && stand > 0.5) Face(dc, bow > 0.25 ? 3 : 2, bow > 0.25 ? 0 : 0.8 * Math.Sign(Math.Cos(Math.PI * phase)), done);
                    else if (dizzy) Daze(dc, done, now - dizzyAt); else if (eyes > 0) Face(dc, 2, lookX * 2.4, done, eyes); else if (key == 50) Face(dc, 3, 0, done); else Face(dc, Math.Abs(turn), (turn - 0.5 * Math.Sign(turn)) * 6 / 7, done);
                }
            }

            Follow(dt, age, ended);

            int beatNow = (int)Math.Floor(phase);
            if (beatNow != lastBeat)
            {
                lastBeat = beatNow;
                bool time = rate > 0 && (1 - done) / rate > DanceTime + 0.5; // the lyrics must not cut it short
                if (playing && !dancing && Outfit == "fedora" && time && Opacity > 0.6 && now - danceAt > 8 && Luck.NextDouble() < DanceChance) Dance();
                if (playing && beatNow % 2 == 0 && flying.Count < Most && Opacity > 0.6)
                {
                    count++;
                    flying.Add(new Flying { Side = count % 2 == 0 ? -1 : 1, Lean = count * 0.618 % 1, Shape = count % Shapes.Length });
                }
            }
            foreach (Flying f in flying) f.Age += dt;
            flying.RemoveAll(f => f.Age >= Life);
            if (flying.Count == 0 && empty) return;
            empty = flying.Count == 0;
            using (DrawingContext dc = air.RenderOpen())
                foreach (Flying f in flying)
                {
                    double p = f.Age / Life, up = 1 - (1 - p) * (1 - p), seen = Math.Min(1, p / 0.18) * Math.Min(1, (1 - p) / 0.45);
                    double x = Width / 2 + f.Side * size * (1.75 + 0.35 * f.Lean + 0.75 * up) + Math.Sin(f.Age * 3 + f.Lean * 6) * size * 0.09, y = Height / 2 - size * (0.25 + 1.25 * up);
                    KeyValuePair<Geometry, double> g = Glyph(Shapes[f.Shape]);
                    double big = 0.62 * (0.6 + 0.4 * Math.Min(1, p / 0.2));
                    var m = new TransformGroup { Children = { new TranslateTransform(-g.Value / 2, 0), new ScaleTransform(big, big), new RotateTransform(Math.Sin(f.Age * 2.4 + f.Lean * 5) * 11), new TranslateTransform(x, y) } };
                    m.Freeze();
                    dc.PushOpacity(seen * 0.85);
                    dc.PushTransform(m);
                    dc.DrawGeometry(sung, null, g.Key);
                    dc.Pop(); dc.Pop();
                }
        }

        KeyValuePair<Geometry, double> Glyph(string c)
        {
            KeyValuePair<Geometry, double> found;
            if (glyphs.TryGetValue(c, out found)) return found;
            var text = new FormattedText(c, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI, Segoe UI Symbol, Yu Gothic UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, Brushes.White, 1);
            Geometry g = text.BuildGeometry(new Point(0, -text.Baseline));
            g.Freeze();
            return glyphs[c] = new KeyValuePair<Geometry, double>(g, text.WidthIncludingTrailingWhitespace);
        }

        // side: -3 fully left, 3 fully right. The drop stays on the far side, on both when facing forward, and the eye on the near side moves toward the mouth.
        void Face(DrawingContext dc, int pose, double side, double done, int eyes = 0)
        {
            string[] p = Poses[pose];
            double u = size / 40, near = Math.Abs(side) * 3.5, eyeL = 34 - (side < 0 ? near : 0), eyeR = 34 - (side > 0 ? near : 0);
            double room = Outfit.Length > 0 ? 6.5 : 9, gapL = (3 + side) * room + (side > 0 ? near : 0), gapR = (3 - side) * room + (side < 0 ? near : 0);
            double inner = gapL + eyeL + 24 + eyeR + gapR, x0 = Width / 2 / u - inner / 2 + side * 3, y = Height / 2 / u + 13;
            var all = new GeometryGroup { FillRule = FillRule.Nonzero };
            Action<string, double> put = (c, mid) =>
            {
                KeyValuePair<Geometry, double> g = Glyph(c);
                Geometry one = g.Key.Clone();
                double big = c == "@" ? 0.8 : c == "☆" ? 0.7 : c == "╬" ? 0.62 : 1, up = c == "@" ? 1 : c == "☆" ? 4 : c == "╬" ? 9 : 0; // some characters are larger than the rest of the face
                one.Transform = new MatrixTransform(big, 0, 0, big, mid * u - g.Value * big / 2, (y - up) * u);
                all.Children.Add(one);
            };
            centered = eyes == 0 ? side == 0 : Math.Abs(side) < (centered ? 0.65 : 0.45); // the margin keeps the second drop from flickering
            double high = (Middle("˘") - Middle("ᴗ")) / size, rise = eyes > 0 ? 0 : pose == 0 ? high - 0.05 : pose == 1 ? high : pose == 2 ? 0 : pose == 3 ? 0.03 : 0.06;
            aimSide = eyes == Behind ? 0 : side; aimUp = eyes > 0 && eyes < Dizzy ? lookY * 0.12 : rise;
            double level = y;
            put("(", x0 - 6);
            Action<double> eye = mid =>
            {
                if (eyes > 1) { put(eyes == 2 ? "-" : "\u1D17", mid); return; }
                double r = 11 * u, cy = (y - 12) * u, reach = 4.2 * u;
                all.Children.Add(Geometry.Combine(new EllipseGeometry(new Point(mid * u, cy), r, r), new EllipseGeometry(new Point(mid * u, cy), r - 2.6 * u, r - 2.6 * u), GeometryCombineMode.Exclude, null));
                all.Children.Add(new EllipseGeometry(new Point(mid * u + lookX * reach, cy + lookY * reach), 4.6 * u, 4.6 * u));
            };
            if (eyes > 0 && eyes < Dizzy) y += lookY * 5; // the whole face leans toward the mouse
            string drop = p[3];
            if (eyes == Cross) { p = Angry; drop = p[3]; centered = false; }
            else if (eyes == Dizzy) { p = Dazzled; drop = (int)((last - dizzyAt) / 0.22) % 2 == 0 ? "☆" : "*"; centered = false; }
            else if (eyes > 0) drop = "。";
            bool open = eyes > 0 && eyes < Cross;
            if (eyes != Behind)
            {
                if (open) eye(x0 + gapL + eyeL / 2); else put(p[0], x0 + gapL + eyeL / 2);
                bool hairyLip = Outfit == "moustache";
                double before = y;
                if (hairyLip) y += rise * 40; // the mouth stays right under the moustache, and both nod with the eyes
                put(open || hairyLip ? "_" : p[1], x0 + gapL + eyeL + 12);
                y = before;
                if (open) eye(x0 + gapL + eyeL + 24 + eyeR / 2); else put(p[2], x0 + gapL + eyeL + 24 + eyeR / 2);
                if (centered || side > 0 || eyes >= Cross && side == 0) put(drop, x0 + gapL - 12);
                if (centered || side < 0) put(drop, x0 + inner - gapR + 12);
            }
            double faceY = y;
            y = level;
            put(")", x0 + inner + 6);
            all.Freeze();
            Paint(dc, all, done, (x0 - 14 + done * (inner + 28)) * u);
            if (Outfit == "moustache" && eyes != Behind) Effects.Lip(dc, (x0 + gapL + eyeL / 2) * u, (x0 + gapL + eyeL + 12) * u, (x0 + gapL + eyeL + 24 + eyeR / 2) * u, Height / 2 + rise * size + (faceY - level) * u, size, eyes == Cross);
        }

        double Middle(string c) { Rect b = Glyph(c).Key.Bounds; return b.Y + b.Height / 2; }
        void Paint(DrawingContext dc, Geometry all, double done, double to)
        {
            if (tint <= 0) { dc.DrawGeometry(still, null, all); return; }
            dc.DrawGeometry(rest, null, all);
            if (done > 0) Fill(dc, all, to);
            if (tint > 0.98) return;
            dc.PushOpacity(1 - tint);
            dc.DrawGeometry(still, null, all);
            dc.Pop();
        }

        const int Cross = 4, Dizzy = 5, Behind = 6;
        static readonly string[] Angry = { "ò", "_", "ó", "╬" }, Dazzled = { "@", "_", "@", "☆" };

        // The head turns around twice, showing its back in between, and then sways ever less.
        void Daze(DrawingContext dc, double done, double age)
        {
            double once = Math.Min(1, age / 1.3), angle = spin * 4 * Math.PI * (1 - (1 - once) * (1 - once));
            if (once < 1) Face(dc, 2, Math.Sin(angle) * 3, done, Math.Cos(angle) < -0.25 ? Behind : Dizzy);
            else Face(dc, 2, spin * Math.Sin((age - 1.3) * 5) * 2.2 * Math.Max(0, 1 - (age - 1.3) / (Dazed - 1.3)), done, Dizzy);
        }

        void Fill(DrawingContext dc, Geometry all, double to)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, -size, Math.Max(0, to), Height + size * 2)));
            dc.DrawGeometry(sung, null, all);
            dc.Pop();
        }
    }
}