// The small collapsible lyrics window at the bottom right, shown while another app is open.
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MusikiLyrics
{
    public class MiniWindow : Window
    {
        readonly TextBlock line = new TextBlock();
        readonly TextBlock button = new TextBlock();
        readonly Border bar = new Border();

        public bool Collapsed { get; private set; }
        public event Action Toggled;

        public MiniWindow(bool closed)
        {
            Title = Program.Name + " (mini)";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Width = 320; Height = 52;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI Symbol, Segoe UI");
            Foreground = Brushes.White;

            line.FontSize = 13;
            line.TextWrapping = TextWrapping.Wrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            line.MaxHeight = 36;
            line.VerticalAlignment = VerticalAlignment.Center;
            line.Margin = new Thickness(14, 0, 0, 0);
            line.RenderTransform = new TranslateTransform();

            button.FontSize = 16;
            button.Width = 36;
            button.TextAlignment = TextAlignment.Center;
            button.VerticalAlignment = VerticalAlignment.Center;

            var hit = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = button };
            hit.MouseLeftButtonUp += delegate
            {
                Collapsed = !Collapsed;
                ApplyState();
                if (Toggled != null) Toggled();
            };
            var dock = new DockPanel();
            DockPanel.SetDock(hit, Dock.Right);
            dock.Children.Add(hit);
            dock.Children.Add(line);

            bar.Child = dock;
            bar.ClipToBounds = true;
            bar.RenderTransform = new TranslateTransform();
            bar.Opacity = 0;
            bar.MinHeight = 36;
            bar.CornerRadius = new CornerRadius(12);
            bar.Background = new SolidColorBrush(Color.FromArgb(225, 21, 22, 28));
            // The window is fixed and its content is right-aligned, so it does not move off the corner when opening and closing. The empty part lets clicks through.
            bar.HorizontalAlignment = HorizontalAlignment.Right;
            bar.VerticalAlignment = VerticalAlignment.Bottom;
            Content = bar;

            Collapsed = closed;
            ApplyState();
            SourceInitialized += delegate
            {
                const int ToolWindow = 0x80, NoActivate = 0x8000000;
                IntPtr h = new WindowInteropHelper(this).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | ToolWindow | NoActivate); // do not steal focus
            };
        }

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);

        void ApplyState()
        {
            line.BeginAnimation(OpacityProperty, new DoubleAnimation(Collapsed ? 0 : 1, TimeSpan.FromMilliseconds(180)));
            Fit(IsVisible);
            button.Text = Collapsed ? "\u266A" : "\u00D7";
            button.ToolTip = Lang.T(Collapsed ? "Sözleri aç" : "Sözleri kapat");
        }

        bool wanted; // whether it should be visible (the window is still open while the closing animation runs)

        // The width of the box changes smoothly with the lyrics.
        void Fit(bool smooth)
        {
            double wide = 36;
            if (!Collapsed)
            {
                var probe = new TextBlock { Text = line.Text, FontSize = line.FontSize, FontFamily = FontFamily };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                wide = Math.Min(Width, Math.Ceiling(probe.DesiredSize.Width) + 14 + 36 + 2);
            }
            double from = bar.ActualWidth;
            if (!smooth || from <= 0) { bar.BeginAnimation(WidthProperty, null); bar.Width = wide; return; }
            bar.BeginAnimation(WidthProperty, new DoubleAnimation(from, wide, TimeSpan.FromMilliseconds(240)) { EasingFunction = Smooth });
        }

        static readonly CubicEase Smooth = MakeSmooth();
        static CubicEase MakeSmooth()
        {
            var e = new CubicEase { EasingMode = EasingMode.EaseOut };
            e.Freeze(); // see Nod.Surface
            return e;
        }

        public void Update(bool visible, string text)
        {
            bool opening = visible && !wanted;
            if (visible != wanted)
            {
                wanted = visible;
                if (visible && !IsVisible)
                {
                    Rect a = SystemParameters.WorkArea;
                    Left = a.Right - Width - 10;
                    Top = a.Bottom - Height - 10;
                    Show();
                }
                var time = TimeSpan.FromMilliseconds(visible ? 220 : 140);
                var fade = new DoubleAnimation(visible ? 1 : 0, time) { EasingFunction = Smooth };
                if (!visible) fade.Completed += delegate { if (!wanted) Hide(); };
                bar.BeginAnimation(OpacityProperty, fade);
                bar.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(visible ? 0 : 10, time) { EasingFunction = Smooth });
            }
            if (!visible || line.Text == text) return; // do not change the text while closing
            line.Text = text;
            Fit(!opening);
            if (Collapsed) return;
            var quick = TimeSpan.FromMilliseconds(200);
            line.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, quick));
            line.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, quick) { EasingFunction = Smooth });
        }
    }
}
