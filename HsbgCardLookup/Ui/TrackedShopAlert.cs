using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Host;
using HsbgCardLookup.Localization;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The in-game alert for <see cref="Game.TrackedShopWatcher"/>: a strip with each tracked card's
    /// thumbnail and name, held for a few seconds and then faded out. Clicking a card reopens the F3
    /// search on it. It lives on the overlay canvas (so a click passes through everywhere else) and
    /// never takes the focus from the game.
    ///
    /// It is also the trinket-pick prompt (<see cref="ShowOffer"/>), and there it can be PINNED: the
    /// strip folds into a small icon (the trinket glyph and how many are on offer) and stays on the
    /// screen until the pick is made — the Timewarp box's closed marker, in miniature. Clicking the
    /// icon unfolds the names, clicking the strip's head folds it back. A transient alert that comes
    /// and goes while an icon is pinned puts the icon back when it has faded.
    ///
    /// Placement: by default top-centre. The user can move it from Settings → Card Search ("Arrange")
    /// — <see cref="PillArrange"/> drags it and saves the spot in <see cref="PluginConfig.TrackedShopAlertHud"/>.
    /// While that arrange session runs the strip is forced on screen with a sample built from the
    /// player's own tracked cards (or a card from the current pool when none is tracked), placed below
    /// the arrange banner so it is never covered by it, and the fact is written to the log.
    /// </summary>
    public sealed class TrackedShopAlert
    {
        private const double HoldSeconds = 7;
        private static readonly Brush PanelBg = Frozen(Color.FromArgb(0xE6, 0x12, 0x16, 0x20));
        private static readonly Brush GoldBrush = Frozen(Color.FromRgb(0xE8, 0xC1, 0x6A));

        private readonly PluginConfig _config;
        private readonly CardStore _store;          // the arrange sample's cards
        private readonly Action<BgCard> _open;
        private readonly Action<string> _log;
        private readonly PillArrange _arrange;
        private Border _host;
        private bool _attached;
        private string _lastSig;
        private SizeChangedEventHandler _sizeHandler;
        private bool _arranging;
        private bool _demo;                 // showing the sample card during an arrange

        // A pinned offer (the trinket pick): the strip folds into an icon and is kept until the pick
        // is made. _offerOpen = the names are unfolded right now.
        private IReadOnlyList<BgCard> _offer;
        private string _offerTitle;
        private bool _offerPinned, _offerOpen;

        public TrackedShopAlert(PluginConfig config, CardStore store, Action<BgCard> open, Action<string> log = null)
        {
            _config = config;
            _store = store;
            _open = open;
            _log = log;
            _arrange = new PillArrange(config, () => _config.TrackedShopAlertHud ?? (_config.TrackedShopAlertHud = new HudPlacement()), Layout);
        }

        /// <summary>A new batch of tracked cards appeared in the shop (UI thread).</summary>
        public void Show(IReadOnlyList<BgCard> cards)
        {
            if (cards == null || cards.Count == 0) return;
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null) return;
            if (!_config.AlertTrackedInShop && !_arranging) return;

            var d = HostServices.Overlay?.Dispatcher ?? canvas.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(() => Show(cards))); return; }

            EnsureAttached(canvas);
            _demo = false;

            // Rebuild only on a real change: the watcher reports at most once per entity, but a
            // shop refresh can bring several cards in quick succession.
            var sig = string.Join("|", cards);
            if (sig != _lastSig)
            {
                _lastSig = sig;
                SetContent(Build(cards, null, "★", false, null));
            }

            Reveal(HoldSeconds);
        }

        /// <summary>
        /// The trinkets on offer (UI thread). With <paramref name="pin"/> the prompt is the small icon
        /// that stays until <see cref="HideOffer"/>; without it, the named strip that fades away — the
        /// old behaviour. Its own switch, so the shop alert can be off while this one is on.
        /// </summary>
        public void ShowOffer(IReadOnlyList<BgCard> cards, string titleKey, bool pin)
        {
            if (cards == null || cards.Count == 0) return;
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null) return;
            if (!_config.AlertTrinketOffer && !_arranging) return;

            var d = HostServices.Overlay?.Dispatcher ?? canvas.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(() => ShowOffer(cards, titleKey, pin))); return; }

            EnsureAttached(canvas);
            _demo = false;

            bool fresh = _offer == null || !SameCards(_offer, cards);
            _offer = cards;
            _offerTitle = Strings.T(titleKey);
            _offerPinned = pin;
            if (!pin) _offerOpen = true;            // no icon to unfold from
            else if (fresh) _offerOpen = false;     // a new pick starts folded

            DrawOffer();
            Reveal(pin ? 0 : HoldSeconds);
        }

        /// <summary>The pick is over (the trinkets left the offer area): take the icon away. UI thread.</summary>
        public void HideOffer()
        {
            if (_offer == null) return;
            var d = HostServices.Overlay?.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(HideOffer)); return; }
            _offer = null;
            _offerOpen = false;
            _lastSig = null;
            if (_demo || _host == null) return;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            _host.Visibility = Visibility.Collapsed;
        }

        /// <summary>Fold or unfold a pinned offer (the icon's click, the strip head's click). UI thread.</summary>
        public void SetOfferOpen(bool open)
        {
            if (_offer == null || !_offerPinned || _offerOpen == open) return;
            var d = HostServices.Overlay?.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(() => SetOfferOpen(open))); return; }
            _offerOpen = open;
            _lastSig = null;
            DrawOffer();
            Reveal(0);
        }

        private static bool SameCards(IReadOnlyList<BgCard> a, IReadOnlyList<BgCard> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i]?.Id != b[i]?.Id) return false;
            return true;
        }

        // The pinned offer as it should be now: the folded icon, or the strip.
        private void DrawOffer()
        {
            if (_offer == null || _host == null) return;
            bool fold = _offerPinned && !_offerOpen;
            string sig = "offer|" + fold + "|" + _offerTitle + "|" + string.Join("|", _offer);
            if (sig == _lastSig) return;
            _lastSig = sig;
            SetContent(fold ? BuildIcon(_offer)
                : Build(_offer, _offerTitle, "◈", _offerPinned, _offer.Count > 0 ? _offer[0] : null));
        }

        private void SetContent(FrameworkElement content)
        {
            if (_host == null) return;
            _host.Child = content;
            _host.Width = double.NaN; _host.Height = double.NaN;   // let it re-measure the new content
            Layout();
        }

        private void EnsureAttached(Canvas canvas)
        {
            if (_attached) return;
            _host = new Border { Visibility = Visibility.Collapsed, SnapsToDevicePixels = true };
            _host.MouseEnter += OnHold;
            _host.MouseLeave += OnResume;
            Panel.SetZIndex(_host, 20);     // above the ordinary boxes, below drag handles
            canvas.Children.Add(_host);
            try { HostServices.Overlay?.SetHitTestVisible(_host); } catch { }
            _sizeHandler = (s, e) => { if (_host != null && _host.Visibility == Visibility.Visible) Layout(); };
            canvas.SizeChanged += _sizeHandler;
            _arrange.Attach(canvas, _host);
            _attached = true;
        }

        private void Reveal(double seconds)
        {
            if (_host == null) return;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            _host.Visibility = Visibility.Visible;
            _host.Opacity = 1;
            // A pinned offer, and anything during an arrange, stays up: no fade at all.
            if (_arranging || seconds <= 0) return;
            var fade = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(seconds)))
            {
                BeginTime = TimeSpan.FromSeconds(1.5)
            };
            fade.Completed += (s, e) =>
            {
                if (_host == null) return;
                if (_arranging) return;
                _host.Visibility = Visibility.Collapsed;
                RestoreOffer();     // a transient alert must not take a pinned icon with it
            };
            _host.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // Brings a pinned offer back after something transient covered it.
        private void RestoreOffer()
        {
            if (_offer == null || !_offerPinned || _demo) return;
            _lastSig = null;
            DrawOffer();
            Reveal(0);
        }

        private bool Held => _arranging || (_offer != null && _offerPinned);

        private void OnHold(object s, MouseEventArgs e)
        {
            if (_host == null || Held) return;
            _host.BeginAnimation(UIElement.OpacityProperty, null);
            _host.Opacity = 1;
        }

        private void OnResume(object s, MouseEventArgs e)
        {
            if (_host == null || !_host.IsVisible || Held) return;
            var fade = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(2)));
            fade.Completed += (o, a) => { if (_host != null && !_arranging) _host.Visibility = Visibility.Collapsed; };
            _host.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private FrameworkElement Build(IReadOnlyList<BgCard> cards, string title, string glyph, bool collapsible, BgCard glyphCard)
        {
            double s = Scale();
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // The head's badge: the trinket's OWN card art when there is one (the pick is about those
            // two or three trinkets), the star/lozenge otherwise.
            var star = GlyphNode(glyph, glyphCard, s);
            row.Children.Add(star);

            var titleBlock = new TextBlock
            {
                Text = title ?? Strings.T("trackedShop.alert"), Foreground = UiKit.TextPrimary,
                FontSize = 14 * s, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12 * s, 0)
            };
            row.Children.Add(titleBlock);

            // A pinned strip folds back into the icon when its head is clicked.
            if (collapsible)
            {
                var head = new Border
                {
                    Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                    Child = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }
                };
                var headRow = (StackPanel)head.Child;
                row.Children.Remove(star);
                row.Children.Remove(titleBlock);
                headRow.Children.Add(star);
                headRow.Children.Add(titleBlock);
                row.Children.Insert(0, head);
                titleBlock.Margin = new Thickness(0, 0, 12 * s, 0);
                Tip.Set(head, Strings.T("trackedShop.fold"));
                head.MouseLeftButtonUp += (e, a) => { a.Handled = true; SetOfferOpen(false); };
            }

            int shown = 0;
            foreach (var card in cards)
            {
                // The rows keep the WHOLE card at thumbnail size: the strip already names the card,
                // and the full face is what the player recognises in the shop. Only the head badge
                // and the folded pill are square icons (they stand for the pick, not for one row).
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
                    if (_arranging) return;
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

            return Wrap(row, s);
        }

        // The folded form: the trinket's own art (or the lozenge) and how many are on offer, small
        // enough to leave alone.
        private FrameworkElement BuildIcon(IReadOnlyList<BgCard> cards)
        {
            double s = Scale();
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(GlyphNode("◈", cards != null && cards.Count > 0 ? cards[0] : null, s, large: true));
            row.Children.Add(new TextBlock
            {
                Text = (cards == null ? 0 : cards.Count).ToString(), Foreground = UiKit.TextPrimary,
                FontSize = 15 * s, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
            });
            var pill = Wrap(row, s);
            pill.Padding = new Thickness(9 * s, 3 * s, 11 * s, 3 * s);
            pill.Cursor = Cursors.Hand;
            Tip.Set(pill, Strings.T("trinketOffer.unfold"));
            pill.MouseLeftButtonUp += (e, a) => { if (_arranging) return; a.Handled = true; SetOfferOpen(true); };
            return pill;
        }

        // A card's own art in place of the glyph — a small rounded card, so the icon and the strip
        // both read as "this trinket" rather than a symbol that means nothing in particular.
        private FrameworkElement GlyphNode(string glyph, BgCard card, double s, bool large = false)
        {
            if (card == null) return new TextBlock
            {
                Text = glyph, Foreground = GoldBrush, FontSize = (large ? 17 : 18) * s, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, (large ? 7 : 8) * s, 0)
            };

            var thumb = Thumb(card, (large ? 26 : 24) * s, 5 * s);
            thumb.Margin = new Thickness(0, 0, (large ? 7 : 8) * s, 0);
            return thumb;
        }

        // A card's art as a small square icon. One shape for the folded pill, the strip's head and
        // its rows, so the whole prompt reads as a list of the same objects.
        private FrameworkElement Thumb(BgCard card, double side, double radius)
        {
            var img = new Image { Width = side, Height = side, Stretch = Stretch.UniformToFill };
            img.Clip = new RectangleGeometry(new Rect(0, 0, side, side), radius, radius);
            LoadThumb(card, img);
            return new Border
            {
                Width = side, Height = side, CornerRadius = new CornerRadius(radius),
                Background = PanelBg, ClipToBounds = true, Child = img,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        // The card's upper part only: at fingertip size the full card face is an unreadable smear of
        // name and rules text, while the art and the cost badge are what make it recognisable.
        private static void LoadThumb(BgCard card, Image img)
        {
            const int decode = 256;
            Action<System.Windows.Media.Imaging.BitmapSource> set = bmp =>
            {
                if (bmp == null) return;
                try
                {
                    // A square out of the card's upper half: the cost badge and the art, which is
                    // what makes a trinket recognisable at fingertip size (the name and rules text
                    // are unreadable there and only add noise).
                    int bw = bmp.PixelWidth, bh = bmp.PixelHeight;
                    int side = Math.Max(1, (int)Math.Min(bw, bh * 0.50));
                    int sx = Math.Max(0, (bw - side) / 2), sy = Math.Max(0, (int)(bh * 0.035));
                    img.Source = new System.Windows.Media.Imaging.CroppedBitmap(
                        bmp, new Int32Rect(sx, sy, side, side));
                }
                catch { img.Source = bmp; }
            };

            var sync = CardArt.GetSync(card, false, decode);
            if (sync != null) { set(sync); return; }
            img.Tag = card;   // a recycled element must not take a late load for another card
            var token = card;
            System.Threading.Tasks.Task.Run(() => CardArt.LoadAsync(card, false, decode))
                .ContinueWith(t =>
                {
                    var bmp = t.Result;
                    if (bmp == null) return;
                    try { img.Dispatcher.BeginInvoke(new Action(() => { if (ReferenceEquals(img.Tag, token)) set(bmp); })); }
                    catch { }
                }, System.Threading.Tasks.TaskContinuationOptions.OnlyOnRanToCompletion);
        }

        private static Border Wrap(UIElement row, double s) => new Border
        {
            Child = row, Background = PanelBg, BorderBrush = GoldBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8 * s), Padding = new Thickness(12 * s, 7 * s, 12 * s, 7 * s),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.7 },
        };

        private void Layout()
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null || _host == null) return;
            double cw = canvas.ActualWidth, ch = canvas.ActualHeight;
            if (cw <= 0 || ch <= 0) return;
            // Measure the CONTENT, never the host: every Layout runs before the first Reveal, and a
            // Collapsed element measures to nothing — which used to leave the host at a NaN place
            // (drawn in the canvas' top-left corner, where nobody looked for it). The host is a bare
            // Border around that content, so the two sizes are the same.
            var content = _host.Child as FrameworkElement;
            if (content == null) return;
            content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = content.DesiredSize.Width, h = content.DesiredSize.Height;
            if (w <= 0 || h <= 0) return;
            // PillArrange.End reads Width/Height back to save the centre; a plain Border leaves them
            // NaN, so pin the measured size (it's re-measured on each rebuild).
            _host.Width = w; _host.Height = h;

            double left = (cw - w) / 2, top = ch * 0.06;   // default: centred near the top
            var p = _config.TrackedShopAlertHud;
            if (PillArrange.Placed(p))
            {
                var r = PillArrange.RectAt(p, cw, ch, w, h);
                left = r.Left; top = r.Top;
            }
            else if (_arranging)
            {
                // Nothing saved yet: the sample goes where the arrange banner cannot sit on it, so
                // the first session always has something to see and to drag.
                top = ch * 0.30;
                _log?.Invoke("alert: arrange sample placed at the default spot, below the banner");
            }
            Canvas.SetLeft(_host, Math.Max(0, left));
            Canvas.SetTop(_host, Math.Max(0, top));
            _arrange.PlaceHandle(left, top, w);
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
            if (!_config.AlertTrackedInShop && !_arranging) return;

            var d = HostServices.Overlay?.Dispatcher ?? canvas.Dispatcher;
            if (d != null && !d.CheckAccess()) { d.BeginInvoke(new Action(() => ShowFeedback(card, added))); return; }

            EnsureAttached(canvas);
            _demo = false;
            _lastSig = null;
            SetContent(BuildFeedback(card, added));
            Reveal(2.8);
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
            return Wrap(row, s);
        }

        // ── Arrange session: show a sample strip, draggable, even outside a match ────────────────

        /// <summary>The arrange session for this alert started/ended (UI thread).</summary>
        public void SetArranging(bool on)
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (on && canvas == null) { _log?.Invoke("alert: arrange requested with no overlay canvas"); return; }
            _arranging = on;
            if (on)
            {
                EnsureAttached(canvas);
                _demo = true;
                _lastSig = null;
                var sample = Sample();
                // Built BEFORE it is shown, and shown before any placement: an exception in one of
                // the two must never leave the session with nothing on screen to drag.
                FrameworkElement view = null;
                try { view = Build(sample, Strings.T("trackedShop.arrangeDemo"), "★", false, null); }
                catch (Exception ex) { _log?.Invoke("alert: sample build failed: " + ex.Message); }
                if (view != null) SetContent(view);
                Reveal(0);
                _log?.Invoke("alert: arrange sample shown with " + sample.Count + " card(s)");
            }
            else
            {
                if (_demo && _host != null)
                {
                    _host.BeginAnimation(UIElement.OpacityProperty, null);
                    _host.Visibility = Visibility.Collapsed;
                }
                _demo = false;
                _lastSig = null;
                RestoreOffer();
                _log?.Invoke("alert: arrange ended");
            }
            if (_attached) { _arrange.SetArranging(on); if (!on) _arrange.Hide(); }
            ArrangeSession.Fade(_host, on);
        }

        // The cards the sample shows: the player's own tracked ones, so the sample looks like the
        // thing it is arranging; a card from the current pool when none is tracked yet.
        private List<BgCard> Sample()
        {
            var list = new List<BgCard>();
            try
            {
                if (_config.TrackedCardIds != null && _store != null)
                    foreach (int id in _config.TrackedCardIds)
                    {
                        BgCard c;
                        if (_store.ById.TryGetValue(id, out c) && c != null) { list.Add(c); if (list.Count >= 2) break; }
                    }
                if (list.Count == 0 && _store != null)
                {
                    var c = DemoCards.Minion(_store, new DemoCards.Want(null, 4, "Deathrattle"), null)
                            ?? _store.Current.FirstOrDefault(x => x != null && x.CardType == "minion");
                    if (c != null) list.Add(c);
                }
            }
            catch { }
            return list;
        }

        public void OnSettingsChanged()
        {
            if (!_config.AlertTrackedInShop && !_arranging && _offer == null && _host != null) _host.Visibility = Visibility.Collapsed;
            if (_offer != null && _offerPinned != _config.TrinketOfferPin)
            {
                _offerPinned = _config.TrinketOfferPin;
                if (!_offerPinned) _offerOpen = true;
                _lastSig = null;
                DrawOffer();
            }
            _lastSig = null;
        }

        public void OnLanguageChanged()
        {
            _lastSig = null;
            if (_arranging && _host != null)
            {
                var sample = Sample();
                SetContent(Build(sample, Strings.T("trackedShop.arrangeDemo"), "★", false, null));
            }
            else if (_offer != null) DrawOffer();
        }

        public void CloseAll()
        {
            try
            {
                var d = HostServices.Overlay?.Dispatcher;
                Action close = () =>
                {
                    _arranging = false; _demo = false; _offer = null;
                    var canvas = HostServices.Overlay?.Canvas;
                    if (canvas != null && _attached)
                    {
                        _arrange.Detach(canvas);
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
