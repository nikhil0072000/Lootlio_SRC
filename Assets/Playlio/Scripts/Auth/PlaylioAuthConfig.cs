using System;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Auth + API settings read from Assets/Resources/Playlio/auth_config.json.
    /// mode: "mock" = offline fake server for testing, "live" = the real Lootlio server.
    /// environment: "local" (http://localhost:3000, Editor / iOS simulator), "emulator"
    ///   (http://10.0.2.2:3000, Android emulator), "production" (https://vybelio.com) or "custom".
    /// apiBaseUrl: when set, it overrides environment (e.g. a LAN IP or tunnel URL for a phone).
    /// endpoints / profiles: the server routes; change them only if the API moves.
    /// The same base URL is used by every Lootlio feature (profiles, location, shop, scores...).
    /// </summary>
    [Serializable]
    public sealed class PlaylioAuthConfig
    {
        public const string ResourcePath = "Playlio/auth_config";
        public const string ModeMock = "mock";
        public const string ModeLive = "live";

        public const string EnvLocal = "local";
        public const string EnvEmulator = "emulator";
        public const string EnvProduction = "production";
        public const string EnvCustom = "custom";

        public const string LocalUrl = "http://localhost:3000";
        public const string EmulatorUrl = "http://10.0.2.2:3000";
        public const string ProductionUrl = "https://vybelio.com";

        [Serializable]
        public sealed class Endpoints
        {
            public const string DefaultSignUp = "/api/v1/auth/sign-up";
            public const string DefaultSignIn = "/api/v1/auth/sign-in";
            public const string DefaultSession = "/api/auth/get-session";
            public const string DefaultSignOut = "/api/auth/sign-out";
            public const string DefaultProviders = "/api/v1/auth/providers";
            public const string DefaultSocial = "/api/auth/sign-in/social";
            public const string DefaultPasswordReset = "/api/auth/request-password-reset";
            public const string DefaultPasswordResetRedirect = "https://vybelio.com/reset-password";

            public string signUp = DefaultSignUp;
            public string signIn = DefaultSignIn;
            public string session = DefaultSession;
            public string signOut = DefaultSignOut;
            public string providers = DefaultProviders;
            public string social = DefaultSocial;
            public string passwordReset = DefaultPasswordReset;
            public string passwordResetRedirect = DefaultPasswordResetRedirect;

            internal void ApplyDefaults()
            {
                signUp = CleanPath(signUp, DefaultSignUp);
                signIn = CleanPath(signIn, DefaultSignIn);
                session = CleanPath(session, DefaultSession);
                signOut = CleanPath(signOut, DefaultSignOut);
                providers = CleanPath(providers, DefaultProviders);
                social = CleanPath(social, DefaultSocial);
                passwordReset = CleanPath(passwordReset, DefaultPasswordReset);
                if (string.IsNullOrWhiteSpace(passwordResetRedirect))
                    passwordResetRedirect = DefaultPasswordResetRedirect;
            }

            internal static string CleanPath(string value, string fallback)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return fallback;
                value = value.Trim();
                return value.StartsWith("/", StringComparison.Ordinal) ? value : "/" + value;
            }
        }

        [Serializable]
        public sealed class MockSettings
        {
            public float delaySeconds = 0.6f;
            public bool simulateOffline;
        }

        /// <summary>
        /// Multiple profiles per account ("Who's watching?"). The routes use "{id}" for the profile id.
        /// In mock mode profiles live on the device; in live mode they use these server routes.
        /// </summary>
        [Serializable]
        public sealed class ProfileSettings
        {
            public const int ServerMaxProfiles = 6;
            public const string DefaultList = "/api/v1/player/profiles";
            public const string DefaultCreate = "/api/v1/player/profiles";
            public const string DefaultUpdate = "/api/v1/player/profiles/{id}";
            public const string DefaultRemove = "/api/v1/player/profiles/{id}";

            public bool enabled = true;
            public int maxProfiles = ServerMaxProfiles;
            public bool showPickerOnLaunch = true;
            public string list = DefaultList;
            public string create = DefaultCreate;
            public string update = DefaultUpdate;
            public string remove = DefaultRemove;

            internal void ApplyDefaults()
            {
                maxProfiles = Mathf.Clamp(maxProfiles, 1, ServerMaxProfiles);
                list = Endpoints.CleanPath(list, DefaultList);
                create = Endpoints.CleanPath(create, DefaultCreate);
                update = Endpoints.CleanPath(update, DefaultUpdate);
                remove = Endpoints.CleanPath(remove, DefaultRemove);
            }
        }

        /// <summary>
        /// Native Google sign-in client IDs (console.cloud.google.com > APIs &amp; Services > Credentials).
        /// googleWebClientId: the "Web application" client = the server's GOOGLE_CLIENT_ID (the ID token audience).
        /// googleIosClientId: the "iOS" client for the iPhone bundle ID (iOS builds only).
        /// </summary>
        [Serializable]
        public sealed class SocialSettings
        {
            public string googleWebClientId = string.Empty;
            public string googleIosClientId = string.Empty;

            public bool HasGoogleClient => !string.IsNullOrWhiteSpace(googleWebClientId);

            internal void ApplyDefaults()
            {
                googleWebClientId = (googleWebClientId ?? string.Empty).Trim();
                googleIosClientId = (googleIosClientId ?? string.Empty).Trim();
            }
        }

        public string mode = ModeMock;
        public string environment = EnvLocal;
        public string apiBaseUrl = string.Empty;
        public string origin = string.Empty;
        public bool showOnLaunch = true;
        public Endpoints endpoints = new Endpoints();
        public MockSettings mock = new MockSettings();
        public ProfileSettings profiles = new ProfileSettings();
        public SocialSettings social = new SocialSettings();

        public bool IsMock => !string.Equals(mode, ModeLive, StringComparison.OrdinalIgnoreCase);
        public bool HasServer => !string.IsNullOrWhiteSpace(apiBaseUrl);

        /// <summary>The server address for an environment name ("" for custom / unknown).</summary>
        public static string UrlForEnvironment(string env)
        {
            switch ((env ?? string.Empty).Trim().ToLowerInvariant())
            {
                case EnvLocal: return LocalUrl;
                case EnvEmulator: return EmulatorUrl;
                case EnvProduction: return ProductionUrl;
                default: return string.Empty;
            }
        }

        public static PlaylioAuthConfig Load()
        {
            var config = new PlaylioAuthConfig();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                Debug.LogWarning("[Playlio] Resources/Playlio/auth_config.json not found - using mock mode defaults.");
            }
            else
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(asset.text, config);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Playlio] auth_config.json could not be read: " + ex.Message);
                }
            }

            config.Normalize();
            return config;
        }

        /// <summary>Applies defaults and resolves apiBaseUrl from environment (public for the Editor validator).</summary>
        public void Normalize()
        {
            mode = (mode ?? ModeMock).Trim().ToLowerInvariant();
            environment = (environment ?? EnvLocal).Trim().ToLowerInvariant();
            apiBaseUrl = (apiBaseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (string.IsNullOrEmpty(apiBaseUrl))
                apiBaseUrl = UrlForEnvironment(environment);
            origin = (origin ?? string.Empty).Trim().TrimEnd('/');
            if (endpoints == null)
                endpoints = new Endpoints();
            endpoints.ApplyDefaults();
            if (mock == null)
                mock = new MockSettings();
            if (profiles == null)
                profiles = new ProfileSettings();
            profiles.ApplyDefaults();
            if (social == null)
                social = new SocialSettings();
            social.ApplyDefaults();

#if !UNITY_EDITOR
            if (!IsMock && apiBaseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                Debug.LogWarning("[Playlio] apiBaseUrl uses http:// in a device build - Android/iOS block it. "
                    + "Use \"environment\": \"production\" (https://vybelio.com) for release builds.");
#endif
        }
    }
}
