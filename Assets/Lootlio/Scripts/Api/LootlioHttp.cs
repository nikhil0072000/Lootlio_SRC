using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Playlio.Auth;
using UnityEngine;
using UnityEngine.Networking;

namespace Lootlio.Api
{
    /// <summary>
    /// The one HTTP helper every Lootlio feature uses (auth, profiles, location, shop, payments, scores,
    /// leaderboards). Adds the common headers from the API doc:
    ///   Authorization: Bearer &lt;token&gt; (when signed in), X-Lootlio-Platform: web|ios|android,
    ///   X-Country (optional hint), Content-Type / Accept: application/json.
    /// HTTP 429 is retried once after Retry-After (capped). Tokens are never logged.
    /// Base URL and mock/live mode come from Assets/Resources/Playlio/auth_config.json.
    /// </summary>
    public static class LootlioHttp
    {
        public const int TimeoutSeconds = 15;
        private const float MaxRetryAfterSeconds = 10f;
        private const float DefaultRetryAfterSeconds = 2f;

        private static readonly ISessionStore Store = new ObscuredPrefsSessionStore();

        /// <summary>Server address (from auth_config.json; localhost when the config is not loaded yet).</summary>
        public static string BaseUrl
        {
            get
            {
                PlaylioAuthConfig config = PlaylioAuth.Config;
                return config != null && config.HasServer ? config.apiBaseUrl : PlaylioAuthConfig.LocalUrl;
            }
        }

        /// <summary>True when auth_config.json is "live" with a server address; otherwise features use their mock data.</summary>
        public static bool IsLive
        {
            get
            {
                PlaylioAuthConfig config = PlaylioAuth.Config;
                return config != null && !config.IsMock && config.HasServer;
            }
        }

        /// <summary>
        /// "web", "ios" or "android" (the Editor reports the active build target; Android by default).
        /// The server opens checkout only for "web".
        /// </summary>
        public static string PlatformKey
        {
            get
            {
#if UNITY_WEBGL
                return "web";
#elif UNITY_IOS
                return "ios";
#else
                return "android";
#endif
            }
        }

        /// <summary>Optional X-Country hint (two letters). The account country always wins on the server.</summary>
        public static string CountryHint { get; set; }

        public static bool HasToken => !string.IsNullOrEmpty(Store.ReadToken());

        /// <summary>Sends one request (coroutine). done always runs exactly once.</summary>
        public static IEnumerator Send(string method, string path, string json, bool authenticated, Action<ApiResult> done,
            IList<KeyValuePair<string, string>> extraHeaders = null)
        {
            string url = Combine(BaseUrl, path);
            string token = authenticated ? Store.ReadToken() : null;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                using (UnityWebRequest request = Build(method, url, json, token, CountryHint, extraHeaders))
                {
                    yield return request.SendWebRequest();

                    if (request.responseCode == 429 && attempt == 0)
                    {
                        float wait = RetryAfterSeconds(request.GetResponseHeader("Retry-After"));
                        yield return new WaitForSecondsRealtime(wait);
                        continue;
                    }

                    done?.Invoke(ToResult(request));
                    yield break;
                }
            }
        }

        /// <summary>Builds a request with the common headers (shared with the Editor smoke test).</summary>
        public static UnityWebRequest Build(string method, string url, string json, string bearerToken, string country,
            IList<KeyValuePair<string, string>> extraHeaders = null)
        {
            var request = new UnityWebRequest(url, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };

            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            request.SetRequestHeader("Accept", "application/json");
            request.SetRequestHeader("X-Lootlio-Platform", PlatformKey);
            if (!string.IsNullOrEmpty(country))
                request.SetRequestHeader("X-Country", country);
            if (!string.IsNullOrEmpty(bearerToken))
                request.SetRequestHeader("Authorization", "Bearer " + bearerToken);

            if (extraHeaders != null)
            {
                for (int i = 0; i < extraHeaders.Count; i++)
                    request.SetRequestHeader(extraHeaders[i].Key, extraHeaders[i].Value);
            }
            return request;
        }

        /// <summary>Turns a finished request into an ApiResult, with the error code parsed from either error style.</summary>
        public static ApiResult ToResult(UnityWebRequest request)
        {
            string body = request.downloadHandler != null ? request.downloadHandler.text : null;
            bool ok = request.result == UnityWebRequest.Result.Success
                && request.responseCode >= 200 && request.responseCode < 300;

            var result = new ApiResult
            {
                success = ok,
                statusCode = request.responseCode,
                text = ok || !string.IsNullOrWhiteSpace(body) ? body : request.error,
                headerToken = request.GetResponseHeader("set-auth-token"),
            };

            if (!ok)
            {
                LootlioApiError.TryParse(body, out result.errorCode, out result.errorMessage);
            }
            return result;
        }

        public static string Combine(string baseUrl, string path)
        {
            baseUrl = (baseUrl ?? string.Empty).TrimEnd('/');
            if (string.IsNullOrEmpty(path))
                return baseUrl;
            return path.StartsWith("/", StringComparison.Ordinal) ? baseUrl + path : baseUrl + "/" + path;
        }

        /// <summary>Escapes one query-string value.</summary>
        public static string Q(string value)
        {
            return UnityWebRequest.EscapeURL(value ?? string.Empty);
        }

        /// <summary>New key for X-Idempotency-Key / Idempotency-Key (a GUID: 32 characters).</summary>
        public static string NewIdempotencyKey()
        {
            return Guid.NewGuid().ToString("N");
        }

        private static float RetryAfterSeconds(string header)
        {
            float seconds;
            if (!string.IsNullOrEmpty(header)
                && float.TryParse(header.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
            {
                return Mathf.Clamp(seconds, 0.5f, MaxRetryAfterSeconds);
            }
            return DefaultRetryAfterSeconds;
        }
    }
}
