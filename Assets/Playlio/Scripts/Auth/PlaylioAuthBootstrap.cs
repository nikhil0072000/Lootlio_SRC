using Playlio.Profiles;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Starts account sign-in automatically when the game launches (no scene setup needed):
    /// creates one persistent "PlaylioAuth" object, picks the backend from auth_config.json
    /// ("mode": "mock" = offline fake for testing, "live" = real Better Auth server),
    /// restores a saved session silently, and shows the Sign In / Sign Up screen when nobody is signed in.
    /// After sign-in (or "Play as guest") the "Who's watching?" profile picker opens.
    /// Other features use PlaylioAuth.Service (IsSignedIn, UserName, SignOut, events)
    /// and PlaylioProfiles.Service (CurrentProfile, ProfileSelected).
    /// </summary>
    public static class PlaylioAuth
    {
        public static PlaylioAuthService Service { get; private set; }
        public static PlaylioAuthConfig Config { get; private set; }

        private static Transform root;
        private static ISessionStore sessionStore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Service != null)
                return;

            Config = PlaylioAuthConfig.Load();

            var go = new GameObject("PlaylioAuth");
            Object.DontDestroyOnLoad(go);
            root = go.transform;

            Service = go.AddComponent<PlaylioAuthService>();
            sessionStore = new ObscuredPrefsSessionStore();
            PlaylioProfiles.Setup(go, Config, sessionStore);

            IAuthBackend backend = CreateBackend(Config, sessionStore);
            if (backend == null)
            {
                PlaylioProfiles.OpenAfterSignIn();   // sign-in is off: guest profiles only
                return;
            }

            Service.Initialize(backend);
            Service.RestoreSession(signedIn =>
            {
                if (signedIn || !Config.showOnLaunch)
                    PlaylioProfiles.OpenAfterSignIn();
                else
                    ShowSignInScreen();
            });
        }

        private static IAuthBackend CreateBackend(PlaylioAuthConfig config, ISessionStore store)
        {
            if (config.IsMock)
            {
                Debug.Log("[Playlio] Auth is in MOCK mode (no server). "
                    + "Set \"mode\": \"live\" in Assets/Resources/Playlio/auth_config.json before release.");
                return new MockAuthBackend(config, store);
            }

            if (!config.HasServer)
            {
                Debug.LogWarning("[Playlio] auth_config.json apiBaseUrl is empty - sign-in is turned off. "
                    + "Set it in Assets/Resources/Playlio/auth_config.json, or use \"mode\": \"mock\" to test.");
                return null;
            }

            return new PlaylioApiClient(config, store);
        }

        /// <summary>
        /// Opens the Sign In / Sign Up screen (e.g. from a Settings button). Null if sign-in is off.
        /// When it closes (signed in, or "Play as guest") the profile picker opens.
        /// </summary>
        public static PlaylioAuthScreen ShowSignInScreen()
        {
            if (Service == null || root == null || !Service.IsConfigured)
                return null;
            PlaylioAuthScreen screen = PlaylioAuthScreen.Show(root, Service);
            if (screen == null)
            {
                PlaylioProfiles.OpenAfterSignIn();   // prefab missing: the player can still play as guest
                return null;
            }
            screen.Closed += PlaylioProfiles.OpenAfterSignIn;
            return screen;
        }

        /// <summary>Signs out, forgets the chosen profile and, when the screen is enabled, shows it again.</summary>
        public static void SignOut()
        {
            if (Service == null || !Service.IsConfigured)
                return;
            PlaylioProfiles.Clear();
            Service.SignOut(() =>
            {
                if (Config != null && Config.showOnLaunch)
                    ShowSignInScreen();
                else
                    PlaylioProfiles.OpenAfterSignIn();
            });
        }
    }

    /// <summary>
    /// Multiple profiles per account, like Netflix / JioHotstar. Use PlaylioProfiles.Service.CurrentProfile
    /// to know who is playing, and PlaylioProfiles.ShowPicker() for a "Switch profile" button.
    /// Signed-in accounts in live mode keep their profiles on the server; mock mode and guests keep them on this device.
    /// </summary>
    public static class PlaylioProfiles
    {
        public static PlaylioProfileService Service { get; private set; }

        private static Transform root;
        private static PlaylioAuthConfig config;
        private static ISessionStore sessionStore;
        private static ProfilePickerScreen picker;

        public static bool Enabled => Service != null && config != null && config.profiles.enabled;

        internal static void Setup(GameObject host, PlaylioAuthConfig authConfig, ISessionStore store)
        {
            root = host.transform;
            config = authConfig;
            sessionStore = store;
            Service = host.AddComponent<PlaylioProfileService>();
        }

        /// <summary>Called once the player is signed in or chose "Play as guest".</summary>
        public static void OpenAfterSignIn()
        {
            if (!Enabled)
                return;

            UseCurrentAccount();
            if (config.profiles.showPickerOnLaunch)
            {
                ShowPicker();
                return;
            }

            // no picker: quietly continue with the last chosen (or first) profile
            Service.Load(DefaultName(), (ok, message) =>
            {
                if (!ok)
                {
                    Debug.LogWarning("[Playlio] profiles could not be loaded: " + message);
                    return;
                }
                PlayerProfile last = null;
                string lastId = Service.LastSelectedId;
                foreach (PlayerProfile profile in Service.Profiles)
                {
                    if (profile.id == lastId)
                        last = profile;
                }
                Service.Select(last ?? Service.Profiles[0]);
            });
        }

        /// <summary>Opens "Who's watching?" (e.g. from a Settings "Switch profile" button).</summary>
        public static ProfilePickerScreen ShowPicker()
        {
            if (!Enabled || root == null)
                return null;
            if (picker != null)
                return picker;
            if (!Service.IsReady)
                UseCurrentAccount();

            picker = ProfilePickerScreen.Show(root, Service, DefaultName());
            picker.Closed += () => picker = null;
            return picker;
        }

        /// <summary>Forgets the account's profiles and closes the picker (sign-out).</summary>
        public static void Clear()
        {
            if (picker != null)
            {
                Object.Destroy(picker.gameObject);
                picker = null;
            }
            if (Service != null)
                Service.Clear();
        }

        private static void UseCurrentAccount()
        {
            PlaylioAuthService auth = PlaylioAuth.Service;
            bool signedIn = auth != null && auth.IsSignedIn;
            // live server only for a known signed-in user; guests, mock mode and offline restores stay on the device
            bool live = signedIn && !config.IsMock && config.HasServer && !string.IsNullOrEmpty(auth.UserId);

            IProfileBackend backend = live
                ? (IProfileBackend)new PlaylioProfileApiClient(config, sessionStore)
                : new MockProfileBackend(config.profiles.maxProfiles, config.IsMock ? config.mock.delaySeconds : 0f);

            string account = signedIn ? (string.IsNullOrEmpty(auth.UserId) ? "signed-in" : auth.UserId) : "guest";
            Service.UseAccount(account, backend, config.profiles.maxProfiles);
        }

        private static string DefaultName()
        {
            PlaylioAuthService auth = PlaylioAuth.Service;
            if (auth != null && auth.IsSignedIn)
                return string.IsNullOrEmpty(auth.UserName) ? "Player" : auth.UserName;
            return "Guest";
        }
    }
}
