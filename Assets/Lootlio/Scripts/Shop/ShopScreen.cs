using System.Collections.Generic;
using Lootlio.Api;
using Lootlio.Payments;
using Lootlio.Theme;
using Playlio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio.Shop
{
    /// <summary>
    /// Neon Shop: category chips (All, Boosters, Avatars, Gifts, Merch, Games, Digital, Bundles)
    /// and item cards with price and Buy. Buy opens the PaymentScreen (tax quote, payment method).
    /// </summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        private const int SortingOrder = 1100;
        private const int ChipsPerRow = 4;

        private static ShopScreen open;

        private readonly List<Button> chips = new List<Button>();
        private RectTransform list;
        private TextMeshProUGUI statusLabel;
        private int categoryIndex;
        private int requestVersion;
        private string notice;
        private HashSet<string> owned = new HashSet<string>();

        public static ShopScreen Show()
        {
            if (open != null)
                return open;
            var go = new GameObject("ShopScreen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            open = go.AddComponent<ShopScreen>();
            open.Build();
            open.Reload();
            BoosterPurchases.Default.BoostersAdded += open.OnBoostersAdded;
            BoosterPurchases.Default.Recheck();   // payments confirmed after the player left
            return open;
        }

        private void OnBoostersAdded(Booster.BoosterType type, int amount)
        {
            notice = "+" + amount + " " + BoosterCatalog.Name(type) + " added to your boosters";
            Reload();
        }

        private void OnDestroy()
        {
            BoosterPurchases.Default.BoostersAdded -= OnBoostersAdded;
            if (open == this)
                open = null;
        }

        private void Build()
        {
            RectTransform body = NeonLayout.CreateScreen(gameObject, SortingOrder, "Shop", Close);

            RectTransform row = null;
            for (int i = 0; i < ShopCategories.Keys.Length; i++)
            {
                if (i % ChipsPerRow == 0)
                    row = NeonLayout.CreateRow(body, 84f, 12f);
                int index = i;
                Button chip = NeonButtonStyler.Create(row, ShopCategories.Labels[i], PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Magenta,
                    PlaylioNeonPalette.Canvas, 84f, 32f);
                chip.onClick.AddListener(() => { categoryIndex = index; Reload(); });
                chips.Add(chip);
            }

            statusLabel = NeonLabelStyler.Create(body, string.Empty, 34f, PlaylioNeonPalette.TextSecondary);
            NeonLayout.SetHeight(statusLabel.gameObject, 60f);

            list = NeonLayout.CreateScrollList(body, 16f);
        }

        private void Reload()
        {
            for (int i = 0; i < chips.Count; i++)
            {
                if (i == categoryIndex)
                    NeonButtonStyler.Apply(chips[i], PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Magenta, PlaylioNeonPalette.Canvas);
                else
                    NeonButtonStyler.ApplyFlat(chips[i], PlaylioNeonPalette.TextSecondary);
            }

            NeonLayout.DestroyChildren(list);
            statusLabel.color = PlaylioNeonPalette.TextSecondary;
            statusLabel.text = "Loading…";
            int version = ++requestVersion;
            string category = ShopCategories.Keys[categoryIndex];

            ShopService.LoadOwned(ids =>
            {
                if (this == null || version != requestVersion)
                    return;
                owned = ids ?? new HashSet<string>();
                ShopService.LoadItems(category, (items, error) =>
                {
                    if (this == null || version != requestVersion)
                        return;
                    if (items == null)
                    {
                        statusLabel.color = PlaylioNeonPalette.Red;
                        statusLabel.text = error;
                        return;
                    }
                    bool hasNotice = !string.IsNullOrEmpty(notice);
                    if (hasNotice)
                        statusLabel.color = PlaylioNeonPalette.Lime;
                    statusLabel.text = hasNotice ? notice
                        : items.Count == 0 ? "Nothing here yet."
                        : LootlioHttp.IsLive ? "Prices for " + ShopService.Country() : "Mock shop (no server) - nothing is charged";
                    notice = null;
                    foreach (ShopItemDto item in items)
                        CreateCard(item);
                });
            });
        }

        private void CreateCard(ShopItemDto item)
        {
            Color start;
            Color end;
            PlaylioNeonPalette.Gradient(item.accentTheme, out start, out end);

            RectTransform card = NeonLayout.CreateCard(list, start, 170f);
            var layout = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 16, 16);
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            string category = CategoryLabel(item.category);
            Booster.BoosterType boosterType;
            int boosterAmount;
            if (BoosterCatalog.TryParse(item.sku, out boosterType, out boosterAmount))
                category = "You have " + (int)MonoSingleton<PlayerDataManager>.Instance.BoosterCount[(int)boosterType];
            TextMeshProUGUI info = NeonLabelStyler.Create(card,
                "<b>" + item.title + "</b>\n<size=70%><color=#B7C1D6>" + category
                + (string.IsNullOrEmpty(item.subtitle) ? string.Empty : "  ·  " + item.subtitle) + "</color></size>",
                38f, PlaylioNeonPalette.TextPrimary, false, TextAlignmentOptions.MidlineLeft);
            info.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string reason;
            bool canBuy = ShopService.CanBuyNow(item, out reason);
            bool isOwned = owned.Contains(item.id) && item.category != "booster";
            string caption = isOwned ? "Owned" : canBuy ? item.DisplayPrice : "Soon";
            Button buy = NeonButtonStyler.Create(card, caption, start, end, PlaylioNeonPalette.Canvas, 110f, 36f);
            NeonLayout.SetWidth(buy.gameObject, 260f);
            buy.interactable = canBuy && !isOwned;

            ShopItemDto target = item;
            buy.onClick.AddListener(() => PaymentScreen.Show(target));
        }

        private static string CategoryLabel(string key)
        {
            int index = System.Array.IndexOf(ShopCategories.Keys, key);
            return index >= 0 ? ShopCategories.Labels[index] : key;
        }

        private void Close()
        {
            Destroy(gameObject);
        }
    }
}
