using System;
using System.Collections;
using System.Text;
using Playlio.Auth;
using UnityEngine;
using UnityEngine.Networking;

namespace Playlio.Profiles
{
    /// <summary>
    /// Profiles on the real server, using the routes in auth_config.json "profiles"
    /// (defaults: GET/POST /api/mobile/players, PATCH/DELETE /api/mobile/players/{id}).
    /// The signed-in account comes from the session cookie, so accountId is not sent.
    /// The cookie is never logged.
    /// </summary>
    public sealed class PlaylioProfileApiClient : IProfileBackend
    {
        private const int TimeoutSeconds = 15;

        private readonly string apiBaseUrl;
        private readonly string origin;
        private readonly PlaylioAuthConfig.ProfileSettings routes;
        private readonly ISessionStore sessionStore;

        public PlaylioProfileApiClient(PlaylioAuthConfig config, ISessionStore store)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            sessionStore = store ?? throw new ArgumentNullException(nameof(store));
            apiBaseUrl = config.apiBaseUrl;
            origin = config.origin;
            routes = config.profiles ?? new PlaylioAuthConfig.ProfileSettings();
        }

        public IEnumerator List(string accountId, Action<ApiResult> done)
        {
            yield return Send("GET", routes.list, null, done);
        }

        public IEnumerator Create(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            yield return Send("POST", routes.create, JsonUtility.ToJson(profile), done);
        }

        public IEnumerator Update(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            yield return Send("PATCH", WithId(routes.update, profile.id), JsonUtility.ToJson(profile), done);
        }

        public IEnumerator Delete(string accountId, string profileId, Action<ApiResult> done)
        {
            yield return Send("DELETE", WithId(routes.remove, profileId), null, done);
        }

        private static string WithId(string route, string id)
        {
            return route.Replace("{id}", UnityWebRequest.EscapeURL(id ?? string.Empty));
        }

        private IEnumerator Send(string method, string path, string json, Action<ApiResult> done)
        {
            using (var request = new UnityWebRequest(apiBaseUrl + path, method))
            {
                if (json != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }

                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = TimeoutSeconds;
                request.SetRequestHeader("Accept", "application/json");
                if (!string.IsNullOrEmpty(origin))
                    request.SetRequestHeader("Origin", origin);

                string cookie = sessionStore.ReadCookie();
                if (!string.IsNullOrEmpty(cookie))
                    request.SetRequestHeader("Cookie", cookie);

                yield return request.SendWebRequest();

                bool ok = request.result == UnityWebRequest.Result.Success;
                string body = request.downloadHandler != null ? request.downloadHandler.text : null;
                done?.Invoke(new ApiResult
                {
                    success = ok,
                    statusCode = request.responseCode,
                    text = ok || !string.IsNullOrWhiteSpace(body) ? body : request.error,
                });
            }
        }
    }
}
