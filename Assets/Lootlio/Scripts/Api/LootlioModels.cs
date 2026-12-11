using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Request / response shapes of the Lootlio API (unity-links.md), parsed with Newtonsoft JSON.
// Field names match the JSON exactly. Unknown fields are ignored and missing ones stay default,
// so a server that adds fields never breaks the game. Adapted from the Lootlio Unity sample models.
namespace Lootlio.Api
{
    /// <summary>Shared JSON settings: ignore unknown members, leave out nulls when sending.</summary>
    public static class LootlioJson
    {
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
        };

        public static string ToJson(object value)
        {
            return JsonConvert.SerializeObject(value, Formatting.None, Settings);
        }

        /// <summary>Parses json, or returns null (never throws).</summary>
        public static T TryParse<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            string trimmed = json.Trim();
            if (!trimmed.StartsWith("{", StringComparison.Ordinal) && !trimmed.StartsWith("[", StringComparison.Ordinal))
                return null;
            try
            {
                return JsonConvert.DeserializeObject<T>(trimmed, Settings);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Store routes wrap the payload as { "data": ... }; game routes do not. Returns the payload either way.</summary>
        public static T TryParseData<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                JToken root = JToken.Parse(json);
                JToken data = root.Type == JTokenType.Object ? root["data"] : null;
                return (data ?? root).ToObject<T>(JsonSerializer.Create(Settings));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Route names from a JSON array of strings or of objects with "route".</summary>
        public static List<string> RouteNames(JToken routes)
        {
            var names = new List<string>();
            if (routes == null || routes.Type != JTokenType.Array)
                return names;
            foreach (JToken entry in routes)
            {
                string name = entry.Type == JTokenType.Object ? (string)entry["route"] : entry.Type == JTokenType.String ? (string)entry : null;
                if (!string.IsNullOrEmpty(name))
                    names.Add(name);
            }
            return names;
        }

        /// <summary>Minor units to a display string: 49900 + "INR" = "₹499.00".</summary>
        public static string FormatMinor(long minor, string currency)
        {
            string code = string.IsNullOrEmpty(currency) ? string.Empty : currency.Trim().ToUpperInvariant();
            int decimals = code == "JPY" || code == "KRW" ? 0 : 2;
            decimal amount = decimals == 0 ? minor : minor / 100m;
            string number = amount.ToString(decimals == 0 ? "N0" : "N2", CultureInfo.InvariantCulture);
            switch (code)
            {
                case "INR": return "₹" + number;
                case "USD": return "$" + number;
                case "EUR": return "€" + number;
                case "GBP": return "£" + number;
                case "JPY": return "¥" + number;
                case "": return number;
                default: return number + " " + code;
            }
        }
    }

    // ---------------------------------------------------------------- 1. Auth

    [Serializable]
    public sealed class ProvidersResponse
    {
        public List<string> supported = new List<string>();
        public List<string> social = new List<string>();

        public bool IsConfigured(string provider) => social != null && social.Contains(provider);
    }

    [Serializable]
    public sealed class SignUpRequest
    {
        public string email;
        public string password;
        public string displayName;
        public bool acceptedTerms;
    }

    [Serializable]
    public sealed class SignInRequest
    {
        public string email;
        public string password;
    }

    [Serializable]
    public sealed class IdTokenDto
    {
        public string token;
    }

    [Serializable]
    public sealed class SocialSignInRequest
    {
        public string provider;
        public IdTokenDto idToken;
        public bool? requestSignUp;   // sent only from the sign-up screen after "I accept the terms"
    }

    [Serializable]
    public sealed class PasswordResetRequest
    {
        public string email;
        public string redirectTo;
    }

    [Serializable]
    public sealed class LootlioPlayer
    {
        public string id;
        public string displayName;
        public string name;
        public string email;
        public string username;
        public string country;
        public string avatarUrl;
    }

    /// <summary>Sign-up / sign-in / social reply: { token, player } or { verificationRequired: true }.</summary>
    [Serializable]
    public sealed class AuthResponse
    {
        public string token;
        public bool verificationRequired;
        public LootlioPlayer player;
        public LootlioPlayer user;   // Better Auth style replies (get-session, social)
    }

    // ---------------------------------------------------------------- 2. Profiles

    public static class ProfileRules
    {
        public const int MinAge = 4;
        public const int MaxAge = 120;
        public const int MaxProfiles = 6;
        public static readonly string[] Genders = { "male", "female", "non_binary", "prefer_not_to_say", "other" };

        public static bool IsValidAge(int age) => age >= MinAge && age <= MaxAge;

        public static bool IsValidGender(string gender)
        {
            return Array.IndexOf(Genders, gender) >= 0;
        }
    }

    [Serializable]
    public sealed class ProfileDto
    {
        public string id;
        public string userId;
        public string displayName;
        public string username;
        public string avatarUrl;
        public int age;
        public string gender;
        public string region;
        public bool isPrimary;
        public bool isActive;
    }

    [Serializable]
    public sealed class ProfileListResponse
    {
        public string userId;
        public int maxProfiles;
        public string activeProfileId;
        public List<ProfileDto> profiles = new List<ProfileDto>();
    }

    [Serializable]
    public sealed class CreateProfileRequest
    {
        public string displayName;
        public string username;
        public int? age;        // left out when not set yet
        public string gender;
        public string avatarUrl;
        public string region;
        public bool setActive;
    }

    [Serializable]
    public sealed class UpdateProfileRequest
    {
        public string displayName;
        public string username;
        public int? age;
        public string gender;
        public string avatarUrl;
        public string region;
        public bool? isActive;
    }

    // ---------------------------------------------------------------- 3. Location

    [Serializable]
    public sealed class LocationRequest
    {
        public double latitude;
        public double longitude;
        public string city;
        public string state;
        public string country;
        public string category;
        public int limit = 12;
    }

    [Serializable]
    public sealed class LocationOfferDto
    {
        public string id;
        public string title;
        public string merchantName;
        public string brand;
        public string discountText;
        public string description;
        public string affiliateUrl;
        public string url;
        public string imageUrl;
        public string logoUrl;
        public string category;
        public string couponCode;
        public double latitude;
        public double longitude;
        public double distanceKm;
    }

    [Serializable]
    public sealed class LocationResponse
    {
        public bool synced;
        public JToken market;
        public JToken location;
        public List<LocationOfferDto> offers = new List<LocationOfferDto>();
        public JToken popup;
        public int totalOffers;
    }

    // ---------------------------------------------------------------- 4. Shop

    public static class ShopCategories
    {
        public const string All = "all";
        public static readonly string[] Keys = { "all", "booster", "avatar", "gift", "merch", "game", "digital_product", "bundle" };
        public static readonly string[] Labels = { "All", "Boosters", "Avatars", "Gifts", "Merch", "Games", "Digital", "Bundles" };
    }

    [Serializable]
    public sealed class ShopItemDto
    {
        public string id;
        public string sku;
        public string gameSlug;
        public string category;
        public string title;
        public string subtitle;
        public string description;
        public long displayPriceMinor;
        public string displayCurrency;
        public string rarity;
        public string accentTheme;
        public string iconKey;
        public string imageUrl;
        public bool isPhysical;
        public bool isGiftable;
        public string defaultBillingRoute;
        public JToken allowedRoutes;

        public string DisplayPrice => LootlioJson.FormatMinor(displayPriceMinor, displayCurrency);
        public bool IsMerch => isPhysical || category == "merch";
    }

    [Serializable]
    public sealed class ShopItemsResponse
    {
        public string platform;
        public string country;
        public int total;
        public List<ShopItemDto> items = new List<ShopItemDto>();
    }

    [Serializable]
    public sealed class InventoryItemDto
    {
        public string inventoryId;
        public string itemId;
        public string sku;
        public string category;
        public string title;
        public int quantity;
        public bool equipped;
    }

    [Serializable]
    public sealed class InventoryResponse
    {
        public string profileId;
        public int total;
        public List<InventoryItemDto> items = new List<InventoryItemDto>();
    }

    // ---------------------------------------------------------------- 5. Payments

    [Serializable]
    public sealed class CheckoutRequest
    {
        public string itemId;
        public int quantity = 1;
        public string platform;
        public string billingRoute;
        public string profileId;
        public string recipientProfileId;   // gifts only
        public bool quoteOnly;
    }

    [Serializable]
    public sealed class ComplianceDto
    {
        public JToken allowedRoutes;
        public string defaultRoute;
        public string complianceRuleApplied;
        public bool parentalConsentRequired;

        public List<string> RouteNames => LootlioJson.RouteNames(allowedRoutes);
    }

    /// <summary>Tax quote. The doc names subtotal/tax/total/rate; minor-unit variants are read too.</summary>
    [Serializable]
    public sealed class TaxQuoteDto
    {
        public string jurisdiction;
        public string taxName;
        public string currency;
        public long subtotal;
        public long tax;
        public long total;
        public double rate;
        public long subtotalMinor;
        public long taxMinor;
        public long totalMinor;
        public int taxRateBps;

        public long Subtotal => subtotalMinor != 0 ? subtotalMinor : subtotal;
        public long Tax => taxMinor != 0 ? taxMinor : tax;
        public long Total => totalMinor != 0 ? totalMinor : total;

        /// <summary>Rate as a percentage for display (rate may be 0.18 or 18; bps 1800 = 18%).</summary>
        public double RatePercent
        {
            get
            {
                if (taxRateBps != 0)
                    return taxRateBps / 100.0;
                return rate > 0 && rate < 1 ? rate * 100.0 : rate;
            }
        }
    }

    [Serializable]
    public sealed class CheckoutResponse
    {
        public string purchaseId;
        public string orderNumber;
        public string status;
        public string selectedRoute;
        public string paymentUrl;
        public ComplianceDto compliance;
        public TaxQuoteDto taxQuote;
    }

    [Serializable]
    public sealed class VerifyRequest
    {
        public string purchaseId;
    }

    [Serializable]
    public sealed class VerifyResponse
    {
        public bool verified;
        public string status;
        public string purchaseId;
        public string orderNumber;

        public static bool IsFinal(string status)
        {
            return status == "fulfilled" || status == "failed" || status == "canceled" || status == "refunded";
        }
    }

    // ---------------------------------------------------------------- 6. Score sync

    [Serializable]
    public sealed class ScoreSyncRequest
    {
        public string gameSlug;
        public string profileId;
        public long score;
        public int levelReached;
        public int starsEarned;
        public int playDurationSec;
        public string platform = "unity";
        public string country;
        public string checksum;
        public string clientSyncedAt;
    }

    [Serializable]
    public sealed class ScoreSyncResponse
    {
        public bool synced;
        public string scoreId;
        public long bestScore;
        public bool isNewPersonalBest;
        public int rank;
    }

    // ---------------------------------------------------------------- 7. Leaderboards

    public static class LeaderboardPeriods
    {
        public const string AllTime = "all_time";
        public const string Weekly = "weekly";
        public const string Daily = "daily";
    }

    [Serializable]
    public sealed class LeaderboardEntryDto
    {
        public int rank;
        public string profileId;
        public string displayName;
        public string username;
        public long bestScore;
        public int bestLevel;
        public int gamesPlayed;
        public string country;
        public string lastPlatform;
        public bool isCurrentUser;
    }

    [Serializable]
    public sealed class LeaderboardResponse
    {
        public string gameSlug;
        public string period;
        public string country;
        public int totalEntries;
        public List<LeaderboardEntryDto> entries = new List<LeaderboardEntryDto>();
        public LeaderboardEntryDto currentUserEntry;
    }
}
