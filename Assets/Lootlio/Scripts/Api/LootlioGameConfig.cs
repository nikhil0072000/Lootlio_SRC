using System;
using UnityEngine;

namespace Lootlio.Api
{
    /// <summary>
    /// Game settings for the Lootlio API, read from Assets/Resources/Lootlio/game_api.json.
    /// gameSlug: this game's slug on the web side (scores, leaderboards, shop items).
    /// defaultCountry: two-letter fallback when the account and profile have no country.
    /// </summary>
    [Serializable]
    public sealed class LootlioGameConfig
    {
        public const string ResourcePath = "Lootlio/game_api";
        public const string DefaultSlug = "VYBELIO";

        public string gameSlug = DefaultSlug;
        public string defaultCountry = "IN";
        public int leaderboardLimit = 25;
        public float verifyPollSeconds = 3f;
        public float verifyTimeoutSeconds = 180f;
        public float locationMinMoveKm = 2f;

        private static LootlioGameConfig current;

        public static LootlioGameConfig Current => current ?? (current = Load());

        public static LootlioGameConfig Load()
        {
            var config = new LootlioGameConfig();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(asset.text, config);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Lootlio] game_api.json could not be read: " + ex.Message);
                }
            }
            else
            {
                Debug.LogWarning("[Lootlio] Resources/Lootlio/game_api.json not found - using defaults.");
            }
            config.Normalize();
            return config;
        }

        public void Normalize()
        {
            gameSlug = string.IsNullOrWhiteSpace(gameSlug) ? DefaultSlug : gameSlug.Trim();
            defaultCountry = string.IsNullOrWhiteSpace(defaultCountry) ? "IN" : defaultCountry.Trim().ToUpperInvariant();
            leaderboardLimit = Mathf.Clamp(leaderboardLimit, 5, 100);
            verifyPollSeconds = Mathf.Clamp(verifyPollSeconds, 1f, 30f);
            verifyTimeoutSeconds = Mathf.Clamp(verifyTimeoutSeconds, 10f, 600f);
            locationMinMoveKm = Mathf.Max(0.1f, locationMinMoveKm);
        }
    }
}
