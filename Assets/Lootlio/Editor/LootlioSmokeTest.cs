using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Lootlio.Api;
using Lootlio.Leaderboard;
using Playlio.Auth;
using UnityEditor;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Lootlio.EditorTools
{
    /// <summary>
    /// Read-only check against a running Lootlio server (GET requests only, no sign-in, nothing is written):
    /// auth providers, shop items, this game's leaderboard. Each reply must parse into the game's models.
    /// When the server cannot be reached every check is SKIPPED (exit code 0), so it never fails a build offline.
    /// Base URL: -lootlioBaseUrl &lt;url&gt; argument, else LOOTLIO_BASE_URL, else auth_config.json, else http://localhost:3000.
    /// Editor: menu Lootlio > Smoke Test Server (read-only).
    /// CLI: Unity -batchmode -projectPath "D:\Unity Projects" -executeMethod Lootlio.EditorTools.LootlioSmokeTest.RunBatch -quit
    /// </summary>
    public static class LootlioSmokeTest
    {
        private const int TimeoutMs = 15000;

        [MenuItem("Lootlio/Smoke Test Server (read-only)")]
        public static void RunFromMenu()
        {
            string summary;
            Run(out summary);
            EditorUtility.DisplayDialog("Lootlio smoke test", summary, "OK");
        }

        public static void RunBatch()
        {
            string summary;
            bool ok = Run(out summary);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>False only when the server answered and a reply was wrong.</summary>
        public static bool Run(out string summary)
        {
            string baseUrl = ResolveBaseUrl();
            LootlioGameConfig game = LootlioGameConfig.Load();
            Debug.Log("[LootlioSmoke] server " + baseUrl + ", game " + game.gameSlug);

            var results = new List<string>();
            int failed = 0;
            int skipped = 0;

            string providersJson;
            Outcome providers = Get(baseUrl, "/api/v1/auth/providers", out providersJson);
            if (providers == Outcome.Unreachable)
            {
                summary = "SKIP: " + baseUrl + " could not be reached. Start the server (or set -lootlioBaseUrl) and run again.";
                Debug.LogWarning("[LootlioSmoke] " + summary);
                return true;
            }
            Record(results, "GET /api/v1/auth/providers", providers, providersJson,
                json => LootlioJson.TryParse<ProvidersResponse>(json) != null, ref failed, ref skipped);

            string shopPath = "/api/v1/shop/items?platform=android&country=" + game.defaultCountry
                + "&category=all&gameSlug=" + LootlioHttp.Q(game.gameSlug);
            string shopJson;
            Outcome shop = Get(baseUrl, shopPath, out shopJson);
            Record(results, "GET " + shopPath, shop, shopJson,
                json => LootlioJson.TryParseData<ShopItemsResponse>(json) != null, ref failed, ref skipped);

            string boardPath = LeaderboardService.Path(game.gameSlug, LeaderboardPeriods.AllTime, "ALL", game.leaderboardLimit);
            string boardJson;
            Outcome board = Get(baseUrl, boardPath, out boardJson);
            if (board == Outcome.NotFound)
                results.Add("NOTE leaderboard 404: the server may not know game slug \"" + game.gameSlug
                    + "\" (slugs in the API doc are lowercase, e.g. neon-runner).");
            Record(results, "GET " + boardPath, board, boardJson,
                json => LeaderboardService.Parse(json) != null, ref failed, ref skipped);

            summary = string.Join("\n", results.ToArray()) + "\n\n" + (failed == 0 ? "OK" : failed + " failed") + (skipped > 0 ? ", " + skipped + " skipped" : string.Empty);
            foreach (string line in results)
                Debug.Log("[LootlioSmoke] " + line);
            return failed == 0;
        }

        private enum Outcome { Ok, NotFound, HttpError, Unreachable }

        private static void Record(List<string> results, string name, Outcome outcome, string json, Func<string, bool> parses,
            ref int failed, ref int skipped)
        {
            switch (outcome)
            {
                case Outcome.Ok:
                    if (parses(json))
                    {
                        results.Add("PASS " + name);
                    }
                    else
                    {
                        results.Add("FAIL " + name + " (reply did not match the models)");
                        failed++;
                    }
                    break;
                case Outcome.Unreachable:
                    results.Add("SKIP " + name + " (no answer)");
                    skipped++;
                    break;
                default:
                    results.Add("FAIL " + name + " (" + outcome + ")");
                    failed++;
                    break;
            }
        }

        private static Outcome Get(string baseUrl, string path, out string body)
        {
            body = null;
            using (UnityWebRequest request = LootlioHttp.Build("GET", LootlioHttp.Combine(baseUrl, path), null, null, null))
            {
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                Stopwatch clock = Stopwatch.StartNew();
                while (!operation.isDone && clock.ElapsedMilliseconds < TimeoutMs)
                    Thread.Sleep(50);

                if (!operation.isDone)
                {
                    request.Abort();
                    return Outcome.Unreachable;
                }
                body = request.downloadHandler != null ? request.downloadHandler.text : null;
                if (request.result == UnityWebRequest.Result.ConnectionError)
                    return Outcome.Unreachable;
                if (request.responseCode == 404)
                    return Outcome.NotFound;
                return request.responseCode >= 200 && request.responseCode < 300 ? Outcome.Ok : Outcome.HttpError;
            }
        }

        private static string ResolveBaseUrl()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-lootlioBaseUrl" && !string.IsNullOrWhiteSpace(args[i + 1]))
                    return args[i + 1].Trim();
            }
            string env = Environment.GetEnvironmentVariable("LOOTLIO_BASE_URL");
            if (!string.IsNullOrWhiteSpace(env))
                return env.Trim();

            PlaylioAuthConfig config = PlaylioAuthConfig.Load();
            return config != null && config.HasServer ? config.apiBaseUrl : PlaylioAuthConfig.LocalUrl;
        }
    }
}
