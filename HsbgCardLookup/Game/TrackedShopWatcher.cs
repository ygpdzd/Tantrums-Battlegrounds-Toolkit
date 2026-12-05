using System;
using System.Collections.Generic;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Host;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Game
{
    /// <summary>
    /// Watches Bob's shop for cards the player pinned in the F3 search. It walks the very same
    /// entities <see cref="ShopTribesMemory"/> uses to read the shop (Bob's seat, in play, from
    /// the bacon pool, not a combat copy), maps each entity's card id back to a <see cref="BgCard"/>
    /// and reports the ones that are tracked. <see cref="Poll"/> runs on the UI thread about every
    /// 100 ms; the walk is throttled to 250 ms and each shop entity is reported at most once per
    /// batch, so re-reading a frozen snapshot can never spam the alert.
    /// </summary>
    public sealed class TrackedShopWatcher
    {
        private const int CardTypeGame = 1, CardTypeMinion = 4, ZonePlay = 1, IsBaconPoolMinion = 1456;

        private readonly CardStore _store;
        private readonly PluginConfig _config;
        private readonly Ui.TrackedCards _tracked;
        private readonly Action<string> _log;
        private readonly HashSet<int> _alerted = new HashSet<int>();
        private readonly List<BgCard> _hits = new List<BgCard>();
        private DateTime _nextScan;
        private int _turn = -1;

        /// <summary>A tracked card showed up in the shop (UI thread). The list is reused each call.</summary>
        public event Action<IReadOnlyList<BgCard>> Found;

        public TrackedShopWatcher(CardStore store, PluginConfig config, Ui.TrackedCards tracked, Action<string> log)
        {
            _store = store;
            _config = config;
            _tracked = tracked;
            _log = log;
            var g = HostServices.Game;
            if (g != null) g.GameStarted += Reset;   // a new match starts with an empty shop
        }

        /// <summary>Forget which shop entities already fired — a new match starts a fresh batch.</summary>
        public void Reset()
        {
            _alerted.Clear();
            _turn = -1;
            _nextScan = DateTime.UtcNow;
        }

        /// <summary>About every 100 ms, on the UI thread.</summary>
        public void Poll()
        {
            if (!_config.AlertTrackedInShop) return;
            if (_tracked == null || _tracked.Count == 0) return;   // nothing to look for

            var g = HostServices.Game;
            if (g == null) return;
            bool bg = false, fight = false;
            int turn = 0, bob = 0;
            IList<Host.IGameEntity> entities = null;
            try
            {
                bg = g.IsBattlegroundsMatch;
                if (!bg) return;
                fight = g.IsBattlegroundsCombatPhase;
                if (fight) return;                                  // the shop is gone during a fight
                turn = g.TurnNumber;
                bob = g.OpponentId;
                if (bob <= 0) return;

                var now = DateTime.UtcNow;
                if (now < _nextScan) return;
                _nextScan = now.AddMilliseconds(250);

                if (turn != _turn) { _turn = turn; _alerted.Clear(); }   // a new shop batch
                entities = g.Entities();
            }
            catch { return; }

            try
            {
                // While a fight's boards are being laid out, Bob's seat holds the opponent's copies
                // and next-round shop; skip those snapshots (same guard as ShopTribes.cs).
                foreach (var e in entities)
                    if (e.GetTag(Tags.CARDTYPE) == CardTypeGame && e.GetTag(Tags.BACON_COMBAT_SETUP) == 1) return;

                _hits.Clear();
                foreach (var e in entities)
                {
                    if (_alerted.Contains(e.Id)) continue;
                    if (e.GetTag(Tags.CARDTYPE) != CardTypeMinion || e.GetTag(Tags.CONTROLLER) != bob
                        || e.GetTag(Tags.ZONE) != ZonePlay) continue;
                    if (e.GetTag(Tags.COPIED_FROM_ENTITY_ID) != 0 || e.GetTag(IsBaconPoolMinion) != 1
                        || string.IsNullOrEmpty(e.CardId)) continue;
                    // Shop buttons carry a card id too; they are not minions on offer.
                    string cid = e.CardId;
                    if (cid.IndexOf("_Button", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.StartsWith("TB_BaconShop_Drag", StringComparison.OrdinalIgnoreCase)) continue;

                    var card = _store.Lookup(StripGold(cid));
                    if (card == null)
                    {
                        int baseId = e.GetTag(Tags.BACON_TRIPLED_BASE_MINION_ID);
                        if (baseId > 0) _store.ById.TryGetValue(baseId, out card);
                    }
                    if (card == null || !_tracked.IsTracked(card)) continue;

                    _alerted.Add(e.Id);
                    _hits.Add(card);
                }
                if (_hits.Count > 0)
                {
                    try { _log?.Invoke("[tracked] in shop: " + string.Join(", ", _hits)); } catch { }
                    Found?.Invoke(_hits);
                }
            }
            catch { }
        }

        // Tripled/golden ids carry a trailing _G with no record of their own → use the base card
        // (the same rule the other in-match readers use).
        private static string StripGold(string cardId) =>
            string.IsNullOrEmpty(cardId) ? cardId
                : (cardId.EndsWith("_G", StringComparison.Ordinal) ? cardId.Substring(0, cardId.Length - 2) : cardId);
    }
}
