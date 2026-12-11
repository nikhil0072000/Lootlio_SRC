using System;
using System.Collections.Generic;
using Lootlio.Api;
using Playlio.Auth;
using UnityEngine;

namespace Playlio.Profiles
{
    /// <summary>
    /// The profiles of the current account and which one is playing ("Who's watching?").
    /// Lives on the persistent "PlaylioAuth" object. The screens only talk to this class.
    /// </summary>
    public sealed class PlaylioProfileService : MonoBehaviour
    {
        private const string LastProfileKeyPrefix = "playlio.profile.last.";

        /// <summary>The list changed (loaded, added, edited, deleted).</summary>
        public event Action ProfilesChanged;
        /// <summary>A profile was chosen to play.</summary>
        public event Action<PlayerProfile> ProfileSelected;

        private readonly List<PlayerProfile> profiles = new List<PlayerProfile>();
        private IProfileBackend backend;
        private string accountId;

        public IReadOnlyList<PlayerProfile> Profiles => profiles;
        public PlayerProfile CurrentProfile { get; private set; }
        /// <summary>Id of the profile playing now (scores, inventory and purchases belong to it), or null.</summary>
        public string CurrentProfileId => CurrentProfile != null ? CurrentProfile.id : null;
        public int MaxProfiles { get; private set; } = PlaylioAuthConfig.ProfileSettings.ServerMaxProfiles;
        public bool CanAdd => profiles.Count < MaxProfiles;
        public bool IsReady => backend != null;
        public string AccountId => accountId;

        /// <summary>Id of the profile chosen last time on this device for this account.</summary>
        public string LastSelectedId => PlayerPrefs.GetString(LastProfileKeyPrefix + accountId, string.Empty);

        /// <summary>Points the service at an account. Call Load next.</summary>
        public void UseAccount(string account, IProfileBackend profileBackend, int maxProfiles)
        {
            accountId = string.IsNullOrEmpty(account) ? "guest" : account;
            backend = profileBackend;
            MaxProfiles = Mathf.Max(1, maxProfiles);
            profiles.Clear();
            CurrentProfile = null;
        }

        /// <summary>Forgets the account and the chosen profile (sign-out).</summary>
        public void Clear()
        {
            backend = null;
            accountId = null;
            profiles.Clear();
            CurrentProfile = null;
            ProfilesChanged?.Invoke();
        }

        /// <summary>Loads the profiles; an account with none gets one named defaultName.</summary>
        public void Load(string defaultName, Action<bool, string> done)
        {
            if (backend == null)
            {
                done?.Invoke(false, "Profiles are not set up.");
                return;
            }

            StartCoroutine(backend.List(accountId, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(false, FriendlyError(result));
                    return;
                }

                PlayerProfileList list = Parse<PlayerProfileList>(result.text);
                profiles.Clear();
                if (list != null && list.players != null)
                    profiles.AddRange(list.players);
                if (list != null && list.maxProfiles > 0)
                    MaxProfiles = Mathf.Min(list.maxProfiles, PlaylioAuthConfig.ProfileSettings.ServerMaxProfiles);

                if (profiles.Count == 0)
                {
                    string first = string.IsNullOrWhiteSpace(defaultName) ? "Player" : defaultName.Trim();
                    if (first.Length > ProfileColors.MaxNameLength)
                        first = first.Substring(0, ProfileColors.MaxNameLength);
                    Add(first, 0, false, 0, string.Empty, done);   // age / gender can be set later in Edit
                    return;
                }

                ProfilesChanged?.Invoke();
                done?.Invoke(true, null);
            }));
        }

        /// <summary>Creates a profile. age 0 / gender "" = not set (only for the automatic first profile).</summary>
        public void Add(string name, int colorIndex, bool isKids, int age, string gender, Action<bool, string> done)
        {
            string error = CheckName(name) ?? CheckAgeGender(age, gender);
            if (error != null) { done?.Invoke(false, error); return; }
            if (!CanAdd) { done?.Invoke(false, "You can have up to " + MaxProfiles + " profiles."); return; }

            var profile = new PlayerProfile
            {
                name = name.Trim(),
                colorIndex = colorIndex,
                isKids = isKids,
                age = age,
                gender = gender ?? string.Empty,
                region = PlaylioAuth.Service != null ? PlaylioAuth.Service.UserCountry : null,
                isActive = profiles.Count == 0,
            };
            StartCoroutine(backend.Create(accountId, profile, result =>
            {
                PlayerProfile saved = result.success ? ParseOne(result.text) : null;
                if (saved == null)
                {
                    done?.Invoke(false, result.success ? "The server sent no profile back." : FriendlyError(result));
                    return;
                }
                profiles.Add(saved);
                ProfilesChanged?.Invoke();
                done?.Invoke(true, null);
            }));
        }

        /// <summary>Saves name, colour and Kids flag of an existing profile.</summary>
        public void Edit(PlayerProfile changed, Action<bool, string> done)
        {
            string error = changed == null ? "No profile selected." : CheckName(changed.name) ?? CheckAgeGender(changed.age, changed.gender);
            if (error != null) { done?.Invoke(false, error); return; }

            PlayerProfile request = changed.Copy();
            request.name = request.name.Trim();
            StartCoroutine(backend.Update(accountId, request, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(false, FriendlyError(result));
                    return;
                }
                PlayerProfile saved = ParseOne(result.text) ?? request;
                int index = profiles.FindIndex(p => p.id == saved.id);
                if (index >= 0)
                    profiles[index] = saved;
                if (CurrentProfile != null && CurrentProfile.id == saved.id)
                    CurrentProfile = saved;
                ProfilesChanged?.Invoke();
                done?.Invoke(true, null);
            }));
        }

        public void Remove(string profileId, Action<bool, string> done)
        {
            if (profiles.Count <= 1) { done?.Invoke(false, "The last profile can't be deleted."); return; }

            StartCoroutine(backend.Delete(accountId, profileId, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(false, FriendlyError(result));
                    return;
                }
                profiles.RemoveAll(p => p.id == profileId);
                if (CurrentProfile != null && CurrentProfile.id == profileId)
                    CurrentProfile = null;
                ProfilesChanged?.Invoke();
                done?.Invoke(true, null);
            }));
        }

        /// <summary>Chooses who is playing and remembers it for next launch.</summary>
        public void Select(PlayerProfile profile)
        {
            if (profile == null)
                return;
            CurrentProfile = profile;
            PlayerPrefs.SetString(LastProfileKeyPrefix + accountId, profile.id);
            PlayerPrefs.Save();
            Debug.Log("[Playlio] profile selected: " + profile.name + (profile.isKids ? " (Kids)" : string.Empty));
            if (!string.IsNullOrEmpty(profile.region))
                LootlioHttp.CountryHint = profile.region.ToUpperInvariant();

            // Tell the server, so scores, inventory and purchases belong to this profile.
            if (backend != null && !profile.isActive && !string.IsNullOrEmpty(profile.id))
            {
                StartCoroutine(backend.Activate(accountId, profile.id, result =>
                {
                    if (!result.success)
                        Debug.LogWarning("[Playlio] could not switch the active profile on the server: " + FriendlyError(result));
                    else
                        foreach (PlayerProfile p in profiles)
                            p.isActive = p.id == profile.id;
                }));
            }
            ProfileSelected?.Invoke(profile);
        }

        // ---------------- helpers ----------------

        private static string CheckName(string name)
        {
            string trimmed = name != null ? name.Trim() : string.Empty;
            if (trimmed.Length == 0)
                return "Enter a profile name.";
            if (trimmed.Length > ProfileColors.MaxNameLength)
                return "Names can have up to " + ProfileColors.MaxNameLength + " characters.";
            return null;
        }

        private static string CheckAgeGender(int age, string gender)
        {
            if (age != 0 && !ProfileGender.IsValidAge(age))
                return "Age must be between " + ProfileGender.MinAge + " and " + ProfileGender.MaxAge + ".";
            if (!string.IsNullOrEmpty(gender) && !ProfileGender.IsValid(gender))
                return "Choose a gender from the list.";
            return null;
        }

        private static PlayerProfile ParseOne(string json)
        {
            PlayerProfileEnvelope envelope = Parse<PlayerProfileEnvelope>(json);
            return envelope != null && envelope.player != null && !string.IsNullOrEmpty(envelope.player.id)
                ? envelope.player
                : null;
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                return null;
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static string FriendlyError(ApiResult result)
        {
            if (result.statusCode == 401)
                return "Your session expired. Please sign in again.";
            string code = result.errorCode;
            string message = result.errorMessage;
            if (code == null && message == null)
                LootlioApiError.TryParse(result.text, out code, out message);
            return LootlioApiError.Friendly(code, result.statusCode, message);
        }
    }
}
