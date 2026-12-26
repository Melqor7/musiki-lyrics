// Motions of the lyrics: spring transitions and word motions that vary by line.
// Ideas inspired by the "lyricwall" part of the digit desktop (github.com/altugcetin/digit, MIT).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MusikiLyrics
{
    // A spring that slightly overshoots its target and settles. Fast at first: most of the way is done in half the time.
    public class SpringEase : EasingFunctionBase
    {
        const double Decay = 7.5, Frequency = 6.2;

        public SpringEase() { EasingMode = EasingMode.EaseIn; } // use the curve as it is

        protected override double EaseInCore(double t) { return At(t); }

        public static double At(double t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            double tail = Math.Min(1, (1 - t) * 4); // smoothly end the small vibration left at the end
            tail = tail * tail * (3 - 2 * tail);
            return 1 - (Math.Cos(Frequency * t) + Decay / Frequency * Math.Sin(Frequency * t)) * Math.Exp(-Decay * t) * tail;
        }

        protected override Freezable CreateInstanceCore() { return new SpringEase(); }
    }

    // Code is compiled the first time it runs and holds up that frame; so all of it is compiled in the background at startup.
    public static class Warm
    {
        public static void Up()
        {
            var kinds = new List<Type>();
            foreach (Type t in typeof(Warm).Assembly.GetTypes()) if (!t.ContainsGenericParameters) kinds.Add(t);
            foreach (Type t in new[] { typeof(Effects), typeof(Cities), typeof(Tints), typeof(Moves), typeof(Flows) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle); // shapes must be built on the UI thread
            var work = new System.Threading.Thread(() =>
            {
                const System.Reflection.BindingFlags All = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                foreach (Type t in kinds)
                    foreach (System.Reflection.MethodInfo m in t.GetMethods(All))
                    {
                        if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null) continue;
                        try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { } // if not, it is compiled on first use
                    }
            });
            work.IsBackground = true;
            work.Priority = System.Threading.ThreadPriority.BelowNormal;
            work.Start();
        }
    }

    // Frame clock. WPF's own clock is uneven in a transparent window: frames pile up and then leave a gap (measured: 6 ms and 36 ms).
    // Here a separate thread waits for every display refresh and requests frames at even intervals.
    public static class Pace
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int i);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();

        static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        static readonly ManualResetEvent go = new ManualResetEvent(false);
        static Dispatcher ui;
        static Action frame;
        static int waiting;
        static double tick;

        public static double Time { get; private set; } // moment of the frame being drawn, seconds
        public static bool Running { get; private set; }

        public static void Setup()
        {
            // GPU rendering can hold hundreds of MB in a transparent window; software rendering is enough for one this small.
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(60));
        }

        public static int Limit = 90; // most frames per second

        // A whole divisor of the display refresh rate that keeps to the limit.
        static int Every()
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            int hz = GetDeviceCaps(dc, 116);
            ReleaseDC(IntPtr.Zero, dc);
            return hz < 30 ? 1 : (hz + Limit - 1) / Limit;
        }

        // If drawing nearly fills a processor core, frames would be skipped unevenly: an even but lower rate looks smoother and leaves room for others.
        static int strain, busy; // how many refreshes more to wait between frames; for how many checks in a row the core has been full
        static double usedAt, used;
        static void Weigh(double now)
        {
            using (var me = System.Diagnostics.Process.GetCurrentProcess())
            {
                double all = me.TotalProcessorTime.TotalSeconds, load = (all - used) / Math.Max(0.1, now - usedAt);
                bool known = now - usedAt < 3; // not after a pause
                used = all; usedAt = now;
                if (!known) return;
                busy = load > 0.98 ? busy + 1 : 0;
                if (busy >= 2 && strain < 2) { strain++; busy = 0; }
                else if (load < 0.5 && strain > 0) strain--;
            }
        }

        public static void Start(Dispatcher dispatcher, Action draw)
        {
            ui = dispatcher; frame = draw;
            new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "kare saati" }.Start();
        }

        public static void Run(bool on)
        {
            if (on == Running) return;
            Running = on;
            if (on) go.Set(); else go.Reset();
        }

        static void Loop()
        {
            int n = 0, limit = Limit, every = Every();
            double looked = 0;
            Action draw = delegate
            {
                Time = tick;
                Interlocked.Exchange(ref waiting, 0);
                if (Running) frame();
            };
            while (true)
            {
                go.WaitOne();
                double before = watch.Elapsed.TotalSeconds;
                if (DwmFlush() != 0 || watch.Elapsed.TotalSeconds - before < 0.0005) Thread.Sleep(4); // returns without waiting while the display is off
                double now = watch.Elapsed.TotalSeconds;
                if (now - looked > 5 || limit != Limit) { looked = now; limit = Limit; every = Every(); } // the refresh rate can change on battery
                if (now - usedAt > 1.5) Weigh(now);
                if (++n % (every + strain) != 0 || Interlocked.Exchange(ref waiting, 1) == 1) continue; // do not pile up if the previous frame has not finished
                tick = now;
                ui.BeginInvoke(DispatcherPriority.Render, draw);
            }
        }

        public static double Clock { get { return watch.Elapsed.TotalSeconds; } }

        // The Windows clock can advance in steps of 15 ms; this one knows the moments in between too.
        static DateTime origin = DateTime.UtcNow;
        static double originAt = watch.Elapsed.TotalSeconds;
        public static DateTime UtcNow
        {
            get
            {
                DateTime coarse = DateTime.UtcNow, fine = origin.AddSeconds(Clock - originAt);
                if (Math.Abs((coarse - fine).TotalMilliseconds) < 40) return fine;
                origin = coarse; originAt = Clock; // the clock was set or the computer slept
                return coarse;
            }
        }
    }

    // One-time transitions. Used instead of WPF animations: all advance with the same frame clock.
    public static class Tweens
    {
        class Item { public DependencyObject On; public DependencyProperty What; public double From, To, Peak, Start, Length; public bool Begun, Kick; public Func<double, double> Ease; public Action Done; }
        static readonly List<Item> items = new List<Item>();

        public static bool Any { get { return items.Count > 0; } }

        public static double Out(double p) { p = 1 - p; return 1 - p * p * p; }
        public static double InOut(double p) { return p * p * p * (p * (6 * p - 15) + 10); }
        public static double Spring(double p) { return SpringEase.At(p); }

        public static void To(DependencyObject on, DependencyProperty what, double to, double ms, Func<double, double> ease = null, double wait = 0, Action done = null)
        {
            Stop(on, what);
            items.Add(new Item { On = on, What = what, To = to, Start = Pace.Clock + wait / 1000, Length = ms / 1000, Ease = ease ?? Out, Done = done });
        }

        // Goes from where it is to a peak and springs back.
        public static void Kick(DependencyObject on, DependencyProperty what, double rest, double peak, double ms)
        {
            Stop(on, what);
            items.Add(new Item { On = on, What = what, To = rest, Peak = peak, Kick = true, Start = Pace.Clock, Length = ms / 1000 });
        }

        public static void Stop(DependencyObject on, DependencyProperty what) { items.RemoveAll(t => t.On == on && t.What == what); }

        public static void Step(double now)
        {
            foreach (Item t in items.ToArray())
            {
                if (now < t.Start || !items.Contains(t)) continue;
                if (!t.Begun) { t.Begun = true; t.From = (double)t.On.GetValue(t.What); }
                double p = t.Length <= 0 ? 1 : Math.Min(1, (now - t.Start) / t.Length), up = 0.32;
                double v = !t.Kick ? t.From + (t.To - t.From) * t.Ease(p)
                    : p < up ? t.From + (t.Peak - t.From) * (0.5 - 0.5 * Math.Cos(p / up * Math.PI))
                    : t.Peak + (t.To - t.Peak) * SpringEase.At((p - up) / (1 - up));
                t.On.SetValue(t.What, p >= 1 ? t.To : v);
                if (p < 1) continue;
                items.Remove(t);
                if (t.Done != null) t.Done();
            }
        }
    }
    // Springs that advance together. Velocity is kept when the target changes: with fast lyrics the strip keeps flowing instead of stopping and starting.
    public class Glider
    {
        const double Damping = 0.86;
        readonly double[] at, speed, goal, pull;
        readonly Action<double[]> apply;

        public Glider(double[] start, Action<double[]> set)
        {
            at = (double[])start.Clone(); goal = (double[])start.Clone();
            speed = new double[at.Length]; pull = new double[at.Length];
            apply = set;
            apply(at);
        }

        public double this[int i] { get { return at[i]; } }
        public double Speed(int i) { return speed[i]; }
        public void Push(int i, double v) { speed[i] = v; }

        // ms: most of the way is done in about half of this time.
        public void To(int i, double value, double ms) { goal[i] = value; pull[i] = 9700 / Math.Max(40, ms); }

        public bool Step(double dt) // false once it has settled
        {
            bool moving = false;
            for (int i = 0; i < at.Length; i++)
            {
                double off = at[i] - goal[i];
                if (off == 0 && speed[i] == 0) continue;
                double w = pull[i], damped = w * Math.Sqrt(1 - Damping * Damping), fall = Math.Exp(-Damping * w * dt); // exact solution: stays right even if frames are skipped
                double a = off, b = (speed[i] + Damping * w * off) / damped, cos = Math.Cos(damped * dt), sin = Math.Sin(damped * dt);
                double now = fall * (a * cos + b * sin);
                speed[i] = fall * ((b * damped - Damping * w * a) * cos - (a * damped + Damping * w * b) * sin);
                at[i] = goal[i] + now;
                if (Math.Abs(now) < 0.0005 && Math.Abs(speed[i]) < 0.005) { at[i] = goal[i]; speed[i] = 0; }
                else moving = true;
            }
            apply(at);
            return moving;
        }
    }

    public static class Moves
    {
        // ---- Transforms: every text contains a body that can be moved independently of its place ----

        const int Hold = 0, Size = 1, Lean = 2, Turn = 3, Shift = 4;

        public static TransformGroup Rest()
        {
            return new TransformGroup { Children = { new ScaleTransform(1, 1), new ScaleTransform(1, 1), new SkewTransform(), new RotateTransform(), new TranslateTransform(),
                new ScaleTransform(1, 1), new RotateTransform(), new TranslateTransform(), new TranslateTransform(), new RotateTransform() } }; // the last five: three for word effects, one to make room for a growing neighbor, one to follow the slope of the flow path
        }

        static void Kick(Animatable target, DependencyProperty property, double rest, double peak, int ms) { Tweens.Kick(target, property, rest, peak, ms); }

        // ---- Word mode: motion of the word arriving at the center ----

        // style: motion of the line. order: index of the word (alternates right and left). power: larger in the chorus.
        public static void Act(TransformGroup body, int style, int order, double power, double textSize, int ms)
        {
            var size = body.Children[Size]; var turn = body.Children[Turn];
            var lean = body.Children[Lean]; var shift = body.Children[Shift];
            double side = order % 2 == 0 ? 1 : -1;
            switch (style)
            {
                case 0: // bounce
                    Kick(shift, TranslateTransform.YProperty, 0, -0.28 * textSize * power, ms);
                    break;
                case 1: // grow and settle
                    Kick(size, ScaleTransform.ScaleXProperty, 1, 1 + 0.12 * power, ms);
                    Kick(size, ScaleTransform.ScaleYProperty, 1, 1 + 0.12 * power, ms);
                    break;
                case 2: // swing
                    Kick(turn, RotateTransform.AngleProperty, 0, 7 * side * power, ms);
                    break;
                case 3: // lean sideways
                    Kick(lean, SkewTransform.AngleXProperty, 0, -13 * side * power, ms);
                    break;
                case 4: // squash and spring up
                    Kick(size, ScaleTransform.ScaleXProperty, 1, 1 + 0.12 * power, ms);
                    Kick(size, ScaleTransform.ScaleYProperty, 1, 1 - 0.24 * power, ms);
                    Kick(shift, TranslateTransform.YProperty, 0, 0.1 * textSize * power, ms);
                    break;
                default: // spinning jump
                    Kick(shift, TranslateTransform.YProperty, 0, -0.24 * textSize * power, ms);
                    Kick(turn, RotateTransform.AngleProperty, 0, -8 * side * power, ms);
                    break;
            }
        }

        public const int CalmActs = 4, AllActs = 6; // the first four are calm, the last two only in the chorus

        // A held word grows as it is sung; its neighbors move aside by push.
        public static void Grow(TransformGroup body, double value, double push)
        {
            var hold = (ScaleTransform)body.Children[Hold]; var aside = (TranslateTransform)body.Children[8];
            if (Math.Abs(hold.ScaleX - value) > 0.0004 || (value == 1 && hold.ScaleX != 1)) hold.ScaleX = hold.ScaleY = value;
            if (Math.Abs(aside.X - push) > 0.03 || (push == 0 && aside.X != 0)) aside.X = push;
        }

        // Height on the flow path; the vertical part of the same transform whose shift makes room for a growing neighbor.
        public static void Lift(TransformGroup body, double y)
        {
            var aside = (TranslateTransform)body.Children[8];
            if (Math.Abs(aside.Y - y) > 0.01) aside.Y = y;
        }

        // Slope of the flow path since the letters were last bent, in degrees.
        public static void Tilt(TransformGroup body, double angle)
        {
            var turn = (RotateTransform)body.Children[9]; var aside = (TranslateTransform)body.Children[8];
            if (Math.Abs(turn.Angle - angle) < 0.02 && (angle != 0 || turn.Angle == 0)) return;
            turn.CenterX = aside.X; turn.CenterY = aside.Y; turn.Angle = angle;
        }

        public static double Lifted(TransformGroup body) { return ((TranslateTransform)body.Children[8]).Y; }

        // Current pose of the word effect (shaking, turning, heartbeat...).
        public static void SetPose(TransformGroup body, Pose p)
        {
            var size = (ScaleTransform)body.Children[5]; var turn = (RotateTransform)body.Children[6]; var shift = (TranslateTransform)body.Children[7];
            if (size.ScaleX != p.Size) size.ScaleX = size.ScaleY = p.Size;
            if (turn.Angle != p.Turn) turn.Angle = p.Turn;
            if (shift.X != p.X) shift.X = p.X;
            if (shift.Y != p.Y) shift.Y = p.Y;
        }

        // ---- Line mode: how words enter ----

        public const int Entrances = 7;

        public static void Enter(TransformGroup body, int style, int order, double power, double textSize, int ms, TimeSpan begin)
        {
            var size = (ScaleTransform)body.Children[Size];
            var turn = (RotateTransform)body.Children[Turn];
            var shift = (TranslateTransform)body.Children[Shift];
            double side = order % 2 == 0 ? 1 : -1;
            switch (style)
            {
                case 0: shift.Y = 0.8 * textSize * power; break;                                   // from below
                case 1: shift.Y = -0.9 * textSize * power; break;                                  // falling from above
                case 2: size.ScaleX = size.ScaleY = 0.45; break;                                   // growing
                case 3: shift.Y = 0.4 * textSize; turn.Angle = 16 * side * power; break;           // swinging
                case 4: shift.X = 1.2 * textSize * side * power; break;                            // from both sides
                case 5: size.ScaleY = 0.05; break;                                                 // spreading open
                default:                                                                           // gathering from scattered pieces
                    shift.X = (order * 37 % 5 - 2) * 0.6 * textSize * power;
                    shift.Y = (order * 53 % 5 - 2) * 0.45 * textSize * power;
                    turn.Angle = (order * 29 % 5 - 2) * 11 * power;
                    break;
            }
            Back(size, ScaleTransform.ScaleXProperty, size.ScaleX, 1, ms, begin);
            Back(size, ScaleTransform.ScaleYProperty, size.ScaleY, 1, ms, begin);
            Back(turn, RotateTransform.AngleProperty, turn.Angle, 0, ms, begin);
            Back(shift, TranslateTransform.XProperty, shift.X, 0, ms, begin);
            Back(shift, TranslateTransform.YProperty, shift.Y, 0, ms, begin);
        }

        static void Back(Animatable target, DependencyProperty property, double from, double to, int ms, TimeSpan begin)
        {
            if (from == to) return;
            Tweens.To(target, property, to, ms, Tweens.Spring, begin.TotalMilliseconds);
        }

        // Chosen from the text rather than at random, so that the same line always makes the same motion.
        public static int Pick(string text, int count)
        {
            int h = 17;
            foreach (char c in LyricsService.Norm(text)) h = (h * 31 + c) & 0x7FFFFFF;
            return h % count;
        }
    }
}
