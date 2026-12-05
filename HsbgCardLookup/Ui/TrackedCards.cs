using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Localization;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The "tracked cards" watchlist: cards the player pinned in the F3 search. The ids live in
    /// <see cref="PluginConfig.TrackedCardIds"/> (XML, survives restarts), and a small always-on-top
    /// panel keeps them on screen while the game runs, so a plan or a card to lookout for isn't lost
    /// when the search closes. Every method runs on the UI thread.
    /// </summary>
    public sealed class TrackedCards
    {
        private readonly PluginConfig _config;
        private readonly CardStore _store;
        private readonly Action<BgCard> _onOpenCard;   // clicking a tracked card reopens the search on it
        private TrackedCardsPanel _panel;

        public TrackedCards(PluginConfig config, CardStore store, Action<BgCard> onOpenCard)
        {
            _config = config;
            _store = store;
            _onOpenCard = onOpenCard;
        }

        public bool IsTracked(BgCard card) =>
            card != null && _config.TrackedCardIds != null && _config.TrackedCardIds.Contains(card.Id);

        /// <summary>Cards currently tracked, in the order they were added, that still exist in the
        /// (possibly refreshed) card pool. A card removed by a patch is dropped from the view but kept
        /// in the config so it comes back if the data set is restored.</summary>
        public List<BgCard> Cards
        {
            get
            {
                var result = new List<BgCard>();
                if (_config.TrackedCardIds == null) return result;
                foreach (int id in _config.TrackedCardIds)
                {
                    BgCard c;
                    if (_store.ById.TryGetValue(id, out c) && c != null) result.Add(c);
                }
                return result;
            }
        }

        /// <summary>Add/remove a card and persist. Returns the new tracked state.</summary>
        public bool Toggle(BgCard card)
        {
            if (card == null) return false;
            if (_config.TrackedCardIds == null) _config.TrackedCardIds = new List<int>();
            bool now = !_config.TrackedCardIds.Contains(card.Id);
            if (now)
            {
                _config.TrackedCardIds.Add(card.Id);
                // Tracking is a visible act: bring the panel up the first time so there's feedback
                // (and so the just-pinned card can be seen without hunting for a setting).
                if (!_config.ShowTrackedPanel) _config.ShowTrackedPanel = true;
            }
            else _config.TrackedCardIds.Remove(card.Id);
            _config.Save();
            Sync();
            return now;
        }

        public void Remove(BgCard card)
        {
            if (card == null || _config.TrackedCardIds == null) return;
            if (!_config.TrackedCardIds.Remove(card.Id)) return;
            _config.Save();
            Sync();
        }

        /// <summary>Drop every tracked card (the panel's "Clear" action).</summary>
        public void Clear()
        {
            if (_config.TrackedCardIds == null || _config.TrackedCardIds.Count == 0) return;
            _config.TrackedCardIds.Clear();
            _config.Save();
            Sync();
        }

        /// <summary>Settings changed, or the card data was refreshed: reconcile the panel with the
        /// current config (hidden when the switch is off or nothing is tracked).</summary>
        public void OnSettingsChanged() => Sync();

        public void OnLanguageChanged()
        {
            if (_panel != null) _panel.Relabel();
            Sync();
        }

        /// <summary>Re-read the panel's position after a wholesale config import.</summary>
        public void ReloadPlacement()
        {
            if (_panel == null) return;
            _panel.RestorePlacement();
        }

        public void CloseAll()
        {
            if (_panel == null) return;
            try { _panel.Close(); } catch { }
            _panel = null;
        }

        // Show/hide is a pure function of the switch + the list, so a toggle can never strand a
        // panel with a stale set of cards (or an empty one with nothing to show).
        private void Sync()
        {
            var cards = Cards;
            bool show = _config.ShowTrackedPanel && cards.Count > 0;
            if (!show)
            {
                CloseAll();
                return;
            }
            if (_panel == null)
            {
                // The panel's close is a hide: it turns the switch off (persisted) so a later Sync
                // doesn't bring it straight back. The cards themselves stay in the list.
                var panel = new TrackedCardsPanel(_config, cards, Remove, Clear, _onOpenCard, () =>
                {
                    _config.ShowTrackedPanel = false;
                    _config.Save();
                });
                panel.Closed += (s, e) => { if (ReferenceEquals(_panel, s)) _panel = null; };
                _panel = panel;
                panel.RestorePlacement();
                panel.Show();   // ShowActivated=false → never steals focus from the game
            }
            else _panel.SetCards(cards);
        }
    }

    /// <summary>
    /// A compact no-activate topmost window listing the tracked cards (thumbnail + name). It has a
    /// transparent drag strip and a corner close, like the other overlays; a card click reopens the
    /// search on it, its small ✕ removes just that card, and "Clear" empties the whole list. The
    /// position is saved when a drag ends. Window-level mouse moves use WM_NCHITTEST for the drag
    /// (WPF mouse capture is unreliable on a non-foreground transparent window).
    /// </summary>
    internal sealed class TrackedCardsPanel : Window
    {
        private const double HeaderH = 30;
        private readonly PluginConfig _config;
        private readonly Action<BgCard> _remove;
        private readonly Action _clear;
        private readonly Action<BgCard> _open;
        private readonly Action _hide;
        private readonly TextBlock _title;
        private readonly StackPanel _list;
        private List<BgCard> _cards = new List<BgCard>();
        private HwndSource _src;
        private double _dpi = 1.0;

        public TrackedCardsPanel(PluginConfig config, List<BgCard> cards, Action<BgCard> remove,
                                 Action clearAll, Action<BgCard> open, Action hide)
        {
            _config = config;
            _remove = remove;
            _clear = clearAll;
            _open = open;
            _hide = hide;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Manual;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Title = Strings.T("tracked.title");
            Width = 250;
            Height = 360;

            _title = new TextBlock
            {
                Foreground = UiKit.TextPrimary, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0)
            };
            var close = UiKit.CornerCloseButton(HidePanel, Strings.T("common.closeEsc"));
            var header = new Grid();
            header.Children.Add(_title);

            _list = new StackPanel();
            var scroller = new ScrollViewer
            {
                Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(10, 2, 10, 10)
            };
            try { scroller.Resources[typeof(ScrollBar)] = UiKit.ThinScrollBarStyle(6); } catch { }

            var clearBtn = UiKit.ClearButton(() => _clear?.Invoke(), Strings.T("tracked.clear"));
            clearBtn.Margin = new Thickness(0, 0, 10, 0);
            var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 0, 0, 8) };
            var hint = new TextBlock
            {
                Text = Strings.T("tracked.hint"), Foreground = UiKit.TextMuted, FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
            };
            DockPanel.SetDock(clearBtn, Dock.Right);
            footer.Children.Add(clearBtn);
            footer.Children.Add(hint);

            var body = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(header, Dock.Top);
            DockPanel.SetDock(footer, Dock.Bottom);
            body.Children.Add(header);
            body.Children.Add(footer);
            body.Children.Add(scroller);

            var root = new Grid();
            root.Children.Add(UiKit.Panel(body, 10));
            // Drag strip sits over the panel's top band; the corner close above it takes its clicks.
            var dragBar = new Border
            {
                Height = HeaderH, VerticalAlignment = VerticalAlignment.Top,
                Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Margin = new Thickness(1, 1, 1, 0)
            };
            root.Children.Add(dragBar);
            root.Children.Add(close);
            Content = root;

            SourceInitialized += OnSourceInitialized;
            SetCards(cards);
            Relabel();
        }

        public void RestorePlacement()
        {
            double l = _config.TrackedPanelLeft, t = _config.TrackedPanelTop;
            if (l != 0 || t != 0)
            {
                Left = l;
                Top = t;
            }
            else
            {
                // First run: tuck it into the top-right corner, clear of the game's own UI.
                var area = SystemParameters.WorkArea;
                Left = Math.Max(0, area.Right - Width - 20);
                Top = Math.Max(0, area.Top + 20);
            }
        }

        public void SetCards(List<BgCard> cards)
        {
            _cards = cards ?? new List<BgCard>();
            _title.Text = Strings.F("tracked.count", _cards.Count);
            _list.Children.Clear();
            if (cards.Count == 0)
            {
                _list.Children.Add(new TextBlock
                {
                    Text = Strings.T("tracked.empty"), Foreground = UiKit.TextMuted, FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 2, 2)
                });
                return;
            }
            foreach (var c in cards) _list.Children.Add(Row(c));
        }

        public void Relabel() => SetCards(_cards);

        private UIElement Row(BgCard card)
        {
            var img = new Image
            {
                Stretch = Stretch.Uniform, Width = 56, Height = 78,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            ArtImage.SetDecode(img, 160);
            ArtImage.SetCard(img, card);

            var name = new TextBlock
            {
                Text = card.DisplayName, Foreground = UiKit.TextPrimary, FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 4, 0)
            };
            var remove = UiKit.ClearButton(() => _remove?.Invoke(card), Strings.T("tracked.remove"), 13);
            var info = new DockPanel { Margin = new Thickness(8, 0, 2, 0) };
            DockPanel.SetDock(remove, Dock.Right);
            info.Children.Add(remove);
            info.Children.Add(name);

            var line = new DockPanel { LastChildFill = true, Margin = new Thickness(2, 4, 2, 4) };
            DockPanel.SetDock(img, Dock.Left);
            line.Children.Add(img);
            line.Children.Add(info);

            var row = new Border
            {
                Child = line, Cursor = Cursors.Hand, Background = Brushes.Transparent,
                Padding = new Thickness(4), CornerRadius = new CornerRadius(6)
            };
            row.MouseEnter += (s, e) => row.Background = UiKit.Br(UiKit.RowBg);
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (s, e) =>
            {
                if (e.OriginalSource is Image || e.OriginalSource is TextBlock) _open?.Invoke(card);
            };
            return row;
        }

        private void HidePanel()
        {
            try { _hide?.Invoke(); } catch { }
            try { Close(); } catch { }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            try
            {
                _src = (HwndSource)PresentationSource.FromVisual(this);
                if (_src?.CompositionTarget != null) _dpi = _src.CompositionTarget.TransformToDevice.M11;
                if (_src == null) return;
                _src.AddHook(WndProc);
                int ex = GetWindowLong(_src.Handle, GWL_EXSTYLE);
                SetWindowLong(_src.Handle, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_MOUSEACTIVATE:
                    handled = true;
                    return (IntPtr)MA_NOACTIVATE;   // a click here never steals the game's foreground
                case WM_NCHITTEST:
                {
                    handled = true;
                    int sy = unchecked((short)((long)lParam >> 16));
                    if (GetWindowRect(hwnd, out RECT r) && sy >= r.top && sy <= r.top + HeaderH * _dpi)
                        return (IntPtr)HTCAPTION;    // drag strip → system move
                    return (IntPtr)HTCLIENT;         // cards/footer → normal WPF clicks
                }
                case WM_NCRBUTTONUP:
                    handled = true;
                    HidePanel();
                    return IntPtr.Zero;
                case WM_EXITSIZEMOVE:
                    handled = false;
                    try
                    {
                        _config.TrackedPanelLeft = Left;
                        _config.TrackedPanelTop = Top;
                        _config.Save();
                    }
                    catch { }
                    break;
            }
            return IntPtr.Zero;
        }

        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int MA_NOACTIVATE = 3;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    }
}
