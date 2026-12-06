using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using HsbgCardLookup.Localization;

namespace HsbgCardLookup.Game
{
    /// <summary>
    /// Chinese name, condition and effect text for the Dark Gifts. The store carries no Chinese names
    /// (Chinese players otherwise read 47 English names), and the offering condition is metadata the
    /// data does not carry at all. The table is data\dark-gifts.zh.json: one row per gift, keyed by
    /// English name + the gift's own opening turn, because four gifts exist twice with different
    /// numbers (Battle Scars, Death's Embrace, Spell Siphon, Dexterity).
    ///
    /// The TURN WINDOW is never taken from this table. It is a reading aid transcribed from a written
    /// list, so it drifts as patches renumber the gifts — the card data is the authority and already
    /// disagreed with the list in eleven places (Jaws of Death 3→5, Amalgamation 5→8, Worship 12→11…).
    /// Only the name, the condition line and the effect wording come from here, and only for Chinese.
    /// </summary>
    internal static class DarkGiftZh
    {
        private sealed class Row
        {
            public string En;
            public int Min;
            public string Name;
            public string Cond;
            public string Text;
        }

        private static Dictionary<string, Row> _rows;
        private static string _for;

        /// <summary>Is the current UI language Chinese? Both zh-cn and zh-tw read the same table: the
        /// wording is shared, only the glyph forms differ, and a wrong simplification beats English.</summary>
        private static bool Wanted()
        {
            string web = Strings.Web ?? "";
            return web.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }

        private static void Load()
        {
            if (_rows != null && string.Equals(_for, Strings.Web, StringComparison.OrdinalIgnoreCase)) return;
            _rows = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
            _for = Strings.Web;
            try
            {
                string path = Data.CardStore.BundledDataPath("dark-gifts.zh.json");
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                var rows = JsonConvert.DeserializeObject<List<Row>>(File.ReadAllText(path));
                if (rows == null) return;
                foreach (var r in rows)
                {
                    if (r == null || string.IsNullOrEmpty(r.En)) continue;
                    _rows[r.En + "|" + r.Min] = r;
                }
            }
            catch { _rows.Clear(); }
        }

        /// <summary>Overwrite the display fields of a resolved gift list with the Chinese table, when the
        /// UI language is Chinese and the table has a row for that gift. Silent no-op otherwise.</summary>
        public static void Apply(IReadOnlyList<DarkGift> gifts)
        {
            if (gifts == null || gifts.Count == 0 || !Wanted()) return;
            Load();
            if (_rows.Count == 0) return;
            foreach (var g in gifts)
            {
                if (g == null || string.IsNullOrEmpty(g.Name)) continue;
                Row r;
                if (!_rows.TryGetValue(g.Name + "|" + g.MinTurn, out r)) continue;
                if (!string.IsNullOrEmpty(r.Name)) g.DisplayName = r.Name;
                if (!string.IsNullOrEmpty(r.Cond)) g.CondText = r.Cond;
                if (!string.IsNullOrEmpty(r.Text)) g.DisplayText = r.Text;
            }
        }
    }
}
