/*
 * Created on 2023
 *
 * Copyright (c) 2023 dotmobstudio
 * Support : dotmobstudio@gmail.com
 *
 * The game's shop. Each row sells one booster from the Lootlio server (BoosterShopRow);
 * Buy opens the checkout screen. Edit the look in Assets/Prefab/UIPopupShopCoin 2.prefab.
 */
using System.Collections.Generic;
using Lootlio.Api;
using Lootlio.Payments;
using Lootlio.Shop;
using UnityEngine;
using UnityEngine.UI;
using EasyUI.Toast;

public class PopupShopCoin : Popup
{
    public static bool isNewUser;

    public Button WatchAds;

    public Text[] listPrice;

    public Button RestoreButton;

    public Image ImageBackBlocking;

    [SerializeField] private BoosterShopRow[] boosterRows = new BoosterShopRow[0];

    private void Awake()
    {
        GetListPrice();
    }

    public override void Start()
    {
        base.Start();
        if ((bool)RestoreButton)
        {
            RestoreButton.gameObject.SetActive(false);
        }
        if (boosterRows.Length == 0)
        {
            return;
        }
        BoosterPurchases.Default.BoostersAdded += OnBoostersAdded;
        LoadBoosters();
        BoosterPurchases.Default.Recheck();   // payments confirmed after the player left
    }

    private void LoadBoosters()
    {
        for (int i = 0; i < boosterRows.Length; i++)
        {
            boosterRows[i].ShowLoading();
        }
        ShopService.LoadItems(BoosterCatalog.Category, (items, error) =>
        {
            if (this == null)
            {
                return;   // closed while loading
            }
            if (items == null)
            {
                Toast.Show(string.IsNullOrEmpty(error) ? "The shop could not be loaded." : error, 3f, ToastColor.Yellow);
            }
            for (int i = 0; i < boosterRows.Length; i++)
            {
                boosterRows[i].Bind(FindItem(items, boosterRows[i].BoosterType));
            }
        });
    }

    /// <summary>The item for this booster; one that can be bought wins over a "Soon" one.</summary>
    private static ShopItemDto FindItem(List<ShopItemDto> items, Booster.BoosterType wanted)
    {
        ShopItemDto found = null;
        for (int i = 0; items != null && i < items.Count; i++)
        {
            Booster.BoosterType type;
            int amount;
            string reason;
            if (!BoosterCatalog.TryParse(items[i].sku, out type, out amount) || type != wanted)
            {
                continue;
            }
            if (ShopService.CanBuyNow(items[i], out reason))
            {
                return items[i];
            }
            found = found ?? items[i];
        }
        return found;
    }

    private void OnBoostersAdded(Booster.BoosterType type, int amount)
    {
        for (int i = 0; i < boosterRows.Length; i++)
        {
            boosterRows[i].RefreshOwned();
        }
    }

    private void GetListPrice()
    {
        if (listPrice == null)
        {
            return;
        }
        for (int i = 0; i < listPrice.Length; i++)
        {
            if ((bool)listPrice[i])
            {
                listPrice[i].text = string.Empty;
            }
        }
    }

    public void Restore()
    {
        Toast.Show("Purchases are currently unavailable.", 3f, ToastColor.Yellow);
    }

    /// <summary>Called by the Buy buttons in the prefab; indexProduct is the row (0 = first).</summary>
    public void MakeBuyProduct(int indexProduct)
    {
        bool isRow = indexProduct >= 0 && indexProduct < boosterRows.Length;
        if (isRow && boosterRows[indexProduct].Item != null)
        {
            PaymentScreen.Show(boosterRows[indexProduct].Item);
            return;
        }
        Toast.Show("Purchases are currently unavailable.", 3f, ToastColor.Yellow);
    }

    public void OnClickWatchAds()
    {
        // Rewarded ads removed with the Gley MobileAds package.
        Toast.Show("Ads are currently unavailable.", 3f, ToastColor.Yellow);
    }

    private void CompleteMethod(bool completed)
    {
        if (completed == true)
        {
            base.OnEventClose();
            PopupRewardCoins popupRewardCoins = MonoSingleton<PopupManager>.Instance.Open(PopupType.PopupRewardCoins, enableBackCloseButton: true) as PopupRewardCoins;
        }
        else
        {
            Debug.Log("No Reward");
        }
    }

    public override void OnEventClose()
    {
        base.OnEventClose();
        UIManager.holdOnUpdateCoin = false;
        MonoSingleton<UIManager>.Instance.SetCoinCurrencyMenuLayer(isPopupOverLayer: false);
        if (MonoSingleton<PopupManager>.Instance.CurrentPopupType == PopupType.PopupInGameItemStore || (MonoSingleton<SceneControlManager>.Instance.CurrentSceneType == SceneType.Game && (MonoSingleton<PopupManager>.Instance.CurrentPopupType == PopupType.PopupGameOver || MonoSingleton<PopupManager>.Instance.CurrentPopupType == PopupType.PopupGameOverCollectInfo)))
        {
            MonoSingleton<UIManager>.Instance.SetCoinCurrencyMenuLayer(isPopupOverLayer: true);
        }
        else if (MonoSingleton<SceneControlManager>.Instance.CurrentSceneType == SceneType.Game)
        {
            MonoSingleton<UIManager>.Instance.HideCoinCurrentMenuLayer();
        }
        PeriodEventData.CheckAndOpenPopup();
    }

    private void OnDestroy()
    {
        BoosterPurchases.Default.BoostersAdded -= OnBoostersAdded;
    }
}
