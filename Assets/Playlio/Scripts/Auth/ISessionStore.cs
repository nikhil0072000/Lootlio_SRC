using CodeStage.AntiCheat.ObscuredTypes;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Keeps the signed-in session. The Lootlio API uses a Bearer token ("Authorization: Bearer &lt;token&gt;").
    /// The cookie methods remain only so an old Better Auth cookie from earlier builds can be detected and cleared.
    /// </summary>
    public interface ISessionStore
    {
        string ReadToken();
        void WriteToken(string token);
        string ReadCookie();
        void WriteCookie(string cookie);
        void Clear();
    }

    /// <summary>Development store: forgets the session when the app closes.</summary>
    public sealed class MemorySessionStore : ISessionStore
    {
        private string token;
        private string cookie;
        public string ReadToken() => token;
        public void WriteToken(string value) => token = value;
        public string ReadCookie() => cookie;
        public void WriteCookie(string value) => cookie = value;
        public void Clear() => token = cookie = null;
    }

    /// <summary>
    /// Keeps the session across app restarts, encrypted with Anti-Cheat Toolkit's ObscuredPrefs.
    /// Every instance shares one cache, so the HTTP helpers always see the latest token.
    /// Better than plain PlayerPrefs, but not OS-secure storage: replace with an
    /// Android Keystore / iOS Keychain store before release.
    /// </summary>
    public sealed class ObscuredPrefsSessionStore : ISessionStore
    {
        private const string TokenKey = "lootlio.session.token";
        private const string CookieKey = "playlio.session";

        private static string cachedToken;
        private static bool tokenLoaded;

        public string ReadToken()
        {
            if (!tokenLoaded)
            {
                cachedToken = ObscuredPrefs.HasKey(TokenKey) ? ObscuredPrefs.GetString(TokenKey, string.Empty) : string.Empty;
                tokenLoaded = true;
            }
            return string.IsNullOrEmpty(cachedToken) ? null : cachedToken;
        }

        public void WriteToken(string value)
        {
            cachedToken = value ?? string.Empty;
            tokenLoaded = true;
            ObscuredPrefs.SetString(TokenKey, cachedToken);
            PlayerPrefs.Save();
        }

        public string ReadCookie()
        {
            string cookie = ObscuredPrefs.HasKey(CookieKey) ? ObscuredPrefs.GetString(CookieKey, string.Empty) : string.Empty;
            return string.IsNullOrEmpty(cookie) ? null : cookie;
        }

        public void WriteCookie(string value)
        {
            ObscuredPrefs.SetString(CookieKey, value ?? string.Empty);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            cachedToken = string.Empty;
            tokenLoaded = true;
            ObscuredPrefs.DeleteKey(TokenKey);
            ObscuredPrefs.DeleteKey(CookieKey);
            PlayerPrefs.Save();
        }
    }
}
