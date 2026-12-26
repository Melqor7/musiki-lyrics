// The small question that opens when the resting character is double-clicked (should the app be closed?) and before the app is removed.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MusikiLyrics
{
    public class AskWindow : Window
    {
        static AskWindow open;
        bool closing;

        // near: the place on the screen that was clicked. title, detail: another question than closing the app.
        public static void Show(Rect near, Action quit, string title = null, string detail = null)
        {
            if (open != null) { open.Activate(); return; }
            open = new AskWindow(near, quit, title, detail);
            open.Closed += delegate { open = null; };
            open.Show();
            open.Activate();
        }

        public AskWindow(Rect near, Action quit) : this(near, quit, null, null) { }

        AskWindow(Rect near, Action quit, string title, string detail)
        {
            Title = Program.Name;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = near.Left; Top = near.Top;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FlowDirection = Lang.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            var ask = new TextBlock { Text = title ?? string.Format(Lang.T("{0} kapansın mı?"), Program.Name), FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 300, Foreground = Brush(0xECECF1), Margin = new Thickness(0, 0, 0, 14) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            buttons.Children.Add(Choice(Lang.T("Vazgeç"), 0x2B2D39, 0x383B4A, Finish));
            buttons.Children.Add(Choice(title ?? Lang.T("Çıkış"), 0x7C66EE, 0x8E7BF2, () => { Finish(); quit(); }));
            var all = new StackPanel();
            all.Children.Add(ask);
            if (detail != null) all.Children.Add(new TextBlock { Text = detail, FontSize = 13, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 340, Foreground = Brush(0xA9ACBC), Margin = new Thickness(0, -6, 0, 16) });
            all.Children.Add(buttons);
            Content = new Border { Background = Brush(0x15161C), BorderBrush = Brush(0x343746), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 16, 20, 16), Child = all };

            Loaded += delegate
            {
                Point p = Spot(near, new Size(ActualWidth, ActualHeight), SystemParameters.WorkArea);
                Left = p.X; Top = p.Y;
            };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Finish(); };
            Deactivated += delegate { Finish(); }; // clicking anywhere else means no
            Closing += delegate { closing = true; };
        }

        // Above the character, below it if there is no room, and always entirely on the screen.
        public static Point Spot(Rect near, Size size, Rect area)
        {
            double x = near.Left + near.Width / 2 - size.Width / 2, y = near.Top - size.Height - 10;
            if (y < area.Top) y = near.Bottom + 10;
            return new Point(Math.Max(area.Left, Math.Min(area.Right - size.Width, x)), Math.Max(area.Top, Math.Min(area.Bottom - size.Height, y)));
        }

        void Finish()
        {
            if (closing) return;
            closing = true;
            Close();
        }

        static Border Choice(string text, int color, int lit, Action chosen)
        {
            var b = new Border { Background = Brush(color), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 7, 16, 8), Margin = new Thickness(5, 0, 5, 0), MinWidth = 84, Cursor = Cursors.Hand };
            b.Child = new TextBlock { Text = text, FontSize = 14, Foreground = Brush(0xECECF1), TextAlignment = TextAlignment.Center };
            b.MouseEnter += delegate { b.Background = Brush(lit); };
            b.MouseLeave += delegate { b.Background = Brush(color); };
            b.MouseLeftButtonUp += delegate { chosen(); };
            return b;
        }

        static Brush Brush(int rgb)
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            return b;
        }
    }
}