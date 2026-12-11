using System;
using System.Collections;
using Lootlio.Api;
using Newtonsoft.Json.Linq;
using Playlio.Auth;
using UnityEngine.Networking;

namespace Playlio.Profiles
{
    /// <summary>
    /// Profiles on the real Lootlio server (Bearer token), routes from auth_config.json "profiles":
    ///   GET    /api/v1/player/profiles          -> { userId, maxProfiles, activeProfileId, profiles[] }
    ///   POST   /api/v1/player/profiles          { displayName, username, age, gender, avatarUrl, region, setActive }
    ///   PATCH  /api/v1/player/profiles/{id}     edit, or { "isActive": true } to switch
    ///   DELETE /api/v1/player/profiles/{id}
    /// Replies are converted to the internal { players } / { player } shape the service reads.
    /// </summary>
    public sealed class PlaylioProfileApiClient : IProfileBackend
    {
        private readonly PlaylioAuthConfig.ProfileSettings routes;

        public PlaylioProfileApiClient(PlaylioAuthConfig config, ISessionStore store)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            routes = config.profiles ?? new PlaylioAuthConfig.ProfileSettings();
        }

        public IEnumerator List(string accountId, Action<ApiResult> done)
        {
            yield return LootlioHttp.Send("GET", routes.list, null, true, result => done?.Invoke(ConvertList(result)));
        }

        public IEnumerator Create(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            var body = new CreateProfileRequest
            {
                displayName = profile.name,
                username = string.IsNullOrEmpty(profile.username) ? null : profile.username,
                age = profile.age > 0 ? profile.age : (int?)null,
                gender = string.IsNullOrEmpty(profile.gender) ? null : profile.gender,
                avatarUrl = string.IsNullOrEmpty(profile.avatarUrl) ? null : profile.avatarUrl,
                region = string.IsNullOrEmpty(profile.region) ? null : profile.region,
                setActive = profile.isActive,
            };
            yield return LootlioHttp.Send("POST", routes.create, LootlioJson.ToJson(body), true,
                result => done?.Invoke(ConvertOne(result, profile)));
        }

        public IEnumerator Update(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            var body = new UpdateProfileRequest
            {
                displayName = profile.name,
                username = string.IsNullOrEmpty(profile.username) ? null : profile.username,
                age = profile.age > 0 ? profile.age : (int?)null,
                gender = string.IsNullOrEmpty(profile.gender) ? null : profile.gender,
                avatarUrl = string.IsNullOrEmpty(profile.avatarUrl) ? null : profile.avatarUrl,
                region = string.IsNullOrEmpty(profile.region) ? null : profile.region,
            };
            yield return LootlioHttp.Send("PATCH", WithId(routes.update, profile.id), LootlioJson.ToJson(body), true,
                result => done?.Invoke(ConvertOne(result, profile)));
        }

        public IEnumerator Delete(string accountId, string profileId, Action<ApiResult> done)
        {
            yield return LootlioHttp.Send("DELETE", WithId(routes.remove, profileId), null, true, done);
        }

        public IEnumerator Activate(string accountId, string profileId, Action<ApiResult> done)
        {
            string body = LootlioJson.ToJson(new UpdateProfileRequest { isActive = true });
            yield return LootlioHttp.Send("PATCH", WithId(routes.update, profileId), body, true, done);
        }

        private static string WithId(string route, string id)
        {
            return route.Replace("{id}", UnityWebRequest.EscapeURL(id ?? string.Empty));
        }

        // ---------------- server JSON -> internal shape ----------------

        private static ApiResult ConvertList(ApiResult result)
        {
            if (!result.success)
                return result;

            ProfileListResponse reply = LootlioJson.TryParse<ProfileListResponse>(result.text);
            var list = new PlayerProfileList();
            if (reply != null)
            {
                list.activeProfileId = reply.activeProfileId;
                list.maxProfiles = reply.maxProfiles;
                if (reply.profiles != null)
                {
                    for (int i = 0; i < reply.profiles.Count; i++)
                    {
                        PlayerProfile profile = FromDto(reply.profiles[i], null);
                        profile.colorIndex = i % ProfileColors.Count;
                        if (!string.IsNullOrEmpty(reply.activeProfileId))
                            profile.isActive = profile.id == reply.activeProfileId;
                        list.players.Add(profile);
                    }
                }
            }
            result.text = LootlioJson.ToJson(list);
            return result;
        }

        /// <summary>Reads { profile }, { player } or the bare profile object.</summary>
        private static ApiResult ConvertOne(ApiResult result, PlayerProfile sent)
        {
            if (!result.success)
                return result;

            ProfileDto dto = null;
            try
            {
                JToken root = JToken.Parse(result.text ?? "{}");
                JToken node = root.Type == JTokenType.Object ? (root["profile"] ?? root["player"] ?? root["data"] ?? root) : null;
                dto = node != null ? node.ToObject<ProfileDto>(Newtonsoft.Json.JsonSerializer.Create(LootlioJson.Settings)) : null;
            }
            catch (Exception)
            {
                dto = null;
            }

            PlayerProfile saved = dto != null && !string.IsNullOrEmpty(dto.id) ? FromDto(dto, sent) : null;
            result.text = saved != null ? LootlioJson.ToJson(new PlayerProfileEnvelope { player = saved }) : "{}";
            return result;
        }

        private static PlayerProfile FromDto(ProfileDto dto, PlayerProfile local)
        {
            return new PlayerProfile
            {
                id = dto.id,
                name = dto.displayName,
                username = dto.username,
                age = dto.age,
                gender = dto.gender,
                avatarUrl = dto.avatarUrl,
                region = dto.region,
                isActive = dto.isActive,
                colorIndex = local != null ? local.colorIndex : 0,
                isKids = local != null ? local.isKids : dto.age > 0 && dto.age < 13,
            };
        }
    }
}
