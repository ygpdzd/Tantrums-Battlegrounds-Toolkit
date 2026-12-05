using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Host;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Game
{
    /// <summary>
    /// Middle-click routing: middle-click any card the game's mouse rests on — Bob's shop, the board,
    /// the hand, a trinket slot, the Timewarped tavern — to add or remove it from the tracked list.
    /// A low-level mouse hook watches WM_MBUTTONUP globally and NEVER swallows the click; all game
    /// reads and the list write happen on the UI thread. The hovered entity comes from the same
    /// <see cref="IClientMemory.HoveredCard"/> seam HoverSpread and TimewarpWatcher use, so "wherever
    /// the card is" needs no per-zone code. Golden and tripled ids resolve to their base card.
    /// </summary>
    public sealed class MiddleClickTracker
    {
        private const int WH_MOUSE_LL = 14, WM_MBUTTONUP = 0x0208;

        private readonly PluginConfig _config;
        private readonly CardStore _store;
        private readonly Ui.TrackedCards _tracked;
        private readonly Dispatcher _ui;
        private readonly Action<BgCard, bool> _toggled;   // (card, added)
        private readonly Action<string> _log;

        private LowLevelMouseProc _proc;    // keep the delegate alive while hooked
        private IntPtr _hook;
        private int _ownPid;
        private DateTime _lastClick = DateTime.MinValue;

        public MiddleClickTracker(PluginConfig config, CardStore store, Ui.TrackedCards tracked,
                                  Dispatcher ui, Action<BgCard, bool> toggled, Action<string> log)
        {
            _config = config; _store = store; _tracked = tracked; _ui = ui;
            _toggled = toggled; _log = log;
            try { _ownPid = Process.GetCurrentProcess().Id; } catch { _ownPid = -1; }
            Install();
        }

        private void Install()
        {
            if (_hook != IntPtr.Zero) return;
            try
            {
                _proc = OnMouse;
                _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
                if (_hook == IntPtr.Zero) _proc = null;
            }
            catch { _hook = IntPtr.Zero; _proc = null; }
        }

        /// <summary>Uninstall the hook; called on the way out.</summary>
        public void CloseAll()
        {
            try { if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook); } catch { }
            _hook = IntPtr.Zero;
            _proc = null;
        }

        private IntPtr OnMouse(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_MBUTTONUP)
            {
                try
                {
                    // One toggle per click even if the hook delivers a message twice.
                    var now = DateTime.UtcNow;
                    if ((now - _lastClick).TotalMilliseconds > 200)
                    {
                        _lastClick = now;
                        var d = _ui ?? HostServices.Overlay?.Dispatcher;
                        if (d != null) d.BeginInvoke(new Action(HandleClick));
                        else HandleClick();
                    }
                }
                catch { }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);   // never interfere with the game
        }

        private void HandleClick()
        {
            try
            {
                if (!_config.TrackOnMiddleClick) return;
                if (!IsForeground()) return;                   // not in the game (or our own overlay)
                var g = HostServices.Game;
                var mem = HostServices.Memory;
                if (g == null || mem == null || !g.IsBattlegroundsMatch) return;

                int id = mem.HoveredCard();
                if (id <= 0) return;                           // 0 = no card, -1 = host can't tell
                BgCard card = ResolveCard(_store, g, id);
                if (card == null) return;                      // a button/token, not a catalogue card

                bool added = _tracked.Toggle(card);
                try { _log?.Invoke("[track] middle-click " + (added ? "+" : "-") + card.Name); } catch { }
                try { _toggled?.Invoke(card, added); } catch { }
            }
            catch { }
        }

        /// <summary>Map the hovered entity to a catalogue card: plain, golden ("_G") and tripled
        /// (BACON_TRIPLED_BASE_MINION_ID) ids all resolve to their base card; buttons/tokens don't.</summary>
        internal static BgCard ResolveCard(CardStore store, IGameState game, int entityId)
        {
            try
            {
                var e = game.Entity(entityId);
                if (e == null || string.IsNullOrEmpty(e.CardId)) return null;
                string cid = e.CardId;
                if (cid.EndsWith("_G", StringComparison.Ordinal)) cid = cid.Substring(0, cid.Length - 2);
                BgCard card = store.Lookup(cid);
                if (card == null)
                {
                    int baseId = e.GetTag(Tags.BACON_TRIPLED_BASE_MINION_ID);
                    if (baseId > 0) store.ById.TryGetValue(baseId, out card);
                }
                return card;
            }
            catch { return null; }
        }

        // Hearthstone in front — or our own no-activate overlay (the game is still the real target).
        private bool IsForeground()
        {
            try
            {
                var fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                GetWindowThreadProcessId(fg, out uint pid);
                if (pid == 0) return false;
                if (pid == _ownPid) return true;
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                        return string.Equals(p.ProcessName, "Hearthstone", StringComparison.OrdinalIgnoreCase);
                }
                catch { return false; }
            }
            catch { return false; }
        }

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    }
}
