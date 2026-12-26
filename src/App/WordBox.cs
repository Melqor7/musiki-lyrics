// The box of one word. While nothing changes inside it the whole word is kept as a single image.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MusikiLyrics
{
    // Measured: in a transparent window WPF draws in software, and nearly all the time goes to temporary layers and to resampling images.
    // An opacity between 0 and 1 needs such a layer, unless it is set on the very element that is kept as an image. So a word that waits,
    // has been sung or is leaving becomes one image, and its opacity, place and size are applied to that image.
    public class WordBox : Grid
    {
        const int Patience = 3, Steps = 6; // frames without a change before the image is made; steps in which the fade of a side word changes
        readonly double sharp;
        readonly double[] was = new double[14];
        BitmapCache image;
        int still = Patience, rest = Patience; // frames since the look and the pose last changed; a new word does not change until its turn comes
        double fade, faded = -1, goal, pace;
        int side;

        public bool Running; // the coloring is on its way across the word

        public WordBox(double sharp) { this.sharp = sharp; }

        public Grid Body { get { return (Grid)Children[0]; } }
        Border Over { get { UIElementCollection c = Body.Children; return (Border)c[c.Count - 1]; } }
        BentText Below { get { UIElementCollection c = Body.Children; return c[c.Count - 2] as BentText; } }

        // A word beside the sung one fades toward its outer end. where: -1 left, 1 right, 0 not at all.
        // clear: it may be the one being sung, so it stays readable to its end. fits: how much of its width is inside the window.
        public void Fade(int where, double ms, bool clear = false, double fits = 1)
        {
            fits = Math.Round(Math.Max(0.1, Math.Min(1, fits)), 2);
            if (where != 0 && (clear != this.clear || fits != this.fits)) { this.clear = clear; this.fits = fits; faded = -1; }
            if (where != 0 && side != where) { side = where; faded = -1; }
            goal = where == 0 ? 0 : 1;
            if (ms <= 0) fade = goal;
            pace = 1000 / Math.Max(1, ms);
        }

        bool clear;
        double fits = 1;

        // Once per frame, after everything else has been updated. If only the body moves inside the box, the body alone becomes an image.
        // whole: the box itself may become one too; not in a line, where neighbors keep pushing the bodies and the image would be made again and again.
        public void Settle(double dt, bool whole)
        {
            if (fade != goal) fade = fade < goal ? Math.Min(goal, fade + dt * pace) : Math.Max(goal, fade - dt * pace);
            double now = Math.Round(fade * Steps) / Steps;
            if (now != faded)
            {
                faded = now;
                if (now == 0) Body.OpacityMask = null;
                else
                {
                    Color far = Color.FromArgb((byte)(255 - (clear ? 70 : 225) * now), 0, 0, 0);
                    var mask = new LinearGradientBrush(side < 0 ? far : Colors.Black, side < 0 ? Colors.Black : far, 0);
                    if (clear && fits < 1) // the end that leaves the window fades out completely
                    {
                        Color gone = Color.FromArgb((byte)(255 - 255 * now), 0, 0, 0);
                        Func<double, double> at = part => side < 0 ? 1 - part : part;
                        mask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Black, at(0)), new GradientStop(far, at(fits * 0.7)), new GradientStop(gone, at(fits)) }, 0);
                    }
                    mask.Freeze();
                    Body.OpacityMask = mask;
                }
            }

            bool same = !Running && Over.OpacityMask == null && Body.Clip == null;
            BentText below = Below;
            if (below != null && below.Moving) same = false;
            int n = 0;
            if (Body.Children.Count > 2) same &= Same(n++, Body.Children[0].Opacity);
            still = same ? still + 1 : 0;
            bool rests = Same(n++, Body.Opacity);
            foreach (Transform t in ((TransformGroup)Body.RenderTransform).Children)
            {
                Matrix m = t.Value;
                rests &= Same(n++, m.M11 + 3 * m.M12 + 5 * m.M21 + 7 * m.M22 + m.OffsetX + 11 * m.OffsetY);
            }
            rest = rests ? rest + 1 : 0;
            whole &= rest >= Patience;
            Hold(this, still >= Patience && whole);
            Hold(Body, still >= Patience && !whole);
        }

        void Hold(UIElement what, bool on)
        {
            if (on == (what.CacheMode != null)) return;
            what.CacheMode = on ? image ?? (image = new BitmapCache(sharp)) : null;
        }
        bool Same(int i, double v)
        {
            if (Math.Abs(was[i] - v) < 0.0005) return true;
            was[i] = v;
            return false;
        }

        // Sharpness: raised when the word's turn comes.
        public void Sharpen(double scale) { if (image == null) image = new BitmapCache(scale); else image.RenderAtScale = scale; }
    }
}