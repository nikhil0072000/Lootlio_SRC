using System;
using System.Collections.Generic;
using GeoAds;
using Lootlio.Api;
using Lootlio.Leaderboard;
using Playlio.Profiles;
using UnityEditor;
using UnityEngine;

namespace Lootlio.EditorTools
{
    /// <summary>
    /// Offline check of the Lootlio API models against sample replies taken from the API doc
    /// (unity-links.md). No server needed.
    /// Editor: menu Lootlio > Validate API Models.
    /// CLI: Unity -batchmode -projectPath "D:\Unity Projects" -executeMethod Lootlio.EditorTools.LootlioApiValidator.RunBatch -quit
    /// (exit code 1 when a check fails).
    /// </summary>
    public static class LootlioApiValidator
    {
        private static readonly List<string> Failures = new List<string>();
        private static int passed;

        [MenuItem("Lootlio/Validate API Models")]
        public static void RunFromMenu()
        {
            bool ok = RunAll();
            EditorUtility.DisplayDialog("Lootlio API models", ok
                ? "All " + passed + " checks passed."
                : Failures.Count + " check(s) failed - see the Console.", "OK");
        }

        public static void RunBatch()
        {
            bool ok = RunAll();
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool RunAll()
        {
            Failures.Clear();
            passed = 0;

            Run("providers", Providers);
            Run("auth reply", AuthReply);
            Run("error styles", Errors);
            Run("profiles list", Profiles);
            Run("profile rules", ProfileRulesCheck);
            Run("location", Location);
            Run("shop items", ShopItems);
            Run("checkout quote", CheckoutQuote);
            Run("verify", Verify);
            Run("score sync body", ScoreBody);
            Run("leaderboard", LeaderboardRows);
            Run("money format", Money);
            Run("game config", GameConfig);

            foreach (string failure in Failures)
                Debug.LogError("[LootlioValidator] FAIL " + failure);
            Debug.Log("[LootlioValidator] " + passed + " passed, " + Failures.Count + " failed.");
            return Failures.Count == 0;
        }

        // ---------------- checks ----------------

        private static void Providers()
        {
            var p = LootlioJson.TryParse<ProvidersResponse>("{\"supported\":[\"google\",\"facebook\"],\"social\":[\"google\"]}");
            Check(p != null && p.supported.Count == 2, "supported list");
            Check(p.IsConfigured("google") && !p.IsConfigured("facebook"), "social = configured providers");
        }

        private static void AuthReply()
        {
            var a = LootlioJson.TryParse<AuthResponse>("{\"token\":\"t\",\"player\":{\"id\":\"u1\",\"displayName\":\"Asha\",\"email\":\"a@b.c\",\"country\":\"IN\"}}");
            Check(a != null && a.token == "t" && a.player != null && a.player.displayName == "Asha", "token + player");
            var v = LootlioJson.TryParse<AuthResponse>("{\"verificationRequired\":true}");
            Check(v != null && v.verificationRequired && v.token == null, "verificationRequired");
            string body = LootlioJson.ToJson(new SocialSignInRequest { provider = "google", idToken = new IdTokenDto { token = "x" } });
            Check(body.Contains("\"idToken\":{\"token\":\"x\"}") && !body.Contains("requestSignUp"), "social body leaves out requestSignUp when not set");
        }

        private static void Errors()
        {
            string code;
            string message;
            Check(LootlioApiError.TryParse("{\"error\":\"email_in_use\",\"message\":\"Taken\"}", out code, out message)
                && code == "email_in_use" && message == "Taken", "game route style");
            Check(LootlioApiError.TryParse("{\"error\":{\"code\":\"cart_empty\",\"message\":\"Empty\"}}", out code, out message)
                && code == "cart_empty", "store route style");
            Check(!string.IsNullOrEmpty(LootlioApiError.Friendly("invalid_credentials", 401, null)), "friendly text");
        }

        private static void Profiles()
        {
            var list = LootlioJson.TryParse<ProfileListResponse>(
                "{\"userId\":\"u1\",\"maxProfiles\":6,\"activeProfileId\":\"p2\",\"profiles\":[" +
                "{\"id\":\"p1\",\"displayName\":\"Asha\",\"age\":34,\"gender\":\"female\",\"isPrimary\":true}," +
                "{\"id\":\"p2\",\"displayName\":\"Kid\",\"age\":null,\"gender\":\"male\",\"isActive\":true}]}");
            Check(list != null && list.profiles.Count == 2 && list.maxProfiles == 6, "list shape");
            Check(list.profiles[0].age == 34 && list.profiles[1].age == 0, "age (null -> 0)");
            string create = LootlioJson.ToJson(new CreateProfileRequest { displayName = "A", age = 10, gender = "female" });
            Check(create.Contains("\"age\":10") && !create.Contains("username"), "create body");
            string activate = LootlioJson.ToJson(new UpdateProfileRequest { isActive = true });
            Check(activate == "{\"isActive\":true}", "activate body is only isActive");
        }

        private static void ProfileRulesCheck()
        {
            Check(ProfileGender.IsValidAge(4) && ProfileGender.IsValidAge(120) && !ProfileGender.IsValidAge(3) && !ProfileGender.IsValidAge(121), "age 4-120");
            foreach (string g in ProfileRules.Genders)
                Check(ProfileGender.IsValid(g), "gender " + g + " accepted by the UI list");
            Check(ProfileGender.Values.Length == ProfileRules.Genders.Length, "same gender list as the API");
            Check(PlaylioAuthConfigMax() == ProfileRules.MaxProfiles, "max 6 profiles");
        }

        private static int PlaylioAuthConfigMax()
        {
            return Playlio.Auth.PlaylioAuthConfig.ProfileSettings.ServerMaxProfiles;
        }

        private static void Location()
        {
            var reply = LootlioJson.TryParseData<LocationResponse>(
                "{\"synced\":true,\"market\":{\"country\":\"IN\"},\"location\":{\"city\":\"Bengaluru\"},\"offers\":[" +
                "{\"id\":\"o1\",\"title\":\"20% off\",\"merchantName\":\"Cafe\",\"affiliateUrl\":\"https://x.example/a\",\"couponCode\":\"SAVE20\",\"distanceKm\":1.2}]," +
                "\"popup\":null,\"totalOffers\":1}");
            Check(reply != null && reply.synced && reply.offers.Count == 1, "location reply");
            GeoAdResponse cards = LootlioLocationSource.Convert(reply);
            Check(cards.offers.Length == 1 && cards.offers[0].isAffiliate && cards.offers[0].isCoupon
                && cards.offers[0].coupon.code == "SAVE20" && cards.offers[0].storeName == "Cafe", "offers -> carousel cards");
        }

        private static void ShopItems()
        {
            var items = LootlioJson.TryParseData<ShopItemsResponse>(
                "{\"platform\":\"android\",\"country\":\"IN\",\"total\":1,\"items\":[{\"id\":\"i1\",\"category\":\"booster\",\"title\":\"Hammer\"," +
                "\"displayPriceMinor\":4900,\"displayCurrency\":\"INR\",\"defaultBillingRoute\":\"xsolla\",\"allowedRoutes\":[\"xsolla\",{\"route\":\"google_pay\"}]}]}");
            Check(items != null && items.items.Count == 1, "items list");
            Check(items.items[0].DisplayPrice == "\u20B949.00", "price display");
            Check(LootlioJson.RouteNames(items.items[0].allowedRoutes).Count == 2, "routes as strings or objects");
            var wrapped = LootlioJson.TryParseData<ShopItemsResponse>("{\"data\":{\"items\":[{\"id\":\"i2\"}]}}");
            Check(wrapped != null && wrapped.items.Count == 1, "{data} wrapper");
        }

        private static void CheckoutQuote()
        {
            var quote = LootlioJson.TryParse<CheckoutResponse>(
                "{\"status\":\"quote\",\"compliance\":{\"allowedRoutes\":[\"xsolla\",\"google_pay\"],\"defaultRoute\":\"xsolla\",\"complianceRuleApplied\":\"IN_GST\"}," +
                "\"taxQuote\":{\"jurisdiction\":\"IN\",\"taxName\":\"GST\",\"currency\":\"INR\",\"subtotal\":4900,\"tax\":882,\"total\":5782,\"rate\":0.18}}");
            Check(quote != null && quote.compliance.RouteNames.Count == 2 && quote.compliance.defaultRoute == "xsolla", "compliance");
            Check(quote.taxQuote.Total == 5782 && Math.Abs(quote.taxQuote.RatePercent - 18.0) < 0.001, "tax quote");
            string body = LootlioJson.ToJson(new CheckoutRequest { itemId = "i1", platform = "android", quoteOnly = true });
            Check(body.Contains("\"quoteOnly\":true") && !body.Contains("recipientProfileId"), "checkout body");
        }

        private static void Verify()
        {
            Check(VerifyResponse.IsFinal("fulfilled") && VerifyResponse.IsFinal("canceled") && !VerifyResponse.IsFinal("pending"), "final statuses");
        }

        private static void ScoreBody()
        {
            string body = LootlioJson.ToJson(new ScoreSyncRequest
            {
                gameSlug = "VYBELIO", profileId = "p1", score = 48210, levelReached = 12, starsEarned = 3,
                playDurationSec = 420, country = "IN", clientSyncedAt = "2026-12-11T10:15:00Z",
            });
            Check(body.Contains("\"platform\":\"unity\"") && body.Contains("\"score\":48210") && !body.Contains("checksum"), "score body");
        }

        private static void LeaderboardRows()
        {
            const string row = "{\"rank\":1,\"displayName\":\"A\",\"bestScore\":900,\"bestLevel\":5,\"isCurrentUser\":true}";
            Check(Rows("{\"entries\":[" + row + "]}") == 1, "entries key");
            Check(Rows("{\"rows\":[" + row + "]}") == 1, "rows key");
            Check(Rows("{\"leaderboard\":[" + row + "]}") == 1, "leaderboard key");
            Check(Rows("[" + row + "]") == 1, "bare array");
            string path = LeaderboardService.Path("VYBELIO", LeaderboardPeriods.Weekly, "IN", 25);
            Check(path == "/api/v1/games/VYBELIO/leaderboard?period=weekly&country=IN&limit=25", "path " + path);
        }

        private static int Rows(string json)
        {
            LeaderboardResponse board = LeaderboardService.Parse(json);
            return board != null && board.entries != null ? board.entries.Count : -1;
        }

        private static void Money()
        {
            Check(LootlioJson.FormatMinor(12345, "USD") == "$123.45", "USD");
            Check(LootlioJson.FormatMinor(500, "JPY") == "\u00A5500", "JPY has no decimals");
        }

        private static void GameConfig()
        {
            LootlioGameConfig config = LootlioGameConfig.Load();
            Check(string.Equals(config.gameSlug, "VYBELIO", System.StringComparison.OrdinalIgnoreCase), "game slug from game_api.json is VYBELIO (any letter case)");
        }

        // ---------------- helpers ----------------

        private static string current;

        private static void Run(string name, Action check)
        {
            current = name;
            try
            {
                check();
            }
            catch (Exception ex)
            {
                Failures.Add(name + ": threw " + ex.GetType().Name + " " + ex.Message);
            }
        }

        private static void Check(bool condition, string what)
        {
            if (condition)
                passed++;
            else
                Failures.Add(current + ": " + what);
        }
    }
}
