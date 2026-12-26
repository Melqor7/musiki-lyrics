// The desktop layer that shows the lyrics, the tray icon and startup.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using WF = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Musiki-Lyrics")]
[assembly: System.Reflection.AssemblyProduct("Musiki-Lyrics")]
[assembly: System.Reflection.AssemblyDescription("Shows the lyrics of the playing song on the desktop")]
[assembly: System.Reflection.AssemblyVersion("1.1.4.0")]

namespace MusikiLyrics
{
    public static class Program
    {
        public const string Name = "Musiki-Lyrics";

        // One bad moment must not take the lyrics off the desktop: it is written down and the app goes on.
        // If they keep coming, something is really broken and the app closes.
        static readonly Queue<DateTime> troubles = new Queue<DateTime>();
        static bool Trouble(Exception e)
        {
            DateTime now = DateTime.UtcNow;
            troubles.Enqueue(now);
            while ((now - troubles.Peek()).TotalSeconds > 60) troubles.Dequeue();
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(SongClock.LogPath), "hata.log");
                if (File.Exists(path) && new FileInfo(path).Length > 200000) File.Delete(path);
                if (troubles.Count <= 5) File.AppendAllText(path, DateTime.Now.ToString("s") + " " + e + "\n\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return troubles.Count < 40;
        }

        [STAThread]
        public static void Main(string[] args)
        {
            bool quiet = Array.IndexOf(args, AutoStart.Quiet) >= 0;
            bool first;
            using (var mutex = new Mutex(true, Name + ".Single", out first))
            using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Open"))
            {
                if (!first)
                {
                    if (!quiet) open.Set(); // already running: open its main screen instead
                    return;
                }
                Pace.Setup();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var lyrics = new LyricsWindow();
                Warm.Up();
                BeatFinder.Allowed = true;
                app.Exit += delegate { lyrics.Cleanup(); };
                app.DispatcherUnhandledException += (s, e) => e.Handled = Trouble(e.Exception);
                ThreadPool.RegisterWaitForSingleObject(open, delegate
                {
                    app.Dispatcher.BeginInvoke(new Action(lyrics.OpenSettings));
                }, null, Timeout.Infinite, false);
                app.Startup += delegate
                {
                    lyrics.Show();
                    if (!quiet) lyrics.OpenSettings();
                };
                app.Run();
                if (Remover.Wanted) Remover.Run();
            }
        }
    }

    public class LyricsWindow : Window
    {
        readonly MediaWatcher media = new MediaWatcher();
        readonly TextBlock header = new TextBlock();
        readonly Canvas viewport = new Canvas();
        readonly StackPanel stack = new StackPanel(); // messages and unsynced lyrics
        readonly Grid corner = new Grid(); // the line waiting at the corner
        readonly Grid stage = new Grid();             // the current line of synced lyrics
        readonly Canvas notes = new Canvas();         // the character that nods along while there are no lyrics
        readonly LinearGradientBrush fade;            // top and bottom edges of scrolling plain text
        readonly TranslateTransform scroll = new TranslateTransform();
        readonly Border panel = new Border();
        readonly List<TextBlock> blocks = new List<TextBlock>();

        WF.NotifyIcon tray;
        WF.ContextMenuStrip menu;
        SettingsWindow settings;
        MiniWindow mini;

        NowPlaying current;
        LyricsResult lyrics;
        List<LyricLine> shown = new List<LyricLine>(); // what appears on screen in turn: whole lines or single words
        List<LyricLine> units = new List<LyricLine>(); // the parts that get colored: words with their times
        readonly Dictionary<int, FrameworkElement> lineWords = new Dictionary<int, FrameworkElement>(); // words on screen in line mode
        bool wordMode, lively = true; // lively: lively animations
        readonly HashSet<string> chorus = new HashSet<string>(); // lines that occur more than once
        Nod note; // the note shown in wordless parts; fills up with the time left until the lyrics
        double noteStart = -1;
        string[] kinds = new string[0]; // effect of each word; empty if none
        readonly Dictionary<int, Rect> spots = new Dictionary<int, Rect>(); // screen positions of words whose effect is still running
        readonly EffectLayer behind = new EffectLayer(false), ahead = new EffectLayer(true);
        int flowTick;
        bool blend = true; // colors adapt to the wallpaper
        DateTime looked;
        bool rhythm = false; // lyrics sway to the rhythm of the song
        readonly Listener listener = new Listener();
        readonly ScaleTransform pulse = new ScaleTransform(1, 1);
        readonly RotateTransform tilt = new RotateTransform();
        readonly TranslateTransform sway = new TranslateTransform();
        readonly TranslateTransform glide = new TranslateTransform(); // keeps the lyrics from ever standing still
        readonly Glider gliding;
        int face; // font
        int flow; // shape of the path the lyrics flow along
        List<LyricLine> echoes = new List<LyricLine>(); // backing vocals in parentheses; shown below the lyrics
        readonly Canvas under = new Canvas();
        readonly Grid words = new Grid(); // everything but the character; fades out while the music is stopped
        double stoppedAt = -1;
        bool resting; // the music has been stopped for a while: the character watches the mouse
        FrameworkElement echo;
        int echoIndex = -1;
        int active = -1, requestId;
        bool polling, hideBackground = true;
        bool small = true;                             // show a small window at the bottom right when the text is covered
        bool hideWhenBusy = true, covered, miniClosed; // covered: the text is entirely behind windows and is not drawn
        bool lineGone; // the line was removed during a long gap
        readonly Dictionary<int, FrameworkElement> strip = new Dictionary<int, FrameworkElement>(); // what is on screen in word mode
        double textSize = 30;
        string message = "";
        IntPtr handle;
        DateTime retryAt = DateTime.MaxValue, durationBy = DateTime.MaxValue;

        static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Musiki-Lyrics", "ayarlar.txt");

        public LyricsWindow() : this(null) { }

        // owner: if set, this is the preview on the settings screen; it is never opened as a window, only its content is used.
        LyricsWindow(LyricsWindow owner)
        {
            this.owner = owner;
            Title = Program.Name;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            area = new Rect(0, 0, 560, HeightFor(textSize));
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            area.X = SystemParameters.WorkArea.Right - area.Width - 24;
            area.Y = SystemParameters.WorkArea.Bottom - area.Height - 24;

            header.FontSize = 13;
            header.Opacity = 0.65;
            header.TextTrimming = TextTrimming.CharacterEllipsis;
            header.TextAlignment = TextAlignment.Center;
            header.Margin = new Thickness(0, 0, 0, 8);

            stack.RenderTransform = scroll;
            viewport.RenderTransformOrigin = new Point(0.5, 0.5);
            viewport.RenderTransform = new TransformGroup { Children = { pulse, tilt, sway, glide } };
            gliding = new Glider(new double[2], v => { glide.X = v[0]; glide.Y = v[1]; });
            viewport.Children.Add(words);
            words.Children.Add(behind);
            words.Children.Add(stack);
            words.Children.Add(corner);
            corner.SetBinding(WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = stage });
            corner.SetBinding(HeightProperty, new System.Windows.Data.Binding("ActualHeight") { Source = stage });
            words.Children.Add(stage);
            words.Children.Add(under);
            words.Children.Add(ahead);
            viewport.Children.Add(notes);
            fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.18));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.82));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            // Scale the mask to the whole area, not to the visible content.
            viewport.Background = Veil;

            var dock = new DockPanel();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(viewport);
            panel.CornerRadius = new CornerRadius(18);
            panel.Padding = new Thickness(22, 14, 22, 14);
            panel.Child = dock;
            panel.Effect = null;
            Content = panel;

            viewport.SizeChanged += delegate
            {
                stack.Width = stage.Width = viewport.ActualWidth;
                stage.Height = viewport.ActualHeight;
                stack.UpdateLayout();
                Recenter();
            };
            if (owner != null) return;

            LoadSettings();
            SetArea(area);
            PutOnScreen(); // it may have been on a monitor that has been removed
            BuildMenu();
            ApplyBackground();
            ShowMessage("Bir müzik uygulamasında şarkı aç, sözleri burada akacak");
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(WndProc);
                MakeUntouchable();
                RegisterHotKey(handle, 1, 0x4003, 0x28); // Ctrl+Alt+Down arrow
                RegisterHotKey(handle, 2, 0x4003, 0x26); // Ctrl+Alt+Up arrow
                PinToDesktop();
            };

            var pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            pollTimer.Tick += async delegate { await Poll(); };
            pollTimer.Start();
            // Runs in step with the display while something moves, rarely otherwise.
            var idleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            idleTimer.Tick += delegate
            {
                Pace.Run(Wanted);
                if (!Pace.Running) Frame();
            };
            idleTimer.Start();
            Pace.Start(Dispatcher, Frame);
            var stateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            stateTimer.Tick += delegate
            {
                UpdateCovered(); UpdateMini(); UpdateScene();
                // Closely while windows open, close or change; otherwise events tell in time and a look now and then is enough.
                Relax();
                var wait = TimeSpan.FromMilliseconds(!OpenWindows.Still ? 30 : resting || covered || playingGame ? 250 : 100);
                if (stateTimer.Interval != wait) stateTimer.Interval = wait;
                var ask = TimeSpan.FromMilliseconds(covered && !mini.IsVisible ? 1000 : resting || playingGame ? 350 : 200);
                if (pollTimer.Interval != ask) pollTimer.Interval = ask;
                var look = TimeSpan.FromMilliseconds(!covered ? 60 : mini.IsVisible ? 100 : 400); // behind windows only the small window needs to know the line
                if (idleTimer.Interval != look) idleTimer.Interval = look;
            };
            stateTimer.Start();
            OpenWindows.Changed += delegate { UpdateCovered(); if (!OpenWindows.Still) stateTimer.Interval = TimeSpan.FromMilliseconds(30); }; // right when it happens, without waiting for the timer
            OpenWindows.Watch();
            mini = new MiniWindow(miniClosed);
            mini.Toggled += delegate { miniClosed = mini.Collapsed; SaveSettings(); };
            UpdateCovered();
        }

        // ---- Frame loop ----

        // ---- Preview on the settings screen ----

        readonly LyricsWindow owner; // the real window that the preview mirrors
        LyricsWindow demo;
        Grid frame;
        DateTime began;
        double loop = 1;
        string matched, spoken;

        bool Alive { get { return owner != null ? panel.IsVisible : IsVisible; } }
        double Position { get { return owner != null ? (Pace.UtcNow - began).TotalSeconds % loop : media.Position; } }

        bool Demoing
        {
            get
            {
                if (demo == null || !demo.Alive) return false;
                Window w = GetWindow(demo.panel);
                return w != null && w.WindowState != WindowState.Minimized;
            }
        }

        // A self-looping sample that shows lyrics with the same settings as the desktop.
        public FrameworkElement MakeDemo()
        {
            if (demo == null)
            {
                demo = new LyricsWindow(this);
                demo.Content = null;
                demo.panel.HorizontalAlignment = HorizontalAlignment.Center;
                demo.panel.Width = 568; // the real width arrives with Match on the first frame
                demo.frame = new Grid { Width = 568, Height = DemoHeight, ClipToBounds = true, Children = { demo.panel } };
            }
            return new Viewbox { Child = demo.frame, FlowDirection = FlowDirection.LeftToRight };
        }

        public const double DemoHeight = 140;

        // If a setting changed in the real window, brings the preview in line with it.
        void Match()
        {
            string now = string.Join("|", new object[] { Chance.Set, Chance.Has(Chance.Flow) ? 0 : owner.FlowNow, owner.wordMode, owner.lively, owner.face, Faces.Stamp, owner.textSize, owner.area.Width, owner.hideBackground,
                Outline.Set, Outline.Own, Outline.Thick, Scene.Sung, Scene.Rest, Scene.Edge, Lang.Code });
            if (now == matched) return;
            matched = now;
            flow = Chance.Has(Chance.Flow) ? Flows.Straight : owner.FlowNow; wordMode = owner.wordMode; lively = owner.lively; face = owner.face; textSize = owner.textSize; hideBackground = owner.hideBackground;
            area = owner.area;
            FontFamily = Faces.Of(face);
            Foreground = Ink();
            ApplyBackground();
            // Show the whole area; in a narrow one the text is not enlarged, so that two lines fit.
            panel.Width = area.Width;
            frame.Width = Math.Max(area.Width, Math.Max(568, textSize * 3.7 * 568 / DemoHeight));
            frame.Height = frame.Width * DemoHeight / 568;
            frame.UpdateLayout();

            string[] lines = { Lang.T("Her şarkı farklı bir akışla gelir"), Lang.T("Bir müzik uygulamasında şarkı aç, sözleri burada akacak") };
            var raw = new System.Text.StringBuilder();
            double at = 0.8;
            foreach (string line in lines)
            {
                raw.Append("[00:" + at.ToString("00.00", CultureInfo.InvariantCulture) + "]" + line + "\n");
                at += Math.Max(2.6, line.Length * 0.085);
            }
            loop = at + 0.9;
            if (spoken != lines[1]) { spoken = lines[1]; began = Pace.UtcNow; }
            current = new NowPlaying { Title = "demo", Duration = loop, Playing = true };
            leaving.Clear(); gliders.Clear(); RemoveNote();
            ShowLyrics(LyricsService.Build(true, raw.ToString(), 0));
        }

        bool Wanted { get { return Demoing || IsVisible && (Tweens.Any && panel.Visibility == Visibility.Visible || !covered && (gliders.Count > 0 || note != null && note.Moving || current != null && current.Playing)); } }
        double steppedAt;
        readonly Dictionary<FrameworkElement, Glider> gliders = new Dictionary<FrameworkElement, Glider>(); // springs of the words in the strip

        // Everything advances together in one frame: position, bending, coloring, effects.
        void Frame()
        {
            double now = Pace.Running ? Pace.Time : Pace.Clock, dt = Math.Max(0, Math.Min(0.1, now - steppedAt));
            steppedAt = now;
            if (owner != null && viewport.ActualWidth > 0) Match();
            if (lyrics != null && lyrics.Synced) Advance(Position + lyrics.Offset);
            Slide(dt);
            if (camera != null) camera.Step(dt);
            Tweens.Step(now);
            UpdateLine(); UpdateFlow(); if (owner == null && current != null && current.Playing) BeatFinder.Listen(current.Key); UpdateNote(); UpdateEcho(); UpdateEffects(); if (owner == null) UpdateBeat();
            Float(now, dt);
            Settle(dt);
            if (Demoing) demo.Frame();
        }

        // The lyrics never come to a halt while they are sung: they keep moving slowly toward the next word while the current one lasts,
        // and float a little even when nothing else happens. A spring joins the steps, so that a new word causes no jerk.
        void Float(double now, double dt)
        {
            double x = 0, y = 0;
            if (lively && lyrics != null && lyrics.Synced && active >= 0 && active < shown.Count && !lineGone && current != null && current.Playing)
            {
                double from = shown[active].Time - Lead(active), length = active + 1 < shown.Count ? shown[active + 1].Time - Lead(active + 1) - from : 3;
                length = Math.Max(0.1, Math.Min(5, length));
                double gone = Math.Max(0, Math.Min(1, (Position + lyrics.Offset - from) / length));
                double way = (wordMode ? 0.26 * Math.Min(1, length / 0.9) : 0.2 * Math.Min(1, length / 2.5)) * (1 - 2 * gone);
                x = 0.09 * Math.Sin(now * 0.6); y = 0.06 * Math.Sin(now * 0.47 + 1.3);
                if (Flows.Stacked(FlowNow)) y += way * 0.6; else x += way;
            }
            gliding.To(0, x * textSize, 900); gliding.To(1, y * textSize, 900);
            gliding.Step(dt);
        }

        int cutLine = -1, cutNext; // the line whose letters are being prepared, the next word to prepare

        // Prepares the letters of the coming line one word per frame, so that building it causes no hitch.
        void Prepare()
        {
            if (lyrics == null || !lyrics.Synced || covered) return;
            if (wordMode) // the few words about to appear
            {
                int from = active < 0 ? 0 : center + 1;
                if (cutLine != -2 || cutNext < from || cutNext > from + 5) { cutLine = -2; cutNext = from; }
                if (cutNext > from + 4 || cutNext >= units.Count) return;
                Ready(cutNext++, 1);
                return;
            }
            int line = active + 1;
            if (line >= shown.Count) return;
            if (cutLine != line) { cutLine = line; cutNext = 0; while (cutNext < units.Count && units[cutNext].Line < line) cutNext++; cutFit = -1; return; }
            if (cutNext >= units.Count || units[cutNext].Line != line) return;
            if (cutFit < 0) { cutFit = Fit(line); return; }
            Ready(cutNext++, cutFit);
        }

        void Ready(int k, double fit)
        {
            int set = RimsOf(k);
            if (set != 0 || Bent(k)) Cut.Ahead(units[k].Text, FontOf(k), textSize * fit * SizeOf(k), (set & ~(1 << Outline.Line)) != 0);
        }
        double cutFit;

        void Settle(double dt)
        {
            Prepare();
            if (wordMode) { foreach (UIElement e in stage.Children) { var word = e as WordBox; if (word != null) word.Settle(dt, true); } }
            else foreach (FrameworkElement e in lineWords.Values) ((WordBox)e).Settle(dt, false);
        }

        void Slide(double dt)
        {
            foreach (FrameworkElement box in new List<FrameworkElement>(gliders.Keys))
            {
                Glider g = gliders[box];
                bool moving = g.Step(dt);
                if (box.IsEnabled ? stage.Children.Contains(box) : moving && g[4] > 0.01) continue;
                gliders.Remove(box);
                stage.Children.Remove(box);
            }
        }

        // ---- Tracking the song ----

        async Task Poll()
        {
            if (polling) return;
            polling = true;
            try
            {
                NowPlaying np = await media.PollAsync();
                if (np == null)
                {
                    if (current != null)
                    {
                        current = null; requestId++;
                        header.Text = "";
                        ShowMessage("Bir müzik uygulamasında şarkı aç, sözleri burada akacak");
                    }
                    return;
                }
                bool changed = current == null || current.Key != np.Key;
                current = np;
                if (changed)
                {
                    requestId++; // the previous song's search is no longer valid
                    retryAt = DateTime.MaxValue; failed = 0;
                    header.Text = SongName(np);
                    ShowMessage("Sözler aranıyor…");
                    // The duration is needed to pick the right recording; if it does not arrive, search without it after 6 s.
                    durationBy = DateTime.UtcNow.AddSeconds(6);
                }
                bool waiting = durationBy != DateTime.MaxValue;
                if (waiting && (np.Duration > 0 || DateTime.UtcNow >= durationBy))
                {
                    durationBy = DateTime.MaxValue;
                    StartSearch(false);
                }
                else if (!waiting && DateTime.UtcNow >= retryAt) StartSearch(false);
            }
            catch (Exception ex)
            {
                // The player may close at that very moment; it is retried on the next round.
                System.Diagnostics.Debug.WriteLine(ex);
                media.Reconnect();
            }
            finally { polling = false; }
        }

        static string SongName(NowPlaying np)
        {
            return np.Artist.Length > 0 ? np.Artist + "  ·  " + np.Title : np.Title;
        }

        async void StartSearch(bool ignoreCache)
        {
            if (current == null) return;
            int id = ++requestId;
            NowPlaying np = current;
            retryAt = DateTime.MaxValue;
            header.Text = SongName(np);

            LyricsResult found = ignoreCache ? null : LyricsService.Load(np.Key, np.Duration);
            if (found == null)
            {
                if (np.Duration > 900) { ShowMessage("Bu bir şarkıya benzemiyor"); return; }
                ShowMessage("Sözler aranıyor…");
                try
                {
                    // Matching and merging the recordings takes a moment; not on the thread that draws.
                    found = await Task.Run(() => LyricsService.FindAsync(np.Artist, np.Title, np.Album, np.Duration));
                }
                catch (Exception)
                {
                    if (id != requestId) return;
                    ShowMessage("Söz sunucusuna ulaşılamadı, tekrar denenecek");
                    retryAt = DateTime.UtcNow.AddSeconds(Math.Min(120, 10 << Math.Min(4, failed++)));
                    return;
                }
                if (id != requestId) return; // the song changed in the meantime
                failed = 0;
                if (found != null) LyricsService.Save(np.Key, found);
            }
            if (found == null || found.Lines.Count == 0) { ShowMessage("Bu şarkının sözleri bulunamadı"); return; }
            ShowLyrics(found);
            if (!found.Dated) { await Compare(found, np, id); return; }
            LyricsResult better = null;
            try { better = await Task.Run(() => LyricsService.FindAsync(np.Artist, np.Title, np.Album, np.Duration)); }
            catch (Exception) { return; } // no connection: the ones at hand will do
            if (better == null || better.Lines.Count == 0 || found.Synced && !better.Synced) better = found;
            LyricsService.Save(np.Key, better);
            if (id == requestId && better.Raw != found.Raw && found.Offset == 0) ShowLyrics(better);
        }
        // Once for every song: do other recordings put these word times at another moment?
        async Task Compare(LyricsResult found, NowPlaying np, int id)
        {
            if (found.Checked || found.Offset != 0 || !found.Synced || !found.Lines.Exists(l => l.Words != null)) return;
            LyricsResult moved;
            try { moved = await Task.Run(() => LyricsService.CheckAsync(found, np.Artist, np.Title, np.Duration)); }
            catch (Exception) { return; } // no answer: asked again the next time it plays
            if (found.Offset != 0) return; // shifted by hand in the meantime
            LyricsResult right = moved ?? found;
            right.Checked = true;
            LyricsService.Save(np.Key, right);
            if (moved != null && id == requestId) ShowLyrics(moved);
        }

        int failed; // searches in a row that got no answer

        // ---- Display ----

        TextBlock MakeBlock(string text, double size, FontFamily font = null)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontFamily = font ?? FontFamily, // so that it is measured correctly even before it is on screen
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 5, 0, 5),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
        }

        // An almost invisible ground: the fade of plain text needs it, and it lets clicks reach the resting character.
        // While synced lyrics move it is taken away, otherwise the whole window would be redrawn on every frame.
        static readonly Brush Veil = Solid(0x000000, 1);
        void Ground() { viewport.Background = resting || lyrics == null || !lyrics.Synced ? Veil : null; }

        void ShowMessage(string text)
        {
            lyrics = null;
            viewport.OpacityMask = null;
            message = text;
            Ground();
            // While a song plays, status text appears only on the main screen; the desktop shows the note.
            header.Visibility = Visibility.Collapsed;
            if (current != null) { SetBlocks(new TextBlock[0]); return; }
            SetBlocks(new[] { MakeBlock(Lang.T(text), 18) });
            blocks[0].Opacity = 0.7;
            Recenter();
        }

        void ShowLyrics(LyricsResult r)
        {
            lyrics = r;
            var texts = new List<string>();
            foreach (LyricLine l in r.Lines) texts.Add(l.Text);
            if (owner == null) Tints.Learn(texts); // keep the language of the playing song
            if (owner == null && Faces.Read(texts)) FontFamily = Faces.Of(face);
            shown = Units(r);
            Ground();
            viewport.OpacityMask = r.Synced ? null : fade; // costly on every frame; only when needed
            viewport.ClipToBounds = !r.Synced; // keep long scrolling text inside the area
            var list = new List<TextBlock>();
            if (!r.Synced)
                foreach (LyricLine l in r.Lines) list.Add(MakeBlock(l.Text, 18));
            SetBlocks(list);
            header.Visibility = r.Synced ? Visibility.Collapsed : Visibility.Visible;
            Recenter();
            UpdateLine();
        }

        List<LyricLine> Units(LyricsResult r)
        {
            chorus.Clear(); turns.Clear();
            var seen = new HashSet<string>();
            List<LyricLine> mains = r.Lines;
            units = new List<LyricLine>();
            echoes = new List<LyricLine>();
            if (r.Synced) LyricsService.Split(r.Lines, out mains, out units, out echoes);
            RemoveEcho();
            foreach (LyricLine l in mains)
            {
                string key = LyricsService.Norm(l.Text);
                if (key.Length > 0 && !seen.Add(key)) chorus.Add(key);
            }
            kinds = Effects.Assign(units);
            spots.Clear();
            if (r.Synced && FlowNow == Flows.Corner) mains = Fold(mains); // the line numbers of the words are assigned accordingly
            if (wordMode && r.Synced && owner == null) units = LyricsService.Together(units, ref kinds);
            return wordMode && r.Synced ? units : mains;
        }

        // Corner turn does not go sentence by sentence: a sentence under 4 words turns at its end, a longer one at a random spot between 4 and 7 words.
        List<LyricLine> Fold(List<LyricLine> mains)
        {
            var result = new List<LyricLine>();
            var words = new Dictionary<int, List<LyricLine>>();
            foreach (LyricLine u in units)
            {
                List<LyricLine> own;
                if (!words.TryGetValue(u.Line, out own)) words[u.Line] = own = new List<LyricLine>();
                own.Add(u);
            }
            for (int i = 0; i < mains.Count; i++)
            {
                List<LyricLine> own;
                if (!words.TryGetValue(i, out own)) { result.Add(mains[i]); continue; }
                var cuts = Cuts(own, WidthOf(mains[i].Text), RowWidth, i + 1 < mains.Count ? mains[i + 1].Time : own[own.Count - 1].Time + 2, i * 7919 + mains[i].Text.Length * 31 + own[0].Text[0]);
                double until = i + 1 < mains.Count ? mains[i + 1].Time - 0.3 : double.MaxValue;
                if (cuts.Count > 0 && own[cuts[cuts.Count - 1]].Time > until) cuts.Clear(); // overlapping lines are not split
                bool again = chorus.Contains(LyricsService.Norm(mains[i].Text));
                cuts.Add(own.Count);
                for (int c = 0, from = 0; c < cuts.Count; from = cuts[c++])
                {
                    var text = new List<string>();
                    for (int k = from; k < cuts[c]; k++) { own[k].Line = result.Count; text.Add(own[k].Text); }
                    var piece = new LyricLine { Time = from == 0 ? mains[i].Time : own[from].Time, Text = LyricsService.Joined(text) };
                    if (again) chorus.Add(LyricsService.Norm(piece.Text));
                    result.Add(piece);
                }
            }
            return result;
        }

        // Where to turn within a sentence. The same line always turns at the same spot, so seeking does not change it.
        static List<int> Cuts(List<LyricLine> words, double width, double most, double end, int seed)
        {
            var cuts = new List<int>();
            var dice = new Random(seed);
            double letters = 0;
            foreach (LyricLine w in words) letters += w.Text.Length + 1;
            int from = 0;
            while (words.Count - from >= 4)
            {
                int n = Math.Min(dice.Next(4, 8), words.Count - from);
                Func<int, double> wide = c => { double sum = 0; for (int k = from; k < from + c; k++) sum += words[k].Text.Length + 1; return width * sum / letters; };
                Func<int, double> lasts = c => from + c < words.Count ? words[from + c].Time - words[from].Time : 99;
                while (n > 2 && wide(n) > most && lasts(n - 1) > 1) n--; // must fit on a single row
                while (from + n < words.Count && lasts(n) < 1.2 && wide(n + 1) * 0.7 < most) n++; // frequent turns make fast lyrics dizzying
                if (words.Count - from - n == 1) n += wide(n + 1) * 0.8 < most ? 1 : -1; // do not leave a single word behind
                int rest = words.Count - from;
                if (n < rest && end - words[from + n].Time < 1.1 && wide(rest) * 0.75 < most) n = rest; // a remainder that would flash by is not split off
                if (from + n >= words.Count) break;
                cuts.Add(from + n);
                from += n;
            }
            return cuts;
        }
        double RowWidth { get { return Math.Max(textSize * 3, area.Width * 0.95); } } // the widest lyrics that fit on a single row

        double WidthOf(string text)
        {
            TextBlock probe = MakeBlock(text, textSize * Faces.Size(face));
            probe.TextWrapping = TextWrapping.NoWrap;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width;
        }

        double Fit(int line) { return FlowNow == Flows.Corner ? Math.Max(0.4, Math.Min(1, RowWidth / Math.Max(1, LineWidth(line)))) : 1; }

        double LineWidth(int line)
        {
            if (!Uneven) return WidthOf(shown[line].Text);
            double sum = 0;
            for (int k = 0; k < units.Count; k++)
            {
                if (units[k].Line != line) continue;
                TextBlock probe = MakeBlock(units[k].Text, textSize * SizeOf(k), FontOf(k));
                probe.TextWrapping = TextWrapping.NoWrap;
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                sum += probe.DesiredSize.Width + textSize * 0.3;
            }
            return sum;
        }

        // ---- Random choices for each word ----

        readonly Dice chance = new Dice();
        int Roll(int what, int k, int count) { return chance.Roll(current != null ? current.Key : "", what, k, count); }
        static bool Uneven { get { return Chance.Has(Chance.Font | Chance.Size); } } // words of a line differ in height
        FontFamily FontOf(int k)
        {
            if (k < 0 || !Chance.Has(Chance.Font)) return FontFamily;
            int i = Roll(Chance.Font, k, Faces.Count);
            return Faces.Of(i, i);
        }
        double SizeOf(int k) // together with the font's own correction
        {
            return Faces.Size(k >= 0 && Chance.Has(Chance.Font) ? Roll(Chance.Font, k, Faces.Count) : face) * (k >= 0 && Chance.Has(Chance.Size) ? Chance.Sizes[Roll(Chance.Size, k, Chance.Sizes.Length)] : 1);
        }
        int RimsOf(int k) { return k >= 0 && Chance.Has(Chance.Rim) ? Chance.Rims[Roll(Chance.Rim, k, Chance.Rims.Length)] : Outline.Set; }
        int FlowOf(int k) { return Chance.Has(Chance.Flow) && k >= 0 ? Chance.Flows[Roll(Chance.Flow, k, wordMode ? Chance.Flows.Length : Chance.Shapes)] : FlowNow; }

        // With random motion some lines come around a corner. Not after a long gap, nor for lines too long for one row.
        readonly Dictionary<int, bool> turns = new Dictionary<int, bool>();
        bool Turning(int line)
        {
            if (!Chance.Has(Chance.Flow) || !lively || line < 1) return false;
            bool yes;
            if (turns.TryGetValue(line, out yes)) return yes;
            yes = Roll(Chance.Turn, line, 5) < 2;
            if (yes && wordMode)
            {
                int k = units.FindIndex(w => w.Line == line);
                yes = k > 0 && Sung(k) && Sung(k - 1) && Room(k - 1) < 5;
            }
            else if (yes) yes = Sung(line) && Sung(line - 1) && Room(line - 1) < 8 && LineWidth(line) <= RowWidth && LineWidth(line - 1) <= RowWidth;
            return turns[line] = yes;
        }

        // Does this line come around a corner? In the corner turn motion every line does.
        bool CornerIn(int line) { return !Chance.Has(Chance.Flow) && FlowNow == Flows.Corner || Turning(line); }

        // Word by word: the last word before a random corner and the first two after it are laid out along the corner.
        bool AtCorner(int k)
        {
            if (k >= units.Count) return false;
            int line = units[k].Line;
            if (k + 1 < units.Count && units[k + 1].Line != line && Turning(units[k + 1].Line)) return true;
            for (int back = 1; back <= 2 && k - back >= 0; back++) if (units[k - back].Line != line) return Turning(line);
            return false;
        }

        public void SetChance(int set)
        {
            Chance.Set = set;
            SaveSettings();
            spots.Clear();
            if (CanShift) Reflow();
        }

        // Splits the lines again and redraws the lyrics on screen.
        void Reflow()
        {
            shown = Units(lyrics);
            leaving.Clear();
            stage.Children.Clear(); DropAwaited(); awaited = -1;
            active = -1;
            UpdateLine();
        }

        void SetBlocks(IEnumerable<TextBlock> items)
        {
            active = -1;
            blocks.Clear();
            stack.Children.Clear();
            stage.Children.Clear(); DropAwaited(); awaited = -1;
            RemoveEcho();
            lineGone = false;
            foreach (TextBlock b in items) { blocks.Add(b); stack.Children.Add(b); }
            stack.UpdateLayout();
        }

        void UpdateLine()
        {
            if (lyrics == null) return;
            if (!lyrics.Synced) { Recenter(); return; }
            double pos = Position + lyrics.Offset;
            Advance(pos);
            Paint(pos);
        }

        // Colors the sung part from left to right. Tied to the song position: stops on pause, follows seeking.
        void Paint(double pos)
        {
            double grown = wordMode && lively && strip.ContainsKey(center) && center < units.Count ? Held(center, pos) : 1;
            if (camera != null && center + 1 < units.Count && units[center + 1].Line != units[center].Line) grown = Math.Min(grown, 1.1); // must not touch the word at the corner
            double push = grown > 1 && !Flows.Stacked(FlowNow) ? (grown - 1) * TextWidth(strip[center]) * Big / 2 : 0;
            if (wordMode && lively && FlowNow == Flows.Elastic && strip.ContainsKey(center) && center < units.Count)
            {
                // Keeps the stretching word off its neighbors; the extra room grows along with the word's own stretch.
                double from, till, all = TextWidth(strip[center]);
                Span(center, out from, out till);
                double gone = till > from ? Math.Max(0, Math.Min(1, (pos - from) / (till - from))) * all : 0;
                push += Flows.Stretch * textSize * Big * Math.Min(1, Math.Min(gone, all - gone) / (textSize * 0.4));
            }
            if (!wordMode && lively) Stand(pos);
            foreach (var pair in wordMode ? strip : lineWords)
            {
                if (pair.Key >= units.Count) continue;
                LyricLine u = units[pair.Key];
                double begin, end;
                Span(pair.Key, out begin, out end);
                double done = end > begin ? Math.Max(0, Math.Min(1, (pos - begin) / (end - begin))) : (pos >= begin ? 1 : 0);
                var clip = (RectangleGeometry)pair.Value.Tag;
                // The 10 units at both ends are room for the shadow.
                double w = done <= 0 ? 0 : done >= 1 ? TextWidth(pair.Value) + 40 : 10 + done * TextWidth(pair.Value);
                if (Math.Abs(clip.Rect.Width - w) > 0.1) clip.Rect = new Rect(0, 0, w, 2000);
                Shine(pair.Value, pos, begin, end);
                if (!lively) continue;
                if (wordMode) Moves.Grow(Body(pair.Value), pair.Key == center ? grown : 1, pair.Key < center ? -push : pair.Key > center ? push : 0);
                else
                {
                    // growing and pushing happen in Stand
                    // The sung word rises slightly from the line and stays there: one glance shows where we are in the line.
                    double near, hop = raised.TryGetValue(pair.Key, out near) ? -0.04 * textSize * near : 0, rest = FlowOf(pair.Key) == Flows.Straight ? -0.07 * textSize * Tweens.Out(Math.Max(0, Math.Min(1, (pos - begin) / 0.7))) : 0;
                    if (!Flows.Bends(FlowOf(pair.Key))) Moves.Lift(Body(pair.Value), hop + rest);
                }
            }
        }

        readonly Dictionary<int, double> crest = new Dictionary<int, double>(), raised = new Dictionary<int, double>(); // distance of the wave crest from the middle of the word; how far the word stands out

        // Position of the wave crest in the row that holds the word. Moves with the coloring and passes between words without a break;
        // it enters from the left of the row and leaves on the right.
        double Crest(int i, List<int> keys, double[] row, double[] mid, double pos)
        {
            double begin, end, speed = textSize * 7, gap = textSize * 0.13; // gap: half of the space between words
            int first = i, last = i;
            while (first > 0 && row[first - 1] == row[i]) first--;
            while (last + 1 < keys.Count && row[last + 1] == row[i]) last++;
            for (int k = first; k <= last; k++)
            {
                Span(keys[k], out begin, out end);
                double half = TextWidth(lineWords[keys[k]]) / 2 + gap;
                if (pos < begin && k == first) return mid[k] - half - (begin - pos) * speed;
                if (pos >= end && k == last) return mid[k] + half + (pos - end) * speed;
                if (pos < end) return mid[k] - half + 2 * half * Math.Max(0, pos - begin) / Math.Max(0.01, end - begin);
            }
            return mid[i];
        }

        DateTime sharpened;

        // Brings the words, one at a time and in order, to a resolution that stays sharp when they stand out.
        void Sharpen(List<int> keys, double pos)
        {
            if ((DateTime.UtcNow - sharpened).TotalMilliseconds < 45) return;
            foreach (int k in keys)
            {
                double begin, end;
                Span(k, out begin, out end);
                if (pos > end && k != keys[keys.Count - 1]) continue; // its turn has passed
                var layers = ((Grid)((Grid)lineWords[k]).Children[0]).Children;
                var below = layers[layers.Count - 2] as BentText; var above = ((Border)layers[layers.Count - 1]).Child as BentText;
                if (below == null || above == null || below.Sharp >= Dpi * 1.24) continue;
                below.Sharp = above.Sharp = Dpi * 1.25;
                ((WordBox)lineWords[k]).Sharpen(Dpi * 1.25);
                sharpened = DateTime.UtcNow;
                return;
            }
        }

        // In line mode the sung word stands out: it grows and pushes its neighbors aside; unsung words wait slightly dimmed.
        void Stand(double pos)
        {
            const double More = 0.17;
            var keys = new List<int>();
            foreach (int k in lineWords.Keys) if (k < units.Count) keys.Add(k);
            keys.Sort();
            int n = keys.Count;
            if (n == 0) return;
            var row = new double[n]; var grow = new double[n]; var wide = new double[n];
            FrameworkElement line = null;
            foreach (UIElement e in stage.Children) if (e.IsEnabled && e is TextBlock) line = (FrameworkElement)e;
            bool swings = CornerIn(active) && DateTime.UtcNow < swingEnds;
            if (swings)
                foreach (FrameworkElement old in leaving.Values)
                {
                    UIElement part = ((Grid)old).Children[0];
                    double clear = Clear(old);
                    if (clear < part.Opacity - 0.01) part.Opacity = clear;
                }
            bool wraps = line != null && line.RenderSize.Height > textSize * 2.2;
            var mid = new double[n];
            for (int i = 0; i < n; i++)
            {
                FrameworkElement box = lineWords[keys[i]];
                if (line == null || !line.IsAncestorOf(box)) continue;
                Point p = box.TransformToAncestor(line).Transform(new Point(box.RenderSize.Width / 2, 0));
                mid[i] = p.X;
                if (wraps) row[i] = Math.Round(p.Y / textSize);
            }
            crest.Clear(); raised.Clear();
            for (int i = 0; i < n; i++)
            {
                FrameworkElement box = lineWords[keys[i]];
                double begin, end, top = Crest(i, keys, row, mid, pos) - mid[i], reach = textSize * 0.6;
                Span(keys[i], out begin, out end);
                // Rises as the crest enters the word and sinks as it leaves: while one goes down, the next comes up.
                double ahead = Tweens.InOut(Math.Max(0, Math.Min(1, (TextWidth(box) / 2 - Math.Abs(top) + reach) / (2 * reach))));
                crest[keys[i]] = top; raised[keys[i]] = ahead;
                grow[i] = More * ahead + (Held(keys[i], pos) - 1) * (wraps ? 0.5 : 0.85); // keep stacked rows from touching
                wide[i] = grow[i] * TextWidth(box);
                double seen = 0.6 + 0.4 * Math.Max(0, Math.Min(1, 1 - (begin - pos) / 0.12));
                if (pos >= begin && pos < end) seen = 1;
                else if (pos >= end) seen = 1 - 0.3 * Tweens.InOut(Math.Min(1, (pos - end) / 0.3));
                if (swings) seen *= Clear(box);
                UIElement body = ((Grid)box).Children[0];
                if (Math.Abs(body.Opacity - seen) > 0.01) body.Opacity = seen;
            }
            Sharpen(keys, pos);
            bool pinned = CornerIn(active + 1); // keep the right end in place so that it does not touch the word waiting at the corner
            for (int i = 0; i < n; i++)
            {
                double push = 0;
                for (int j = 0; j < n; j++)
                    if (row[j] == row[i]) push += (j < i ? wide[j] : j > i ? -wide[j] : 0) / 2 - (pinned ? wide[j] / 2 : 0);
                Moves.Grow(Body(lineWords[keys[i]]), 1 + grow[i], push);
            }
        }

        // ---- Blending with the wallpaper ----

        // Looks at the wallpaper now and then; new colors apply from the next word on.
        void UpdateScene()
        {
            if (!blend || covered || !IsVisible || (DateTime.UtcNow - looked).TotalSeconds < 8) return;
            looked = DateTime.UtcNow;
            double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
            Scene.Look(new Rect(area.X / w, area.Y / h, area.Width / w, area.Height / h), a => Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!blend) return;
                a();
                Foreground = Ink();
            })));
        }

        static Brush Ink() // the unsung state of the text; the scene shows through faintly
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(Scene.On ? 232 : 255), (byte)(Scene.Rest >> 16), (byte)(Scene.Rest >> 8), (byte)Scene.Rest));
            b.Freeze();
            return b;
        }

        public const int SungPart = 0, RestPart = 1, RimPart = 2;

        // part: which color changes. rgb: -1 means automatic.
        public void SetColor(int part, int rgb)
        {
            if (part == SungPart) { Scene.OwnFill = rgb; Chance.Set &= ~Chance.Color; } else if (part == RestPart) Scene.OwnText = rgb; else { Outline.Own = rgb; Chance.Set &= ~Chance.RimColor; }
            Foreground = Ink();
            Redraw();
            SaveSettings();
        }

        public void SetOutline(int set, double thick)
        {
            if (set != Outline.Set) Chance.Set &= ~Chance.Rim;
            Outline.Set = set; Outline.Thick = thick;
            Redraw();
            SaveSettings();
        }

        // The unsung text of a box; null if it is not drawn from letter shapes.
        static BentText Lower(FrameworkElement box)
        {
            var layers = ((Grid)((Grid)box).Children[0]).Children;
            return layers[layers.Count - 2] as BentText;
        }

        // The echo and the highlighter advance with the coloring of the word.
        static void Follow(FrameworkElement box, double shut = 0)
        {
            BentText below = Lower(box);
            if (below != null && below.Follows) below.Progress(((RectangleGeometry)box.Tag).Rect.Width, shut);
        }

        void Redraw() // redraws the visible lyrics with the new colors
        {
            if (!CanShift) return;
            stage.Children.Clear(); DropAwaited(); awaited = -1;
            active = -1;
            UpdateLine();
        }

        public bool Blend { get { return blend; } }

        public void SetBlend(bool on)
        {
            blend = on;
            looked = DateTime.MinValue;
            if (!on) { Scene.Reset(); Foreground = Ink(); }
            SaveSettings();
        }

        // ---- Rhythm ----

        // Sways left and right with the drums and grows slightly on the bass. The kind of motion is chosen per song.
        void UpdateBeat()
        {
            bool on = rhythm && !covered && IsVisible && current != null && current.Playing && lyrics != null && lyrics.Synced;
            // Off: starting and stopping audio capture repeatedly crashed the Windows Audio service (2026-12-25). Do not enable before finding a safe way.
            const bool Safe = false;
            on = on && Safe;
            listener.Want(on);
            Beat b = on ? listener.Now() : new Beat();
            double turn = 0, x = 0, y = 0, much = 1 + 0.35 * b.Heft; // more in the loud parts
            switch (current != null ? Moves.Pick(current.Key, 3) : 0)
            {
                case 0: turn = 1.7 * b.Sway; x = 0.12 * b.Sway; y = -0.05 * b.Sway * b.Sway; break; // like a boat
                case 1: x = 0.2 * b.Sway; y = 0.05 * b.Go; break;                                   // side to side
                default: y = 0.11 * b.Sway; turn = 0.8 * b.Go; break;                               // like nodding
            }
            double size = 1 + 0.045 * b.Bass * b.Bass * much;
            if (Math.Abs(tilt.Angle - turn * much) > 0.01 || turn == 0) tilt.Angle = turn * much;
            if (Math.Abs(sway.X - x * much * textSize) > 0.05 || x == 0) sway.X = x * much * textSize;
            if (Math.Abs(sway.Y - y * much * textSize) > 0.05 || y == 0) sway.Y = y * much * textSize;
            if (Math.Abs(pulse.ScaleX - size) > 0.0008 || size == 1) pulse.ScaleX = pulse.ScaleY = size;
        }

        public bool Rhythm { get { return rhythm; } }

        public void SetRhythm(bool on) { rhythm = on; SaveSettings(); }

        // ---- Flow shape ----

        // How the words are placed. With random motion every word brings its own; a line stays straight and only its words differ.
        int FlowNow { get { return Chance.Has(Chance.Flow) ? wordMode ? AtCorner(Math.Max(0, center)) ? Flows.Corner : FlowOf(Math.Max(0, center)) : Flows.Straight : Flows.For(flow, current != null ? current.Key : ""); } }

        // Horizontal distance from the middle of the word to the middle of the area.
        double Across(FrameworkElement box)
        {
            if (wordMode && camera != null) // along the direction the camera faces
            {
                double turn = camera[2] * Math.PI / 180;
                return (Place(box).X - camera[0]) * Math.Cos(turn) + (Place(box).Y - camera[1]) * Math.Sin(turn);
            }
            if (wordMode) return Place(box).X;
            return box.TransformToAncestor(stage).Transform(new Point(box.RenderSize.Width / 2, 0)).X - stage.ActualWidth / 2;
        }

        // Bends the text along the path. Tied to the song position: stops on pause.
        void UpdateFlow()
        {
            if (lyrics == null || !lyrics.Synced || covered || !Alive) return;
            flowTick++; // checking the bend every few frames is enough; the center word and its neighbors are bent on different frames to spread the load
            double pos = Position + lyrics.Offset, half = textSize * 7, damp = 1;
            var boxes = wordMode ? strip : lineWords;
            if (Outline.Any || Chance.Has(Chance.Rim))
                foreach (var pair in boxes)
                {
                    BentText below = Lower(pair.Value);
                    if (below == null || !below.Follows || flowTick % 3 != 0 && !below.Is(Outline.Marker)) continue; // the echo opens slowly; the front of the highlighter must keep up
                    double begin, end = pos;
                    bool closes = !wordMode && below.Is(Outline.Echo) && pair.Key < units.Count; // in line mode the echo of a finished word closes, to avoid clutter
                    if (closes) Span(pair.Key, out begin, out end);
                    Follow(pair.Value, closes ? Tweens.InOut(Math.Max(0, Math.Min(1, (pos - end) / 0.4))) : 0);
                }
            var at = new Dictionary<int, double>();
            foreach (var pair in boxes)
                if ((Flows.Bends(FlowOf(pair.Key)) || pair.Key < units.Count && Bent(pair.Key)) && stage.IsAncestorOf(pair.Value) && pair.Value.IsEnabled && pair.Value.ActualWidth > 0) at[pair.Key] = Across(pair.Value);
            if (!wordMode)
            {
                half = textSize * 4;
                foreach (var a in at) half = Math.Max(half, Math.Abs(a.Value) + TextWidth(boxes[a.Key]) / 2);
                foreach (UIElement line in stage.Children)
                    if (line.IsEnabled && line.RenderSize.Height > textSize * 2.2) damp = 0.6; // keep stacked rows from touching
            }
            double calm = damp;
            foreach (var a in at)
            {
                FrameworkElement box = boxes[a.Key];
                int kind = FlowOf(a.Key);
                bool bends = Flows.Bends(kind);
                damp = !wordMode && Chance.Has(Chance.Flow) ? calm * 0.6 : calm; // neighbors do not share a path: keep them closer to the line
                if (!wordMode && kind == Flows.Elastic) damp *= 0.3; // words sit close together in a line; do not touch the neighbor
                if (!bends) kind = wordMode || !lively ? Flows.Swell : Flows.Ripple;
                var layers = ((Grid)((Grid)box).Children[0]).Children;
                var below = layers[layers.Count - 2] as BentText;
                if (below == null) continue;
                double scale = wordMode ? ((ScaleTransform)((TransformGroup)box.RenderTransform).Children[0]).ScaleX : 1;
                double w = ((RectangleGeometry)box.Tag).Rect.Width, pen = w > 10 && w < 10 + TextWidth(box) ? w : -1;
                double off = 0;
                if (kind == Flows.Ripple)
                {
                    if (!crest.TryGetValue(a.Key, out off)) continue;
                    double away = Math.Abs(off) - TextWidth(box) / 2; // a word far from the crest barely moves: drawing it rarely goes unnoticed
                    bool near = away < textSize * 0.2;
                    if ((flowTick + a.Key) % (near ? 1 : 4) == 0) below.Bend(kind, 0, 1, half, 0, below.ActualWidth / 2 + off, damp, w > 0 ? (BentText)((Border)layers[layers.Count - 1]).Child : null, double.NaN, near);
                    continue;
                }
                // The sung letter stands out with the same wave in the other flows too; in the bouncing one the letter already jumps by itself.
                double top = double.NaN;
                if (!wordMode && lively && kind != Flows.Hop && crest.TryGetValue(a.Key, out off))
                {
                    top = below.ActualWidth / 2 + off;
                    if (Math.Abs(off) - TextWidth(box) / 2 < textSize * 0.2) pen = Math.Max(pen, 1); // draw often while under the crest
                }
                // Outlined text is expensive to draw: the sung word is bent on every frame, waiting ones rarely; less often still where the whole word can ride along the path. Rising and falling still happen on every frame.
                if (!double.IsNaN(top) && Math.Abs(off) - TextWidth(box) / 2 > textSize * 2.4) top = double.NaN; // the crest does not reach this word
                bool rides = Flows.Rides(kind) && double.IsNaN(top);
                int every = rides ? Flows.Ride(kind, TextWidth(box) * scale, textSize, pen > 0, below.Is(Outline.Neon) || below.Is(Outline.Hollow)) : pen > 0 ? 1 : !below.Outlined ? 2 : below.Is(Outline.Neon) || below.Is(Outline.Solid) ? 4 : 3;
                if ((flowTick + Math.Abs(a.Key - (wordMode ? center : 0))) % every == 0) below.Bend(kind, a.Value, scale, half, pos, pen, damp, w > 0 ? (BentText)((Border)layers[layers.Count - 1]).Child : null, top, every == 1);
                if (bends) Moves.Lift(Body(box), Flows.Y(kind, a.Value, textSize, half, pos) * damp / scale);
                Moves.Tilt(Body(box), rides ? Flows.Slope(kind, a.Value, textSize, half, pos, damp) - below.Tilt : 0);
            }
        }

        // Coloring lasts as long as the word is on screen: it starts the moment the word arrives and ends as it makes way for the next one.
        void Span(int k, out double begin, out double end)
        {
            LyricLine u = units[k];
            double gap = k + 1 < units.Count ? units[k + 1].Time - u.Time : 2.5;
            bool last = k + 1 >= units.Count || units[k + 1].Line != u.Line;
            double lead = wordMode ? 0.2 : last ? Math.Min(0.45, gap * 0.5) : 0;
            begin = u.Time - (wordMode ? 0.2 - Math.Min(0.1, gap * 0.2) : 0);
            end = u.Time + gap - lead;
            // Silence after the end of a line does not count toward the word; lasts until its end if known, otherwise up to 2.5 seconds.
            if (last) end = Math.Min(end, u.End > 0 ? Math.Max(u.End, u.Time + 0.25) : u.Time + 2.5);
        }

        // Word effects: moves the word and has the surroundings drawn.
        void UpdateEffects()
        {
            var live = new List<LiveEffect>();
            bool possible = lively && !covered && Alive && lyrics != null && lyrics.Synced;
            if (possible)
            {
                double pos = Position + lyrics.Offset, begin, end;
                foreach (var pair in wordMode ? strip : lineWords)
                {
                    int k = pair.Key;
                    if (k >= kinds.Length || kinds[k].Length == 0 || !viewport.IsAncestorOf(pair.Value) || !pair.Value.IsEnabled) continue;
                    Span(k, out begin, out end);
                    Moves.SetPose(Body(pair.Value), Effects.PoseOf(kinds[k], pos - begin, end - begin, textSize));
                    if (kinds[k] == "bye") ((Grid)((Grid)pair.Value).Children[0]).Clip = Effects.Crumble(pos - begin, end - begin, k % 97, pair.Value.RenderSize);
                    if (pos < begin || (pos > end && spots.ContainsKey(k))) continue;
                    Size size = pair.Value.RenderSize;
                    if (size.Width > 20 && size.Height > 30) // 10: room for the shadow, 5: line spacing
                        spots[k] = camera != null || !wordMode && CornerIn(active) ? Upright(pair.Value, size) : pair.Value.TransformToAncestor(viewport).TransformBounds(new Rect(10, 15 + Moves.Lifted(Body(pair.Value)), size.Width - 20, size.Height - 30));
                }
                foreach (int k in new List<int>(spots.Keys))
                {
                    if (k >= kinds.Length) { spots.Remove(k); continue; }
                    Span(k, out begin, out end);
                    if (pos < begin || pos > end + Effects.Linger) { spots.Remove(k); continue; }
                    double seen = 1;
                    FrameworkElement old;
                    if (!wordMode && !lineWords.ContainsKey(k) && leaving.TryGetValue(k, out old)) // the effect of a line that swings out leaves with it
                    {
                        if (!viewport.IsAncestorOf(old)) { spots.Remove(k); continue; }
                        spots[k] = Upright(old, old.RenderSize);
                        seen = gone.Opacity;
                    }
                    live.Add(new LiveEffect { Kind = kinds[k], Text = units[k].Text, Font = FontOf(k), Word = spots[k], Age = pos - begin, Span = end - begin, Seed = k % 97, Seen = seen });
                }
            }
            behind.Show(live, textSize);
            ahead.Show(live, textSize);
        }

        // The longer a word is held, the more it grows: unchanged for the first third of a second, then slowly up to 50%,
        // returning to its old size when it ends. Never grows beyond the area.
        double Held(int k, double pos)
        {
            LyricLine u = units[k];
            bool inside = k + 1 < units.Count && units[k + 1].Line == u.Line;
            if (!inside && u.End <= 0) return 1; // end of line: how long it was held is unknown
            double end = inside ? units[k + 1].Time - 0.05 : u.End, length = end - u.Time;
            if (k + 1 < units.Count) end = Math.Min(end, units[k + 1].Time - 0.05);
            if (length < 0.7 || pos <= u.Time) return 1;
            double sung = Math.Min(pos, end) - u.Time;
            double grow = 0.5 * (1 - Math.Exp(-Math.Max(0, sung - 0.3) / 1.1));
            FrameworkElement box;
            if (wordMode && strip.TryGetValue(k, out box))
                grow = Math.Min(grow, Math.Max(0, viewport.ActualWidth * 0.95 / Math.Max(1, TextWidth(box) * Big) - 1));
            double back = inside ? Math.Max(0, Math.Min(1, (end - pos) / 0.18)) : 1 - Math.Max(0, Math.Min(1, (pos - end) / 0.35));
            return 1 + grow * back * back * (3 - 2 * back);
        }
        void Advance(double pos)
        {
            int i = -1;
            while (i + 1 < shown.Count && shown[i + 1].Time - Lead(i + 1) <= pos) i++;
            if (lineGone && i == active && !Silent(i, pos)) active = -1; // seeked back: let the line come in again
            if (i == active)
            {
                if (toAwait != null && !lineGone && pos > shown[i].Time + Math.Max(0.12, SwingTime(i) / 1000.0 - Lead(i) + 0.03)) { TextBlock b = toAwait; toAwait = null; Await(b, i); }
                // Long solo or gap: do not leave a finished line hanging on screen.
                if (!lineGone && Silent(i, pos))
                {
                    lineGone = true;
                    DropAwaited(); awaited = -1;
                    foreach (UIElement old in stage.Children) Leave((FrameworkElement)old, true);
                }
                return;
            }
            active = i;
            lineGone = Silent(i, pos);
            bool sung = Sung(i) && !lineGone;
            if (wordMode && sung)
            {
                // The duration is the time the strip takes to slide by one word; shorter for fast lyrics.
                ShowWord(i, (int)Math.Max(60, Math.Min(lively ? 0.42 : 0.26, Room(i) * 0.8) * 1000));
                return;
            }
            if (!sung) { DropAwaited(); awaited = -1; }
            foreach (UIElement old in stage.Children) Leave((FrameworkElement)old, !sung);
            if (sung) Enter(i, Lead(i)); // otherwise an instrumental part: the screen stays empty
        }

        // The moment the sung part ends: right after the last word if its end is known, otherwise with some margin.
        double QuietFrom(int i)
        {
            int k = i;
            if (!wordMode)
            {
                k = -1;
                for (int n = 0; n < units.Count && units[n].Line <= i; n++) if (units[n].Line == i) k = n;
            }
            if (k < 0 || k >= units.Count) return shown[i].Time + 4;
            double begin, end;
            Span(k, out begin, out end);
            return Math.Max(end, shown[i].Time) + (units[k].End > 0 ? 0.35 : 1);
        }

        // The lyrics ended and the next ones are at least three seconds away: the text leaves and the note takes its place.
        bool Silent(int i, double pos)
        {
            if (!Sung(i) || pos < shown[i].Time + 0.3) return false;
            int next = i + 1;
            while (next < shown.Count && !Sung(next)) next++;
            double to = next < shown.Count ? shown[next].Time - Lead(next) : current != null ? current.Duration : 0;
            if (to - shown[i].Time < 3.5) return false;
            double from = QuietFrom(i);
            return pos >= from && to - from >= 3;
        }

        bool Sung(int i) { return i >= 0 && i < shown.Count && shown[i].Text != "\u266A"; }

        // A line enters this long before its lyrics start and has settled exactly on time.
        // Shorter for fast lyrics, so as not to steal too much of the previous line's time.
        double Lead(int i)
        {
            if (wordMode) return 0.2; // everything slides evenly; not shortened even for fast lyrics
            const double Full = 0.45;
            return i == 0 ? Full : Math.Min(Full, (shown[i].Time - shown[i - 1].Time) * 0.25);
        }

        // Music is playing but there are no lyrics on screen: intro, solo, instrumental part or a song without lyrics.
        bool Wordless
        {
            get
            {
                if (current == null) return false;
                if (lyrics == null) return true;
                return lyrics.Synced && (active < 0 || lineGone || shown[active].Text == "\u266A");
            }
        }

        // In a wordless part a single note stands and fills from left to right over the time until the lyrics start.
        // For a song with no lyrics at all, the fill follows the whole song.
        void UpdateNote()
        {
            Rest();
            bool idle = resting && !Wordless;
            if (!Wordless && !resting || covered || !Alive) { if (note != null) HideNote(); return; }
            double pos = Position + (lyrics != null ? lyrics.Offset : 0), from = 0, to = 0;
            if (idle) from = to = -2;
            else if (lyrics == null) to = message.StartsWith("Sözler aranıyor", StringComparison.Ordinal) ? 0 : current.Duration;
            else
            {
                int last = active, next = active + 1; // last: the last one sung
                while (last >= 0 && !Sung(last)) last--;
                while (next < shown.Count && !Sung(next)) next++;
                if (last >= 0)
                {
                    from = QuietFrom(last);
                    if (last + 1 < shown.Count && !Sung(last + 1)) from = Math.Min(from, shown[last + 1].Time);
                }
                to = next < shown.Count ? shown[next].Time - Lead(next) : current.Duration;
                if (to - from < 2 && !resting) { HideNote(); return; } // a gap that is over in the blink of an eye
            }
            if (note != null && noteStart != from) HideNote();
            if (note == null)
            {
                if (viewport.ActualWidth <= 0) return;
                double size = Math.Min(textSize * 1.2, viewport.ActualWidth * 0.8 / 4.9);
                note = new Nod(size, Ink(), (lively ? Tints.Word("\u266A") : Tints.Plain).Fill, Tints.Plain.Fill, Shadow());
                noteStart = from;
                Canvas.SetLeft(note, (viewport.ActualWidth - note.Width) / 2);
                Canvas.SetTop(note, (viewport.ActualHeight - note.Height) / 2);
                note.Opacity = 0;
                Nod made = note;
                note.MouseLeftButtonDown += (s, e) => { made.Poke(); if (e.ClickCount == 2) AskToQuit(made); };
                notes.Children.Add(note);
                // The note appears while the text fades out; it follows slightly later so that they do not overlap.
                double wait = stage.Children.Count > 0 || idle ? 380 : 0;
                Tweens.To(note, OpacityProperty, 1, 500, null, wait);
            }
            double done = to > from ? Math.Max(0, Math.Min(1, (pos - from) / (to - from))) : 0;
            bool playing = current != null && current.Playing;
            Point? look = playing ? null : MouseFrom(note);
            note.Outfit = current != null ? Effects.CostumeOf(current.Artist) : "";
            note.Step(steppedAt, playing, done, look);
            Touchable(look.HasValue && Math.Abs(look.Value.X) < 2.45 && Math.Abs(look.Value.Y) < 0.7);
        }

        // Clicks normally pass through to the desktop. Only while the mouse is on the resting character does the window take them.
        bool touchable;
        void Touchable(bool on)
        {
            if (on == touchable || owner != null || handle == IntPtr.Zero) return;
            touchable = on;
            if (note != null) note.IsHitTestVisible = on;
            int style = GetWindowLong(handle, ExStyle);
            SetWindowLong(handle, ExStyle, on ? style & ~Transparent : style | Transparent);
        }

        void AskToQuit(Nod nod)
        {
            PresentationSource source = PresentationSource.FromVisual(nod);
            if (source == null) return;
            Matrix m = source.CompositionTarget.TransformFromDevice;
            AskWindow.Show(new Rect(m.Transform(nod.PointToScreen(new Point(0, 0))), m.Transform(nod.PointToScreen(new Point(nod.Width, nod.Height)))), () => Application.Current.Shutdown());
        }

        void Rest()
        {
            bool playing = owner != null || current != null && current.Playing;
            if (playing) stoppedAt = -1; else if (stoppedAt < 0) stoppedAt = steppedAt;
            bool now = !playing && (current == null || steppedAt - stoppedAt > 0.5);
            if (now == resting) return;
            resting = now;
            Ground();
            Tweens.To(words, OpacityProperty, now ? 0 : 1, now ? 420 : 200);
            Tweens.To(header, OpacityProperty, now ? 0 : 0.65, now ? 420 : 200);
        }

        // The mouse relative to the middle of the character, in units of its size.
        static Point? MouseFrom(Nod nod)
        {
            CursorPoint p;
            if (PresentationSource.FromVisual(nod) == null || !GetCursorPos(out p)) return null;
            Point mid = nod.PointToScreen(new Point(nod.Width / 2, nod.Height / 2)), edge = nod.PointToScreen(new Point(nod.Width / 2 + nod.Height / 1.4, nod.Height / 2));
            double unit = Math.Max(1, (edge - mid).Length);
            return new Point((p.X - mid.X) / unit, (p.Y - mid.Y) / unit);
        }
        struct CursorPoint { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint p);

        void HideNote()
        {
            if (note == null) return;
            Touchable(false);
            FrameworkElement old = note;
            note = null;
            Tweens.To(old, OpacityProperty, 0, 260, null, 0, () => notes.Children.Remove(old));
        }

        // Backing vocals: appear below the main lyrics in small text, at their own time, and are colored as they are sung.
        void UpdateEcho()
        {
            double pos = Position + (lyrics != null ? lyrics.Offset : 0), height = viewport.ActualHeight;
            int now = EchoAt(pos);
            if (now != echoIndex)
            {
                if (echo != null)
                {
                    FrameworkElement old = echo;
                    Tweens.To(old, OpacityProperty, 0, 200, null, 0, () => under.Children.Remove(old));
                    echo = null;
                }
                echoIndex = now;
                if (now >= 0 && viewport.ActualWidth > 0)
                {
                    double size = textSize * 0.6, room = viewport.ActualWidth * 0.95;
                    echo = Painted(echoes[now].Text, 1, size);
                    if (TextWidth(echo) > room) echo = Painted(echoes[now].Text, 1, size * room / TextWidth(echo));
                    Canvas.SetLeft(echo, (viewport.ActualWidth - echo.DesiredSize.Width) / 2);
                    Canvas.SetTop(echo, height);
                    echo.Opacity = 0;
                    under.Children.Add(echo);
                    Tweens.To(echo, OpacityProperty, 0.8, 200);
                    Moves.Enter(Body(echo), 0, 0, 1, size, 260, TimeSpan.Zero);
                }
            }
            if (echo == null) return;
            double half = note != null ? textSize * 1.1 : textSize * (FlowNow == Flows.Wave ? 1.22 : wordMode && Flows.Stacked(FlowNow) ? 1.5 : 0.85); // half the height of the lyrics above
            if (!wordMode)
                foreach (UIElement line in stage.Children)
                    if (line.IsEnabled) half = Math.Max(half, line.RenderSize.Height / 2);
            double top = Math.Min(height / 2 + half - 5, height - echo.DesiredSize.Height + 12); // keep multi-row lyrics inside the area
            if (Math.Abs(Canvas.GetTop(echo) - top) > 0.5) Canvas.SetTop(echo, top);
            LyricLine e = echoes[now];
            double done = Math.Max(0, Math.Min(1, (pos - e.Time) / Math.Max(0.3, e.End - e.Time)));
            double w = done <= 0 ? 0 : 10 + done * TextWidth(echo);
            var clip = (RectangleGeometry)echo.Tag;
            if (Math.Abs(clip.Rect.Width - w) > 0.1) { clip.Rect = new Rect(0, 0, w, 2000); Follow(echo); }
        }

        // The backing vocal that should be on screen right now; -1 if none.
        int EchoAt(double pos)
        {
            if (lyrics == null || !lyrics.Synced) return -1;
            int i = -1;
            while (i + 1 < echoes.Count && echoes[i + 1].Time - 0.2 <= pos) i++;
            return i >= 0 && pos < Math.Max(echoes[i].End + 0.5, echoes[i].Time + 1.2) ? i : -1;
        }

        void RemoveEcho() { echo = null; echoIndex = -1; under.Children.Clear(); }

        void RemoveNote() { note = null; notes.Children.Clear(); }
        // Time from the line to the next one.
        double Room(int i)
        {
            if (i + 1 < shown.Count) return shown[i + 1].Time - shown[i].Time;
            return current != null && current.Duration > shown[i].Time ? current.Duration - shown[i].Time : 4;
        }

        Effect Shadow()
        {
            return hideBackground ? new DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Color = Color.FromRgb((byte)(Scene.Edge >> 16), (byte)(Scene.Edge >> 8), (byte)Scene.Edge), Opacity = 1 } : null;
        }

        static double Dpi { get { return WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; } }

        // Draws the text with its shadow once and keeps it as an image; not recomputed while moving.
        // sharpUpTo: stays sharp when enlarged up to this factor.
        FrameworkElement Cached(TextBlock text, double sharpUpTo = 1)
        {
            text.Effect = Shadow();
            return new Border
            {
                Child = text,
                Padding = new Thickness(10), // keep the shadow from being cut off
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CacheMode = new BitmapCache(Dpi * sharpUpTo)
            };
        }

        // The words of a line side by side, each a box of its own.
        TextBlock Compose(int line, double fit, Dictionary<int, FrameworkElement> into)
        {
            TextBlock b = MakeBlock("", textSize * fit);
            if (Uneven) { b.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; b.LineHeight = textSize * fit * 1.5; } // rows stay equally far apart
            for (int k = 0; k < units.Count; k++)
            {
                if (units[k].Line != line) continue;
                FrameworkElement box = Painted(units[k].Text, lively ? 0.75 : 1, textSize * fit, Bent(k), k); // avoids a hitch while a line is built in one frame; Sharpen makes it crisp shortly after
                box.Margin = new Thickness(-10); // the shadow margin must not spread the line layout
                if (into.Count > 0 && !LyricsService.Glued(units[k - 1].Text, units[k].Text)) b.Inlines.Add(new System.Windows.Documents.Run(" "));
                b.Inlines.Add(new System.Windows.Documents.InlineUIContainer(box));
                into[k] = box;
            }
            return b;
        }

        // Words enter one after another, sliding up from below and fading in.
        void Enter(int line, double lead)
        {
            HideNote();
            DropCorner();
            DropAwaited();
            bool waited = awaited == line, swings = Swinging(line); // waited: this line was waiting at the corner
            double fit = Fit(line);
            lineWords.Clear();
            TextBlock b = Compose(line, fit, lineWords);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform() } };
            // Even the last word is in place by the end: half the time is for the order, half for the motion.
            double wait = stage.Children.Count > 0 ? Math.Min(0.09, lead * 0.22) : 0; // clear the old line so that they do not overlap
            double spread = lineWords.Count > 1 ? (lead - wait) * 0.5 : 0;
            int length = (int)Math.Max(60, (lead - wait - spread) * 1000), n = 0;
            int style = lively ? Moves.Pick(shown[line].Text, Moves.Entrances) : 0;
            foreach (FrameworkElement box in lineWords.Values)
            {
                TimeSpan begin = TimeSpan.FromSeconds(wait + (lineWords.Count > 1 ? spread * n / (lineWords.Count - 1) : 0));
                box.Opacity = 0;
                Tweens.To(box, OpacityProperty, 1, length, null, begin.TotalMilliseconds);
                if (!Flows.Stacked(FlowNow) && !swings) Moves.Enter(Body(box), style, n, Power(shown[line].Text), textSize, (int)(length * 1.4), begin);
                n++;
            }
            stage.Children.Add(b);
            awaited = -1; toAwait = CornerIn(line + 1) ? b : null; // the waiting line is prepared after the turn ends: doing both in one frame causes a hitch
            if (swings)
            {
                if (waited) foreach (FrameworkElement box in lineWords.Values) box.Opacity = SideOpacity; // continue from there with the brightness it had
                Swing(b, true, SwingTime(line), waited);
                return;
            }
            if (!Flows.Stacked(FlowNow)) return;
            // The line rotates as a whole or approaches from afar.
            var whole = (TransformGroup)b.RenderTransform;
            var size = (ScaleTransform)whole.Children[0]; var move = (TranslateTransform)whole.Children[1];
            bool drum = FlowNow == Flows.Drum;
            size.ScaleX = drum ? 0.75 : 0.3; size.ScaleY = drum ? 0.1 : 0.3; move.Y = textSize * (drum ? 1.3 : 0.6);
            int time = (int)Math.Max(80, lead * 1100);
            Func<double, double> glide = lively ? (Func<double, double>)Tweens.Spring : Tweens.Out;
            Tweens.To(size, ScaleTransform.ScaleXProperty, 1, time, glide);
            Tweens.To(size, ScaleTransform.ScaleYProperty, 1, time, glide);
            Tweens.To(move, TranslateTransform.YProperty, 0, time, glide);
        }

        // A random corner is only turned if the line was really waiting there, such as not right after seeking.
        bool Swinging(int line) { return Turning(line) ? awaited == line : CornerIn(line); }

        // The turn lasts long enough to be easy on the eyes; if the lyrics are very dense, it ends within the first half of the line.
        int SwingTime(int line)
        {
            double lead = Lead(line);
            return (int)Math.Max(120, Math.Max(lead * 1300, Math.Min(420, (lead + Room(line) * 0.5) * 1000)));
        }

        readonly Dictionary<int, FrameworkElement> leaving = new Dictionary<int, FrameworkElement>(); // words of the line that swings out
        FrameworkElement gone; // that line
        DateTime swingEnds; // the moment the turn ends

        // During a turn, a word nearing the top or bottom edge of the window fades instead of being cut. 1: fully visible.
        // A mask over the whole stage did the same job but dropped frames.
        double Clear(FrameworkElement box)
        {
            if (!viewport.IsAncestorOf(box)) return 1;
            GeneralTransform to = box.TransformToAncestor(viewport);
            double w = box.RenderSize.Width, h = box.RenderSize.Height, middle = viewport.ActualHeight / 2;
            double a = to.Transform(new Point(10, h / 2)).Y, b = to.Transform(new Point(w - 10, h / 2)).Y;
            double left = middle + spill - textSize * 0.4 - Math.Max(Math.Abs(a - middle), Math.Abs(b - middle));
            return Math.Max(0, Math.Min(1, left / (textSize * 1.1)));
        }
        // Corner turn in line mode: the new line straightens by rotating around its start, the old one leaves by rotating around its end.
        // joined: the two lines are connected at the corner and move together, as if the stage were turning in one piece.
        void Swing(TextBlock b, bool comes, int time, bool joined = false)
        {
            b.Measure(new Size(Math.Max(1, viewport.ActualWidth), double.PositiveInfinity));
            double half = b.DesiredSize.Width / 2, turn = Corner(active);
            var spin = new RotateTransform(comes ? turn : 0, comes ? -half : half, 0); var slide = new TranslateTransform(comes ? half + (joined ? awaitedAt : 0) : 0, 0);
            var whole = (TransformGroup)b.RenderTransform;
            whole.Children.Add(spin); whole.Children.Add(slide);
            if (comes) swingEnds = DateTime.UtcNow.AddMilliseconds(time + 60);
            Func<double, double> ease = Tweens.InOut;
            Tweens.To(spin, RotateTransform.AngleProperty, comes ? 0 : -turn, time, ease);
            Tweens.To(slide, TranslateTransform.XProperty, comes ? 0 : -half - (joined ? awaitedHalf : 0), time, ease);
        }

        // In line mode the next line waits at a right angle at the end of the sung one. Not shown for long lines that wrap.
        int awaited = -1; // the line waiting at the corner
        TextBlock toAwait;
        double awaitedAt, awaitedHalf; // distance of the corner from the center, half size of the waiting line

        void Await(TextBlock b, int line)
        {
            awaited = -1;
            int next = line + 1;
            if (!lively || !Sung(next) || Room(line) > 12 || b.DesiredSize.Height > textSize * 2.2) return;
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), Opacity = 0 };
            bool mixed = Chance.Set != 0; // every word looks different: build it word by word, as it will come in
            FrameworkElement text = mixed ? Compose(next, Fit(next), new Dictionary<int, FrameworkElement>()) : Painted(shown[next].Text, 1, textSize * Fit(next));
            if (mixed) text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            row.Children.Add(text);
            double half = (mixed ? text.DesiredSize.Width : TextWidth(text)) / 2, room = viewport.ActualWidth / 2;
            if (half > room) return; // a line that does not fit will wrap
            awaitedHalf = half; awaitedAt = b.DesiredSize.Width / 2 + textSize * 0.72;
            double turn = Corner(next), seen = textSize * 4.6 / Math.Max(1, 2 * half);
            if (seen < 1) // the end that leaves the window fades softly
                row.OpacityMask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Black, 0), new GradientStop(Colors.Black, seen * 0.55), new GradientStop(Colors.Transparent, seen) }, 0);
            row.RenderTransform = new TransformGroup { Children = { new RotateTransform(turn, -half, 0), new TranslateTransform(awaitedAt + half, turn > 0 ? -textSize * 0.25 : textSize * 0.25) } };
            corner.Children.Clear();
            corner.Children.Add(row);
            awaited = next;
            Tweens.To(row, OpacityProperty, SideOpacity, 350);
        }

        void DropAwaited()
        {
            toAwait = null;
            corner.Children.Clear();
        }

        // Light cast by a color word: a blurred copy of the text and a glow spreading behind it.
        // Drawn once and kept; only its brightness changes while sung. Takes no space in the layout.
        FrameworkElement Halo(string text, double size, Tint tint, FontFamily font)
        {
            TextBlock copy = MakeBlock(text, size, font);
            copy.Foreground = tint.Light;
            copy.Effect = new BlurEffect { Radius = size * 0.45, RenderingBias = RenderingBias.Performance };
            copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = copy.DesiredSize.Width, h = copy.DesiredSize.Height, reach = size * 1.5;
            var beam = new RadialGradientBrush();
            foreach (var stop in new[] { new[] { 0.0, 0.55 }, new[] { 0.35, 0.3 }, new[] { 0.7, 0.08 }, new[] { 1.0, 0.0 } })
                beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * stop[1]), tint.Glow.R, tint.Glow.G, tint.Glow.B), stop[0]));
            var area = new System.Windows.Shapes.Ellipse { Width = w + 2 * reach, Height = h + 2 * reach, Fill = beam };
            if (tint.Light is LinearGradientBrush) { area.Fill = tint.Light; area.OpacityMask = beam; } // rainbow
            var halo = new Canvas { Opacity = 0, IsHitTestVisible = false, Tag = tint.Glow.R > 230 && tint.Glow.G > 230 ? 0.25 : 0.65, CacheMode = new BitmapCache(0.75) }; // something blurry does not need full resolution
            Canvas.SetLeft(area, 10 - reach); Canvas.SetTop(area, 10 - reach);
            Canvas.SetLeft(copy, 10); Canvas.SetTop(copy, 10); // 10: room for the shadow
            halo.Children.Add(area);
            halo.Children.Add(copy);
            return halo;
        }

        // The light comes on as the word starts, breathes gently while it is sung, then dims.
        static void Shine(FrameworkElement box, double pos, double begin, double end)
        {
            var body = (Grid)((Grid)box).Children[0];
            if (body.Children.Count < 3) return;
            double on = Math.Max(0, Math.Min(1, (pos - begin) / 0.18));
            double off = Math.Max(0, Math.Min(1, (pos - end) / 0.6));
            double dim = (double)((FrameworkElement)body.Children[0]).Tag; // black text; unreadable if its light is dimmed
            double light = on * (1 - dim * off) * (0.9 + 0.1 * (1 - off) * Math.Sin((pos - begin) * 7));
            if (Math.Abs(body.Children[0].Opacity - light) > 0.015) body.Children[0].Opacity = light;
        }

        // The body of the text, moved independently of its place on screen.
        static TransformGroup Body(FrameworkElement box) { return (TransformGroup)((Grid)box).Children[0].RenderTransform; }

        double Power(string line) { return chorus.Contains(LyricsService.Norm(line)) ? 1.3 : 0.9; } // motions are bigger in the chorus

        // Two texts on top of each other: white below, colored above. The colored one shows as far as the clip in the box's Tag.
        // Both are kept as images, so only the clip changes while coloring.
        FrameworkElement Painted(int k, double sharpUpTo) { return Painted(units[k].Text, sharpUpTo, textSize, Bent(k), k); }

        // bent: text that can bend along the flow shape. k: which word it is, for the random choices; -1: none.
        FrameworkElement Painted(string text, double sharpUpTo, double size, bool bent = false, int k = -1)
        {
            size *= SizeOf(k);
            FontFamily font = FontOf(k);
            int set = RimsOf(k), own = Outline.Own;
            Func<int, bool> has = kind => (set >> kind & 1) != 0;
            TextBlock below = MakeBlock(text, size, font), above = MakeBlock(text, size, font);
            below.Foreground = Ink();
            Tint tint = lively ? Tints.Word(text) : Tints.Plain;
            if (k >= 0 && Chance.Has(Chance.Color) && tint == Tints.Plain) tint = Tints.Own(Scene.Hue(Roll(Chance.Color, k, Scene.Hues))); // a word with a color of its own keeps it
            above.Foreground = tint.Fill;
            var clip = new RectangleGeometry(new Rect(0, 0, 0, 2000));
            var grid = new WordBox(Dpi * sharpUpTo) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Tag = clip };
            // Outlined text is drawn from the letter shapes too. If the word has its own color, neon and echo take it.
            bool shaped = bent || set != 0;
            var rims = new Brush[Outline.Count];
            var plain = tint.Fill as SolidColorBrush; // null: a gradient, such as the rainbow
            int word = plain == null ? Scene.Sung : plain.Color.R << 16 | plain.Color.G << 8 | plain.Color.B;
            double thick = Outline.Thick;
            if (k >= 0 && Chance.Has(Chance.Rim)) thick = Math.Min(thick, 1);
            if (k >= 0 && Chance.Has(Chance.Font) && Faces.Thin(Roll(Chance.Font, k, Faces.Count))) thick = Math.Min(thick, 0.55);
            if (k >= 0 && Chance.Has(Chance.RimColor))
            {
                int hue = Roll(Chance.RimColor, k, Scene.Hues);
                own = Scene.Hue(hue);
                if (Effects.Apart(own, word) < 170) own = Scene.Hue(hue + Scene.Hues / 2); // too close to the word itself: the opposite color
            }
            for (int i = 1; i < rims.Length; i++)
                if (has(i)) rims[i] = own < 0 && plain == null && i != Outline.Line && i != Outline.Hollow && i != Outline.Solid ? tint.Fill : Solid(own >= 0 ? own : Outline.ColorOf(i, word));
            Brush ink = set == 0 ? below.Foreground : Solid(Scene.Rest); // keep the outline from showing through semi-transparent text
            Brush sung = has(Outline.Marker) ? OnMarker(rims[Outline.Marker]) : tint.Fill;
            var one = rims[Outline.Neon] as SolidColorBrush;
            if (!has(Outline.Marker) && one != null) sung = Solid(Effects.Mix(one.Color.R << 16 | one.Color.G << 8 | one.Color.B, 0xFFFFFF, 0.6));
            var lit = (Brush[])rims.Clone(); // on the sung copy the edge of a hollow letter is lighter than its fill and fully covers the edge below
            if (own < 0) lit[Outline.Hollow] = has(Outline.Marker) ? sung : Solid(Effects.Mix(word, Scene.Rest, 0.5));
            // A single color can carry the soft front edge itself; a mask would need an extra layer on every frame.
            var flat = sung as SolidColorBrush;
            LinearGradientBrush front = null;
            if (flat != null && !has(Outline.Neon) && !has(Outline.Hollow)) // with an edge line of its own, line and fill would show through each other
            {
                Color c = flat.Color;
                sung = front = new LinearGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B), 0) { MappingMode = BrushMappingMode.Absolute };
                if (!shaped) above.Foreground = front;
            }
            FrameworkElement top = shaped ? new BentText(text, font, size, sung, false, Dpi * sharpUpTo, set, lit, true, thick) : Cached(above, sharpUpTo);
            above.Effect = null; // the shadow belongs to the lower one
            var body = new Grid { RenderTransform = Moves.Rest(), RenderTransformOrigin = new Point(0.5, 0.5) };
            if (tint.Shines) body.Children.Add(Halo(text, size, tint, font));
            body.Children.Add(shaped ? new BentText(text, font, size, ink, hideBackground, Dpi * sharpUpTo, set, rims, false, thick) : Cached(below, sharpUpTo));
            var over = new Border { Child = top, Visibility = Visibility.Hidden };
            body.Children.Add(over);
            grid.Children.Add(body);
            grid.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            SoftEdge(grid, over, clip, grid.DesiredSize.Width, size * 0.2, front, shaped ? 0 : top.Margin.Left);
            if (k >= 0 && Uneven) // letters of different fonts and sizes stand on the same line; 10: the shadow margin taken off in Compose
            {
                below.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                TextBlock.SetBaselineOffset(grid, (grid.DesiredSize.Height - below.DesiredSize.Height) / 2 + below.Margin.Top + below.BaselineOffset - 10);
            }
            return grid;
        }

        static Brush Solid(int c, byte seen = 255)
        {
            var b = new SolidColorBrush(Color.FromArgb(seen, (byte)(c >> 16), (byte)(c >> 8), (byte)c));
            b.Freeze();
            return b;
        }

        // Text on the highlighter: dark on a light color, white on a dark one.
        static Brush OnMarker(Brush band)
        {
            var one = band as SolidColorBrush; var many = band as GradientBrush;
            Color c = one != null ? one.Color : many != null && many.GradientStops.Count > 0 ? many.GradientStops[many.GradientStops.Count / 2].Color : Colors.White;
            var b = new SolidColorBrush(Scene.Light(c.R << 16 | c.G << 8 | c.B) > 0.45 ? Color.FromRgb(0x14, 0x15, 0x1F) : Colors.White);
            b.Freeze();
            return b;
        }

        // The front edge of the coloring is soft, not cut with a knife. It lands exactly at the start and end of the word.
        static void SoftEdge(WordBox word, Border over, RectangleGeometry clip, double total, double soft, LinearGradientBrush front, double left)
        {
            var edge = new LinearGradientBrush(Colors.Black, Color.FromArgb(0, 0, 0, 0), 0) { MappingMode = BrushMappingMode.Absolute };
            CacheMode kept = over.Child.CacheMode;
            clip.Changed += delegate
            {
                double w = clip.Rect.Width;
                Visibility seen = w > 0 ? Visibility.Visible : Visibility.Hidden;
                if (over.Visibility != seen) over.Visibility = seen;
                word.Running = w > 0 && w < total;
                if (front != null) // an image that changes on every frame would only be extra work
                {
                    var bent = over.Child as BentText;
                    if (bent != null) bent.Loosen(word.Running);
                    else if (word.Running) over.Child.CacheMode = null;
                    else if (over.Child.CacheMode == null) over.Child.CacheMode = kept;
                }
                if (w <= 0) return;
                if (front != null)
                {
                    double x = w >= total ? total * 2 : w + soft * (2 * Math.Max(0, Math.Min(1, (w - 10) / Math.Max(1, total - 20))) - 1);
                    front.StartPoint = new Point(x - soft - left, 0); front.EndPoint = new Point(x + soft - left, 0);
                    return;
                }
                if (w >= total) { if (over.OpacityMask != null) over.OpacityMask = null; return; }
                double at = w + soft * (2 * Math.Max(0, Math.Min(1, (w - 10) / Math.Max(1, total - 20))) - 1);
                edge.StartPoint = new Point(at - soft, 0); edge.EndPoint = new Point(at + soft, 0);
                if (over.OpacityMask == null) over.OpacityMask = edge;
            };
        }

        // The letters of a held word swell one after another even when the flow is straight.
        bool Bent(int k)
        {
            if (Flows.Bends(FlowOf(k))) return true;
            if (!wordMode && lively) return true; // the wave traveling along the line
            if (!lively || k >= units.Count) return false;
            double begin, end;
            Span(k, out begin, out end);
            return end - begin >= 0.9 && (k + 1 < units.Count && units[k + 1].Line == units[k].Line || units[k].End > 0);
        }

        static double TextWidth(FrameworkElement box) { return box.DesiredSize.Width - box.Margin.Left - box.Margin.Right - 20; } // excluding room for the shadow

        const double Big = 1.2, SideOpacity = 0.42, GuessOpacity = 0.72; // size of the center word, visibility of the side ones; brighter if their times are only estimated
        double SideOf(int k) { return k >= 0 && k < units.Count && units[k].Guess ? GuessOpacity : SideOpacity; }
        int center; // index of the center word

        static TranslateTransform Place(FrameworkElement box) { return (TranslateTransform)((TransformGroup)box.RenderTransform).Children[1]; }

        // Puts the word in the strip; from then on springs drive its place, size and visibility.
        void Join(FrameworkElement box, double x, double y, double wide, double high, double push)
        {
            Seat(box, x, y, wide, high, 0);
            gliders[box].Push(0, push);
            stage.Children.Add(box);
        }

        void Seat(FrameworkElement box, double x, double y, double wide, double high, double seen)
        {
            box.RenderTransformOrigin = new Point(0.5, 0.5);
            var size = new ScaleTransform(); var move = new TranslateTransform();
            box.RenderTransform = new TransformGroup { Children = { size, move } };
            gliders[box] = new Glider(new[] { x, y, wide, high, seen }, v =>
            {
                move.X = v[0]; move.Y = v[1]; size.ScaleX = v[2]; size.ScaleY = v[3];
                box.Opacity = Math.Max(0, Math.Min(1, v[4]));
            });
        }

        // Leaves the corner layout for another one: every word stays where it is seen, but no longer depends on the camera.
        void Straighten(int ms)
        {
            if (camera == null) return;
            double lean = camera[2], turn = -lean * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn);
            foreach (FrameworkElement box in stage.Children)
            {
                Glider g;
                if (!gliders.TryGetValue(box, out g)) continue;
                var parts = ((TransformGroup)box.RenderTransform).Children;
                var own = parts.Count > 2 ? (RotateTransform)parts[2] : null;
                Point at = new Point(g[0], g[1]);
                if (own != null) at = own.Transform(at);
                double x = at.X - camera[0], y = at.Y - camera[1], rest = (own != null ? own.Angle : 0) - lean;
                Seat(box, x * cos - y * sin, x * sin + y * cos, g[2], g[3], g[4]);
                if (!box.IsEnabled) gliders[box].To(4, 0, 220); // it was already leaving
                if (Math.Abs(rest) < 0.01) continue;
                var tilt = new RotateTransform(rest, x * cos - y * sin, x * sin + y * cos);
                ((TransformGroup)box.RenderTransform).Children.Add(tilt);
                if (Math.Abs(rest) < 45) Tweens.To(tilt, RotateTransform.AngleProperty, 0, Math.Min(ms, 260));
            }
            DropCorner();
        }

        void SlideTo(FrameworkElement box, double x, double y, double wide, double high, double ms, double seen, double msSeen)
        {
            Glider g;
            if (!gliders.TryGetValue(box, out g)) return;
            g.To(0, x, ms); g.To(1, y, ms); g.To(2, wide, ms); g.To(3, high, ms); g.To(4, seen, msSeen);
        }

        double WidthOf(int k) { return TextWidth(strip[k]) * (k == center ? Big : 1); }

        // Words slide left like a single strip: previous on the left, sung in the middle, next on the right.
        // They never overlap because they all move together.
        void ShowWord(int i, int ms)
        {
            HideNote();
            center = i;
            foreach (int k in new List<int>(strip.Keys))
                if (!stage.Children.Contains(strip[k]) || !strip[k].IsEnabled) strip.Remove(k);

            if (FlowNow == Flows.Corner) { ShowCorner(i, ms); Accent(i); return; }
            Straighten(ms);
            if (Flows.Stacked(FlowNow)) { ShowStack(i, ms); Accent(i); return; }

            // Words before and after a long gap do not belong with this one.
            const double Far = 6;
            int first = Sung(i - 1) && Room(i - 1) < Far ? i - 1 : i;
            int last = Sung(i + 1) && Room(i) < Far ? i + 1 : i;

            double space = textSize * 0.38;
            var fresh = new List<int>();
            for (int k = first; k <= last; k++)
            {
                if (strip.ContainsKey(k)) continue;
                FrameworkElement box = Painted(k, Big);
                strip[k] = box;
                fresh.Add(k);
            }

            // Places: the sung word in the center, its neighbors on both sides.
            var x = new Dictionary<int, double>();
            x[i] = 0;
            if (first < i) x[first] = -Apart(first, i, space);
            if (last > i) x[last] = Apart(i, last, space);
            double half = viewport.ActualWidth / 2;
            double left = half + x[first] - WidthOf(first) / 2, right = half - x[last] - WidthOf(last) / 2;
            double shift = left < 0 && right > 0 ? Math.Min(-left, right) : right < 0 && left > 0 ? -Math.Min(-right, left) : 0;
            foreach (int k in new List<int>(x.Keys)) x[k] += shift; // if one side does not fit, use the free space on the other

            // Side words fade with distance from the center.
            foreach (var pair in strip)
            {
                double at, wide = TextWidth(pair.Value);
                double fits = x.TryGetValue(pair.Key, out at) && wide > 0 ? (half + Math.Min(spill, textSize * 0.8) - Math.Abs(at) + wide / 2) / wide : 1;
                ((WordBox)pair.Value).Fade(Math.Sign(pair.Key - i), fresh.Contains(pair.Key) ? 0 : pair.Key == i ? Math.Min(ms, 140) : ms, units[pair.Key].Guess, fits);
            }

            // How far does the strip slide in this step? Words coming in and going out slide by the same amount.
            double travel = textSize, push = 0;
            for (int k = first; k <= last; k++)
                if (!fresh.Contains(k)) { travel = Place(strip[k]).X - x[k]; if (gliders.ContainsKey(strip[k])) push = gliders[strip[k]].Speed(0); break; }

            foreach (int k in new List<int>(strip.Keys))
            {
                FrameworkElement box = strip[k];
                if (k < first || k > last)
                {
                    double small = lively ? 0.75 : 1; // leaves by shrinking and falling
                    SlideTo(box, k == first - 1 ? x[first] - Apart(k, first, space) : Place(box).X - travel, lively ? textSize * 0.3 : 0, small, small, ms, 0, Math.Min(ms, 300));
                    box.IsEnabled = false;
                    strip.Remove(k);
                    continue;
                }
                if (fresh.Contains(k))
                {
                    Join(box, x[k] + travel, 0, 1, 1, push);
                }
                double big = k == i ? Big : 1;
                // Brightness finishes before the slide so that the word is readable at once.
                SlideTo(box, x[k], 0, big, big, ms, k == i ? 1 : SideOf(k), k == i ? Math.Min(ms, 200) : ms);
            }
            Accent(i);
        }

        // Corner turn: words are laid out along a path with corners, each line turning 90 degrees off the end of the previous one.
        // The camera moves, not the words: it follows the sung word and, at the end of a line, turns to straighten the new one.
        // Which way the corner before this line turns: 90 or -90. Random, at most three times the same way in a row;
        // the same song always turns the same way, so seeking does not change it.
        int Corner(int line)
        {
            string song = current != null ? current.Key : "";
            if (song != cornersOf || dice == null) { cornersOf = song; corners.Clear(); dice = new Random(Moves.Pick(song, 1000003)); }
            while (corners.Count <= line)
            {
                int n = corners.Count, side = dice.Next(2) == 0 ? -90 : 90;
                if (n >= 3 && corners[n - 1] == side && corners[n - 2] == side && corners[n - 3] == side) side = -side;
                corners.Add(side);
            }
            return corners[Math.Max(0, line)];
        }
        readonly List<int> corners = new List<int>();
        string cornersOf;
        Random dice;

        Glider camera;
        readonly Dictionary<int, double[]> path = new Dictionary<int, double[]>(); // place of the word on the path: x, y, angle, width
        double lookX, lookY, lookTurn; // where the camera is heading
        ScaleTransform cornerZoom; // zooms out a little and back in while turning the corner

        void DropCorner()
        {
            if (camera == null) return;
            camera = null;
            path.Clear();
            stage.RenderTransform = Transform.Identity;
        }

        void ShowCorner(int i, int ms)
        {
            const double Far = 6, Reach = 5.2; // Reach: from the center to the top and bottom edges of the window, in units of text size
            int first = i, last = i;
            while (first > i - 2 && Sung(first - 1) && Room(first - 1) < Far) first--;
            while (last < i + 2 && Sung(last + 1) && Room(last) < Far) last++;
            foreach (FrameworkElement old in strip.Values) ((WordBox)old).Fade(0, ms);
            if (strip.Count == 0) DropCorner();
            if (camera == null)
            {
                var move = new TranslateTransform(); var turn = new RotateTransform();
                stage.RenderTransformOrigin = new Point(0.5, 0.5);
                cornerZoom = new ScaleTransform(1, 1);
                stage.RenderTransform = new TransformGroup { Children = { move, turn, cornerZoom } };
                camera = new Glider(new[] { 0.0, 0, 0 }, v => { move.X = -v[0]; move.Y = -v[1]; turn.Angle = -v[2]; });
                lookX = lookY = lookTurn = 0;
                path.Clear();
                // Coming from another motion: the words already there go on from their places; those of the next line come in again, upright.
                foreach (int k in new List<int>(strip.Keys))
                {
                    if (k <= i || units[k].Line == units[i].Line) continue;
                    SlideTo(strip[k], Place(strip[k]).X, Place(strip[k]).Y, 0.8, 0.8, ms, 0, 200);
                    strip[k].IsEnabled = false;
                    strip.Remove(k);
                }
                if (strip.ContainsKey(i))
                {
                    double own = TextWidth(strip[i]);
                    path[i] = new[] { 0, 0, 0, own };
                    if (strip.ContainsKey(i - 1)) path[i - 1] = new[] { -(own + TextWidth(strip[i - 1])) * 0.55 - textSize * 0.34, 0, 0, TextWidth(strip[i - 1]) };
                }
            }
            var made = new Dictionary<int, FrameworkElement>();
            for (int k = i; k <= last; k++)
            {
                if (path.ContainsKey(k) && strip.ContainsKey(k)) continue;
                FrameworkElement box;
                if (!strip.TryGetValue(k, out box)) made[k] = box = Painted(k, Big);
                if (path.ContainsKey(k)) continue;
                double w = TextWidth(box);
                double[] a;
                if (path.TryGetValue(k - 1, out a)) { path[k] = Next(a, w, units[k].Line != units[k - 1].Line && CornerIn(units[k].Line), units[k].Line); continue; }
                // The song was seeked: continue from slightly ahead, in the direction the camera faces.
                bool begin = path.Count == 0;
                path.Clear();
                double rad = lookTurn * Math.PI / 180, on = begin ? 0 : textSize * 6;
                path[k] = new[] { lookX + Math.Cos(rad) * on, lookY + Math.Sin(rad) * on, lookTurn, w };
            }
            foreach (var pair in made)
            {
                double[] p = path[pair.Key];
                strip[pair.Key] = pair.Value;
                Join(pair.Value, p[0], p[1], pair.Key == i ? 1 : 0.8, pair.Key == i ? 1 : 0.8, 0);
                ((TransformGroup)pair.Value.RenderTransform).Children.Add(new RotateTransform(p[2], p[0], p[1]));
            }

            double[] now = path[i];
            bool corner = Math.Abs(now[2] - lookTurn) > 1;
            int pace = corner ? Math.Max(480, (int)Math.Min(760, Room(i) * 1100)) : ms; // a turn that is too fast strains the eyes
            lookX = now[0]; lookY = now[1]; lookTurn = now[2];
            camera.To(0, lookX, pace); camera.To(1, lookY, pace);
            // While the last word of a line is sung, the camera starts leaning toward the corner, so the turn does not come abruptly.
            double[] then;
            bool soon = lively && i + 1 <= last && path.TryGetValue(i + 1, out then) && Math.Abs(then[2] - lookTurn) > 1;
            camera.To(2, lookTurn + (soon ? Math.Sign(path[i + 1][2] - lookTurn) * 7 : 0), soon ? Math.Max(pace, Room(i) * 1500) : pace);
            if (corner && lively)
            {
                Tweens.Kick(cornerZoom, ScaleTransform.ScaleXProperty, 1, 0.84, pace * 0.95);
                Tweens.Kick(cornerZoom, ScaleTransform.ScaleYProperty, 1, 0.84, pace * 0.95);
            }

            foreach (int k in new List<int>(strip.Keys))
            {
                FrameworkElement box = strip[k];
                double[] p;
                if (!path.TryGetValue(k, out p) || k < first || k > last)
                {
                    SlideTo(box, Place(box).X, Place(box).Y, 0.8, 0.8, ms, 0, Math.Min(pace, 320));
                    box.IsEnabled = false;
                    strip.Remove(k);
                    continue;
                }
                int far = Math.Abs(k - i);
                double seen = far == 0 ? 1 : far == 1 ? SideOf(k) : 0.18, big = far == 0 ? Math.Min(Big, viewport.ActualWidth * 0.95 / Math.Max(1, p[3])) : 1;
                if (Math.Abs(p[2] - now[2]) > 1) // keep an upright word inside the window
                {
                    double along = Math.Abs((p[0] - now[0]) * Math.Cos(p[2] * Math.PI / 180) + (p[1] - now[1]) * Math.Sin(p[2] * Math.PI / 180));
                    if (far == 1) big = Math.Min(1, textSize * (Reach - 0.3) / Math.Max(1, p[3]));
                    else if (along + p[3] / 2 > textSize * Reach) seen = 0;
                }
                Panel.SetZIndex(box, far == 0 ? 1 : 0);
                SlideTo(box, p[0], p[1], big, big, ms, seen, far == 0 ? Math.Min(ms, 200) : pace);
            }
        }

        // a: place of the previous word. Next to it on the same line, at a right angle from its end on a new one.
        double[] Next(double[] a, double w, bool turns, int line)
        {
            double rad = a[2] * Math.PI / 180, on = turns ? a[3] * 0.6 + textSize * 0.68 : (a[3] + w) * 0.55 + textSize * 0.34;
            double x = a[0] + Math.Cos(rad) * on, y = a[1] + Math.Sin(rad) * on;
            if (!turns) return new[] { x, y, a[2], w };
            double angle = a[2] + Corner(line), r = angle * Math.PI / 180, down = w / 2 - textSize * 0.3;
            return new[] { x + Math.Cos(r) * down, y + Math.Sin(r) * down, angle, w };
        }

        // The upright on-screen frame of the sung word while the stage rotates.
        Rect Upright(FrameworkElement box, Size size)
        {
            Point c = box.TransformToAncestor(viewport).Transform(new Point(size.Width / 2, size.Height / 2));
            var own = box.RenderTransform as TransformGroup; // in line mode a word has no scale of its own
            double z = own != null ? ((ScaleTransform)own.Children[0]).ScaleX : 1, w = (size.Width - 20) * z, h = (size.Height - 30) * z;
            return new Rect(c.X - w / 2, c.Y - h / 2, w, h);
        }

        // Stacked layout: every word takes its place by order; the strip turns one step.
        void ShowStack(int i, int ms)
        {
            const double Far = 6;
            int kind = FlowNow, first = i, last = i;
            while (first > i - (kind == Flows.Drum ? 2 : 1) && Sung(first - 1) && Room(first - 1) < Far) first--;
            while (last < i + 2 && Sung(last + 1) && Room(last) < Far) last++;
            foreach (FrameworkElement old in strip.Values) ((WordBox)old).Fade(0, ms);
            bool busy = lively && i < kinds.Length && kinds[i].Length > 0; // keep the word above from getting in the way during an effect
            double y, wide, high, seen;
            for (int k = first; k <= last; k++)
            {
                if (strip.ContainsKey(k)) continue;
                FrameworkElement box = Painted(k, 1.2);
                Flows.Slot(kind, k - i + 1, out y, out wide, out high, out seen);
                strip[k] = box;
                Join(box, 0, y * textSize, wide, high, 0);
            }
            foreach (int k in new List<int>(strip.Keys))
            {
                FrameworkElement box = strip[k];
                bool stays = k >= first && k <= last;
                Flows.Slot(kind, k - i, out y, out wide, out high, out seen);
                double fit = Math.Min(1, viewport.ActualWidth * 0.95 / Math.Max(1, TextWidth(box) * Big)); // make a long word fit the area
                Panel.SetZIndex(box, k == i ? 1 : 0);
                if (busy && k < i) seen = 0.12;
                SlideTo(box, 0, y * textSize, wide * fit, high * fit, ms, stays ? seen : 0, k == i ? Math.Min(ms, 200) : stays ? ms : Math.Min(ms, 300));
                if (!stays) { box.IsEnabled = false; strip.Remove(k); }
            }
        }

        // The own motion of a word arriving at the center.
        void Accent(int i)
        {
            if (lively && Room(i) >= 0.3) // extra motion makes very fast lyrics hard to read
            {
                string line = shown[i].Full ?? shown[i].Text;
                bool loud = chorus.Contains(LyricsService.Norm(line));
                bool again = i > 0 && LyricsService.Norm(shown[i].Text).Length > 0 && LyricsService.Norm(shown[i].Text) == LyricsService.Norm(shown[i - 1].Text);
                int act = again ? 2 : Moves.Pick(line, loud ? Moves.AllActs : Moves.CalmActs); // a repeated word swings left and right
                if (i >= kinds.Length || !Effects.MovesWord(kinds[i])) // do not add to an effect that already moves the word
                    Moves.Act(Body(strip[i]), act, i, again ? 1.5 : Power(line), textSize, (int)(Math.Min(0.6, Room(i) + 0.2) * 900));
            }
        }

        double Apart(int a, int b, double space) { return (WidthOf(a) + WidthOf(b)) / 2 + space; }

        // The previous line glides away; in lively mode its direction varies by line.
        int leaves;

        // soft: music follows; the text fades unhurriedly while rising slightly.
        void Leave(FrameworkElement b, bool soft = false)
        {
            if (!b.IsEnabled) return; // already leaving
            b.IsEnabled = false;
            gliders.Remove(b); // from here on, the one-time exit animation
            if (soft)
            {
                Tweens.To(b, OpacityProperty, 0, 750, Tweens.InOut, 0, () => stage.Children.Remove(b));
                var parts = b.RenderTransform as TransformGroup;
                if (parts != null) Tweens.To(parts.Children[1], TranslateTransform.YProperty, ((TranslateTransform)parts.Children[1]).Y - textSize * 0.3, 750, Tweens.InOut);
                return;
            }
            int time = wordMode ? 280 : 220;
            Tweens.To(b, OpacityProperty, 0, wordMode ? time : 170, wordMode ? null : (Func<double, double>)Tweens.Out, 0, () => stage.Children.Remove(b));
            var group = b.RenderTransform as TransformGroup;
            if (wordMode || group == null) return;
            Transform size = group.Children[0], move = group.Children[1];
            if (Swinging(active) && b is TextBlock)
            {
                bool joined = awaited == active;
                leaving.Clear();
                foreach (var pair in lineWords) leaving[pair.Key] = pair.Value;
                gone = b;
                if (joined) Tweens.To(b, OpacityProperty, 0, Math.Max(480, SwingTime(active)), Tweens.InOut, 0, () => stage.Children.Remove(b));
                Swing((TextBlock)b, false, joined ? SwingTime(active) : 340, joined);
                return;
            }
            if (Flows.Stacked(FlowNow))
            {
                bool drum = FlowNow == Flows.Drum;
                Tweens.To(size, ScaleTransform.ScaleXProperty, drum ? 0.75 : 1.8, time);
                Tweens.To(size, ScaleTransform.ScaleYProperty, drum ? 0.1 : 1.8, time);
                Tweens.To(move, TranslateTransform.YProperty, textSize * (drum ? -1.3 : -0.4), time);
                return;
            }
            switch (lively ? Math.Max(0, stage.Children.IndexOf(b)) + leaves++ % 4 : 0)
            {
                case 1: Tweens.To(move, TranslateTransform.YProperty, 34, time); break;
                case 2:
                    Tweens.To(size, ScaleTransform.ScaleXProperty, 1.25, time);
                    Tweens.To(size, ScaleTransform.ScaleYProperty, 1.25, time);
                    break;
                case 3: Tweens.To(move, TranslateTransform.XProperty, -60, time); break;
                default: Tweens.To(move, TranslateTransform.YProperty, -30, time); break;
            }
        }

        void Recenter()
        {
            if (blocks.Count == 0 || viewport.ActualHeight <= 0) return;
            if (lyrics != null && !lyrics.Synced)
            {
                // Lyrics without timing scroll in proportion to the song's progress.
                double done = current != null && current.Duration > 0
                    ? Math.Max(0, Math.Min(1, Position / current.Duration)) : 0;
                scroll.Y = viewport.ActualHeight / 2 - stack.ActualHeight * done;
            }
            else scroll.Y = (viewport.ActualHeight - stack.ActualHeight) / 2;
        }

        // ---- Timing adjustment ----

        public void Shift(double seconds)
        {
            if (current == null || lyrics == null || !lyrics.Synced) return;
            lyrics.Offset += seconds;
            LyricsService.Save(current.Key, lyrics);
            UpdateLine();
        }

        // "This line starts now": moves the nearest line start to this moment.
        public void SyncNow()
        {
            if (!CanShift || lyrics.Lines.Count == 0) return;
            double pos = Position + lyrics.Offset - 0.15; // reaction time
            LyricLine near = null;
            foreach (LyricLine l in lyrics.Lines)
                if (l.Text != "\u266A" && (near == null || Math.Abs(l.Time - pos) < Math.Abs(near.Time - pos))) near = l;
            if (near == null || Math.Abs(near.Time - pos) > 5) return;
            Shift(near.Time - pos);
        }

        // ---- Settings used by the main screen ----

        public string SongText { get { return header.Text; } }
        public bool HasBox { get { return !hideBackground; } }
        public double TextSize { get { return textSize; } }
        public bool CanShift { get { return lyrics != null && lyrics.Synced; } }
        public double Offset { get { return CanShift ? lyrics.Offset : 0; } }
        public string StatusText
        {
            get
            {
                if (lyrics == null) return Lang.T(message);
                if (blocked && small) return Lang.T("Yazı pencerelerin altında kaldı; sözler sağ altta küçük gösteriliyor");
                if (lyrics.Synced && lyrics.Loose) return Lang.T("Bu kaydın süresine uyan söz yok; en yakını gösteriliyor, zamanlama kayabilir");
                return Lang.T(lyrics.Synced ? "Senkron sözler gösteriliyor" : "Bu şarkının senkron sözü yok, düz metin kaydırılıyor");
            }
        }

        // Leaves room for lyrics that wrap to three rows.
        public static double HeightFor(double fontSize) { return Math.Round(fontSize * 5.4 + 28); }

        // Area of the text. The window is larger, so that lights and particles are not cut at the edge of the area.
        Rect area;
        double spill;
        public Rect Area { get { return area; } }

        public void SetArea(Rect r)
        {
            bool wider = Math.Abs(r.Width - area.Width) > 1;
            area = r; home = null; turns.Clear();
            spill = Math.Round(textSize * 2.6);
            panel.Margin = new Thickness(spill);
            Left = r.X - spill; Top = r.Y - spill; Width = r.Width + 2 * spill; Height = r.Height + 2 * spill;
            if (wider && !wordMode && CanShift && FlowNow == Flows.Corner) Reflow(); // lines are split for the new width
        }

        public void SetTextSize(double value)
        {
            if (value == textSize) return;
            textSize = value;
            SetArea(area);
            spots.Clear();
            RemoveNote();
            RemoveEcho();
            if (CanShift) Reflow();
        }

        public bool WordMode { get { return wordMode; } }

        public void SetWordMode(bool on)
        {
            wordMode = on;
            SaveSettings();
            if (!CanShift) return;
            Reflow();
        }

        public bool Lively { get { return lively; } }

        public void SetLively(bool on)
        {
            lively = on;
            SaveSettings();
            if (!CanShift) return;
            stage.Children.Clear(); DropAwaited(); awaited = -1;
            active = -1;
            UpdateLine();
        }

        public int Flow { get { return flow; } }

        public int Face { get { return face; } }

        public void SetFace(int value)
        {
            if (value == face && !Chance.Has(Chance.Font)) return;
            face = value; Chance.Set &= ~Chance.Font;
            Faces.Touch();
            NewFont();
        }

        public void SetScriptFace(Faces.Script script, int value)
        {
            if (value == script.Picked && !Chance.Has(Chance.Font)) return;
            Chance.Set &= ~Chance.Font;
            Faces.Pick(script, value);
            NewFont();
        }

        void NewFont()
        {
            FontFamily = Faces.Of(face);
            SaveSettings();
            spots.Clear();
            if (CanShift) Reflow();
        }

        public void SetFlow(int value)
        {
            if (value == flow && !Chance.Has(Chance.Flow)) return;
            flow = value; Chance.Set &= ~Chance.Flow;
            SaveSettings();
            if (CanShift) Reflow();
        }

        public void SetBox(bool on) { hideBackground = !on; ApplyBackground(); SaveSettings(); }

        public bool Small { get { return small; } }

        public void SetSmall(bool on) { small = on; UpdateMini(); SaveSettings(); }

        bool blocked; // the text is covered too much to be read

        void UpdateCovered()
        {
            // The text stays below other windows and its uncovered part remains visible.
            // When most of it is covered the small window appears; when all of it is, it is not drawn at all.
            double seen = hideWhenBusy ? OpenWindows.Seen(handle, spill * Dpi) : 1;
            bool coming = hideWhenBusy && OpenWindows.Coming, still = !hideWhenBusy || OpenWindows.Still;
            if (still || !blocked) blocked = seen < (blocked ? 0.6 : 0.45); // do not flicker at the threshold
            // While a window's opening animation runs, the text withdraws at once and does not return before it ends.
            bool now = seen < 0.01 || coming || (covered && !still);
            if (now == covered) return;
            covered = now;
            if (covered)
            {
                Tweens.To(panel, OpacityProperty, 0, 90, null, 0, delegate { if (covered) panel.Visibility = Visibility.Hidden; }); // not drawn at all while invisible
            }
            else
            {
                panel.Visibility = Visibility.Visible;
                Frame(); // catch up at once: it was hardly followed while covered
                Tweens.To(panel, OpacityProperty, 1, 250);
            }
            Pace.Run(Wanted);
            UpdateMini();
        }

        bool playingGame; // a game or a full-screen video is in front, perhaps on another monitor

        // Leaves the computer to what is being used: full speed on the desktop, fewer frames while another window
        // is in front, and in a game a third of them at a lower priority. Nothing at all is drawn while covered.
        void Relax()
        {
            bool game = OpenWindows.FullScreen();
            Pace.Limit = game ? 30 : OpenWindows.Working || !wordMode ? 60 : 90; // whole lines cost the most to draw and move the least
            BeatFinder.Quiet = covered;
            if (game == playingGame) return;
            playingGame = game;
            try { using (var me = System.Diagnostics.Process.GetCurrentProcess()) me.PriorityClass = game ? System.Diagnostics.ProcessPriorityClass.BelowNormal : System.Diagnostics.ProcessPriorityClass.Normal; }
            catch (System.ComponentModel.Win32Exception) { }
        }

        void UpdateMini()
        {
            if (mini == null) return;
            bool show = small && blocked && IsVisible && current != null && (mini.IsVisible || OpenWindows.Still) && !OpenWindows.FullScreen(); // do not show on top of an opening animation
            string text = Wordless || active < 0 || lyrics == null || !lyrics.Synced
                ? "\u266A " + header.Text : shown[active].Full ?? shown[active].Text;
            if (show && echo != null && echoIndex >= 0) text += "\n(" + echoes[echoIndex].Text + ")"; // below in the small window too
            mini.Update(show, text);
        }

        public void SetShown(bool on)
        {
            if (on) { Show(); PinToDesktop(); } else Hide();
        }

        public void SearchAgain() { StartSearch(true); }

        public void OpenSettings()
        {
            if (settings == null) settings = new SettingsWindow(this, tray.Icon);
            settings.Open();
        }

        public void Cleanup() { OpenWindows.Unwatch(); SaveSettings(); tray.Visible = false; tray.Dispose(); }

        // ---- Tray icon ----

        const string ShownText = "Sözleri masaüstünde göster";
        const string SmallText = "Sağ altta küçük söz penceresi (yazı örtülünce)";

        void BuildMenu()
        {
            menu = new WF.ContextMenuStrip();
            var openItem = menu.Items.Add(Lang.T("Ana ekranı aç"), null, delegate { OpenSettings(); });
            var shownItem = new WF.ToolStripMenuItem(Lang.T(ShownText), null, delegate { SetShown(!IsVisible); }) { ShortcutKeyDisplayString = "Ctrl+Alt+\u2191" };
            menu.Items.Add(shownItem);
            var smallItem = new WF.ToolStripMenuItem(Lang.T(SmallText), null, delegate { SetSmall(!small); });
            menu.Items.Add(smallItem);
            menu.Opening += delegate { shownItem.Checked = IsVisible; smallItem.Checked = small; };
            var quitItem = menu.Items.Add(Lang.T("Çıkış"), null, delegate { Application.Current.Shutdown(); });
            tray = new WF.NotifyIcon { Text = Program.Name, Icon = MakeIcon(), ContextMenuStrip = menu, Visible = true };
            Lang.Changed += delegate
            {
                openItem.Text = Lang.T("Ana ekranı aç"); shownItem.Text = Lang.T(ShownText); smallItem.Text = Lang.T(SmallText); quitItem.Text = Lang.T("Çıkış"); tray.Text = Program.Name;
                if (lyrics == null && message != null) ShowMessage(message);
            };
            tray.MouseClick += delegate(object s, WF.MouseEventArgs e)
            {
                if (e.Button == WF.MouseButtons.Left) OpenSettings();
            };
        }

        static System.Drawing.Icon MakeIcon()
        {
            using (Stream s = typeof(Program).Assembly.GetManifestResourceStream("icon.ico"))
                return new System.Drawing.Icon(s, WF.SystemInformation.SmallIconSize);
        }

        void ApplyBackground()
        {
            panel.Background = new SolidColorBrush(Color.FromArgb((byte)(hideBackground ? 0 : 205), 18, 18, 24));
            stack.Effect = Shadow();
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);

        const int ExStyle = -20, Transparent = 0x20;
        void MakeUntouchable()
        {
            const int ToolWindow = 0x80, NoActivate = 0x8000000;
            // Clicks pass through to the desktop; not listed in Alt+Tab, never takes focus.
            SetWindowLong(handle, ExStyle, GetWindowLong(handle, ExStyle) | Transparent | ToolWindow | NoActivate);
        }

        // ---- Pinning to the wallpaper ----

        const int OwnerIndex = -8;
        static readonly IntPtr Bottom = new IntPtr(1);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        struct WindowPos { public IntPtr Hwnd, After; public int X, Y, W, H; public uint Flags; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        static readonly int ShellStarted = RegisterWindowMessage("TaskbarCreated");

        // A monitor was unplugged: the lyrics wait at the bottom right of the main screen and go back when it returns.
        Rect? home; // the chosen place, while it is not on any screen

        static bool OnScreen(Rect r)
        {
            return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight).Contains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
        }

        async void StayOnScreen()
        {
            await Task.Delay(1500); // Windows moves things around first
            PutOnScreen();
        }

        void PutOnScreen()
        {
            Rect chosen = home ?? area, work = SystemParameters.WorkArea;
            if (OnScreen(chosen)) { if (home == null) return; SetArea(chosen); return; }
            SetArea(new Rect(work.Right - area.Width - 24, work.Bottom - area.Height - 24, area.Width, area.Height));
            home = chosen;
        }

        void PinToDesktop()
        {
            // A window owned by the desktop does not disappear with Win+D.
            SetWindowLongPtr(handle, OwnerIndex, FindWindow("Progman", null));
            SetWindowPos(handle, Bottom, 0, 0, 0, 0, 0x13); // NOSIZE | NOMOVE | NOACTIVATE
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            const int PosChanging = 0x46;
            const uint NoZOrder = 0x4;
            if (msg == 0x312) { if (w.ToInt64() == 2) SetShown(!IsVisible); else SyncNow(); } // WM_HOTKEY
            if (msg == 0x7E) StayOnScreen(); // WM_DISPLAYCHANGE
            if (msg == ShellStarted) PinToDesktop(); // the desktop was restarted, or started after the app
            if (msg == PosChanging)
            {
                // Never comes to the front when clicked; always stays at the bottom.
                var p = (WindowPos)Marshal.PtrToStructure(l, typeof(WindowPos));
                p.After = Bottom;
                p.Flags &= ~NoZOrder;
                Marshal.StructureToPtr(p, l, false);
            }
            return IntPtr.Zero;
        }

        public void SaveSettings()
        {
            if (owner != null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                var c = CultureInfo.InvariantCulture;
                Rect at = home ?? area;
                Disk.Write(SettingsPath, string.Join("\r\n", new[]
                {
                    at.X.ToString(c), at.Y.ToString(c), area.Width.ToString(c), area.Height.ToString(c),
                    hideBackground.ToString(), textSize.ToString(c), small.ToString(), miniClosed.ToString(), wordMode.ToString(), lively.ToString(), flow.ToString(c), rhythm.ToString(), blend.ToString(), Scene.OwnFill.ToString(c), Scene.OwnText.ToString(c), Lang.Code, face.ToString(c), Faces.Choices, "m" + Outline.Set.ToString(c), Outline.Own.ToString(c), Outline.Thick.ToString(c), Chance.Set.ToString(c)
                }) + "\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                string[] s = File.ReadAllLines(SettingsPath);
                var c = CultureInfo.InvariantCulture;
                double l = double.Parse(s[0], c), t = double.Parse(s[1], c);
                double w = double.Parse(s[2], c), h = double.Parse(s[3], c);
                area = new Rect(l, t, w, h);
                hideBackground = bool.Parse(s[4]);
                if (s.Length > 5) textSize = Math.Max(16, Math.Min(72, double.Parse(s[5], c)));
                if (s.Length > 6) small = bool.Parse(s[6]);
                if (s.Length > 7) miniClosed = bool.Parse(s[7]);
                if (s.Length > 8) wordMode = bool.Parse(s[8]);
                if (s.Length > 9) lively = bool.Parse(s[9]);
                if (s.Length > 10) flow = Math.Max(Flows.Mixed, Math.Min(Flows.Count - 1, int.Parse(s[10], c)));
                if (s.Length > 11) rhythm = bool.Parse(s[11]);
                if (s.Length > 12) blend = bool.Parse(s[12]);
                Lang.Set(s.Length > 15 ? s[15] : Lang.SystemCode());
                if (s.Length > 14) { Scene.OwnFill = Math.Max(-1, Math.Min(0xFFFFFF, int.Parse(s[13], c))); Scene.OwnText = Math.Max(-1, Math.Min(0xFFFFFF, int.Parse(s[14], c))); }
                if (s.Length > 16) face = Math.Max(0, Math.Min(Faces.Count - 1, int.Parse(s[16], c)));
                if (s.Length > 17) Faces.Choices = s[17];
                if (s.Length > 20)
                {
                    // starting with "m" it is the set of chosen kinds, otherwise the single kind chosen in an older version
                    Outline.Set = s[18].StartsWith("m", StringComparison.Ordinal) ? int.Parse(s[18].Substring(1), c) & (1 << Outline.Count) - 2 : 1 << Math.Max(0, Math.Min(Outline.Count - 1, int.Parse(s[18], c))) & ~1;
                    Outline.Own = Math.Max(-1, Math.Min(0xFFFFFF, int.Parse(s[19], c)));
                    Outline.Thick = Math.Max(0.4, Math.Min(2.5, double.Parse(s[20], c)));
                }
                if (s.Length > 21) Chance.Set = int.Parse(s[21], c) & Chance.All;
                if (flow == Flows.Echo) { flow = Flows.Straight; Outline.Set = 1 << Outline.Echo; } // these two used to be among the flows
                if (flow == Flows.Marker) { flow = Flows.Straight; Outline.Set = 1 << Outline.Marker; }
                FontFamily = Faces.Of(face);
                Foreground = Ink();
                area.Height = HeightFor(textSize);
            }
            catch (Exception) { } // corrupt settings file: continue with the defaults
        }
    }
}
