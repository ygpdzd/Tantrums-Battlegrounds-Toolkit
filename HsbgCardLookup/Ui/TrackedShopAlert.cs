using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using HsbgCardLookup.Config;
using HsbgCardLookup.Host;
using HsbgCardLookup.Localization;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The in-game alert for <see cref="Game.TrackedShopWatcher"/>: a strip at the top centre of the
    /// game canvas with each tracked card's thumbnail and name, held for a few seconds and then
    /// faded out. Clicking a card reopens the F3 search on it. It lives on the overlay canvas (so a
    /// click passes through everywhere else) and never takes the focus from the game.
    /// </summary>
    public sealed class TrackedShopAlert
    {
        private const double HoldSeconds = 7;
        private static readonly Brush PanelBg = Frozen(Color.FromArgb(0xE6, 0x12, 0x16, 0x20));
        private static readonly Brush GoldBrush = Frozen(Color.FromRgb(0xE8, 0xC1, 0x6A));

        private readonly PluginConfig _config;
        private readonly Action<BgCard> _open;
        private Border _host;
        private bool _attached;
        private string _lastSig;
        private SizeChangedEventHandler _sizeHandler;

        public TrackedShopAlert(PluginConfig config, Action<BgCard> open)
        {
            _config = config;
            _open = open;
        }

        /// <summary>A new batch of tracked cards appeared in the shop (UI thread).</summary>
        public void Show(IReadOnlyList<BgCard> cards)
        {
            if (cards == null || cards.Count == 0) return;
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null) return;
            if (!_config.AlertTrackedInShop) return;

            var d = HostServices.Overlay?.Dispatcher ?? canvas.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(() => Show(cards))); return; }

            if (!_attached)
            {
                _host = new Border { Visibility = Visibility.Collapsed, SnapsToDevicePixels = true };
                _host.MouseEnter += OnHold;
                _host.MouseLeave += OnResume;
                Panel.SetZIndex(_host, 20);     // above the ordinary boxes, below drag handles
                canvas.Children.Add(_host);
                try { HostServices.Overlay?.SetHitTestVisible(_host); } catch { }
                _sizeHandler = (s, e) => { if (_host != null && _host.Visibility == Visibility.Visible) Layout(); };
                canvas.SizeChanged += _sizeHandler;
                _attached = true;
            }

            // Rebuild only on a real change: the watcher reports at most once per entity, but a
            // shop refresh can bring several cards in quick succession.
            var sig = string.Join("|", cards);
            if (sig != _lastSig)
            {
                _lastSig = sig;
                _host.Child = Build(cards);
                Layout();
            }

            _host.Visibility = Visibility.Visible;
            _host.Opacity = 1;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            var fade = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(HoldSeconds)))
            {
                BeginTime = TimeSpan.FromSeconds(1.5)
            };
            fade.Completed += (s, e) => { if (_host != null) _host.Visibility = Visibility.Collapsed; };
            _host.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void OnHold(object s, MouseEventArgs e)
        {
            if (_host == null) return;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            _host.Opacity = 1;
        }

        private void OnResume(object s, MouseEventArgs e)
        {
            if (_host == null || !_host.IsVisible) return;
            var fade = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(2)));
            fade.Completed += (o, a) => { if (_host != null) _host.Visibility = Visibility.Collapsed; };
            _host.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private FrameworkElement Build(IReadOnlyList<BgCard> cards)
        {
            double s = Scale();
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var star = new TextBlock
            {
                Text = "★", Foreground = GoldBrush, FontSize = 18 * s, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8 * s, 0)
            };
            row.Children.Add(star);

            var title = new TextBlock
            {
                Text = Strings.T("trackedShop.alert"), Foreground = UiKit.TextPrimary,
                FontSize = 14 * s, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12 * s, 0)
            };
            row.Children.Add(title);

            int shown = 0;
            foreach (var card in cards)
            {
                var img = new Image { Stretch = Stretch.Uniform, Width = 30 * s, Height = 42 * s };
                ArtImage.SetDecode(img, 160);
                ArtImage.SetCard(img, card);
                var name = new TextBlock
                {
                    Text = card.DisplayName, Foreground = UiKit.TextPrimary, FontSize = 13 * s,
                    VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 180 * s, Margin = new Thickness(6 * s, 0, 12 * s, 0)
                };
                var item = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand };
                item.Children.Add(img);
                item.Children.Add(name);
                var captured = card;
                item.MouseLeftButtonUp += (e, a) =>
                {
                    a.Handled = true;
                    try { _open?.Invoke(captured); } catch { }
                };
                row.Children.Add(item);
                if (++shown >= 3) break;
            }
            if (cards.Count > shown)
                row.Children.Add(new TextBlock
                {
                    Text = Strings.F("trackedShop.more", cards.Count - shown), Foreground = UiKit.TextMuted,
                    FontSize = 12 * s, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10 * s, 0)
                });

            return new Border
            {
                Child = row, Background = PanelBg, BorderBrush = GoldBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8 * s), Padding = new Thickness(12 * s, 7 * s, 12 * s, 7 * s),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.7 },
            };
        }

        private void Layout()
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null || _host == null) return;
            double cw = canvas.ActualWidth, ch = canvas.ActualHeight;
            if (cw <= 0 || ch <= 0) return;
            _host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = _host.DesiredSize.Width;
            Canvas.SetLeft(_host, Math.Max(0, (cw - w) / 2));
            Canvas.SetTop(_host, Math.Max(0, ch * 0.06));
        }

        private static double Scale()
        {
            var rect = HostServices.Overlay?.HearthstoneRect();
            double h = rect.HasValue && rect.Value.Height > 0 ? rect.Value.Height : 1080;
            return Math.Max(0.7, Math.Min(1.8, h / 1080.0));
        }

        /// <summary>Brief confirmation after a middle-click tracks/untracks a card (UI thread).</summary>
        public void ShowFeedback(BgCard card, bool added)
        {
            if (card == null) return;
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null) return;

            if (!_attached)
            {
                _host = new Border { Visibility = Visibility.Collapsed, SnapsToDevicePixels = true };
                _host.MouseEnter += OnHold;
                _host.MouseLeave += OnResume;
                Panel.SetZIndex(_host, 20);
                canvas.Children.Add(_host);
                try { HostServices.Overlay?.SetHitTestVisible(_host); } catch { }
                _sizeHandler = (s, e) => { if (_host != null && _host.Visibility == Visibility.Visible) Layout(); };
                canvas.SizeChanged += _sizeHandler;
                _attached = true;
            }

            _lastSig = null;
            _host.Child = BuildFeedback(card, added);
            Layout();
            _host.Visibility = Visibility.Visible;
            _host.Opacity = 1;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            var fade = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(2.8)))
            {
                BeginTime = TimeSpan.FromSeconds(1)
            };
            fade.Completed += (s, e) => { if (_host != null) _host.Visibility = Visibility.Collapsed; };
            _host.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private FrameworkElement BuildFeedback(BgCard card, bool added)
        {
            double s = Scale();
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = added ? "★" : "☆", Foreground = GoldBrush, FontSize = 18 * s, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8 * s, 0)
            });
            row.Children.Add(new TextBlock
            {
                Text = Strings.F(added ? "trackedShop.middleAdded" : "trackedShop.middleRemoved", card.DisplayName),
                Foreground = UiKit.TextPrimary, FontSize = 14 * s, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 320 * s
            });
            return new Border
            {
                Child = row, Background = PanelBg, BorderBrush = GoldBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8 * s), Padding = new Thickness(12 * s, 7 * s, 12 * s, 7 * s),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.7 },
            };
        }

        public void OnSettingsChanged()
        {
            if (!_config.AlertTrackedInShop && _host != null) _host.Visibility = Visibility.Collapsed;
            _lastSig = null;
        }

        public void OnLanguageChanged() { _lastSig = null; }

        public void CloseAll()
        {
            try
            {
                var d = HostServices.Overlay?.Dispatcher;
                Action close = () =>
                {
                    var canvas = HostServices.Overlay?.Canvas;
                    if (canvas != null)
                    {
                        if (_sizeHandler != null) canvas.SizeChanged -= _sizeHandler;
                        if (_host != null) canvas.Children.Remove(_host);
                    }
                    _host = null; _attached = false; _lastSig = null; _sizeHandler = null;
                };
                if (d == null) close();
                else if (d.CheckAccess()) close();
                else d.Invoke(close);
            }
            catch { }
        }

        private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    }
}
