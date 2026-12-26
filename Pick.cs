// Color picker: shows the current screen contents full screen and returns the color of the clicked point. The image is not saved anywhere.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using WF = System.Windows.Forms;

namespace MusikiLyrics
{
    public class PickWindow : Window
    {
        const int Near = 13;       // number of pixels shown in the magnifier, odd: the one in the middle is picked
        const double Zoom = 11;    // size of one pixel in the magnifier
        readonly Drawing.Bitmap shot;
        readonly Drawing.Rectangle screen;
        readonly BitmapSource picture;
        readonly Canvas lens = new Canvas { Width = Near * Zoom, Height = Near * Zoom + 34, IsHitTestVisible = false };
        readonly Image near = new Image { Width = Near * Zoom, Height = Near * Zoom, Stretch = Stretch.Fill };
        readonly Border swatch = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.White, BorderThickness = new Thickness(1) };
        readonly TextBlock code = new TextBlock { Foreground = Brushes.White, FontSize = 14, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly Action<int> done; // the picked color; -1 if cancelled
        int color = -1;
        bool closing;

        public PickWindow(Action<int> done)
        {
            this.done = done;
            screen = WF.SystemInformation.VirtualScreen;
            shot = new Drawing.Bitmap(screen.Width, screen.Height, Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (Drawing.Graphics g = Drawing.Graphics.FromImage(shot)) g.CopyFromScreen(screen.Location, Drawing.Point.Empty, screen.Size);
            var data = shot.LockBits(new Drawing.Rectangle(0, 0, shot.Width, shot.Height), Drawing.Imaging.ImageLockMode.ReadOnly, shot.PixelFormat);
            picture = BitmapSource.Create(shot.Width, shot.Height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * data.Height, data.Stride);
            shot.UnlockBits(data);
            picture.Freeze();

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Cursor = Cursors.Cross;
            Background = Brushes.Black;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;

            RenderOptions.SetBitmapScalingMode(near, BitmapScalingMode.NearestNeighbor);
            lens.Children.Add(near);
            var frame = new Border { Width = Near * Zoom, Height = Near * Zoom, BorderBrush = Brushes.White, BorderThickness = new Thickness(2) };
            lens.Children.Add(frame);
            var middle = new Border { Width = Zoom + 2, Height = Zoom + 2, BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Child = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1) } };
            Canvas.SetLeft(middle, Near / 2 * Zoom - 1); Canvas.SetTop(middle, Near / 2 * Zoom - 1);
            lens.Children.Add(middle);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
            row.Children.Add(swatch); row.Children.Add(code);
            var label = new Border { Width = Near * Zoom, Height = 30, Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x1F, 0x28)), Child = row };
            Canvas.SetTop(label, Near * Zoom + 2);
            lens.Children.Add(label);
            var all = new Canvas { FlowDirection = FlowDirection.LeftToRight };
            all.Children.Add(new Image { Source = picture, Width = Width, Height = Height, Stretch = Stretch.Fill });
            all.Children.Add(lens);
            Content = all;

            Loaded += delegate { Activate(); Focus(); Follow(); };
            MouseMove += delegate { Follow(); };
            MouseLeftButtonDown += delegate { Follow(); Finish(color); };
            MouseRightButtonDown += delegate { Finish(-1); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Finish(-1); };
            Deactivated += delegate { Finish(-1); }; // do not stay on screen if another window is activated
        }

        void Follow()
        {
            Drawing.Point p = WF.Cursor.Position;
            Show(p.X - screen.X, p.Y - screen.Y);
        }

        // x, y: pixel in the image.
        void Show(int x, int y)
        {
            x = Math.Max(0, Math.Min(shot.Width - 1, x)); y = Math.Max(0, Math.Min(shot.Height - 1, y));
            color = shot.GetPixel(x, y).ToArgb() & 0xFFFFFF;
            // At the edges the magnifier does not read outside the image; pixels out there appear black.
            var part = new DrawingGroup();
            part.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, Near, Near))));
            int l = Math.Max(0, x - Near / 2), t = Math.Max(0, y - Near / 2), r = Math.Min(shot.Width, x + Near / 2 + 1), b = Math.Min(shot.Height, y + Near / 2 + 1);
            RenderOptions.SetBitmapScalingMode(part, BitmapScalingMode.NearestNeighbor);
            part.Children.Add(new ImageDrawing(new CroppedBitmap(picture, new Int32Rect(l, t, r - l, b - t)), new Rect(l - (x - Near / 2), t - (y - Near / 2), r - l, b - t)));
            part.ClipGeometry = new RectangleGeometry(new Rect(0, 0, Near, Near));
            near.Source = new DrawingImage(part);
            swatch.Background = new SolidColorBrush(Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));
            code.Text = "#" + color.ToString("X6");
            double kx = Width / shot.Width, ky = Height / shot.Height, px = x * kx, py = y * ky;
            Canvas.SetLeft(lens, px + 24 + lens.Width > Width ? px - 24 - lens.Width : px + 24);
            Canvas.SetTop(lens, py + 24 + lens.Height > Height ? py - 24 - lens.Height : py + 24);
        }

        void Finish(int c)
        {
            if (closing) return;
            closing = true;
            Close();
            shot.Dispose();
            done(c);
        }
    }
}