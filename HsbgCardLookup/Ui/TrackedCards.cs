using System;
using System.Collections.Generic;
using HsbgCardLookup.Config;
using HsbgCardLookup.Data;
using HsbgCardLookup.Search;

namespace HsbgCardLookup.Ui
{
    /// <summary>
    /// The "tracked cards" list: cards the player pinned in the F3 search so they get an in-game
    /// alert when one of them shows up in Bob's shop. The ids live in
    /// <see cref="PluginConfig.TrackedCardIds"/> (XML, survives restarts). This class only owns the
    /// list; the shop scan is <see cref="Game.TrackedShopWatcher"/> and the alert is
    /// <see cref="TrackedShopAlert"/>. Every method runs on the UI thread.
    /// </summary>
    public sealed class TrackedCards
    {
        private readonly PluginConfig _config;
        private readonly CardStore _store;

        public TrackedCards(PluginConfig config, CardStore store)
        {
            _config = config;
            _store = store;
        }

        public bool IsTracked(BgCard card) =>
            card != null && _config.TrackedCardIds != null && _config.TrackedCardIds.Contains(card.Id);

        /// <summary>How many cards are tracked (0 stops the shop watcher from scanning).</summary>
        public int Count => _config.TrackedCardIds == null ? 0 : _config.TrackedCardIds.Count;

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
            if (now) _config.TrackedCardIds.Add(card.Id);
            else _config.TrackedCardIds.Remove(card.Id);
            _config.Save();
            return now;
        }

        public void Remove(BgCard card)
        {
            if (card == null || _config.TrackedCardIds == null) return;
            if (!_config.TrackedCardIds.Remove(card.Id)) return;
            _config.Save();
        }

        public void Clear()
        {
            if (_config.TrackedCardIds == null || _config.TrackedCardIds.Count == 0) return;
            _config.TrackedCardIds.Clear();
            _config.Save();
        }
    }
}
