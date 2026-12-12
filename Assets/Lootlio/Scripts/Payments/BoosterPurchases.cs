using System;
using System.Collections.Generic;
using Lootlio.Api;
using Lootlio.Shop;
using Newtonsoft.Json;
using UnityEngine;

namespace Lootlio.Payments
{
    /// <summary>
    /// Booster purchases on this device. A purchase is saved before the payment page opens, so it is not lost
    /// when the game closes or the payment is confirmed late. Boosters are added only after the server says
    /// "fulfilled", and once per purchase.
    /// </summary>
    public sealed class BoosterPurchases
    {
        private const string DefaultKey = "Lootlio_BoosterPurchases";
        private const int MaxGrantedIds = 200;
        private const int ExpiryDays = 30;

        [Serializable]
        public sealed class Pending
        {
            public string purchaseId;
            public string sku;
            public long createdUtcTicks;
        }

        [Serializable]
        public sealed class State
        {
            public List<Pending> pending = new List<Pending>();
            public List<string> granted = new List<string>();
        }

        private static BoosterPurchases instance;

        private readonly string storageKey;
        private readonly Action<Booster.BoosterType, int> grant;
        private readonly State state;
        private bool checking;

        /// <summary>Raised after boosters were added to the player's count.</summary>
        public event Action<Booster.BoosterType, int> BoostersAdded;

        public static BoosterPurchases Default
        {
            get
            {
                if (instance == null)
                    instance = new BoosterPurchases(DefaultKey, AddToPlayer);
                return instance;
            }
        }

        public BoosterPurchases(string key, Action<Booster.BoosterType, int> grantBoosters)
        {
            storageKey = key;
            grant = grantBoosters;
            state = Load(key);
        }

        public int PendingCount => state.pending.Count;

        /// <summary>Saves a started purchase. Items that are not boosters are ignored.</summary>
        public void Record(string purchaseId, string sku)
        {
            Booster.BoosterType type;
            int amount;
            if (string.IsNullOrEmpty(purchaseId) || !BoosterCatalog.TryParse(sku, out type, out amount)
                || state.granted.Contains(purchaseId) || Find(purchaseId) != null)
                return;
            state.pending.Add(new Pending { purchaseId = purchaseId, sku = sku, createdUtcTicks = DateTime.UtcNow.Ticks });
            Save();
        }

        /// <summary>Applies a server status: "fulfilled" adds the boosters, other final statuses drop the purchase.</summary>
        public void Settle(string purchaseId, string status)
        {
            Pending purchase = Find(purchaseId);
            if (purchase == null || !VerifyResponse.IsFinal(status))
                return;

            state.pending.Remove(purchase);
            Booster.BoosterType type;
            int amount;
            bool paid = status == "fulfilled" && BoosterCatalog.TryParse(purchase.sku, out type, out amount);
            if (!paid)
            {
                Save();
                return;
            }

            state.granted.Add(purchaseId);
            while (state.granted.Count > MaxGrantedIds)
                state.granted.RemoveAt(0);
            BoosterCatalog.TryParse(purchase.sku, out type, out amount);
            Write();   // grant saves the booster count; both are flushed together
            grant?.Invoke(type, amount);
            PlayerPrefs.Save();
            BoostersAdded?.Invoke(type, amount);
        }

        /// <summary>Asks the server about every unfinished purchase (call when the shop opens).</summary>
        public void Recheck()
        {
            if (checking || state.pending.Count == 0 || !LootlioHttp.IsLive || !LootlioHttp.HasToken)
                return;
            checking = true;
            CheckNext(new Queue<Pending>(state.pending));
        }

        private void CheckNext(Queue<Pending> queue)
        {
            if (queue.Count == 0)
            {
                checking = false;
                return;
            }

            Pending purchase = queue.Dequeue();
            PaymentService.VerifyOnce(purchase.purchaseId, reply =>
            {
                if (reply != null)
                {
                    Settle(purchase.purchaseId, reply.status);
                    DropIfExpired(purchase);
                }
                CheckNext(queue);
            });
        }

        /// <summary>A payment page the player left long ago never gets a final status; stop asking about it.</summary>
        private void DropIfExpired(Pending purchase)
        {
            long age = DateTime.UtcNow.Ticks - purchase.createdUtcTicks;
            if (age > TimeSpan.TicksPerDay * ExpiryDays && state.pending.Remove(purchase))
                Save();
        }

        private Pending Find(string purchaseId)
        {
            return state.pending.Find(p => p.purchaseId == purchaseId);
        }

        private void Write()
        {
            PlayerPrefs.SetString(storageKey, JsonConvert.SerializeObject(state));
        }

        private void Save()
        {
            Write();
            PlayerPrefs.Save();
        }

        private static State Load(string key)
        {
            try
            {
                var loaded = JsonConvert.DeserializeObject<State>(PlayerPrefs.GetString(key, string.Empty));
                if (loaded != null)
                {
                    loaded.pending = loaded.pending ?? new List<Pending>();
                    loaded.granted = loaded.granted ?? new List<string>();
                    return loaded;
                }
            }
            catch (JsonException ex)
            {
                Debug.LogWarning("[Lootlio] saved purchases were unreadable and have been reset: " + ex.GetType().Name);
            }
            return new State();
        }

        private static void AddToPlayer(Booster.BoosterType type, int amount)
        {
            MonoSingleton<PlayerDataManager>.Instance.IncreaseBoosterData(type, amount,
                AppEventManager.ItemEarnedBy.Purchased_with_Real_Money);
        }
    }
}
