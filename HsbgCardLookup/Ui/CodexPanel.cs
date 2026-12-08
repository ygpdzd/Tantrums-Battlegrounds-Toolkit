using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Game;
using HsbgCardLookup.Host;
using HsbgCardLookup.Localization;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The always-available lookup: a small round button on the overlay that opens a panel listing the
    /// things a player wants to plan around BEFORE the game offers them — Dark Gifts, trinkets,
    /// anomalies and the Timewarped Tavern's pool. Everything here is built from the card store, so it
    /// answers with no match running and no game state read: the point is deciding early, and the
    /// in-game watches (<see cref="Game.DarkGiftWatcher"/>, <see cref="Game.TrinketOfferWatcher"/>)
    /// only ever speak once the offer is actually on screen.
    ///
    /// The button is always on the canvas (one switch: <see cref="PluginConfig.ShowCodex"/>) and folds
    /// back into itself when the panel is closed, so it costs one 42px disc of screen. Its place is
    /// draggable through <see cref="PillArrange"/> and remembered in <see cref="PluginConfig.CodexHud"/>.
    ///
    /// Lists are paged rather than scrolled: the overlay can't take a tilt-wheel reliably, and 393
    /// trinkets as live WPF elements would cost far more than the 40 rows a page builds.
    /// </summary>
    public sealed class CodexPanel
    {
        // 400 wide, not 420: the longest gift name is 7 Chinese characters, and at 420 the right-hand
        // turn column floated in ~180px of nothing. Everything is laid out in DIPs at 1080p.
        private const double RefW = 400, RefH = 500;
        private const double FoldD = 44;               // the folded disc
        // What the list viewport holds; the overlay can't scroll reliably. Every row now carries a
        // second line (a condition for gifts, the effect for everything else), so one page size fits
        // all four tabs — which also stops the panel resizing every time a tab is clicked.
        private const int PageSize = 8;

        // The board and its rows come from HsSkin: warm browns behind gilt lines, matching the game.
        // Solid (alpha 0xFF) and effect-free on purpose — see the remarks on HsSkin.
        private static readonly Brush RowBg = FrozenGradient(HsSkin.RowTop, HsSkin.RowBottom);
        private static readonly Brush RowHover = FrozenGradient(
            Color.FromRgb(0x4A, 0x35, 0x1E), Color.FromRgb(0x35, 0x25, 0x15));
        private static readonly Brush GoldBrush = HsSkin.GoldBrush;

        private readonly CardStore _store;
        private readonly PluginConfig _config;
        private readonly Action<BgCard> _open;
        private readonly Action<string> _log;
        private readonly PillArrange _arrange;

        private Border _host;
        private Canvas _canvas;
        private bool _attached;
        private bool _expanded;
        private bool _arranging;
        private int _tab;          // 0 gifts, 1 trinkets, 2 anomalies, 3 timewarp
        private string _filter;    // gifts only: null = all, else "deathrattle" | "battlecry" | …
        private int _turn;         // gifts only: 0 = every turn, else the shop turn being asked about
        private bool _turnAuto = true;   // the turn query follows the live turn until the user picks one
        private TextBlock _turnText;
        private int _page;
        private StackPanel _list;
        private ScrollViewer _scroll;
        private TextBlock _pager;
        private readonly List<Border> _tabs = new List<Border>();
        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>One row of a list: a section header (when <see cref="Section"/> is set) or a card.</summary>
        private sealed class Entry
        {
            public string Section;
            public BgCard Card;
            public string Right;
            // For rows without a card of their own: the Dark Gifts all share one illustration, so a
            // thumbnail there would be the same red gem 43 times — the unlock turn is the useful badge.
            public string Name;
            public string Badge;
            public string Sub;        // second line: the gift's offering condition (tribe / keyword / exclusion)
            public string TipText;
        }

        public CodexPanel(CardStore store, PluginConfig config, Action<BgCard> open, Action<string> log = null)
        {
            _store = store;
            _config = config;
            _open = open;
            _log = log;
            _arrange = new PillArrange(config, () => _config.CodexHud ?? (_config.CodexHud = new HudPlacement()), Layout);
        }

        /// <summary>Per-tick (canvas thread): the button is always there while the switch is on, so this
        /// only attaches it the first time and follows the arrange session's dimming.</summary>
        public void Poll()
        {
            if (!_config.ShowCodex && !_arranging)
            {
                if (_host != null && _host.Visibility == Visibility.Visible) Hide();
                return;
            }
            if (_host == null || _host.Visibility != Visibility.Visible) Show();
            bool act = ArrangeSession.IsActive;
            if (act != _ctxApplied) { _ctxApplied = act; SetContext(act); }
            // Someone is arranging another feature: this panel folds so it is not in the way.
            if (act && !_arranging && _expanded) { _expanded = false; SetContent(); Layout(); }
            // The turn query follows the shop turn while it is on, so "what can I be offered THIS turn"
            // answers itself as the game moves. Picking a turn by hand stops the following.
            if (_expanded && _turnAuto && _tab == 0)
            {
                int now = LiveTurn();
                if (now != _turn)
                {
                    _turn = now;
                    Collect();
                    RenderPage();
                    RefreshTurnText();
                }
            }
        }

        /// <summary>The shop turn the game is on (the player-facing number), or 0 when no match runs.</summary>
        private static int LiveTurn()
        {
            try
            {
                var g = HostServices.Game;
                if (g == null) return 0;
                int t = g.TurnNumber;
                return t > 0 ? t : 0;
            }
            catch { return 0; }
        }

        private bool _ctxApplied;

        /// <summary>Put the button on the canvas (canvas thread).</summary>
        public void Show()
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null) return;
            if (!_config.ShowCodex && !_arranging) { Hide(); return; }
            if (!_attached) EnsureAttached(canvas);
            _host.Visibility = Visibility.Visible;
            Layout();
        }

        /// <summary>Take the button (and the panel) away (canvas thread).</summary>
        public void Hide()
        {
            if (_host != null)
            {
                _host.Visibility = Visibility.Collapsed;
                // Fold the content too: otherwise the next Show would bring the panel back up.
                if (_expanded) { _expanded = false; SetContent(); }
            }
            else _expanded = false;
        }

        /// <summary>Open/close the panel — the button's own click (canvas thread).</summary>
        public void Toggle()
        {
            _expanded = !_expanded;
            if (_expanded)
            {
                _page = 0;
                _turnAuto = true;          // opening the panel asks about the turn being played
                _turn = LiveTurn();
                Collect();
            }
            SetContent();
            Layout();
            _log?.Invoke("codex: " + (_expanded ? "open on tab " + _tab : "folded"));
        }

        /// <summary>Show one of the four lists (0 gifts, 1 trinkets, 2 anomalies, 3 timewarp). Canvas thread.</summary>
        public void OpenTab(int tab)
        {
            _tab = tab;
            _expanded = true;
            _page = 0;
            _turnAuto = true;
            _turn = LiveTurn();
            Collect();
            SetContent();
            Layout();
        }

        /// <summary>The arrange session for this button started/ended (UI thread).</summary>
        public void SetArranging(bool on)
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (on && canvas == null) { _log?.Invoke("codex: arrange requested with no overlay canvas"); return; }
            _arranging = on;
            if (on)
            {
                if (!_attached) EnsureAttached(canvas);
                _expanded = true;
                _page = 0;
                Collect();
                SetContent();
                _host.Visibility = Visibility.Visible;
                Layout();
                _log?.Invoke("codex: arrange sample shown");
            }
            else
            {
                if (_expanded) { _expanded = false; SetContent(); Layout(); }
            }
            if (_attached) { _arrange.SetArranging(on); if (!on) _arrange.Hide(); }
            ArrangeSession.Fade(_host, on);
        }

        public void SetContext(bool on)
        {
            if (_host == null) return;
            _host.Opacity = on ? ArrangeSession.ContextOpacity : 1;
        }

        public void OnSettingsChanged()
        {
            if (!_config.ShowCodex) Hide();
            else { Show(); }
        }

        public void OnLanguageChanged()
        {
            if (_expanded) Collect();
            SetContent();
            Layout();
        }

        public void CloseAll()
        {
            try
            {
                var canvas = HostServices.Overlay?.Canvas;
                if (canvas != null && _attached)
                {
                    _arrange.Detach(canvas);
                    if (_sizeHandler != null) canvas.SizeChanged -= _sizeHandler;
                    if (_host != null) canvas.Children.Remove(_host);
                }
            }
            catch { }
            _host = null; _attached = false; _expanded = false; _sizeHandler = null;
        }

        // ── Structure ───────────────────────────────────────────────────────────────────────────

        private SizeChangedEventHandler _sizeHandler;

        private void EnsureAttached(Canvas canvas)
        {
            _canvas = canvas;
            _host = HsSkin.Crisp(new Border { Visibility = Visibility.Collapsed });
            Panel.SetZIndex(_host, 26);   // above the alert strip, below drag handles
            canvas.Children.Add(_host);
            try { HostServices.Overlay?.SetHitTestVisible(_host); } catch { }
            _sizeHandler = (s, e) => { if (_host != null && _host.Visibility == Visibility.Visible) Layout(); };
            canvas.SizeChanged += _sizeHandler;
            _arrange.Attach(canvas, _host);
            _attached = true;
            SetContent();
        }

        private void SetContent()
        {
            if (_host == null) return;
            _scaleCache = null;      // the content is rebuilt at the current size/settings
            _list = null; _scroll = null; _pager = null; _tabs.Clear();
            _host.Child = _expanded ? BuildExpanded() : BuildCollapsed();
            _host.Width = double.NaN; _host.Height = double.NaN;   // let it re-measure the new content
            RenderPage();
        }

        /// <summary>Two columns of three gilt studs: the mark that says "this title bar moves the panel".</summary>
        private static FrameworkElement Grip(double s)
        {
            var g = new StackPanel
            {
                Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7 * s, 0)
            };
            double dot = Math.Max(2, 2.2 * s), gap = Math.Max(2, 2 * s);
            for (int col = 0; col < 2; col++)
            {
                var column = new StackPanel { Margin = new Thickness(col == 0 ? 0 : gap, 0, 0, 0) };
                for (int i = 0; i < 3; i++)
                    column.Children.Add(new Border
                    {
                        Width = dot, Height = dot, CornerRadius = new CornerRadius(dot / 2),
                        Background = HsSkin.GoldSoftBrush, Margin = new Thickness(0, i == 0 ? 0 : gap, 0, 0)
                    });
                g.Children.Add(column);
            }
            return g;
        }

        private FrameworkElement BuildCollapsed()
        {
            double s = Scale(), d = FoldD * s;
            var glyph = new TextBlock
            {
                Text = "☰", Foreground = GoldBrush, FontFamily = HsSkin.Num,
                FontSize = Math.Max(15, 17 * s), FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var face = new Border
            {
                Width = d, Height = d, CornerRadius = new CornerRadius(d / 2),
                Background = HsSkin.VGrad(HsSkin.BoardTop, HsSkin.BoardBottom),
                BorderBrush = GoldBrush, BorderThickness = new Thickness(1), Child = glyph
            };
            // No DropShadowEffect: an Effect would rasterise the disc (and its glyph) before drawing.
            // The rim colour carries the depth instead — dark outer ring, gold line, brown face.
            double outer = d + 5 * s;
            var b = new Border
            {
                Width = outer, Height = outer, CornerRadius = new CornerRadius(outer / 2),
                Background = HsSkin.InkBrush, BorderBrush = HsSkin.VGrad(HsSkin.Rim, HsSkin.Ink),
                BorderThickness = new Thickness(2.5 * s), Child = face, Cursor = Cursors.Hand
            };
            Tip.Set(b, Strings.T("codex.open"));
            // Drag the disc straight away: the panel is on screen for a whole match, and moving it
            // should not need a trip through the settings window. A press that never moves falls
            // through to the click below, which opens the panel.
            b.MouseLeftButtonDown += (s2, e) =>
            {
                if (_arrange.Arranging) return;
                if (_arrange.BeginAlways(e)) e.Handled = true;
            };
            b.MouseLeftButtonUp += (s2, e) =>
            {
                if (_arrange.Arranging || _arrange.JustDragged) return;   // an arrange press / a move only
                e.Handled = true;
                Toggle();
            };
            return b;
        }

        private FrameworkElement BuildExpanded()
        {
            double s = Scale();

            var title = new TextBlock
            {
                Text = Strings.T("codex.title"), Foreground = HsSkin.ClothBrush, FontFamily = HsSkin.Face,
                FontSize = Math.Max(13, 14.5 * s), FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            var hint = new TextBlock
            {
                Text = Strings.T("codex.hint"), Foreground = HsSkin.DustBrush, FontFamily = HsSkin.Face,
                FontSize = Math.Max(9, 9.5 * s),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7 * s, 0, 0, 0)
            };
            double closeSide = Math.Max(18, 18 * s);
            var closeGlyph = new TextBlock
            {
                Text = "✕", Foreground = HsSkin.DustBrush, FontFamily = HsSkin.Num, FontSize = Math.Max(10, 11 * s),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var close = new Border
            {
                Width = closeSide, Height = closeSide, CornerRadius = new CornerRadius(3 * s), Cursor = Cursors.Hand,
                Background = Brushes.Transparent, Child = closeGlyph
            };
            close.MouseEnter += (a, b) => closeGlyph.Foreground = HsSkin.GoldLitBrush;
            close.MouseLeave += (a, b) => closeGlyph.Foreground = HsSkin.DustBrush;
            Tip.Set(close, Strings.T("codex.fold"));
            close.MouseLeftButtonUp += (a, b) =>
            {
                if (_arrange.Arranging || _arrange.JustDragged) return;
                b.Handled = true;
                Toggle();
            };
            // The close button is not part of the title bar's drag: a press here must reach it.
            close.PreviewMouseLeftButtonDown += (a, b) => b.Handled = true;

            var headText = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headText.Children.Add(Grip(s));
            headText.Children.Add(title);
            headText.Children.Add(hint);
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(headText);
            Grid.SetColumn(close, 1);
            head.Children.Add(close);
            // The title bar is the panel's handle: drag it to move the panel at any time, not only from
            // the settings window's arrange session. The grip on the left says so.
            Tip.Set(head, Strings.T("codex.dragTip"));
            head.Cursor = Cursors.SizeAll;
            head.MouseLeftButtonDown += (a, b) =>
            {
                if (_arrange.Arranging) return;
                if (_arrange.BeginAlways(b)) b.Handled = true;
            };

            // The four things worth looking up before the game offers them. Gilt plate when selected,
            // dark leather when not — the shape the game uses for its own tabs.
            var tabRow = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(0, 6 * s, 0, 5 * s) };
            string[] keys = { "codex.tab.gifts", "codex.tab.trinkets", "codex.tab.anomalies", "codex.tab.timewarp" };
            for (int i = 0; i < keys.Length; i++)
            {
                int index = i;
                var label = new TextBlock
                {
                    Text = Strings.T(keys[i]), FontFamily = HsSkin.Face, FontSize = Math.Max(10, 11 * s),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                var t = new Border
                {
                    CornerRadius = new CornerRadius(4 * s), Padding = new Thickness(0, 4.5 * s, 0, 4.5 * s),
                    Margin = new Thickness(i == 0 ? 0 : 2 * s, 0, i == keys.Length - 1 ? 0 : 2 * s, 0),
                    Cursor = Cursors.Hand, Child = label
                };
                t.MouseLeftButtonUp += (a, b) =>
                {
                    if (_arrange.Arranging) return;
                    b.Handled = true;
                    if (_tab == index) return;
                    OpenTab(index);   // rebuilds the content, which re-creates the tabs and their state
                };
                _tabs.Add(t);
                tabRow.Children.Add(t);
            }

            _list = new StackPanel();
            _scroll = new ScrollViewer
            {
                Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                // Room for the section header plus PageSize rows at their tallest (a gift row carries a
                // second line); a short viewport silently ate the last row. Layout() lowers it again when
                // the game window is shorter than the panel would like.
                // Generous on purpose: this is a ceiling, not a height — the viewer takes its content
                // height — so it only has to be taller than a full page, or the eighth row is cut.
                MaxHeight = (RefH - 80) * s,
                // 400 - 32 of frame + board + panel padding: the exact width the frame measures to.
                Width = (RefW - 32) * s,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var scroll = _scroll;

            // Pager: centred, so it reads as one control instead of two arrows pinned to the edges with
            // a lone number marooned between them.
            _pager = new TextBlock
            {
                Foreground = HsSkin.BrassBrush, FontFamily = HsSkin.Num,
                FontSize = Math.Max(9, 9.5 * s), VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9 * s, 0, 9 * s, 0)
            };
            var pager = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7 * s, 0, 0)
            };
            pager.Children.Add(HsSkin.ArrowButton(true, s, () => StepPage(-1), 22, 19));
            pager.Children.Add(_pager);
            pager.Children.Add(HsSkin.ArrowButton(false, s, () => StepPage(+1), 22, 19));

            var stack = new StackPanel { Margin = new Thickness(11 * s, 8 * s, 11 * s, 7 * s) };
            // The title sits on its own slightly lighter plate: without it the heading, the rule and the
            // board were all one brown field and the panel read as a flat slab.
            stack.Children.Add(new Border
            {
                Background = HsSkin.VGrad(Color.FromRgb(0x39, 0x28, 0x15), Color.FromRgb(0x22, 0x16, 0x0B)),
                CornerRadius = new CornerRadius(4 * s),
                Padding = new Thickness(5 * s, 4 * s, 3 * s, 4 * s),
                Child = head
            });
            stack.Children.Add(HsSkin.Rule(s));
            stack.Children.Add(tabRow);
            if (_tab == 0)
            {
                // Two different questions, two rows: "what can show up this turn" and "what touches this
                // keyword". Both narrow the same list and both are off by default except the turn.
                stack.Children.Add(BuildTurnBar(s));
                stack.Children.Add(BuildFilters(s));
            }
            stack.Children.Add(scroll);
            stack.Children.Add(pager);

            RefreshTabs();
            return HsSkin.Frame(stack, s);
        }

        /// <summary>Turn the page by <paramref name="step"/> (the arrows beside the page number).</summary>
        private void StepPage(int step)
        {
            if (_arrange.Arranging) return;
            int pages = PageCount();
            int p = _page + step;
            if (p < 0 || p >= pages || p == _page) return;
            _page = p;
            RenderPage();
        }

        // ── Turn query (gifts only) ─────────────────────────────────────────────────────────────

        /// <summary>The row above the keyword chips: which turn to ask about. Default is the turn being
        /// played (the panel follows it live); out of a match there is no turn, so it shows every gift.</summary>
        private FrameworkElement BuildTurnBar(double s)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4 * s) };
            row.Children.Add(new TextBlock
            {
                Text = Strings.T("codex.turn.label"), Foreground = HsSkin.DustBrush, FontFamily = HsSkin.Face,
                FontSize = Math.Max(9, 9.5 * s),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6 * s, 0)
            });
            row.Children.Add(HsSkin.ArrowButton(true, s, () => StepTurn(-1), 19, 19));
            _turnText = new TextBlock
            {
                Text = TurnLabel(), Foreground = GoldBrush, FontFamily = HsSkin.Num,
                FontSize = Math.Max(10, 11 * s), FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, MinWidth = 62 * s, TextAlignment = TextAlignment.Center
            };
            row.Children.Add(_turnText);
            row.Children.Add(HsSkin.ArrowButton(false, s, () => StepTurn(+1), 19, 19));

            bool all = _turn <= 0;
            var everyText = new TextBlock
            {
                Text = Strings.T("codex.turn.all"), FontFamily = HsSkin.Face,
                FontSize = Math.Max(9, 9.5 * s), VerticalAlignment = VerticalAlignment.Center
            };
            var every = new Border
            {
                CornerRadius = new CornerRadius(9 * s), Padding = new Thickness(8 * s, 2 * s, 8 * s, 2 * s),
                Margin = new Thickness(7 * s, 0, 0, 0), Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center, Child = everyText
            };
            HsSkin.StyleChip(every, everyText, all);
            every.MouseLeftButtonUp += (a, e) =>
            {
                if (_arrange.Arranging) return;
                e.Handled = true;
                SetTurn(0);
            };
            row.Children.Add(every);
            Tip.Set(row, Strings.T("codex.turn.tip"));
            return row;
        }

        /// <summary>Step the turn being asked about (the arrows beside the label).</summary>
        private void StepTurn(int step)
        {
            if (_arrange.Arranging) return;
            int from = _turn > 0 ? _turn : LiveTurn();
            SetTurn(Math.Max(1, from + step));
        }

        /// <summary>Ask about one turn (1-…), or 0 for every turn. Stops following the live turn.</summary>
        public void SetTurn(int turn)
        {
            _turnAuto = false;
            _turn = turn < 0 ? 0 : turn;
            _page = 0;
            Collect();
            RenderPage();
            RefreshTurnText();
            Layout();
        }

        private string TurnLabel() => _turn > 0 ? Strings.F("codex.turn.n", _turn) : "—";

        private void RefreshTurnText()
        {
            if (_turnText != null) _turnText.Text = TurnLabel();
        }

        // ── Keyword filter (gifts only) ─────────────────────────────────────────────────────────

        private static readonly string[] FilterKeys =
            { null, "deathrattle", "battlecry", "endofturn", "avenge", "divineshield", "spellcraft" };
        private static readonly string[] FilterLabels =
            { "codex.filter.all", "codex.filter.deathrattle", "codex.filter.battlecry", "codex.filter.endOfTurn",
              "codex.filter.avenge", "codex.filter.divineShield", "codex.filter.spellcraft" };

        /// <summary>One chip per keyword a gift can be tied to: "which gifts touch Deathrattle, and from
        /// which turn" is a question asked before the game, not something to read off a 43-row list.</summary>
        private FrameworkElement BuildFilters(double s)
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4 * s) };
            for (int i = 0; i < FilterKeys.Length; i++)
            {
                string f = FilterKeys[i];
                bool on = string.Equals(_filter ?? "", f ?? "", StringComparison.OrdinalIgnoreCase);
                var text = new TextBlock
                {
                    Text = Strings.T(FilterLabels[i]), FontFamily = HsSkin.Face, FontSize = Math.Max(9, 9.5 * s)
                };
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(9 * s), Padding = new Thickness(7 * s, 2 * s, 7 * s, 2 * s),
                    Margin = new Thickness(0, 0, 4 * s, 2 * s), Cursor = Cursors.Hand, Child = text
                };
                HsSkin.StyleChip(chip, text, on);
                string captured = f;
                chip.MouseLeftButtonUp += (a, b) =>
                {
                    if (_arrange.Arranging) return;
                    b.Handled = true;
                    SetFilter(captured);
                };
                row.Children.Add(chip);
            }
            return row;
        }

        /// <summary>Narrow the gift list to one keyword (null = all). Canvas thread.</summary>
        public void SetFilter(string f)
        {
            if (string.Equals(_filter ?? "", f ?? "", StringComparison.OrdinalIgnoreCase)) return;
            _filter = f;
            _page = 0;
            Collect();       // re-filters the rows and rebuilds the pages
            SetContent();    // repaints the chips' selected state with the list
            Layout();
        }

        /// <summary>Does this gift mention <paramref name="filter"/>? Matched on the English source text and
        /// the rule metadata, never on the localized condition line (that follows the UI language).</summary>
        private static bool Matches(DarkGift g, string filter)
        {
            string t = (g.Name ?? "") + " " + (g.Text ?? "") + " " + (g.Requires ?? "");
            switch (filter)
            {
                case "deathrattle": return Has(t, "deathrattle");
                case "battlecry": return Has(t, "battlecry");
                case "endofturn": return string.Equals(g.Requires, "EndOfTurn", StringComparison.OrdinalIgnoreCase)
                                        || (Has(t, "end of") && Has(t, "turn"));
                case "avenge": return Has(t, "avenge");
                case "divineshield": return Has(t, "divine shield");
                case "spellcraft": return Has(t, "spellcraft");
            }
            return true;
        }

        private static bool Has(string haystack, string needle) =>
            haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        // ── Lists ───────────────────────────────────────────────────────────────────────────────

        /// <summary>Build the current tab's rows (data only — the UI is one page of them).</summary>
        private void Collect()
        {
            _entries.Clear();
            try
            {
                switch (_tab)
                {
                    case 0: CollectGifts(); break;
                    case 1: CollectTrinkets(); break;
                    case 2: CollectAnomalies(); break;
                    default: CollectTimewarp(); break;
                }
            }
            catch (Exception ex) { _log?.Invoke("codex: collect failed: " + ex.Message); }
            Paginate();
        }

        // Section headers are headings, not rows: a page holds PageSize ROWS plus whatever header starts
        // it. Counting the header as one of the rows made page 1 one row short and the panel jump height.
        private readonly List<int> _pageStarts = new List<int>();

        private void Paginate()
        {
            _pageStarts.Clear();
            int i = 0;
            while (i < _entries.Count)
            {
                _pageStarts.Add(i);
                int rows = 0;
                while (i < _entries.Count && rows < PageSize)
                {
                    if (_entries[i].Section != null) { i++; continue; }
                    rows++; i++;
                }
            }
            if (_page >= _pageStarts.Count) _page = Math.Max(0, _pageStarts.Count - 1);
        }

        // Every Dark Gift with the turn window it can be offered in and the minions it can land on:
        // what a player plans around at turn 1, long before the button exists. The window is data
        // (darkGiftMinTurn/MaxTurn); the condition is the rules metadata behind each gift — the tribe it
        // is limited to, the keyword the minion must have, or the creatures it never appears on.
        private void CollectGifts()
        {
            var gifts = DarkGifts.Resolve(_store);
            // Two independent narrowings: the turn being asked about, then the keyword chips.
            if (_turn > 0)
                gifts = gifts.Where(g => g.MinTurn <= _turn && (!g.MaxTurn.HasValue || _turn <= g.MaxTurn.Value)).ToList();
            if (!string.IsNullOrEmpty(_filter))
                gifts = gifts.Where(g => Matches(g, _filter)).ToList();
            _entries.Add(new Entry { Section = SectionTitle(gifts.Count) });
            foreach (var g in gifts.OrderBy(g => g.MinTurn).ThenBy(g => g.DisplayName, SearchEngine.NameComparer))
            {
                string note = !string.IsNullOrEmpty(g.CondText) ? g.CondText
                            : string.IsNullOrEmpty(g.Note) ? null : Strings.T(g.Note);
                _entries.Add(new Entry
                {
                    Name = g.DisplayName,
                    Badge = "T" + g.MinTurn,
                    Right = WindowRight(g),
                    Sub = note ?? Strings.T("gifts.note.anyMinion"),
                    TipText = note != null ? note + " — " + g.DisplayText : g.DisplayText
                });
            }
        }

        private string SectionTitle(int count)
        {
            string head = _turn > 0 ? Strings.F("codex.section.turn", _turn) : Strings.T("codex.section.gifts");
            return head + "  ·  " + count;
        }

        /// <summary>The window, only when it says something the T-badge does not: "T3+" or "T3–T5".</summary>
        private static string WindowRight(DarkGift g)
        {
            if (!g.MaxTurn.HasValue) return "T" + g.MinTurn + "+";
            return g.MaxTurn.Value == g.MinTurn ? null : "T" + g.MinTurn + "–T" + g.MaxTurn.Value;
        }

        private void CollectTrinkets()
        {
            var all = _store.All.Where(c => c != null && string.Equals(c.CardType, "trinket", StringComparison.OrdinalIgnoreCase)).ToList();
            var lesser = all.Where(c => !IsGreater(c)).OrderBy(c => c.ManaCost ?? 0).ThenBy(c => c.DisplayName, SearchEngine.NameComparer).ToList();
            var greater = all.Where(IsGreater).OrderBy(c => c.ManaCost ?? 0).ThenBy(c => c.DisplayName, SearchEngine.NameComparer).ToList();
            if (lesser.Count > 0)
            {
                _entries.Add(new Entry { Section = Strings.T("codex.section.lesser") });
                foreach (var c in lesser) _entries.Add(new Entry { Card = c, Right = CostText(c.ManaCost ?? 0), Sub = Short(c.DisplayText) });
            }
            if (greater.Count > 0)
            {
                _entries.Add(new Entry { Section = Strings.T("codex.section.greater") });
                foreach (var c in greater) _entries.Add(new Entry { Card = c, Right = CostText(c.ManaCost ?? 0), Sub = Short(c.DisplayText) });
            }
        }

        private static bool IsGreater(BgCard c) =>
            c != null && string.Equals(c.TrinketTier, "greater", StringComparison.OrdinalIgnoreCase);

        // Trinkets carry no price in the data (the game charges a flat rate per round), so the rows
        // show none; Timewarp prices are Chronum, which is just the number.
        private static string CostText(int cost) => cost > 0 ? cost.ToString() : null;

        /// <summary>Card text flattened for a row's second line. The source is written for a card frame,
        /// so it carries &lt;b&gt; tags and hard line breaks — neither belongs in a list row, and the
        /// row trims whatever is still too long.</summary>
        private static string Short(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string t = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty);
            t = System.Text.RegularExpressions.Regex.Replace(t, "\\s+", " ").Trim();
            return t.Length == 0 ? null : t;
        }

        private void CollectAnomalies()
        {
            var all = _store.All
                .Where(c => c != null && string.Equals(c.CardType, "anomaly", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.DisplayName, SearchEngine.NameComparer).ToList();
            _entries.Add(new Entry { Section = Strings.T("codex.section.anomalies") });
            foreach (var c in all) _entries.Add(new Entry { Card = c, Sub = Short(c.DisplayText) });
        }

        // The Timewarped Tavern's pool for this season, worked out from the card data alone (a sample
        // lobby): what a player wants to know is which cards can turn up and what they cost.
        private void CollectTimewarp()
        {
            TimewarpPool minor, major;
            try { Game.TimewarpWatcher.SamplePools(_store, out minor, out major); }
            catch (Exception ex) { _log?.Invoke("codex: timewarp pools failed: " + ex.Message); return; }

            foreach (var pair in new[] { new { Pool = minor, Key = "codex.section.minor" }, new { Pool = major, Key = "codex.section.major" } })
            {
                var pool = pair.Pool;
                if (pool == null) continue;
                var cards = new List<TimewarpCard>();
                foreach (var g in pool.Main) cards.AddRange(g.Cards);
                foreach (var g in pool.Types) cards.AddRange(g.Cards);
                cards.AddRange(pool.AnyLobby);
                cards.AddRange(pool.Spells);
                // Hero powers are a whole category of their own; list them after the tavern's minions.
                var seen = new HashSet<int>();
                var ordered = cards.Where(c => c != null && c.Card != null && seen.Add(c.Card.Id))
                    .OrderBy(c => c.Cost).ThenBy(c => c.Card.DisplayName, SearchEngine.NameComparer).ToList();
                if (ordered.Count == 0) continue;
                _entries.Add(new Entry { Section = Strings.T(pair.Key) });
                foreach (var c in ordered) _entries.Add(new Entry { Card = c.Card, Right = CostText(c.Cost), Sub = Short(c.Card.DisplayText) });
                var powers = pool.HeroPowers.Where(c => c != null && c.Card != null && seen.Add(c.Card.Id)).ToList();
                if (powers.Count > 0)
                {
                    _entries.Add(new Entry { Section = Strings.T("codex.section.powers") });
                    foreach (var c in powers) _entries.Add(new Entry { Card = c.Card, Sub = Short(c.Card.DisplayText) });
                }
            }
        }

        private int PageCount()
        {
            int n = _pageStarts.Count;
            return n < 1 ? 1 : n;
        }

        private void RenderPage()
        {
            if (_list == null) return;
            _list.Children.Clear();
            double s = Scale();
            int start = _pageStarts.Count > 0 ? _pageStarts[Math.Min(_page, _pageStarts.Count - 1)] : 0;
            int end = _pageStarts.Count > _page + 1 ? _pageStarts[_page + 1] : _entries.Count;
            for (int i = start; i < end && i < _entries.Count; i++)
            {
                var e = _entries[i];
                _list.Children.Add(e.Section != null ? SectionHeader(e.Section, s) : Row(e, s));
            }
            if (_entries.Count == 0)
                _list.Children.Add(new TextBlock
                {
                    Text = Strings.T("codex.empty"), Foreground = HsSkin.DustBrush, FontFamily = HsSkin.Face,
                    FontSize = Math.Max(10, 11 * s),
                    Margin = new Thickness(2 * s, 6 * s, 0, 6 * s)
                });
            if (_pager != null) _pager.Text = Strings.F("codex.page", _page + 1, PageCount());
        }

        /// <summary>A section heading. Long headings carry their own count after a middle dot
        /// ("黑暗之赐 · 28"); split it out so the count can be set in the muted colour.</summary>
        private FrameworkElement SectionHeader(string text, double s)
        {
            string title = text, count = null;
            int cut = text.IndexOf('·');
            if (cut > 0)
            {
                title = text.Substring(0, cut).TrimEnd();
                count = text.Substring(cut + 1).Trim();
            }
            return HsSkin.Section(title, count, s);
        }

        private FrameworkElement Row(Entry e, double s)
        {
            var card = e.Card;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // A fixed-width lead column: every name then starts at the same x whether the row has card
            // art, a gilt rune, or nothing — the rows used to shift sideways between tabs.
            var leadBox = new Grid { Width = 24 * s, VerticalAlignment = VerticalAlignment.Center };
            FrameworkElement lead = CardThumb.Make(card, 20 * s, 3 * s, HsSkin.WellBrush);
            if (lead == null) lead = HsSkin.Rune(s);
            lead.HorizontalAlignment = HorizontalAlignment.Left;
            leadBox.Children.Add(lead);
            grid.Children.Add(leadBox);

            var name = new TextBlock
            {
                Text = !string.IsNullOrEmpty(e.Name) ? e.Name : card != null ? card.DisplayName : "",
                Foreground = HsSkin.ClothBrush, FontFamily = HsSkin.Face,
                FontSize = Math.Max(11.5, 12.5 * s),
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            // A second line carries the offering condition (gifts only). Kept beside the name so the two
            // read as one entry, and the row's own tooltip repeats it for the effects that are long.
            FrameworkElement label = name;
            if (!string.IsNullOrEmpty(e.Sub))
            {
                var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6 * s, 0, 0, 0) };
                col.Children.Add(name);
                col.Children.Add(new TextBlock
                {
                    Text = e.Sub, Foreground = HsSkin.DustBrush, FontFamily = HsSkin.Face,
                    FontSize = Math.Max(9, 9.5 * s),
                    TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0.5 * s, 0, 0)
                });
                label = col;
            }
            else label.Margin = new Thickness(6 * s, 0, 0, 0);
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);
            // The turn window sits in a recessed slot rather than floating at the right edge, so the
            // row's right side carries weight instead of trailing off into empty board.
            if (!string.IsNullOrEmpty(e.Right))
            {
                var right = HsSkin.Pill(e.Right, s);
                right.Margin = new Thickness(5 * s, 0, 0, 0);
                Grid.SetColumn(right, 2);
                grid.Children.Add(right);
            }

            var row = new Border
            {
                Child = grid, Background = RowBg, BorderBrush = HsSkin.RowEdgeBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4 * s),
                Padding = new Thickness(4 * s, 4 * s, 5 * s, 4 * s), Margin = new Thickness(0, 0, 0, 3 * s),
                // Cards with no text would otherwise draw a short row and the list would look ragged.
                MinHeight = 37 * s,
                Cursor = card != null ? Cursors.Hand : Cursors.Arrow
            };
            var tip = e.TipText ?? card?.DisplayText;
            if (!string.IsNullOrEmpty(tip)) Tip.Set(row, tip);
            if (card != null)
            {
                row.MouseEnter += (a, b) => { row.Background = RowHover; row.BorderBrush = HsSkin.GoldSoftBrush; };
                row.MouseLeave += (a, b) => { row.Background = RowBg; row.BorderBrush = HsSkin.RowEdgeBrush; };
                var captured = card;
                row.MouseLeftButtonUp += (a, b) =>
                {
                    if (_arrange.Arranging) return;
                    b.Handled = true;
                    try { _open?.Invoke(captured); } catch { }
                };
            }
            return row;
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Count; i++)
            {
                var text = _tabs[i].Child as TextBlock;
                if (text != null) HsSkin.StyleTab(_tabs[i], text, i == _tab, 1);
            }
        }

        // ── Placement ───────────────────────────────────────────────────────────────────────────

        private void Layout()
        {
            var canvas = HostServices.Overlay?.Canvas;
            if (canvas == null || _host == null) return;
            double cw = canvas.ActualWidth, ch = canvas.ActualHeight;
            if (cw <= 0 || ch <= 0) return;

            _scaleCache = null;      // the game window (or the arrange size) may have changed
            double s = Scale();

            // The list takes what is left of the window, never more: on a short client the fixed
            // chrome would otherwise push the last row under the pager and off the bottom edge.
            if (_scroll != null)
            {
                double room = ch * 0.80 - 140 * s;
                _scroll.MaxHeight = Math.Max(160, Math.Min((RefH - 80) * s, room));
                _scroll.Width = (RefW - 32) * s;
            }

            // Measure the CONTENT: the host is Collapsed until its first Reveal, and a collapsed
            // element measures to nothing (that is how the tracked-shop strip once ended up at NaN).
            // The width is finite on purpose: with an infinite constraint the filter row never wraps,
            // and a language with longer words (English) grew the whole panel from 400 to 495px.
            var content = _host.Child as FrameworkElement;
            if (content == null) return;
            content.Measure(new Size(RefW * s, double.PositiveInfinity));
            double w = content.DesiredSize.Width, h = content.DesiredSize.Height;
            if (w <= 0 || h <= 0) return;
            _host.Width = w; _host.Height = h;

            // Default: the right edge, well below the Dark Gift marker, clear of the shop row.
            double left = cw - w - 24, top = ch * 0.12;
            var p = _config.CodexHud;
            if (PillArrange.Placed(p))
            {
                var r = PillArrange.RectAt(p, cw, ch, w, h);
                left = r.Left; top = r.Top;
            }
            // Keep it whole on screen even at its default spot: Math.Max(0, NaN) is still NaN, and a
            // panel parked past the edge reads to the user as "it isn't there".
            if (double.IsNaN(left) || double.IsNaN(top)) { left = cw - w - 24; top = ch * 0.12; }
            left = Math.Max(0, Math.Min(left, Math.Max(0, cw - w)));
            top = Math.Max(0, Math.Min(top, Math.Max(0, ch - h)));
            Canvas.SetLeft(_host, left);
            Canvas.SetTop(_host, top);
            _arrange.PlaceHandle(left, top, w);
            LogPlacement(cw, ch, s, w, h, left, top);
        }

        // One line per change, not per tick: this is what makes a "nothing on screen" report readable.
        private string _lastPlacement;
        private void LogPlacement(double cw, double ch, double s, double w, double h, double left, double top)
        {
            string line = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "codex: canvas {0:0}x{1:0} scale {2:0.00} panel {3:0}x{4:0} at {5:0},{6:0} ({7})",
                cw, ch, s, w, h, left, top, _expanded ? "open" : "folded");
            if (line == _lastPlacement) return;
            _lastPlacement = line;
            _log?.Invoke(line);
        }

        // The panel is drawn in DIPs on top of the game, so its size follows the game window's height
        // in DIPs — but only down to 0.85: below that the 10px condition line was unreadable on a
        // high-DPI screen, which reads as "the panel is empty". The arrange arrow's size factor is
        // applied on top, so dragging the handle actually resizes this panel (it used to be ignored).
        private double? _scaleCache;
        private double Scale()
        {
            if (_scaleCache.HasValue) return _scaleCache.Value;
            var rect = HostServices.Overlay?.HearthstoneRect();
            double h = rect.HasValue && rect.Value.Height > 0 ? rect.Value.Height : 1080;
            double baseS = Math.Max(0.85, Math.Min(1.35, h / 1080.0));
            double s = baseS * PillArrange.UserScale(_config.CodexHud);
            // Snapped to 0.05: an unsnapped factor turns 12.5 DIP into 16.66, and a font size that is
            // neither whole nor half-pixel is the other reason small text reads soft.
            _scaleCache = Math.Round(Math.Max(0.6, Math.Min(2.4, s)) * 20) / 20;
            return _scaleCache.Value;
        }

        /// <summary>A font size that never falls below <paramref name="floor"/> DIPs, whatever the scale —
        /// and is rounded, because a fractional size at a fractional scale is the other half of "blurry".</summary>
        private double F(double dip, double floor) => Math.Max(floor, Math.Round(dip * Scale()));
        private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        private static Brush FrozenGradient(Color top, Color bottom)
        {
            var b = new LinearGradientBrush(top, bottom, 90);
            b.Freeze();
            return b;
        }
    }
}
