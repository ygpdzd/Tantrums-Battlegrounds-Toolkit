using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The game's own look, for panels that sit over the board: a dark rim around a gold line
    /// around a warm brown board, corner studs, and gold hairlines with a diamond in the middle.
    ///
    /// Two rules here are not decoration but legibility:
    ///   • No DropShadowEffect anywhere. An Effect rasterises the whole subtree before drawing it,
    ///     so every glyph under it is resampled and comes out soft. The frame carries the depth
    ///     instead (rim colour + gold line + board gradient).
    ///   • Boards are fully opaque. The overlay window is AllowsTransparency, and WPF only re-enables
    ///     ClearType on an opaque background — a 95%-alpha board left the text on grey antialiasing,
    ///     which is what "looks blurry" meant.
    /// <see cref="Crisp"/> turns all three text switches on for a subtree.
    /// </summary>
    internal static class HsSkin
    {
        // ── Palette: warm browns and brass, not the blue-grey of the search window ──────────────

        public static readonly Color Ink         = Color.FromRgb(0x06, 0x04, 0x02); // outermost rim
        public static readonly Color BoardTop    = Color.FromRgb(0x23, 0x18, 0x0D);
        public static readonly Color BoardMid    = Color.FromRgb(0x18, 0x10, 0x08);
        public static readonly Color BoardBottom = Color.FromRgb(0x0F, 0x09, 0x05);
        public static readonly Color Rim         = Color.FromRgb(0x74, 0x55, 0x29);
        public static readonly Color Gold        = Color.FromRgb(0xC6, 0x9C, 0x4E);
        public static readonly Color GoldSoft    = Color.FromRgb(0x8A, 0x68, 0x2A);
        public static readonly Color GoldLit     = Color.FromRgb(0xF0, 0xD2, 0x8E);
        public static readonly Color GoldPale    = Color.FromRgb(0xF8, 0xEB, 0xC4);
        public static readonly Color Well        = Color.FromRgb(0x0D, 0x08, 0x03); // inset slots
        // Rows sit a clear step above the board so the gaps read as shadow, not as more board.
        public static readonly Color RowTop      = Color.FromRgb(0x2C, 0x1F, 0x11);
        public static readonly Color RowBottom   = Color.FromRgb(0x22, 0x17, 0x0B);
        public static readonly Color RowEdge     = Color.FromRgb(0x3B, 0x2A, 0x16);
        public static readonly Color RowEdgeHot  = Color.FromRgb(0x7E, 0x5F, 0x2B);
        public static readonly Color Cloth       = Color.FromRgb(0xF5, 0xEA, 0xD2); // primary text
        public static readonly Color Brass       = Color.FromRgb(0xC4, 0xA8, 0x7C); // secondary text
        public static readonly Color Dust        = Color.FromRgb(0x9C, 0x86, 0x66); // muted text

        // Frozen brushes for the hot paths (rows are rebuilt on every page turn).
        public static readonly Brush InkBrush     = Frozen(Ink);
        public static readonly Brush GoldBrush    = Frozen(Gold);
        public static readonly Brush GoldSoftBrush= Frozen(GoldSoft);
        public static readonly Brush GoldLitBrush = Frozen(GoldLit);
        public static readonly Brush WellBrush    = Frozen(Well);
        public static readonly Brush RowEdgeBrush = Frozen(RowEdge);
        public static readonly Brush ClothBrush   = Frozen(Cloth);
        public static readonly Brush BrassBrush   = Frozen(Brass);
        public static readonly Brush DustBrush    = Frozen(Dust);

        /// <summary>Body face. YaHei explicitly, so Chinese never falls back to a bitmap-ish serif.</summary>
        public static readonly FontFamily Face = new FontFamily("Microsoft YaHei");

        /// <summary>Digits and turn numbers: a serif reads as printed on the game's own cards.</summary>
        public static readonly FontFamily Num = new FontFamily("Georgia, Microsoft YaHei");

        // ── Legibility ─────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Pixel-snapped layout plus ClearType. The overlay is an AllowsTransparency window, which
        /// normally forces grey antialiasing on every glyph; ClearTypeHint.Enabled restores colour
        /// subpixel rendering where the background underneath is opaque (see the class remarks).
        /// Display shaping also keeps small text from being hinted for print at fractional scales.
        /// </summary>
        public static T Crisp<T>(T el) where T : DependencyObject
        {
            TextOptions.SetTextFormattingMode(el, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(el, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(el, ClearTypeHint.Enabled);
            var fe = el as FrameworkElement;
            if (fe != null) { fe.UseLayoutRounding = true; fe.SnapsToDevicePixels = true; }
            return el;
        }

        // ── Brushes ────────────────────────────────────────────────────────────────────────────

        public static Brush B(Color c) => Frozen(c);

        public static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>Vertical (top → bottom) gradient.</summary>
        public static Brush VGrad(Color top, Color bottom)
        {
            var g = new LinearGradientBrush(top, bottom, 90);
            g.Freeze();
            return g;
        }

        /// <summary>Three-stop vertical gradient — boards read as curved rather than flat.</summary>
        public static Brush VGrad(Color top, Color mid, Color bottom)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            g.GradientStops.Add(new GradientStop(top, 0));
            g.GradientStops.Add(new GradientStop(mid, 0.55));
            g.GradientStops.Add(new GradientStop(bottom, 1));
            g.Freeze();
            return g;
        }

        /// <summary>A gold hairline that fades out at both ends.</summary>
        public static Brush FadeHairline(double alpha = 0x8C)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0, Gold.R, Gold.G, Gold.B), 0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)alpha, Gold.R, Gold.G, Gold.B), 0.5));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0, Gold.R, Gold.G, Gold.B), 1));
            g.Freeze();
            return g;
        }

        // ── Shapes ─────────────────────────────────────────────────────────────────────────────

        private const string DiamondPath = "M 4,0 L 8,4 L 4,8 L 0,4 Z";

        /// <summary>A small gold lozenge — the game's stand-in for a bullet or a stud.</summary>
        public static Path Diamond(double size, Brush fill)
        {
            return new Path
            {
                Data = Geometry.Parse(DiamondPath), Fill = fill,
                Width = size, Height = size, Stretch = Stretch.Fill,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        /// <summary>Gilt corner brackets, one per corner, just inside the gold line. These are what
        /// make the panel read as a framed board rather than a rounded rectangle.</summary>
        private static Grid Studs(double s)
        {
            var g = new Grid { IsHitTestVisible = false };
            double off = 5 * s, len = 10 * s;
            var corners = new[]
            {
                new { H = HorizontalAlignment.Left,  V = VerticalAlignment.Top,    D = "M 0,0 L 10,0 M 0,0 L 0,10" },
                new { H = HorizontalAlignment.Right, V = VerticalAlignment.Top,    D = "M 10,0 L 0,0 M 10,0 L 10,10" },
                new { H = HorizontalAlignment.Left,  V = VerticalAlignment.Bottom, D = "M 0,10 L 10,10 M 0,10 L 0,0" },
                new { H = HorizontalAlignment.Right, V = VerticalAlignment.Bottom, D = "M 10,10 L 0,10 M 10,10 L 10,0" },
            };
            foreach (var c in corners)
            {
                var p = new Path
                {
                    Data = Geometry.Parse(c.D), Stroke = GoldSoftBrush, StrokeThickness = 1.2,
                    Stretch = Stretch.Fill, Width = len, Height = len, Opacity = 0.7,
                    HorizontalAlignment = c.H, VerticalAlignment = c.V,
                    Margin = new Thickness(off)
                };
                g.Children.Add(p);
            }
            return g;
        }

        // ── Frame ──────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The double frame: a near-black rim, a bright gold line, then the brown board with studs
        /// at the corners. <paramref name="child"/> is laid out inside the board.
        /// </summary>
        public static Border Frame(UIElement child, double s)
        {
            var board = new Border
            {
                Background = VGrad(BoardTop, BoardMid, BoardBottom),
                BorderBrush = GoldBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6 * s),
                Child = child
            };
            var inner = new Grid();
            inner.Children.Add(board);
            inner.Children.Add(Studs(s));
            var outer = new Border
            {
                Background = InkBrush,
                BorderBrush = VGrad(Rim, Color.FromRgb(0x27, 0x1A, 0x0C)),
                BorderThickness = new Thickness(3 * s),
                CornerRadius = new CornerRadius(9 * s),
                Padding = new Thickness(1),
                Child = inner
            };
            return Crisp(outer);
        }

        /// <summary>A gold hairline with a lozenge in the middle: the divider the game puts under titles.</summary>
        public static FrameworkElement Rule(double s)
        {
            var g = new Grid { Margin = new Thickness(0, 4 * s, 0, 4 * s), IsHitTestVisible = false };
            g.Children.Add(new Border
            {
                Height = 1, VerticalAlignment = VerticalAlignment.Center, Background = FadeHairline()
            });
            var d = Diamond(5 * s, GoldBrush);
            d.HorizontalAlignment = HorizontalAlignment.Center;
            g.Children.Add(d);
            return g;
        }

        /// <summary>Section heading: a lozenge, the title, the count, then a rule running to the edge.</summary>
        public static FrameworkElement Section(string title, string count, double s)
        {
            var g = new Grid { Margin = new Thickness(1 * s, 7 * s, 1 * s, 4 * s) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var d = Diamond(5 * s, GoldBrush);
            d.Margin = new Thickness(0, 0, 5 * s, 0);
            left.Children.Add(d);
            left.Children.Add(new TextBlock
            {
                Text = title, Foreground = BrassBrush, FontFamily = Face,
                FontSize = Math.Max(10, 10.5 * s), FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (!string.IsNullOrEmpty(count))
                left.Children.Add(new TextBlock
                {
                    Text = count, Foreground = DustBrush, FontFamily = Num,
                    FontSize = Math.Max(9, 9.5 * s), VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6 * s, 0, 0, 0)
                });
            g.Children.Add(left);

            var line = new Border
            {
                Height = 1, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8 * s, 0, 0, 0), Background = FadeHairline(0x66)
            };
            Grid.SetColumn(line, 1);
            g.Children.Add(line);
            return g;
        }

        /// <summary>A recessed slot with gilt text: turn windows, cost, page numbers.</summary>
        public static Border Pill(string text, double s, bool lit = false)
        {
            return new Border
            {
                Background = lit
                    ? VGrad(Color.FromRgb(0x45, 0x31, 0x17), Color.FromRgb(0x2C, 0x1E, 0x0E))
                    : VGrad(Color.FromRgb(0x22, 0x18, 0x0D), Color.FromRgb(0x18, 0x10, 0x08)),
                BorderBrush = lit ? GoldBrush : Frozen(Color.FromRgb(0x59, 0x42, 0x22)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6 * s),
                Padding = new Thickness(5 * s, 1 * s, 5 * s, 1.5 * s),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text, FontFamily = Num, FontSize = Math.Max(9.5, 9.5 * s),
                    Foreground = lit ? GoldLitBrush : BrassBrush,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
        }

        /// <summary>A small square button (pager arrows, turn steppers) in the board's metal.</summary>
        public static Border IconButton(string glyph, double s, Action onClick, double width = 22, double height = 20)
        {
            var text = new TextBlock
            {
                Text = glyph, Foreground = BrassBrush, FontFamily = Num,
                FontSize = Math.Max(11, 12 * s),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var b = new Border
            {
                Width = width * s, Height = height * s,
                CornerRadius = new CornerRadius(4 * s), Cursor = Cursors.Hand,
                Background = VGrad(RowTop, RowBottom), BorderBrush = RowEdgeBrush,
                BorderThickness = new Thickness(1), Child = text,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.MouseEnter += (a, e) => { b.BorderBrush = GoldBrush; text.Foreground = GoldLitBrush; };
            b.MouseLeave += (a, e) => { b.BorderBrush = RowEdgeBrush; text.Foreground = BrassBrush; };
            b.MouseLeftButtonUp += (a, e) => { e.Handled = true; if (onClick != null) onClick(); };
            return b;
        }

        /// <summary>Gilt gradient when selected, dark leather when not — the game's tab shape.</summary>
        public static void StyleTab(Border tab, TextBlock text, bool on, double s)
        {
            tab.BorderThickness = new Thickness(1);
            if (on)
            {
                tab.Background = VGrad(GoldLit, Color.FromRgb(0x9E, 0x78, 0x36));
                tab.BorderBrush = Frozen(GoldPale);
                text.Foreground = Frozen(Color.FromRgb(0x2B, 0x1B, 0x0B));
                text.FontWeight = FontWeights.Bold;
            }
            else
            {
                tab.Background = Frozen(Color.FromArgb(0xB0, 0x1C, 0x14, 0x0C));
                tab.BorderBrush = RowEdgeBrush;
                text.Foreground = BrassBrush;
                text.FontWeight = FontWeights.Normal;
            }
        }

        /// <summary>The smaller rounded chip (keyword filters, "all turns"): same two states as a tab.</summary>
        public static void StyleChip(Border chip, TextBlock text, bool on)
        {
            chip.BorderThickness = new Thickness(1);
            if (on)
            {
                chip.Background = VGrad(GoldLit, Color.FromRgb(0x9E, 0x78, 0x36));
                chip.BorderBrush = Frozen(GoldPale);
                text.Foreground = Frozen(Color.FromRgb(0x2B, 0x1B, 0x0B));
                text.FontWeight = FontWeights.Bold;
            }
            else
            {
                chip.Background = Frozen(Color.FromRgb(0x24, 0x19, 0x0F));
                chip.BorderBrush = RowEdgeBrush;
                text.Foreground = BrassBrush;
                text.FontWeight = FontWeights.Normal;
            }
        }

        /// <summary>A stepper arrow drawn as a stroke, not a "‹" glyph — the glyph is hair-thin at
        /// 10px and reads as a speck of dust on the board.</summary>
        public static Border ArrowButton(bool left, double s, Action onClick, double w = 19, double h = 19)
        {
            var stroke = new SolidColorBrush(Brass);
            var p = new Path
            {
                Data = Geometry.Parse(left ? "M 6,1 L 1,6.5 L 6,12" : "M 1,1 L 6,6.5 L 1,12"),
                Stroke = stroke, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Fill, Width = 6 * s, Height = 11 * s,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var b = new Border
            {
                Width = w * s, Height = h * s, CornerRadius = new CornerRadius(4 * s), Cursor = Cursors.Hand,
                Background = VGrad(RowTop, RowBottom), BorderBrush = RowEdgeBrush,
                BorderThickness = new Thickness(1), Child = p, VerticalAlignment = VerticalAlignment.Center
            };
            b.MouseEnter += (a, e) => { b.BorderBrush = GoldBrush; stroke.Color = GoldLit; };
            b.MouseLeave += (a, e) => { b.BorderBrush = RowEdgeBrush; stroke.Color = Brass; };
            b.MouseLeftButtonUp += (a, e) => { e.Handled = true; if (onClick != null) onClick(); };
            return b;
        }

        /// <summary>A gift row's lead mark: an outlined gilt lozenge with a solid gold core — the
        /// replacement for card art, drawn rather than filled so it reads as a rune and not a swatch.</summary>
        public static FrameworkElement Rune(double s)
        {
            var g = new Grid { Width = 20 * s, Height = 20 * s, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(new Path
            {
                Data = Geometry.Parse(DiamondPath), Stroke = GoldBrush, StrokeThickness = 1.1,
                Stretch = Stretch.Fill, Width = 13 * s, Height = 13 * s,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            g.Children.Add(new Path
            {
                Data = Geometry.Parse(DiamondPath), Fill = GoldSoftBrush,
                Stretch = Stretch.Fill, Width = 5 * s, Height = 5 * s,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            return g;
        }
    }
}
