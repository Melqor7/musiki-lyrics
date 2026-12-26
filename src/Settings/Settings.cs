// Main screen: position of the lyrics and the other settings. Its look is in Settings.xaml.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace MusikiLyrics
{
    public class SettingsWindow : Window
    {
        readonly LyricsWindow lyrics;
        readonly FrameworkElement root;
        readonly Canvas map;
        readonly Border area;
        readonly TextBlock song, status, sample, offset, widthText, sizeText;
        readonly Slider width, size;
        readonly CheckBox show, words, lively, rhythm, blend, box, busy, autoStart;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };

        readonly Border guideX = Guide(), guideY = Guide(); // alignment lines shown while dragging

        double scale = 1;          // map / real screen
        Vector origin;             // where the virtual screen starts on the map
        Point grab;                // the point held inside the box
        bool dragging, syncing;    // syncing: the controls are being updated from code

        static Rect Desktop
        {
            get
            {
                return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            }
        }

        T Get<T>(string name) where T : class { return (T)root.FindName(name); }

        public SettingsWindow(LyricsWindow owner, System.Drawing.Icon icon)
        {
            lyrics = owner;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Settings.xaml"))
                root = (FrameworkElement)XamlReader.Load(s);

            Title = Program.Name;
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(typeof(Program).Assembly.GetManifestResourceStream("icon.ico"), System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            Width = 620;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height; // in languages with long texts, the overflow scrolls
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = root;

            Get<Border>("Demo").Child = lyrics.MakeDemo();
            map = Get<Canvas>("Map"); area = Get<Border>("Area");
            song = Get<TextBlock>("Song"); status = Get<TextBlock>("Status"); sample = Get<TextBlock>("Sample");
            offset = Get<TextBlock>("Offset"); widthText = Get<TextBlock>("AreaWidthText"); sizeText = Get<TextBlock>("TextSizeText");
            width = Get<Slider>("AreaWidth"); size = Get<Slider>("TextSize");
            show = Get<CheckBox>("ShowLyrics"); box = Get<CheckBox>("Box"); busy = Get<CheckBox>("Busy"); words = Get<CheckBox>("Words"); lively = Get<CheckBox>("Lively"); rhythm = Get<CheckBox>("Rhythm"); blend = Get<CheckBox>("Blend"); autoStart = Get<CheckBox>("AutoStart");

            map.SizeChanged += delegate { DrawScreens(); PlaceArea(); };
            area.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                grab = e.GetPosition(area);
                dragging = area.CaptureMouse();
            };
            area.MouseMove += delegate(object s, MouseEventArgs e) { if (dragging) DragTo(e.GetPosition(map)); };
            map.Children.Add(guideX); map.Children.Add(guideY);
            area.LostMouseCapture += delegate { dragging = false; guideX.Visibility = guideY.Visibility = Visibility.Collapsed; };
            area.MouseLeftButtonUp += delegate { area.ReleaseMouseCapture(); };

            width.ValueChanged += delegate { if (!syncing) { Resize(width.Value, lyrics.TextSize); } };
            size.ValueChanged += delegate { if (!syncing) { Resize(lyrics.Area.Width, Math.Round(size.Value)); } };
            show.Click += delegate { lyrics.SetShown(show.IsChecked == true); };
            box.Click += delegate { lyrics.SetBox(box.IsChecked == true); };
            words.Click += delegate { lyrics.SetWordMode(words.IsChecked == true); };
            lively.Click += delegate { lyrics.SetLively(lively.IsChecked == true); };
            rhythm.Click += delegate { lyrics.SetRhythm(rhythm.IsChecked == true); };
            blend.Click += delegate { lyrics.SetBlend(blend.IsChecked == true); };
            busy.Click += delegate { lyrics.SetSmall(busy.IsChecked == true); };
            autoStart.Click += delegate { ToggleAutoStart(); };
            Get<Button>("FaceButton").Click += delegate { ToggleFaces(); };
            foreach (RadioButton b in Get<WrapPanel>("Flow").Children)
            {
                int kind = int.Parse((string)b.Tag, CultureInfo.InvariantCulture);
                b.Checked += delegate { if (!syncing) lyrics.SetFlow(kind); };
            }
            foreach (System.Windows.Controls.Primitives.ToggleButton b in Get<WrapPanel>("Rims").Children)
            {
                int kind = int.Parse((string)b.Tag, CultureInfo.InvariantCulture);
                b.Click += delegate
                {
                    int was = Chance.Has(Chance.Rim) ? 0 : Outline.Set; // choosing by hand ends the random outlines
                    Chance.Set &= ~Chance.Rim;
                    lyrics.SetOutline(kind == Outline.None ? 0 : was ^ 1 << kind, Outline.Thick); Sync();
                }; // several can be chosen together
            }
            foreach (System.Windows.Controls.Primitives.ToggleButton b in Get<WrapPanel>("Chances").Children)
            {
                int what = int.Parse((string)b.Tag, CultureInfo.InvariantCulture);
                b.Click += delegate { lyrics.SetChance(Chance.Set ^ what); Sync(); if (what == Chance.Font && Get<Border>("FacePanel").IsVisible) ShowFaces(shownScript); };
            }
            Get<Slider>("Thick").ValueChanged += delegate { if (!syncing) { Outline.Thick = Get<Slider>("Thick").Value; thicken.Stop(); thicken.Start(); } };
            thicken.Tick += delegate { thicken.Stop(); lyrics.SetOutline(Outline.Set, Outline.Thick); };
            Get<Button>("Later").Click += delegate { lyrics.Shift(0.25); Sync(); };
            Get<Button>("Earlier").Click += delegate { lyrics.Shift(-0.25); Sync(); };
            Get<Button>("Now").Click += delegate { lyrics.SyncNow(); Sync(); };
            Get<Button>("Research").Click += delegate { lyrics.SearchAgain(); };
            Get<Button>("Quit").Click += delegate { Application.Current.Shutdown(); };
            Get<Button>("Remove").Click += delegate { AskRemove(); };
            foreach (string name in new[] { "CreditRed", "CreditLib", "CreditWave" })
                Get<System.Windows.Documents.Hyperlink>(name).Click += (s, e) => System.Diagnostics.Process.Start(((System.Windows.Documents.Hyperlink)s).NavigateUri.AbsoluteUri);

            SetUpPicker();
            SetUpLanguages();

            timer.Tick += delegate { Sync(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible) { Sync(); timer.Start(); }
                else { timer.Stop(); lyrics.SaveSettings(); }
            };
            // The close button only hides this screen; the lyrics keep running.
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Hide(); };
        }

        public void Open()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        void Sync()
        {
            syncing = true;
            song.Text = lyrics.SongText.Length > 0 ? lyrics.SongText : Lang.T("Çalan şarkı yok");
            status.Text = lyrics.StatusText;
            show.IsChecked = lyrics.IsVisible;
            box.IsChecked = lyrics.HasBox;
            busy.IsChecked = lyrics.Small;
            words.IsChecked = lyrics.WordMode;
            lively.IsChecked = lyrics.Lively;
            rhythm.IsChecked = lyrics.Rhythm;
            blend.IsChecked = lyrics.Blend;
            Get<Border>("SungSwatch").Background = Paint(Scene.Sung);
            Get<Border>("RestSwatch").Background = Paint(Scene.Rest);
            autoStart.IsChecked = AutoStart.Enabled;
            var faceName = Get<TextBlock>("FaceName");
            bool anyFace = Chance.Has(Chance.Font);
            faceName.Text = anyFace ? Lang.T("Rastgele") : Faces.NameOf(lyrics.Face);
            faceName.FontFamily = anyFace ? FontFamily : Faces.Alone(lyrics.Face);
            faceName.FontSize = anyFace ? 14 : 14 * Faces.Size(lyrics.Face);
            foreach (RadioButton b in Get<WrapPanel>("Flow").Children)
                b.IsChecked = !Chance.Has(Chance.Flow) && (string)b.Tag == lyrics.Flow.ToString(CultureInfo.InvariantCulture);
            foreach (System.Windows.Controls.Primitives.ToggleButton b in Get<WrapPanel>("Rims").Children)
            {
                int kind = int.Parse((string)b.Tag, CultureInfo.InvariantCulture);
                b.IsChecked = !Chance.Has(Chance.Rim) && (kind == Outline.None ? !Outline.Any : Outline.Has(kind));
            }
            Get<Slider>("Thick").Value = Outline.Thick;
            Get<Border>("RimSwatch").Background = Paint(Outline.Color);
            bool rimmed = Outline.Any || Chance.Has(Chance.Rim);
            Get<Grid>("RimRow").IsEnabled = rimmed;
            Get<Grid>("RimRow").Opacity = rimmed ? 1 : 0.4;
            foreach (System.Windows.Controls.Primitives.ToggleButton b in Get<WrapPanel>("Chances").Children)
            {
                int what = int.Parse((string)b.Tag, CultureInfo.InvariantCulture);
                b.IsChecked = Chance.Has(what);
                if (what == Chance.RimColor) { b.IsEnabled = rimmed; b.Opacity = rimmed ? 1 : 0.4; } // there is no outline to color
            }
            var stand = Get<Border>("Demo");
            int back = Scene.Light(Scene.Rest) < 0.35 ? 0xD8DAE2 : 0x2C4A4A; // keep both dark outlines and dark text visible
            if (backed != back) { backed = back; stand.Background = Paint(back); }
            width.Maximum = SystemParameters.PrimaryScreenWidth;
            width.Value = lyrics.Area.Width;
            size.Value = lyrics.TextSize;
            widthText.Text = Math.Round(lyrics.Area.Width).ToString(CultureInfo.CurrentCulture);
            sizeText.Text = Math.Round(lyrics.TextSize).ToString(CultureInfo.CurrentCulture);
            offset.Text = lyrics.CanShift
                ? Lang.T("Zamanlama") + ": " + lyrics.Offset.ToString("+0.00;-0.00;0", Lang.Culture) + " " + Lang.T("sn")
                : Lang.T("Zamanlama (senkron söz çalarken)");
            Get<Button>("Now").IsEnabled = Get<Button>("Later").IsEnabled = Get<Button>("Earlier").IsEnabled = lyrics.CanShift;
            syncing = false;
            if (!dragging) PlaceArea();
        }

        readonly DispatcherTimer thicken = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        int backed = -1;

        // ---- Font: scripts on the left, the fonts of the chosen script on the right ----

        void ToggleFaces()
        {
            var panel = Get<Border>("FacePanel");
            bool open = panel.Visibility != Visibility.Visible;
            panel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            var scripts = Get<StackPanel>("FaceScripts");
            if (!open || scripts.Children.Count > 0) return;
            AddScript(scripts, "Latin", null);
            foreach (Faces.Script one in Faces.Scripts) AddScript(scripts, one.Title, one);
            ((RadioButton)scripts.Children[0]).IsChecked = true;
        }

        void AddScript(Panel scripts, string title, Faces.Script script)
        {
            var b = new RadioButton { Content = title, GroupName = "FaceScript", Margin = new Thickness(0, 0, 0, 4) };
            b.Checked += delegate { ShowFaces(script); };
            scripts.Children.Add(b);
        }

        Faces.Script shownScript;
        const double FaceHeight = 60; // the tile and the gap below it

        // script: null for the main fonts. The tiles appear at once and the fonts load one by one, so the screen does not freeze.
        void ShowFaces(Faces.Script script)
        {
            var list = Get<Panel>("FaceList");
            list.Children.Clear();
            shownScript = script;
            int count = script == null ? Faces.Count : script.Fonts.Length, picked = script == null ? lyrics.Face : script.Picked;
            for (int i = 0; i < count; i++)
            {
                int which = i;
                bool own = script != null && script.Fonts[i].Folder.Length == 0; // the main font's own letters
                string name = script == null ? Faces.NameOf(i) : own ? Faces.NameOf(lyrics.Face) : script.Fonts[i].Name;
                double scale = script == null ? Faces.Size(i) : script.Fonts[i].Size;
                var sample = new TextBlock { Text = script == null ? name : script.Sample, FontSize = 15.5 * scale, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var inside = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                inside.Children.Add(sample);
                if (script != null) inside.Children.Add(new TextBlock { Text = name, FontSize = 11, Opacity = 0.65, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center });
                var b = new RadioButton { Content = inside, Height = FaceHeight - 6, GroupName = "Face", IsChecked = i == picked && !Chance.Has(Chance.Font), ToolTip = name };
                b.Checked += delegate
                {
                    if (script == null) lyrics.SetFace(which); else lyrics.SetScriptFace(script, which);
                    Sync();
                };
                list.Children.Add(b);
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    if (list.Children.Contains(b)) sample.FontFamily = script == null ? Faces.Alone(which) : own ? Faces.Alone(lyrics.Face) : Faces.Alone(script.Fonts[which]);
                }));
            }
            Get<ScrollViewer>("FaceScroll").ScrollToVerticalOffset(Math.Max(0, picked / 2 * FaceHeight - FaceHeight));
        }

        // ---- Language ----

        void SetUpLanguages()
        {
            var popup = Get<System.Windows.Controls.Primitives.Popup>("Languages");
            var list = Get<Panel>("LanguageList");
            for (int i = 0; i < Lang.Count; i++)
            {
                string code = Lang.CodeOf(i);
                var b = new RadioButton { Content = Lang.NameOf(i), GroupName = "Language", IsChecked = code == Lang.Code };
                b.Click += delegate
                {
                    Lang.Set(code);
                    lyrics.SaveSettings();
                    popup.IsOpen = false;
                };
                list.Children.Add(b);
            }
            Get<Button>("Language").Click += delegate { popup.IsOpen = true; };
            Lang.Changed += Translate;
            Translate();
        }

        void Translate()
        {
            Title = Program.Name;
            Lang.Apply(root);
            root.FlowDirection = Lang.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Get<TextBlock>("LanguageName").Text = Lang.Name;
            Sync();
        }

        // ---- Picking a color ----

        int picking; // which color is being picked
        bool filling; // filling: the picker's controls are being updated from code
        readonly DispatcherTimer apply = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; // do not redraw at every step of a drag

        static Brush Paint(int c) { return new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)); }

        void SetUpPicker()
        {
            var popup = Get<System.Windows.Controls.Primitives.Popup>("Picker");
            Get<Button>("SungColor").Click += delegate { OpenPicker(LyricsWindow.SungPart, "SungColor"); };
            Get<Button>("RimColor").Click += delegate { OpenPicker(LyricsWindow.RimPart, "RimColor"); };
            Get<Button>("RestColor").Click += delegate { OpenPicker(LyricsWindow.RestPart, "RestColor"); };
            foreach (string n in new[] { "R", "G", "B" })
                Get<Slider>(n).ValueChanged += delegate { if (!filling) Picked(Current(), true); };
            TextBox hex = Get<TextBox>("Hex");
            hex.TextChanged += delegate
            {
                int c;
                string t = hex.Text.Trim().TrimStart('#');
                if (!filling && t.Length == 6 && int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out c)) Picked(c, false);
            };
            Get<Button>("AutoColor").Click += delegate
            {
                apply.Stop();
                lyrics.SetColor(picking, -1);
                popup.IsOpen = false;
                Sync();
            };
            Get<Button>("Dropper").Click += delegate { FromScreen(); };
            apply.Tick += delegate { apply.Stop(); lyrics.SetColor(picking, Current()); Sync(); };
            popup.Closed += delegate { if (apply.IsEnabled) { apply.Stop(); lyrics.SetColor(picking, Current()); Sync(); } };
        }

        int Current()
        {
            return (int)Math.Round(Get<Slider>("R").Value) << 16 | (int)Math.Round(Get<Slider>("G").Value) << 8 | (int)Math.Round(Get<Slider>("B").Value);
        }

        void OpenPicker(int part, string button)
        {
            var popup = Get<System.Windows.Controls.Primitives.Popup>("Picker");
            popup.IsOpen = false; // apply the pending change of the other color first
            picking = part;
            Get<TextBlock>("PickerTitle").Text = Lang.T(part == LyricsWindow.SungPart ? "Söylenen kısmın rengi" : part == LyricsWindow.RestPart ? "Söylenmemiş kısmın rengi" : "Kontur rengi");
            ((Border)Get<TextBlock>("PickerSample").Parent).Visibility = part == LyricsWindow.RimPart ? Visibility.Collapsed : Visibility.Visible; // the outline has its preview on the settings screen
            ShowColor(part == LyricsWindow.SungPart ? Scene.Sung : part == LyricsWindow.RestPart ? Scene.Rest : Outline.Color, true);
            popup.PlacementTarget = Get<Button>(button);
            popup.IsOpen = true;
        }

        // Picking a color from the screen: the settings window steps aside so that what is behind it can be picked too.
        void FromScreen()
        {
            var popup = Get<System.Windows.Controls.Primitives.Popup>("Picker");
            popup.IsOpen = false;
            Opacity = 0;
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; // let the window's disappearance reach the screen
            wait.Tick += delegate
            {
                wait.Stop();
                Action<int> back = c =>
                {
                    Opacity = 1;
                    Activate();
                    if (c >= 0) { lyrics.SetColor(picking, c); ShowColor(c, true); Sync(); }
                    popup.IsOpen = true;
                };
                try { new PickWindow(back).Show(); }
                catch (Exception) { back(-1); } // if the screen could not be read (such as on the lock screen)
            };
            wait.Start();
        }

        void Picked(int c, bool writeHex) { ShowColor(c, writeHex); apply.Stop(); apply.Start(); }

        void ShowColor(int c, bool writeHex)
        {
            filling = true;
            int shift = 16;
            foreach (string n in new[] { "R", "G", "B" })
            {
                Slider s = Get<Slider>(n);
                int v = c >> shift & 255, rest = c & ~(255 << shift);
                s.Value = v;
                Get<TextBlock>(n + "Text").Text = v.ToString(CultureInfo.InvariantCulture);
                // The track shows what the color would become if this channel moved.
                s.Background = new LinearGradientBrush(((SolidColorBrush)Paint(rest)).Color, ((SolidColorBrush)Paint(rest | 255 << shift)).Color, 0);
                shift -= 8;
            }
            if (writeHex) Get<TextBox>("Hex").Text = "#" + c.ToString("X6", CultureInfo.InvariantCulture);
            if (picking == LyricsWindow.RimPart) { filling = false; return; }
            bool pickingFill = picking == LyricsWindow.SungPart;
            TextBlock sample = Get<TextBlock>("PickerSample");
            ((Border)sample.Parent).Background = Paint(Scene.Light(pickingFill ? Scene.Rest : c) < 0.35 ? 0xD8DAE2 : 0x0D0E12); // keep dark text visible too
            string both = Lang.T("Şarkı sözü");
            int half = both.IndexOf(' ') + 1;
            if (half == 0) half = both.Length / 2;
            sample.Inlines.Clear();
            sample.Inlines.Add(new System.Windows.Documents.Run(both.Substring(0, half)) { Foreground = Paint(pickingFill ? c : Scene.Sung) });
            sample.Inlines.Add(new System.Windows.Documents.Run(both.Substring(half)) { Foreground = Paint(pickingFill ? Scene.Rest : c) });
            filling = false;
        }

        // ---- Screen map ----

        void DrawScreens()
        {
            Rect d = Desktop;
            scale = Math.Min(map.ActualWidth / d.Width, map.ActualHeight / d.Height);
            origin = new Vector((map.ActualWidth - d.Width * scale) / 2, (map.ActualHeight - d.Height * scale) / 2);

            for (int i = map.Children.Count - 1; i >= 0; i--)
                if (map.Children[i] != area && map.Children[i] != guideX && map.Children[i] != guideY) map.Children.RemoveAt(i);

            // WinForms gives physical pixels; convert to WPF units.
            double dpi = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth;
            foreach (WF.Screen s in WF.Screen.AllScreens)
            {
                AddRect(s.Bounds, dpi, "#2A2D3A");
                AddRect(s.WorkingArea, dpi, "#353949"); // the area outside the taskbar
            }
        }

        void AddRect(System.Drawing.Rectangle r, double dpi, string color)
        {
            var b = new Border
            {
                Width = r.Width / dpi * scale,
                Height = r.Height / dpi * scale,
                Background = (Brush)new BrushConverter().ConvertFromInvariantString(color)
            };
            Point p = ToMap(new Point(r.X / dpi, r.Y / dpi));
            Canvas.SetLeft(b, p.X); Canvas.SetTop(b, p.Y);
            map.Children.Add(b);
        }

        Point ToMap(Point p)
        {
            Rect d = Desktop;
            return new Point((p.X - d.X) * scale, (p.Y - d.Y) * scale) + origin;
        }

        void PlaceArea()
        {
            Point p = ToMap(new Point(lyrics.Area.X, lyrics.Area.Y));
            Canvas.SetLeft(area, p.X); Canvas.SetTop(area, p.Y);
            area.Width = lyrics.Area.Width * scale;
            area.Height = lyrics.Area.Height * scale;
            sample.FontSize = Math.Max(5, lyrics.TextSize * scale);
        }

        void DragTo(Point mouse)
        {
            Rect d = Desktop;
            double x = (mouse.X - grab.X - origin.X) / scale + d.X;
            double y = (mouse.Y - grab.Y - origin.Y) / scale + d.Y;

            // Snaps when the box gets close to the center or the edges of the screen it is on.
            double w = lyrics.Area.Width, h = lyrics.Area.Height, snap = 7 / scale, lineX, lineY;
            double dpi = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth;
            WF.Screen on = WF.Screen.FromPoint(new System.Drawing.Point((int)((x + w / 2) * dpi), (int)((y + h / 2) * dpi)));
            System.Drawing.Rectangle s = on.Bounds, free = on.WorkingArea;
            bool snapX = Snap(ref x, w, s.Left / dpi, s.Right / dpi, free.Left / dpi, free.Right / dpi, snap, out lineX);
            bool snapY = Snap(ref y, h, s.Top / dpi, s.Bottom / dpi, free.Top / dpi, free.Bottom / dpi, snap, out lineY);
            Move(x, y, w, h);

            Point from = ToMap(new Point(s.Left / dpi, s.Top / dpi)), to = ToMap(new Point(s.Right / dpi, s.Bottom / dpi)), line = ToMap(new Point(lineX, lineY));
            Draw(guideX, line.X - 0.75, from.Y, 1.5, to.Y - from.Y, snapX);
            Draw(guideY, from.X, line.Y - 0.75, to.X - from.X, 1.5, snapY);
        }

        // Moves the box to the center or to the edge of the usable area. line: position of the guide; the center of the screen if not aligned.
        static bool Snap(ref double at, double length, double from, double to, double freeFrom, double freeTo, double near, out double line)
        {
            line = (from + to) / 2;
            if (Math.Abs(at + length / 2 - line) < near) { at = line - length / 2; return true; }
            if (Math.Abs(at - freeFrom) < near) { at = line = freeFrom; return true; }
            if (Math.Abs(at + length - freeTo) < near) { at = freeTo - length; line = freeTo; return true; }
            return false;
        }

        static Border Guide()
        {
            var b = new Border { Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x5C, 0x9A)), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            Panel.SetZIndex(b, 2);
            return b;
        }

        // A line that is aligned lights up; the other stays faint as a guide.
        static void Draw(Border guide, double x, double y, double w, double h, bool snapped)
        {
            Canvas.SetLeft(guide, x); Canvas.SetTop(guide, y);
            guide.Width = w; guide.Height = h;
            guide.Opacity = snapped ? 1 : 0.3;
            guide.Visibility = Visibility.Visible;
        }

        void Resize(double w, double fontSize)
        {
            // Grows while keeping the center of the box in place.
            double cx = lyrics.Area.X + lyrics.Area.Width / 2, cy = lyrics.Area.Y + lyrics.Area.Height / 2;
            lyrics.SetTextSize(fontSize);
            double h = LyricsWindow.HeightFor(fontSize);
            Move(cx - w / 2, cy - h / 2, w, h);
            Sync();
        }

        void Move(double x, double y, double w, double h)
        {
            Rect d = Desktop;
            x = Math.Max(d.Left, Math.Min(d.Right - w, x));
            y = Math.Max(d.Top, Math.Min(d.Bottom - h, y));
            lyrics.SetArea(new Rect(x, y, w, h));
            PlaceArea();
        }

        void AskRemove()
        {
            var b = Get<Button>("Remove");
            Matrix m = PresentationSource.FromVisual(b).CompositionTarget.TransformFromDevice;
            AskWindow.Show(new Rect(m.Transform(b.PointToScreen(new Point(0, 0))), m.Transform(b.PointToScreen(new Point(b.ActualWidth, b.ActualHeight)))),
                () => { Remover.Wanted = true; Application.Current.Shutdown(); },
                Lang.T("Uygulamayı kaldır"), Lang.T("Ayarların, kaydedilen sözler ve otomatik başlatma silinecek. Ardından programın klasörü açılacak; onu kendin silebilirsin."));
        }

        void ToggleAutoStart()
        {
            try { AutoStart.Set(autoStart.IsChecked == true); }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.T("Başlangıç ayarı değiştirilemedi") + ": " + ex.Message, Title);
            }
            Sync();
        }
    }

    // Shortcut in the Startup folder.
    static class AutoStart
    {
        public const string Quiet = "--arkaplan"; // start without opening the main screen

        static readonly string Link = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup), Program.Name + ".lnk");

        public static bool Enabled { get { return File.Exists(Link); } }

        public static void Set(bool on)
        {
            if (!on) { File.Delete(Link); return; }
            string exe = Assembly.GetExecutingAssembly().Location;
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic s = shell.CreateShortcut(Link);
            s.TargetPath = exe;
            s.Arguments = Quiet;
            s.WorkingDirectory = Path.GetDirectoryName(exe);
            s.Save();
        }
    }
}
