using System;
using System.Collections.Generic;
using Lootlio.Api;
using Playlio.Auth;

namespace Lootlio.Shop
{
    /// <summary>
    /// GET /api/v1/shop/items?platform&amp;country&amp;category&amp;gameSlug  and  GET /api/v1/shop/inventory?profileId.
    /// Mock mode: a fixed neon catalogue (boosters, avatars, gifts, merch, games, digital products, bundles).
    /// </summary>
    public static class ShopService
    {
        public const string ItemsRoute = "/api/v1/shop/items";
        public const string InventoryRoute = "/api/v1/shop/inventory";

        public static string ItemsPath(string category)
        {
            return ItemsRoute + "?platform=" + LootlioHttp.Q(LootlioHttp.PlatformKey)
                + "&country=" + LootlioHttp.Q(Country())
                + "&category=" + LootlioHttp.Q(string.IsNullOrEmpty(category) ? ShopCategories.All : category)
                + "&gameSlug=" + LootlioHttp.Q(LootlioGameConfig.Current.gameSlug);
        }

        public static void LoadItems(string category, Action<List<ShopItemDto>, string> done)
        {
            if (!LootlioHttp.IsLive)
            {
                done?.Invoke(MockItems(category), null);
                return;
            }

            LootlioRunner.Run(LootlioHttp.Send("GET", ItemsPath(category), null, LootlioHttp.HasToken, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(null, LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage));
                    return;
                }
                ShopItemsResponse reply = LootlioJson.TryParseData<ShopItemsResponse>(result.text);
                done?.Invoke(reply != null ? BoosterCatalog.WithMissingBoosters(reply.items, category) : null,
                    reply != null ? null : "The shop reply could not be read.");
            }));
        }

        /// <summary>Item ids the playing profile already owns (empty when not signed in or in mock mode).</summary>
        public static void LoadOwned(Action<HashSet<string>> done)
        {
            var owned = new HashSet<string>();
            string profileId = PlaylioProfiles.Service != null ? PlaylioProfiles.Service.CurrentProfileId : null;
            if (!LootlioHttp.IsLive || !LootlioHttp.HasToken || string.IsNullOrEmpty(profileId))
            {
                done?.Invoke(owned);
                return;
            }

            string path = InventoryRoute + "?profileId=" + LootlioHttp.Q(profileId);
            LootlioRunner.Run(LootlioHttp.Send("GET", path, null, true, result =>
            {
                InventoryResponse reply = result.success ? LootlioJson.TryParseData<InventoryResponse>(result.text) : null;
                if (reply != null && reply.items != null)
                {
                    foreach (InventoryItemDto item in reply.items)
                    {
                        if (!string.IsNullOrEmpty(item.itemId))
                            owned.Add(item.itemId);
                    }
                }
                done?.Invoke(owned);
            }));
        }

        public static string Country()
        {
            if (PlaylioAuth.Service != null && !string.IsNullOrEmpty(PlaylioAuth.Service.UserCountry))
                return PlaylioAuth.Service.UserCountry;
            return string.IsNullOrEmpty(LootlioHttp.CountryHint) ? LootlioGameConfig.Current.defaultCountry : LootlioHttp.CountryHint;
        }

        /// <summary>Merch and gifts cannot be bought yet (server side not finished).</summary>
        public static bool CanBuy(ShopItemDto item, out string reason)
        {
            reason = null;
            if (item == null)
            {
                reason = "Item not found.";
                return false;
            }
            if (item.IsMerch)
            {
                reason = "Merch is coming soon.";
                return false;
            }
            if (item.category == "gift")
            {
                reason = "Gifting is coming soon.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// CanBuy, plus for boosters: the server must sell it (it has an id) and the game must know what to give
        /// for its SKU, so nobody pays for something they would not receive.
        /// </summary>
        public static bool CanBuyNow(ShopItemDto item, out string reason)
        {
            if (!CanBuy(item, out reason))
                return false;
            Booster.BoosterType type;
            int amount;
            if (item.category == BoosterCatalog.Category
                && (string.IsNullOrEmpty(item.id) || !BoosterCatalog.TryParse(item.sku, out type, out amount)))
            {
                reason = "This booster is coming soon.";
                return false;
            }
            return true;
        }

        // ---------------- mock catalogue ----------------

        private static List<ShopItemDto> MockItems(string category)
        {
            List<ShopItemDto> all = BoosterCatalog.MockItems();
            all.AddRange(new[]
            {
                Mock("mock-avatar-orca", "avatar", "Glow Orca Avatar", "Animated profile picture", 9900, "magenta"),
                Mock("mock-avatar-jelly", "avatar", "Jelly Pulse Avatar", "Rare", 14900, "lime"),
                Mock("mock-gift-pack", "gift", "Gift: Booster Pack", "Send to a friend's profile", 9900, "orange"),
                Mock("mock-merch-tee", "merch", "VYBELIO Neon Tee", "Physical item", 79900, "red"),
                Mock("mock-game-runner", "game", "Neon Runner (full game)", "Another game from us", 19900, "cyan"),
                Mock("mock-digital-wall", "digital_product", "Ocean Wallpaper Pack", "Phone wallpapers", 2900, "violet"),
                Mock("mock-bundle-starter", "bundle", "Starter Bundle", "Boosters + avatar", 24900, "magenta"),
            });
            if (string.IsNullOrEmpty(category) || category == ShopCategories.All)
                return all;
            return all.FindAll(i => i.category == category);
        }

        private static ShopItemDto Mock(string id, string category, string title, string subtitle, long priceMinor, string accent)
        {
            return new ShopItemDto
            {
                id = id,
                sku = id,
                category = category,
                title = title,
                subtitle = subtitle,
                displayPriceMinor = priceMinor,
                displayCurrency = "INR",
                accentTheme = accent,
                isPhysical = category == "merch",
                isGiftable = category == "gift",
                defaultBillingRoute = "xsolla",
                gameSlug = LootlioGameConfig.Current.gameSlug,
            };
        }
    }
}
