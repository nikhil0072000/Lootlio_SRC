using System.Collections.Generic;
using System.IO;
using Lootlio.Api;
using Lootlio.Payments;
using Lootlio.Shop;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Lootlio.Tests
{
    /// <summary>Boosters as shop items: SKUs, server merge, and boosters added once per paid purchase.</summary>
    public sealed class BoosterShopTests
    {
        private const string Key = "Lootlio_BoosterPurchases_Test";
        private const string HammerSku = "vybelio_booster_hammer_3";
        private const string ItemsPath = "Assets/Lootlio/Docs/booster_shop_items.json";

        private Dictionary<Booster.BoosterType, int> given;

        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey(Key);
            given = new Dictionary<Booster.BoosterType, int>();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        private BoosterPurchases NewPurchases()
        {
            return new BoosterPurchases(Key, (type, amount) =>
            {
                int before;
                given.TryGetValue(type, out before);
                given[type] = before + amount;
            });
        }

        [TestCase("vybelio_booster_hammer_3", Booster.BoosterType.Hammer, 3)]
        [TestCase("vybelio_booster_candy_3", Booster.BoosterType.CandyPack, 3)]
        [TestCase("vybelio_booster_shuffle_3", Booster.BoosterType.Shuffle, 3)]
        [TestCase("vybelio_booster_hbomb_3", Booster.BoosterType.HBomb, 3)]
        [TestCase("VYBELIO_BOOSTER_VBOMB_10", Booster.BoosterType.VBomb, 10)]
        [Category("GameLogic")]
        public void Sku_GivesBoosterAndAmount(string sku, Booster.BoosterType expectedType, int expectedAmount)
        {
            Booster.BoosterType type;
            int amount;
            Assert.IsTrue(BoosterCatalog.TryParse(sku, out type, out amount));
            Assert.AreEqual(expectedType, type);
            Assert.AreEqual(expectedAmount, amount);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("vybelio_booster_hammer")]
        [TestCase("vybelio_booster_hammer_0")]
        [TestCase("vybelio_booster_hammer_-3")]
        [TestCase("vybelio_booster_hammer_1000")]
        [TestCase("vybelio_booster_rocket_3")]
        [TestCase("other_booster_hammer_3")]
        [Category("GameLogic")]
        public void Sku_Unknown_IsRefused(string sku)
        {
            Booster.BoosterType type;
            int amount;
            Assert.IsFalse(BoosterCatalog.TryParse(sku, out type, out amount));
        }

        [Test, Category("GameLogic")]
        public void EmptyServerShop_ShowsFiveBoostersThatCannotBeBought()
        {
            List<ShopItemDto> items = BoosterCatalog.WithMissingBoosters(new List<ShopItemDto>(), "booster");
            Assert.AreEqual(5, items.Count);
            foreach (ShopItemDto item in items)
            {
                string reason;
                Assert.IsFalse(ShopService.CanBuyNow(item, out reason), item.sku);
                Assert.IsNotEmpty(reason);
            }
            Assert.AreEqual(0, BoosterCatalog.WithMissingBoosters(null, "avatar").Count);
        }

        [Test, Category("GameLogic")]
        public void ServerBooster_ReplacesTheSoonCard_AndCanBeBought()
        {
            var server = new List<ShopItemDto>
            {
                new ShopItemDto { id = "11111111-1111-1111-1111-111111111111", sku = HammerSku, category = "booster", displayPriceMinor = 9900 },
            };
            List<ShopItemDto> items = BoosterCatalog.WithMissingBoosters(server, "all");
            Assert.AreEqual(5, items.Count);
            List<ShopItemDto> hammers = items.FindAll(i => i.sku == HammerSku);
            Assert.AreEqual(1, hammers.Count);
            Assert.AreEqual(9900, hammers[0].displayPriceMinor);
            string reason;
            Assert.IsTrue(ShopService.CanBuyNow(hammers[0], out reason));
        }

        [Test, Category("GameLogic")]
        public void ServerBooster_WithUnknownSku_CannotBeBought()
        {
            string reason;
            Assert.IsFalse(ShopService.CanBuyNow(new ShopItemDto { id = "x", sku = "mystery", category = "booster" }, out reason));
            Assert.IsTrue(ShopService.CanBuyNow(new ShopItemDto { id = "x", sku = "any", category = "avatar" }, out reason));
        }

        [Test, Category("ReCheck")]
        public void ReCheck_PaidBooster_IsAddedOnce_EvenIfConfirmedTwice()
        {
            BoosterPurchases purchases = NewPurchases();
            int events = 0;
            purchases.BoostersAdded += (type, amount) => events++;
            purchases.Record("p1", HammerSku);
            purchases.Settle("p1", "fulfilled");
            purchases.Settle("p1", "fulfilled");
            purchases.Record("p1", HammerSku);   // the same purchase cannot be started again
            purchases.Settle("p1", "fulfilled");

            Assert.AreEqual(3, given[Booster.BoosterType.Hammer]);
            Assert.AreEqual(1, given.Count);
            Assert.AreEqual(1, events);
            Assert.AreEqual(0, purchases.PendingCount);
        }

        [Test, Category("GameLogic")]
        public void UnpaidPurchase_GivesNothing()
        {
            BoosterPurchases purchases = NewPurchases();
            purchases.Record("p1", HammerSku);
            purchases.Settle("p1", "pending");
            Assert.AreEqual(1, purchases.PendingCount, "still waiting for the payment");
            purchases.Settle("p1", "canceled");
            Assert.AreEqual(0, purchases.PendingCount);

            purchases.Record("p2", HammerSku);
            purchases.Settle("p2", "failed");
            purchases.Settle("never-started", "fulfilled");
            purchases.Record("p3", "some_avatar");
            Assert.AreEqual(0, purchases.PendingCount);
            Assert.AreEqual(0, given.Count);
        }

        [Test, Category("ReCheck")]
        public void ReCheck_GameClosedWhilePaying_BoosterIsAddedLater_AndOnlyOnce()
        {
            NewPurchases().Record("p1", "vybelio_booster_vbomb_3");

            BoosterPurchases afterRestart = NewPurchases();
            Assert.AreEqual(1, afterRestart.PendingCount);
            afterRestart.Settle("p1", "fulfilled");
            Assert.AreEqual(3, given[Booster.BoosterType.VBomb]);

            BoosterPurchases secondRestart = NewPurchases();
            secondRestart.Record("p1", "vybelio_booster_vbomb_3");
            secondRestart.Settle("p1", "fulfilled");
            Assert.AreEqual(3, given[Booster.BoosterType.VBomb]);
        }

        [Test, Category("GameLogic")]
        public void DamagedSave_StartsEmpty()
        {
            PlayerPrefs.SetString(Key, "{not json");
            Assert.AreEqual(0, NewPurchases().PendingCount);
        }

        [Test, Category("Regression")]
        public void ServerItemFile_ListsTheFiveBoostersOfTheGame()
        {
            JObject file = JObject.Parse(File.ReadAllText(ItemsPath));
            var skus = new List<string>();
            foreach (JToken item in file["items"])
                skus.Add((string)item["sku"]);
            List<string> expected = BoosterCatalog.MockItems().ConvertAll(i => i.sku);
            CollectionAssert.AreEquivalent(expected, skus);
            StringAssert.AreEqualIgnoringCase(LootlioGameConfig.Current.gameSlug, (string)file["gameSlug"]);
        }
    }
}
