using System;
using System.Collections.Generic;
using Lootlio.Api;
using Lootlio.Scores;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Playlio.Auth;

namespace Lootlio.Leaderboard
{
    /// <summary>
    /// GET /api/v1/games/{gameSlug}/leaderboard?period=all_time|weekly|daily&amp;country=XX|ALL&amp;limit=5-100
    /// The token is optional; with it the player's own row is marked (isCurrentUser).
    /// Mock mode: a made-up board that includes this device's best score.
    /// </summary>
    public static class LeaderboardService
    {
        public static string Path(string gameSlug, string period, string country, int limit)
        {
            return "/api/v1/games/" + LootlioHttp.Q(gameSlug) + "/leaderboard?period=" + LootlioHttp.Q(period)
                + "&country=" + LootlioHttp.Q(string.IsNullOrEmpty(country) ? "ALL" : country)
                + "&limit=" + Math.Max(5, Math.Min(100, limit));
        }

        /// <summary>done(board, null) or done(null, friendly error).</summary>
        public static void Load(string period, string country, Action<LeaderboardResponse, string> done)
        {
            LootlioGameConfig game = LootlioGameConfig.Current;
            if (!LootlioHttp.IsLive)
            {
                done?.Invoke(Mock(game.gameSlug, period, country), null);
                return;
            }

            string path = Path(game.gameSlug, period, country, game.leaderboardLimit);
            LootlioRunner.Run(LootlioHttp.Send("GET", path, null, LootlioHttp.HasToken, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(null, LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage));
                    return;
                }
                LeaderboardResponse board = Parse(result.text);
                if (board == null)
                    done?.Invoke(null, "The leaderboard reply could not be read.");
                else
                    done?.Invoke(board, null);
            }));
        }

        /// <summary>Reads the rows from "entries", "rows", "leaderboard", "items" or a bare array.</summary>
        public static LeaderboardResponse Parse(string json)
        {
            try
            {
                JToken root = JToken.Parse(json ?? string.Empty);
                if (root.Type == JTokenType.Object && root["data"] != null)
                    root = root["data"];

                JsonSerializer serializer = JsonSerializer.Create(LootlioJson.Settings);
                var board = root.Type == JTokenType.Object ? root.ToObject<LeaderboardResponse>(serializer) : new LeaderboardResponse();
                if (board == null)
                    return null;

                JToken rows = root.Type == JTokenType.Array ? root
                    : root["entries"] ?? root["rows"] ?? root["leaderboard"] ?? root["items"];
                if (rows != null && rows.Type == JTokenType.Array)
                    board.entries = rows.ToObject<List<LeaderboardEntryDto>>(serializer) ?? new List<LeaderboardEntryDto>();
                if (board.entries == null)
                    board.entries = new List<LeaderboardEntryDto>();

                if (board.currentUserEntry == null && root.Type == JTokenType.Object)
                {
                    JToken mine = root["currentUser"] ?? root["me"] ?? root["player"];
                    if (mine != null && mine.Type == JTokenType.Object)
                        board.currentUserEntry = mine.ToObject<LeaderboardEntryDto>(serializer);
                }
                return board;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static readonly string[] MockNames = { "NeonNova", "PixelPanda", "BlastQueen", "ComboKing", "AquaAce", "StarSurge", "GlowGuru", "BubbleBolt" };
        private static readonly string[] MockCountries = { "IN", "US", "IN", "GB", "IN", "BR", "JP", "IN" };

        private static LeaderboardResponse Mock(string slug, string period, string country)
        {
            var board = new LeaderboardResponse { gameSlug = slug, period = period, country = country };
            long scale = period == LeaderboardPeriods.Daily ? 1 : period == LeaderboardPeriods.Weekly ? 3 : 9;
            var rows = new List<LeaderboardEntryDto>();
            for (int i = 0; i < MockNames.Length; i++)
            {
                if (!string.IsNullOrEmpty(country) && country != "ALL" && MockCountries[i] != country)
                    continue;
                rows.Add(new LeaderboardEntryDto
                {
                    displayName = MockNames[i],
                    username = MockNames[i].ToLowerInvariant(),
                    bestScore = (MockNames.Length - i) * 5200L * scale,
                    bestLevel = (MockNames.Length - i) * 4,
                    gamesPlayed = 10 + i * 3,
                    country = MockCountries[i],
                    lastPlatform = i % 2 == 0 ? "unity" : "web",
                });
            }

            var me = new LeaderboardEntryDto
            {
                displayName = PlaylioProfiles.Service != null && PlaylioProfiles.Service.CurrentProfile != null
                    ? PlaylioProfiles.Service.CurrentProfile.name : "You",
                bestScore = LootlioScoreSync.LocalBest,
                gamesPlayed = 1,
                country = string.IsNullOrEmpty(country) || country == "ALL" ? LootlioGameConfig.Current.defaultCountry : country,
                lastPlatform = "unity",
                isCurrentUser = true,
            };
            rows.Add(me);
            rows.Sort((a, b) => b.bestScore.CompareTo(a.bestScore));
            for (int i = 0; i < rows.Count; i++)
                rows[i].rank = i + 1;

            board.entries = rows;
            board.totalEntries = rows.Count;
            board.currentUserEntry = me;
            return board;
        }
    }
}
