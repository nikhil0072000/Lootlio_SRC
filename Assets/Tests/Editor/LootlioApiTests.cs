using GeoAds;
using Lootlio.Api;
using Lootlio.EditorTools;
using Lootlio.Leaderboard;
using Lootlio.Payments;
using Lootlio.Shop;
using NUnit.Framework;
using Playlio.Profiles;

// No .asmdef on purpose: the game code has none (it is Assembly-CSharp), and an .asmdef assembly
// cannot reference Assembly-CSharp. Scripts in an Editor folder compile into Assembly-CSharp-Editor,
// which sees the game code and, with the Unity Test Framework installed, NUnit.
namespace Lootlio.Tests
{
    /// <summary>EditMode checks of the Lootlio API layer: models, parsing, rules. No server, no scene.</summary>
    public sealed class LootlioApiTests
    {
        [Test, Category("GameLogic")]
        public void ApiValidator_AllDocSamplesPass()
        {
            Assert.IsTrue(LootlioApiValidator.RunAll(), "Lootlio > Validate API Models reported failures - see the Console.");
        }

        [Test, Category("GameLogic")]
        public void ErrorParser_ReadsBothErrorStyles()
        {
            string code;
            string message;
            Assert.IsTrue(LootlioApiError.TryParse("{\"error\":\"country_required\",\"message\":\"Need a country\"}", out code, out message));
            Assert.AreEqual("country_required", code);
            Assert.IsTrue(LootlioApiError.TryParse("{\"error\":{\"code\":\"cart_empty\",\"message\":\"Empty\"}}", out code, out message));
            Assert.AreEqual("cart_empty", code);
            Assert.IsFalse(LootlioApiError.TryParse("<html>oops</html>", out code, out message));
        }

        [Test, Category("GameLogic")]
        public void ProfileRules_AgeAndGender()
        {
            Assert.IsFalse(ProfileGender.IsValidAge(3));
            Assert.IsTrue(ProfileGender.IsValidAge(4));
            Assert.IsTrue(ProfileGender.IsValidAge(120));
            Assert.IsFalse(ProfileGender.IsValidAge(121));
            foreach (string g in new[] { "male", "female", "non_binary", "prefer_not_to_say", "other" })
                Assert.IsTrue(ProfileGender.IsValid(g), g);
            Assert.IsFalse(ProfileGender.IsValid("Female"));
            Assert.IsFalse(ProfileGender.IsValid(""));
        }

        [Test, Category("GameLogic")]
        public void ProfileSummary_ShowsAgeAndGender()
        {
            Assert.AreEqual("11 · Other", new PlayerProfile { age = 11, gender = "other" }.Summary());
            Assert.AreEqual(string.Empty, new PlayerProfile().Summary());
        }

        [Test, Category("GameLogic")]
        public void Leaderboard_ParsesRowsAndMarksCurrentUser()
        {
            LeaderboardResponse board = LeaderboardService.Parse(
                "{\"gameSlug\":\"VYBELIO\",\"entries\":[{\"rank\":1,\"displayName\":\"A\",\"bestScore\":900}," +
                "{\"rank\":2,\"displayName\":\"Me\",\"bestScore\":500,\"isCurrentUser\":true}]}");
            Assert.IsNotNull(board);
            Assert.AreEqual(2, board.entries.Count);
            Assert.IsTrue(board.entries[1].isCurrentUser);
            Assert.AreEqual(900, board.entries[0].bestScore);
            Assert.IsNull(LeaderboardService.Parse("not json"));
        }

        [Test, Category("GameLogic")]
        public void Location_OffersBecomeAffiliateCards()
        {
            var reply = new LocationResponse();
            reply.offers.Add(new LocationOfferDto { id = "o1", title = "Deal", brand = "Shop", url = "https://x.example/d" });
            GeoAdResponse cards = LootlioLocationSource.Convert(reply);
            Assert.AreEqual(1, cards.offers.Length);
            Assert.AreEqual("Shop", cards.offers[0].storeName);
            Assert.AreEqual("https://x.example/d", cards.offers[0].affiliateUrl);
            Assert.IsFalse(cards.offers[0].isCoupon);
            Assert.AreEqual(0, LootlioLocationSource.Convert(null).offers.Length);
        }

        [Test, Category("GameLogic")]
        public void Shop_MerchAndGiftsCannotBeBoughtYet()
        {
            string reason;
            Assert.IsFalse(ShopService.CanBuy(new ShopItemDto { category = "merch" }, out reason));
            Assert.IsFalse(ShopService.CanBuy(new ShopItemDto { category = "gift" }, out reason));
            Assert.IsTrue(ShopService.CanBuy(new ShopItemDto { category = "booster" }, out reason));
            Assert.IsFalse(ShopService.CanBuy(null, out reason));
        }

        [Test, Category("GameLogic")]
        public void Payments_RouteLabelsAndFinalStatuses()
        {
            Assert.AreEqual("Google Pay", PaymentService.RouteLabel("google_pay"));
            Assert.AreEqual("Apple Pay", PaymentService.RouteLabel("apple_pay"));
            StringAssert.StartsWith("Xsolla", PaymentService.RouteLabel("xsolla"));
            Assert.IsTrue(VerifyResponse.IsFinal("fulfilled"));
            Assert.IsTrue(VerifyResponse.IsFinal("refunded"));
            Assert.IsFalse(VerifyResponse.IsFinal("pending"));
        }

        [Test, Category("GameLogic")]
        public void Money_FormatsMinorUnits()
        {
            Assert.AreEqual("₹499.00", LootlioJson.FormatMinor(49900, "INR"));
            Assert.AreEqual("$1.05", LootlioJson.FormatMinor(105, "usd"));
            Assert.AreEqual("12.00 AED", LootlioJson.FormatMinor(1200, "AED"));
        }
    }
}
