using System;
using System.Collections;
using System.Collections.Generic;
using CodeStage.AntiCheat.ObscuredTypes;
using Playlio.Auth;
using UnityEngine;

namespace Playlio.Profiles
{
    /// <summary>
    /// Profiles stored on this device (encrypted ObscuredPrefs), one list per account id
    /// ("guest" for players who did not sign in). Used in mock mode and for guests.
    /// Replies have the same shape and error codes as the server, so the rest of the code
    /// cannot tell the difference.
    /// </summary>
    public sealed class MockProfileBackend : IProfileBackend
    {
        private const string StoreKey = "playlio.mock.profiles";

        [Serializable]
        private class AccountProfiles
        {
            public string accountId;
            public List<PlayerProfile> players = new List<PlayerProfile>();
        }

        [Serializable]
        private class ProfileStore
        {
            public List<AccountProfiles> accounts = new List<AccountProfiles>();
        }

        private readonly int maxProfiles;
        private readonly float delaySeconds;
        private ProfileStore cache;

        public MockProfileBackend(int maxProfiles, float delaySeconds)
        {
            this.maxProfiles = Mathf.Max(1, maxProfiles);
            this.delaySeconds = Mathf.Max(0f, delaySeconds);
        }

        /// <summary>Deletes every stored profile on this device (editor menu: Playlio > Profiles).</summary>
        public static void ResetAll()
        {
            ObscuredPrefs.DeleteKey(StoreKey);
            PlayerPrefs.Save();
        }

        public IEnumerator List(string accountId, Action<ApiResult> done)
        {
            yield return Wait();
            var reply = new PlayerProfileList { players = Account(accountId).players };
            done?.Invoke(Ok(JsonUtility.ToJson(reply)));
        }

        public IEnumerator Create(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            yield return Wait();
            AccountProfiles account = Account(accountId);

            if (account.players.Count >= maxProfiles)
            {
                done?.Invoke(Error(409, "profile_limit_reached", "You can have up to " + maxProfiles + " profiles."));
                yield break;
            }
            ApiResult? invalid = Validate(account, profile, null);
            if (invalid.HasValue)
            {
                done?.Invoke(invalid.Value);
                yield break;
            }

            PlayerProfile stored = profile.Copy();
            stored.id = Guid.NewGuid().ToString("N");
            stored.name = stored.name.Trim();
            stored.isActive = account.players.Count == 0;
            account.players.Add(stored);
            Save();
            done?.Invoke(Ok(JsonUtility.ToJson(new PlayerProfileEnvelope { player = stored })));
        }

        public IEnumerator Update(string accountId, PlayerProfile profile, Action<ApiResult> done)
        {
            yield return Wait();
            AccountProfiles account = Account(accountId);
            int index = IndexOf(account, profile != null ? profile.id : null);
            if (index < 0)
            {
                done?.Invoke(Error(404, "PROFILE_NOT_FOUND", "That profile no longer exists."));
                yield break;
            }
            ApiResult? invalid = Validate(account, profile, profile.id);
            if (invalid.HasValue)
            {
                done?.Invoke(invalid.Value);
                yield break;
            }

            PlayerProfile stored = profile.Copy();
            stored.name = stored.name.Trim();
            account.players[index] = stored;
            Save();
            done?.Invoke(Ok(JsonUtility.ToJson(new PlayerProfileEnvelope { player = stored })));
        }

        public IEnumerator Delete(string accountId, string profileId, Action<ApiResult> done)
        {
            yield return Wait();
            AccountProfiles account = Account(accountId);
            int index = IndexOf(account, profileId);
            if (index < 0)
            {
                done?.Invoke(Error(404, "PROFILE_NOT_FOUND", "That profile no longer exists."));
                yield break;
            }
            if (account.players.Count <= 1)
            {
                done?.Invoke(Error(409, "LAST_PROFILE", "The last profile can't be deleted."));
                yield break;
            }

            account.players.RemoveAt(index);
            Save();
            done?.Invoke(Ok("{\"success\":true}"));
        }

        public IEnumerator Activate(string accountId, string profileId, Action<ApiResult> done)
        {
            yield return Wait();
            AccountProfiles account = Account(accountId);
            if (IndexOf(account, profileId) < 0)
            {
                done?.Invoke(Error(404, "profile_not_found", "That profile no longer exists."));
                yield break;
            }
            foreach (PlayerProfile player in account.players)
                player.isActive = player.id == profileId;
            Save();
            done?.Invoke(Ok("{\"success\":true}"));
        }

        // ---------------- helpers ----------------

        private static ApiResult? Validate(AccountProfiles account, PlayerProfile profile, string ownId)
        {
            string name = profile != null && profile.name != null ? profile.name.Trim() : string.Empty;
            if (name.Length == 0)
                return Error(400, "NAME_REQUIRED", "Enter a profile name.");
            if (name.Length > ProfileColors.MaxNameLength)
                return Error(400, "NAME_TOO_LONG", "Names can have up to " + ProfileColors.MaxNameLength + " characters.");
            // Same rules as the server: age 4-120, gender from the fixed list (0 / "" = not set yet).
            if (profile.age != 0 && !ProfileGender.IsValidAge(profile.age))
                return Error(400, "validation_error", "Age must be between " + ProfileGender.MinAge + " and " + ProfileGender.MaxAge + ".");
            if (!string.IsNullOrEmpty(profile.gender) && !ProfileGender.IsValid(profile.gender))
                return Error(400, "validation_error", "Choose a gender from the list.");

            foreach (PlayerProfile other in account.players)
            {
                if (other.id != ownId && string.Equals(other.name, name, StringComparison.OrdinalIgnoreCase))
                    return Error(409, "NAME_TAKEN", "A profile with that name already exists.");
            }
            return null;
        }

        private static int IndexOf(AccountProfiles account, string id)
        {
            if (string.IsNullOrEmpty(id))
                return -1;
            for (int i = 0; i < account.players.Count; i++)
            {
                if (account.players[i].id == id)
                    return i;
            }
            return -1;
        }

        private AccountProfiles Account(string accountId)
        {
            string key = string.IsNullOrEmpty(accountId) ? "guest" : accountId;
            ProfileStore store = Load();
            foreach (AccountProfiles account in store.accounts)
            {
                if (account.accountId == key)
                    return account;
            }
            var created = new AccountProfiles { accountId = key };
            store.accounts.Add(created);
            return created;
        }

        private ProfileStore Load()
        {
            if (cache != null)
                return cache;

            cache = new ProfileStore();
            string json = ObscuredPrefs.HasKey(StoreKey) ? ObscuredPrefs.GetString(StoreKey, string.Empty) : string.Empty;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    ProfileStore loaded = JsonUtility.FromJson<ProfileStore>(json);
                    if (loaded != null && loaded.accounts != null)
                        cache = loaded;
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("[Playlio] Stored profiles were unreadable and have been reset.");
                }
            }
            return cache;
        }

        private void Save()
        {
            ObscuredPrefs.SetString(StoreKey, JsonUtility.ToJson(cache));
            PlayerPrefs.Save();
        }

        private object Wait()
        {
            return delaySeconds > 0f ? new WaitForSecondsRealtime(delaySeconds) : null;
        }

        private static ApiResult Ok(string body)
        {
            return new ApiResult { success = true, statusCode = 200, text = body };
        }

        private static ApiResult Error(long status, string code, string message)
        {
            return new ApiResult
            {
                success = false,
                statusCode = status,
                text = "{\"error\":\"" + code + "\",\"message\":\"" + message + "\"}",
                errorCode = code,
                errorMessage = message,
            };
        }
    }
}
