using Lootlio.Api;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio.Shop
{
    /// <summary>
    /// One booster row in the game's shop popup (UIPopupShopCoin 2.prefab): name, how many the
    /// player has, price and Buy button. Looks and positions come from the prefab.
    /// </summary>
    public sealed class BoosterShopRow : MonoBehaviour
    {
        private const string Rupee = "₹";

        [SerializeField] private Booster.BoosterType boosterType;
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text ownedLabel;
        [SerializeField] private Text priceLabel;
        [SerializeField] private Button buyButton;

        public Booster.BoosterType BoosterType => boosterType;

        /// <summary>The server item sold in this row; null while loading or when it is not for sale.</summary>
        public ShopItemDto Item { get; private set; }

        /// <summary>Before the shop answers: name and count only, Buy switched off.</summary>
        public void ShowLoading()
        {
            Item = null;
            nameLabel.text = BoosterCatalog.Name(boosterType);
            priceLabel.text = "...";
            buyButton.interactable = false;
            RefreshOwned();
        }

        /// <summary>Shows the item; "Soon" when there is none or it cannot be bought yet.</summary>
        public void Bind(ShopItemDto item)
        {
            Booster.BoosterType type;
            int amount = 0;
            bool known = item != null && BoosterCatalog.TryParse(item.sku, out type, out amount) && type == boosterType;
            string reason;
            bool canBuy = known && ShopService.CanBuyNow(item, out reason);

            Item = canBuy ? item : null;
            nameLabel.text = BoosterCatalog.Name(boosterType) + (known ? " x" + amount : string.Empty);
            priceLabel.text = canBuy ? PriceText(item.DisplayPrice) : "Soon";
            buyButton.interactable = canBuy;
            RefreshOwned();
        }

        public void RefreshOwned()
        {
            ownedLabel.text = "You have " + (int)MonoSingleton<PlayerDataManager>.Instance.BoosterCount[(int)boosterType];
        }

        /// <summary>Writes "Rs " when the label's font has no rupee sign (it would show as an empty box).</summary>
        private string PriceText(string price)
        {
            bool missing = priceLabel.font != null && !priceLabel.font.HasCharacter(Rupee[0]);
            return missing ? price.Replace(Rupee, "Rs ") : price;
        }
    }
}
