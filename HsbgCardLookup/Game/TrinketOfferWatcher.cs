using System;
using System.Collections.Generic;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Host;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Game
{
    /// <summary>
    /// Watches the trinket pick. The lesser and greater rounds each lay three trinkets in front of
    /// the player; this reports the ones on offer once, so an in-game strip can name them (the art
    /// alone doesn't say what a trinket does, and the names are the fastest way to look one up).
    ///
    /// How an offer is told apart from an owned trinket: the entity map holds both. An owned trinket
    /// is ours and IN PLAY (<see cref="ZonePlay"/>); a trinket on offer is ours and set aside — it has
    /// no zone of the board, and the game marks it as an offer (TAG 4486, the same mark the shopped
    /// Timewarp spells carry). So: a card whose data says "trinket", controlled by the local player
    /// (or by nobody yet), and not in play. Each offer entity is reported once per turn, so a frozen
    /// snapshot can't repeat the alert. Pure read — never mutates the game.
    ///
    /// <see cref="Poll"/> runs on the UI thread about every 100 ms; the walk is throttled to 250 ms.
    /// </summary>
    public sealed class TrinketOfferWatcher
    {
        private const int ZonePlay = 1;

        private readonly CardStore _store;
        private readonly PluginConfig _config;
        private readonly Action<string> _log;
        private readonly HashSet<int> _seen = new HashSet<int>();   // offer entities already reported
        private readonly List<BgCard> _hits = new List<BgCard>();
        private DateTime _nextScan;
        private int _turn = -1;
        private string _lastSaid;

        /// <summary>Trinkets on offer appeared (UI thread). The list is reused each call.</summary>
        public event Action<IReadOnlyList<BgCard>> Found;

        public TrinketOfferWatcher(CardStore store, PluginConfig config, Action<string> log)
        {
            _store = store;
            _config = config;
            _log = log;
            var g = HostServices.Game;
            if (g != null) g.GameStarted += Reset;   // a new match opens with no pick
        }

        /// <summary>Forget the entities already reported — a new match starts fresh.</summary>
        public void Reset()
        {
            _seen.Clear();
            _turn = -1;
            _nextScan = DateTime.UtcNow;
            _lastSaid = null;
        }

        /// <summary>About every 100 ms, on the UI thread.</summary>
        public void Poll()
        {
            if (!_config.AlertTrinketOffer) return;

            var g = HostServices.Game;
            if (g == null) return;

            bool bg = false, fight = false;
            int turn = 0, pid = 0;
            IList<IGameEntity> entities = null;
            try
            {
                bg = g.IsBattlegroundsMatch;
                if (!bg) return;
                fight = g.IsBattlegroundsCombatPhase;
                if (fight) return;              // the pick is a shop-phase thing
                turn = g.TurnNumber;
                pid = g.PlayerId;
                if (pid <= 0) return;

                var now = DateTime.UtcNow;
                if (now < _nextScan) return;
                _nextScan = now.AddMilliseconds(250);

                if (turn != _turn) { _turn = turn; _seen.Clear(); }
                entities = g.Entities();
            }
            catch { return; }

            try
            {
                _hits.Clear();
                foreach (var e in entities)
                {
                    if (_seen.Contains(e.Id)) continue;
                    if (e.GetTag(Tags.ZONE) == ZonePlay) continue;     // that one is held, not offered
                    int ctrl = e.GetTag(Tags.CONTROLLER);
                    if (ctrl != pid && ctrl != 0) continue;            // another player's pick

                    string cid;
                    try { cid = e.CardId; } catch { cid = null; }
                    if (string.IsNullOrEmpty(cid)) continue;
                    var card = _store.Lookup(StripGold(cid));
                    if (card == null || !string.Equals(card.CardType, "trinket", StringComparison.OrdinalIgnoreCase)) continue;

                    _seen.Add(e.Id);
                    _hits.Add(card);
                }

                if (_hits.Count == 0) return;
                string said = string.Join(", ", _hits.ConvertAll(c => c.DisplayName));
                if (said != _lastSaid)
                {
                    _lastSaid = said;
                    try { _log?.Invoke("[trinket] on offer: " + said); } catch { }
                }
                Found?.Invoke(_hits);
            }
            catch { }
        }

        // Golden ids carry a trailing _G with no record of their own → use the base card.
        private static string StripGold(string cardId) =>
            string.IsNullOrEmpty(cardId) ? cardId
                : (cardId.EndsWith("_G", StringComparison.Ordinal) ? cardId.Substring(0, cardId.Length - 2) : cardId);
    }
}
