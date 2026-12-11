using System;
using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Lootlio.Api;
using Playlio.Auth;
using UnityEngine;

namespace Lootlio.Scores
{
    /// <summary>
    /// Sends finished runs to POST /api/v1/games/scores/sync for the playing profile.
    /// Every run is queued first (ScoreSyncQueue) and the queue is sent oldest first when the
    /// game is live and signed in: at start-up, after sign-in, when the app resumes and after each run.
    /// Mock mode / guests: runs stay queued and the local best is kept for the mock leaderboard.
    /// </summary>
    public static class LootlioScoreSync
    {
        public const string Route = "/api/v1/games/scores/sync";
        private const string LocalBestKey = "lootlio.best.score";

        private static bool flushing;
        private static bool hooked;
        private static PlaylioAuthService hookedService;

        /// <summary>Best score on this device (mock leaderboard and offline display).</summary>
        public static long LocalBest => long.TryParse(PlayerPrefs.GetString(LocalBestKey, "0"), out long best) ? best : 0;

        /// <summary>Called by GameMain when a level ends (win or lose).</summary>
        public static void SubmitRun(int level, int score, int stars, int playSeconds)
        {
            if (score > LocalBest)
            {
                PlayerPrefs.SetString(LocalBestKey, score.ToString(CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }

            var run = new ScoreSyncRequest
            {
                gameSlug = LootlioGameConfig.Current.gameSlug,
                profileId = CurrentProfileId(),
                score = Math.Max(0, score),
                levelReached = Math.Max(1, level),
                starsEarned = Mathf.Clamp(stars, 0, 3),
                playDurationSec = Math.Max(0, playSeconds),
                country = Country(),
                clientSyncedAt = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            };
            run.checksum = Checksum(run);
            ScoreSyncQueue.Add(run);
            Flush();
        }

        /// <summary>Sends queued runs if possible. Safe to call any time.</summary>
        public static void Flush()
        {
            Hook();
            if (flushing || ScoreSyncQueue.Count == 0 || !LootlioHttp.IsLive || !LootlioHttp.HasToken)
                return;
            flushing = true;
            LootlioRunner.Run(FlushRoutine());
        }

        /// <summary>The player's synced bests for this game and profile (restore on a new device). done(ok, raw JSON).</summary>
        public static void RestoreBests(Action<bool, string> done)
        {
            string profileId = CurrentProfileId();
            if (!LootlioHttp.IsLive || !LootlioHttp.HasToken || string.IsNullOrEmpty(profileId))
            {
                done?.Invoke(false, null);
                return;
            }
            string path = Route + "?gameSlug=" + LootlioHttp.Q(LootlioGameConfig.Current.gameSlug) + "&profileId=" + LootlioHttp.Q(profileId);
            LootlioRunner.Run(LootlioHttp.Send("GET", path, null, true, r => done?.Invoke(r.success, r.text)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAppStart()
        {
            Hook();
            Flush();
        }

        private static void Hook()
        {
            if (!hooked)
            {
                hooked = true;
                LootlioRunner.Resumed += Flush;
            }
            // the auth service may be created after start-up: hook it the first time it exists
            if (hookedService != PlaylioAuth.Service && PlaylioAuth.Service != null)
            {
                hookedService = PlaylioAuth.Service;
                hookedService.SignedIn += Flush;
            }
        }

        private static IEnumerator FlushRoutine()
        {
            try
            {
                while (ScoreSyncQueue.Count > 0)
                {
                    ScoreSyncRequest run = ScoreSyncQueue.Peek();
                    if (string.IsNullOrEmpty(run.profileId))
                    {
                        run.profileId = CurrentProfileId();
                        if (string.IsNullOrEmpty(run.profileId))
                            yield break;   // wait until a profile is chosen
                        ScoreSyncQueue.Save();
                    }

                    ApiResult result = default(ApiResult);
                    yield return LootlioHttp.Send("POST", Route, LootlioJson.ToJson(run), true, r => result = r);

                    if (result.success)
                    {
                        ScoreSyncResponse reply = LootlioJson.TryParse<ScoreSyncResponse>(result.text);
                        if (reply != null && reply.isNewPersonalBest)
                            Debug.Log("[Lootlio] new personal best " + reply.bestScore + (reply.rank > 0 ? ", rank " + reply.rank : string.Empty));
                        ScoreSyncQueue.RemoveOldest();
                        continue;
                    }

                    if (result.statusCode == 400 && result.errorCode == "country_required" && string.IsNullOrEmpty(run.country))
                    {
                        run.country = LootlioGameConfig.Current.defaultCountry;   // fallback, then retry once
                        ScoreSyncQueue.Save();
                        continue;
                    }

                    // Bad run the server will never accept -> drop it so it does not block the rest.
                    if (result.statusCode == 400 || result.statusCode == 404 || result.statusCode == 422)
                    {
                        Debug.LogWarning("[Lootlio] score run dropped: " + LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage));
                        ScoreSyncQueue.RemoveOldest();
                        continue;
                    }

                    // Offline, 401, 429, 5xx: keep everything and try again later.
                    Debug.Log("[Lootlio] score sync paused (HTTP " + result.statusCode + "), " + ScoreSyncQueue.Count + " run(s) queued.");
                    yield break;
                }
            }
            finally
            {
                flushing = false;
            }
        }

        private static string CurrentProfileId()
        {
            return PlaylioProfiles.Service != null ? PlaylioProfiles.Service.CurrentProfileId : null;
        }

        private static string Country()
        {
            if (PlaylioAuth.Service != null && !string.IsNullOrEmpty(PlaylioAuth.Service.UserCountry))
                return PlaylioAuth.Service.UserCountry;
            return string.IsNullOrEmpty(LootlioHttp.CountryHint) ? LootlioGameConfig.Current.defaultCountry : LootlioHttp.CountryHint;
        }

        /// <summary>Optional integrity hint (stored, not verified by the server yet): SHA-256 of the run fields.</summary>
        private static string Checksum(ScoreSyncRequest run)
        {
            string raw = run.gameSlug + "|" + run.profileId + "|" + run.score + "|" + run.levelReached + "|"
                + run.starsEarned + "|" + run.playDurationSec + "|" + run.clientSyncedAt;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var text = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }
}
