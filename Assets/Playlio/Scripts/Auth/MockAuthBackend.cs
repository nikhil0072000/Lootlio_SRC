using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using CodeStage.AntiCheat.ObscuredTypes;
using Lootlio.Api;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Offline fake of the Lootlio auth endpoints, for testing without a server.
    /// Accounts live only on this device (encrypted ObscuredPrefs). Replies use the same JSON shapes
    /// and error codes as the real API ({ token, player } / { error, message }), so the rest of the
    /// code cannot tell the difference. Providers: Google is "configured", Facebook is listed but not
    /// configured, so the disabled-button state can be seen. NOT for release: set "mode": "live".
    /// </summary>
    public sealed class MockAuthBackend : IAuthBackend
    {
        private const string AccountsKey = "playlio.mock.accounts";
        private const string TokenPrefix = "mock_session_";
        private const int MinPasswordLength = 8;
        private const int MaxPasswordLength = 128;

        [Serializable]
        private class MockAccount
        {
            public string id;
            public string name;
            public string email;
            public string provider;   // "" for email accounts
            public string salt;
            public string passwordHash;
        }

        [Serializable]
        private class MockAccountList
        {
            public List<MockAccount> accounts = new List<MockAccount>();
        }

        private readonly ISessionStore sessionStore;
        private readonly float delaySeconds;
        private readonly bool simulateOffline;
        private MockAccountList cache;

        public MockAuthBackend(PlaylioAuthConfig config, ISessionStore store)
        {
            sessionStore = store ?? throw new ArgumentNullException(nameof(store));
            PlaylioAuthConfig.MockSettings mock = config != null ? config.mock : null;
            delaySeconds = mock != null ? Mathf.Max(0f, mock.delaySeconds) : 0.6f;
            simulateOffline = mock != null && mock.simulateOffline;
        }

        public bool HasStoredSession => !string.IsNullOrEmpty(sessionStore.ReadToken());

        public void ClearSession() => sessionStore.Clear();

        /// <summary>Deletes every mock account and the saved session (editor menu: Playlio > Auth).</summary>
        public static void ResetAll()
        {
            ObscuredPrefs.DeleteKey(AccountsKey);
            new ObscuredPrefsSessionStore().Clear();
            PlayerPrefs.Save();
        }

        public IEnumerator GetProviders(Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }
            done?.Invoke(Ok("{\"supported\":[\"google\",\"facebook\"],\"social\":[\"google\"]}"));
        }

        public IEnumerator SignUpEmail(string displayName, string email, string password, bool acceptedTerms, Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }

            email = Normalize(email);
            if (!acceptedTerms)
            {
                done?.Invoke(Error(400, "validation_error", "You must accept the terms."));
                yield break;
            }
            if (string.IsNullOrEmpty(email) || email.IndexOf('@') <= 0)
            {
                done?.Invoke(Error(400, "validation_error", "Enter a valid email address."));
                yield break;
            }
            if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            {
                done?.Invoke(Error(400, "validation_error", "Password must be 8 to 128 characters."));
                yield break;
            }

            MockAccountList list = Load();
            if (FindByEmail(list, email) != null)
            {
                done?.Invoke(Error(409, "email_in_use", "Email already in use."));
                yield break;
            }

            MockAccount account = NewAccount(string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim(), email, string.Empty);
            account.salt = Guid.NewGuid().ToString("N");
            account.passwordHash = Hash(account.salt, password);
            list.accounts.Add(account);
            Save(list);

            done?.Invoke(SignedIn(account));
        }

        public IEnumerator SignInEmail(string email, string password, Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }

            MockAccount account = FindByEmail(Load(), Normalize(email));
            if (account == null || string.IsNullOrEmpty(account.passwordHash) || password == null
                || account.passwordHash != Hash(account.salt, password))
            {
                done?.Invoke(Error(401, "invalid_credentials", "Invalid email or password."));
                yield break;
            }

            done?.Invoke(SignedIn(account));
        }

        public IEnumerator SignInSocial(string provider, string idToken, bool requestSignUp, Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }

            if (provider != SocialProviders.Google)
            {
                done?.Invoke(Error(400, "provider_not_configured", "This sign-in method is not configured yet."));
                yield break;
            }
            if (string.IsNullOrEmpty(idToken))
            {
                done?.Invoke(Error(400, "validation_error", "Missing provider token."));
                yield break;
            }

            MockAccountList list = Load();
            MockAccount account = null;
            foreach (MockAccount candidate in list.accounts)
            {
                if (candidate.provider == provider)
                {
                    account = candidate;
                    break;
                }
            }

            if (account == null)
            {
                if (!requestSignUp)
                {
                    done?.Invoke(Error(403, "signup_disabled", "No account for this Google user. Sign up first."));
                    yield break;
                }
                account = NewAccount("Google Player", "google.player@example.com", provider);
                list.accounts.Add(account);
                Save(list);
            }

            done?.Invoke(SignedIn(account));
        }

        public IEnumerator RequestPasswordReset(string email, Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }
            done?.Invoke(Ok("{\"status\":true}"));   // never reveals whether the email exists
        }

        public IEnumerator GetSession(Action<ApiResult> done)
        {
            yield return Wait();
            if (simulateOffline) { done?.Invoke(Offline()); yield break; }

            MockAccount account = SessionAccount();
            done?.Invoke(account != null
                ? Ok("{\"user\":" + LootlioJson.ToJson(ToPlayer(account)) + "}")
                : Ok("null"));
        }

        public IEnumerator SignOut(Action<ApiResult> done)
        {
            yield return Wait();
            sessionStore.Clear();
            done?.Invoke(simulateOffline ? Offline() : Ok("{\"success\":true}"));
        }

        // ---------------- helpers ----------------

        private ApiResult SignedIn(MockAccount account)
        {
            string token = TokenPrefix + account.id;
            sessionStore.WriteToken(token);
            var reply = new AuthResponse { token = token, player = ToPlayer(account) };
            return Ok(LootlioJson.ToJson(reply));
        }

        private static LootlioPlayer ToPlayer(MockAccount account)
        {
            return new LootlioPlayer { id = account.id, displayName = account.name, email = account.email, country = "IN" };
        }

        private static MockAccount NewAccount(string name, string email, string provider)
        {
            return new MockAccount
            {
                id = Guid.NewGuid().ToString(),
                name = name,
                email = email,
                provider = provider,
                salt = string.Empty,
                passwordHash = string.Empty,
            };
        }

        private object Wait()
        {
            return delaySeconds > 0f ? new WaitForSecondsRealtime(delaySeconds) : null;
        }

        private MockAccount SessionAccount()
        {
            string token = sessionStore.ReadToken();
            if (string.IsNullOrEmpty(token) || !token.StartsWith(TokenPrefix, StringComparison.Ordinal))
                return null;
            string id = token.Substring(TokenPrefix.Length);
            foreach (MockAccount account in Load().accounts)
            {
                if (account.id == id)
                    return account;
            }
            return null;
        }

        private static MockAccount FindByEmail(MockAccountList list, string email)
        {
            foreach (MockAccount account in list.accounts)
            {
                if (account.email == email && string.IsNullOrEmpty(account.provider))
                    return account;
            }
            return null;
        }

        private MockAccountList Load()
        {
            if (cache != null)
                return cache;

            cache = new MockAccountList();
            string json = ObscuredPrefs.HasKey(AccountsKey) ? ObscuredPrefs.GetString(AccountsKey, string.Empty) : string.Empty;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    MockAccountList loaded = JsonUtility.FromJson<MockAccountList>(json);
                    if (loaded != null && loaded.accounts != null)
                        cache = loaded;
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("[Playlio] Mock accounts were unreadable and have been reset.");
                }
            }
            return cache;
        }

        private void Save(MockAccountList list)
        {
            cache = list;
            ObscuredPrefs.SetString(AccountsKey, JsonUtility.ToJson(list));
            PlayerPrefs.Save();
        }

        private static string Normalize(string email)
        {
            return (email ?? string.Empty).Trim().ToLowerInvariant();
        }

        private static string Hash(string salt, string password)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(salt + ":" + password));
                var builder = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                    builder.Append(b.ToString("x2"));
                return builder.ToString();
            }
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

        private static ApiResult Offline()
        {
            return new ApiResult { success = false, statusCode = 0, text = "Cannot connect to destination host (mock offline)" };
        }
    }
}
