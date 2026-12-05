using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// A card's art as a small square icon: the upper part of the card face (cost badge + art), with
    /// rounded corners. At 20-26 DIP the whole card face is an unreadable smear of name and rules
    /// text, while that upper square is exactly what a player recognises at a glance.
    ///
    /// Resolution follows <see cref="CardArt"/>'s order (memory → disk → CDN), async, without blocking
    /// the caller; the frame is a plain rounded border so it looks finished while the art is loading.
    /// </summary>
    internal static class CardThumb
    {
        private const int Decode = 128;

        /// <summary>Build the icon now; the image fills in when its bytes are there. UI thread.</summary>
        public static FrameworkElement Make(BgCard card, double side, double radius, Brush backdrop = null)
        {
            if (card == null) return null;
            var img = new Image { Width = side, Height = side, Stretch = Stretch.UniformToFill };
            img.Clip = new RectangleGeometry(new Rect(0, 0, side, side), radius, radius);
            Load(card, img);
            return new Border
            {
                Width = side, Height = side, CornerRadius = new CornerRadius(radius),
                Background = backdrop ?? Brushes.Transparent, ClipToBounds = true, Child = img,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static void Load(BgCard card, Image img)
        {
            Action<BitmapSource> set = bmp =>
            {
                if (bmp == null) return;
                try
                {
                    int bw = bmp.PixelWidth, bh = bmp.PixelHeight;
                    int side = Math.Max(1, (int)Math.Min(bw, bh * 0.50));
                    int sx = Math.Max(0, (bw - side) / 2), sy = Math.Max(0, (int)(bh * 0.035));
                    img.Source = new CroppedBitmap(bmp, new Int32Rect(sx, sy, side, side));
                }
                catch { img.Source = bmp; }
            };

            var sync = CardArt.GetSync(card, false, Decode);
            if (sync != null) { set(sync); return; }

            img.Tag = card;   // a recycled element must not take a late load for another card
            var token = card;
            System.Threading.Tasks.Task.Run(() => CardArt.LoadAsync(card, false, Decode))
                .ContinueWith(t =>
                {
                    var bmp = t.Result;
                    if (bmp == null) return;
                    try { img.Dispatcher.BeginInvoke(new Action(() => { if (ReferenceEquals(img.Tag, token)) set(bmp); })); }
                    catch { }
                }, System.Threading.Tasks.TaskContinuationOptions.OnlyOnRanToCompletion);
        }
    }
}
