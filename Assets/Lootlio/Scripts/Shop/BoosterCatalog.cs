using System;
using System.Collections.Generic;
using System.Globalization;
using Lootlio.Api;

namespace Lootlio.Shop
{
    /// <summary>
    /// The game's five boosters as shop items. The SKU says what the player receives:
    /// vybelio_booster_{hammer|candy|shuffle|hbomb|vbomb}_{amount}, e.g. vybelio_booster_hammer_3.
    /// Other amounts can be added on the server without a game update.
    /// The server's price is the one charged; prices here are for the mock shop only.
    /// </summary>
    public static class BoosterCatalog
    {
        public const string Category = "booster";
        public const string SkuPrefix = "vybelio_booster_";
        public const int PackSize = 3;
        public const int MaxAmount = 999;

        private sealed class Entry
        {
            public Booster.BoosterType type;
            public string key;
            public string name;
            public string subtitle;
            public string accent;
            public long mockPriceMinor;
        }

        private static readonly Entry[] Entries =
        {
            new Entry { type = Booster.BoosterType.Hammer, key = "hammer", name = "Magic Hammer", subtitle = "Smash any tile", accent = "cyan", mockPriceMinor = 4900 },
            new Entry { type = Booster.BoosterType.CandyPack, key = "candy", name = "Candy Bomb", subtitle = "A big blast", accent = "magenta", mockPriceMinor = 7900 },
            new Entry { type = Booster.BoosterType.Shuffle, key = "shuffle", name = "Shuffle", subtitle = "Mix the board", accent = "violet", mockPriceMinor = 4900 },
            new Entry { type = Booster.BoosterType.HBomb, key = "hbomb", name = "H Bomb", subtitle = "Clear a row", accent = "lime", mockPriceMinor = 5900 },
            new Entry { type = Booster.BoosterType.VBomb, key = "vbomb", name = "V Bomb", subtitle = "Clear a column", accent = "orange", mockPriceMinor = 5900 },
        };

        /// <summary>Reads the booster and amount from a SKU; false when it is not one of our boosters.</summary>
        public static bool TryParse(string sku, out Booster.BoosterType type, out int amount)
        {
            type = Booster.BoosterType.NONE;
            amount = 0;
            string text = (sku ?? string.Empty).Trim();
            if (!text.StartsWith(SkuPrefix, StringComparison.OrdinalIgnoreCase))
                return false;

            string[] parts = text.Substring(SkuPrefix.Length).Split('_');
            int count;
            if (parts.Length != 2
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out count)
                || count < 1 || count > MaxAmount)
                return false;

            foreach (Entry entry in Entries)
            {
                if (string.Equals(entry.key, parts[0], StringComparison.OrdinalIgnoreCase))
                {
                    type = entry.type;
                    amount = count;
                    return true;
                }
            }
            return false;
        }

        public static string Name(Booster.BoosterType type)
        {
            foreach (Entry entry in Entries)
            {
                if (entry.type == type)
                    return entry.name;
            }
            return "Booster";
        }

        /// <summary>The five boosters with ids and prices for the mock shop.</summary>
        public static List<ShopItemDto> MockItems()
        {
            var items = new List<ShopItemDto>(Entries.Length);
            foreach (Entry entry in Entries)
            {
                ShopItemDto item = Create(entry);
                item.id = "mock-" + item.sku;
                item.displayPriceMinor = entry.mockPriceMinor;
                items.Add(item);
            }
            return items;
        }

        /// <summary>
        /// Server items, plus a "Soon" card (no id, so it cannot be bought) for each booster the server does not sell yet.
        /// </summary>
        public static List<ShopItemDto> WithMissingBoosters(List<ShopItemDto> serverItems, string category)
        {
            List<ShopItemDto> items = serverItems ?? new List<ShopItemDto>();
            bool showsBoosters = string.IsNullOrEmpty(category) || category == ShopCategories.All || category == Category;
            if (!showsBoosters)
                return items;

            var sold = new HashSet<Booster.BoosterType>();
            foreach (ShopItemDto item in items)
            {
                Booster.BoosterType type;
                int amount;
                if (item != null && TryParse(item.sku, out type, out amount))
                    sold.Add(type);
            }

            var merged = new List<ShopItemDto>(items);
            foreach (Entry entry in Entries)
            {
                if (!sold.Contains(entry.type))
                    merged.Add(Create(entry));
            }
            return merged;
        }

        private static ShopItemDto Create(Entry entry)
        {
            return new ShopItemDto
            {
                sku = SkuPrefix + entry.key + "_" + PackSize.ToString(CultureInfo.InvariantCulture),
                category = Category,
                title = entry.name + " x" + PackSize.ToString(CultureInfo.InvariantCulture),
                subtitle = entry.subtitle,
                displayCurrency = "INR",
                accentTheme = entry.accent,
                defaultBillingRoute = "xsolla",
                gameSlug = LootlioGameConfig.Current.gameSlug,
            };
        }
    }
}
