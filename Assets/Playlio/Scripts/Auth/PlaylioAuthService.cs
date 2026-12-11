using System;
using Lootlio.Api;
using Playlio.Auth.Social;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Account state for the game: who is signed in, plus sign-up / sign-in (email, Google, Facebook) /
    /// password reset / sign-out / restore. Lives on the persistent "PlaylioAuth" object created by
    /// PlaylioAuth (bootstrap). Talks to the Lootlio API through an IAuthBackend (live or mock).
    /// </summary>
    public sealed class PlaylioAuthService : MonoBehaviour
    {
        public event Action SignedIn;
        public event Action SignedOut;

        private IAuthBackend api;
        private ISocialTokenProvider socialTokens;

        public bool IsSignedIn { get; private set; }
        public string UserId { get; private set; }
        public string UserName { get; private set; }
        public string UserEmail { get; private set; }
        /// <summary>Two-letter account country when the server sent one, else null.</summary>
        public string UserCountry { get; private set; }
        /// <summary>Sign-in methods from GET /api/v1/auth/providers (null until loaded).</summary>
        public ProvidersResponse Providers { get; private set; }
        public bool IsConfigured => api != null;
        public bool IsMock => api is MockAuthBackend;

        /// <summary>backend: PlaylioApiClient (live server) or MockAuthBackend (offline testing).</summary>
        public void Initialize(IAuthBackend backend)
        {
            api = backend;
            if (socialTokens == null)
            {
                PlaylioAuthConfig config = PlaylioAuth.Config;
                if (IsMock)
                {
                    float delay = config != null && config.mock != null ? config.mock.delaySeconds : 0.6f;
                    socialTokens = new MockSocialTokenProvider(true, delay);
                }
                else
                {
                    socialTokens = SocialTokenProviderFactory.CreateLive(config);
                }
            }
        }

        /// <summary>Plugs in the native Google / Facebook SDK adapter (replaces the mock token source).</summary>
        public void SetSocialTokenProvider(ISocialTokenProvider provider)
        {
            if (provider != null)
                socialTokens = provider;
        }

        /// <summary>
        /// Checks the saved token with the server (GET /api/auth/get-session). done(true) = signed in.
        /// Offline with a saved token counts as signed in, so the player is not asked again.
        /// </summary>
        public void RestoreSession(Action<bool> done)
        {
            if (api == null || !api.HasStoredSession)
            {
                done?.Invoke(false);
                return;
            }

            StartCoroutine(api.GetSession(result =>
            {
                if (result.success)
                {
                    LootlioPlayer user = ParsePlayer(result.text);
                    if (user != null)
                    {
                        SetSignedIn(user);
                        done?.Invoke(true);
                        return;
                    }
                    api.ClearSession();   // "null" body: the session expired
                    done?.Invoke(false);
                    return;
                }

                if (result.statusCode == 0)
                {
                    // no network: keep the saved session and let the player in
                    IsSignedIn = true;
                    done?.Invoke(true);
                    return;
                }

                api.ClearSession();
                done?.Invoke(false);
            }));
        }

        /// <summary>Loads which sign-in buttons to show (supported) and which work (social). Cached.</summary>
        public void LoadProviders(Action<ProvidersResponse> done)
        {
            if (Providers != null || api == null)
            {
                done?.Invoke(Providers);
                return;
            }
            StartCoroutine(api.GetProviders(result =>
            {
                ProvidersResponse providers = result.success ? LootlioJson.TryParse<ProvidersResponse>(result.text) : null;
                if (providers != null)
                    Providers = providers;
                done?.Invoke(Providers);
            }));
        }

        public void SignUp(string displayName, string email, string password, bool acceptedTerms, Action<bool, string> done)
        {
            if (api == null)
            {
                done?.Invoke(false, "Sign-in is not configured.");
                return;
            }
            if (!acceptedTerms)
            {
                done?.Invoke(false, "Please accept the terms to create an account.");
                return;
            }
            StartCoroutine(api.SignUpEmail(displayName, email, password, true, result => Finish(result, true, done)));
        }

        public void SignIn(string email, string password, Action<bool, string> done)
        {
            if (api == null)
            {
                done?.Invoke(false, "Sign-in is not configured.");
                return;
            }
            StartCoroutine(api.SignInEmail(email, password, result => Finish(result, false, done)));
        }

        /// <summary>
        /// Google / Facebook (native ID-token flow). isSignUp: true only from the Sign Up tab after the
        /// player accepted the terms; it lets the server create a new account.
        /// </summary>
        public void SignInWithProvider(string provider, bool isSignUp, Action<bool, string> done)
        {
            if (api == null || socialTokens == null)
            {
                done?.Invoke(false, "Sign-in is not configured.");
                return;
            }
            if (Providers != null && !Providers.IsConfigured(provider))
            {
                done?.Invoke(false, "This sign-in method is not available yet.");
                return;
            }

            StartCoroutine(socialTokens.GetIdToken(provider, (token, error) =>
            {
                if (string.IsNullOrEmpty(token))
                {
                    done?.Invoke(false, string.IsNullOrEmpty(error) ? "Sign-in was cancelled." : error);
                    return;
                }
                StartCoroutine(api.SignInSocial(provider, token, isSignUp, result => Finish(result, isSignUp, done)));
            }));
        }

        public void RequestPasswordReset(string email, Action<bool, string> done)
        {
            if (api == null)
            {
                done?.Invoke(false, "Sign-in is not configured.");
                return;
            }
            StartCoroutine(api.RequestPasswordReset(email, result =>
            {
                if (result.success)
                    done?.Invoke(true, "If that email has an account, a reset link is on its way.");
                else
                    done?.Invoke(false, FriendlyError(result));
            }));
        }

        public void SignOut(Action done)
        {
            if (api == null)
            {
                done?.Invoke();
                return;
            }
            StartCoroutine(api.SignOut(_ =>
            {
                api.ClearSession();   // local sign-out even if the server call failed
                IsSignedIn = false;
                UserId = UserName = UserEmail = UserCountry = null;
                SignedOut?.Invoke();
                done?.Invoke();
            }));
        }

        private void Finish(ApiResult result, bool isSignUp, Action<bool, string> done)
        {
            if (!result.success)
            {
                done?.Invoke(false, FriendlyError(result));
                return;
            }

            AuthResponse reply = LootlioJson.TryParse<AuthResponse>(result.text);
            if (reply != null && reply.verificationRequired)
            {
                done?.Invoke(false, "Almost done! Open the link we emailed you, then sign in.");
                return;
            }

            if (!api.HasStoredSession)
                Debug.LogWarning("[Playlio] Signed in, but the server sent no session token; the player will be asked again next launch.");

            SetSignedIn(ParsePlayer(result.text) ?? new LootlioPlayer());
            done?.Invoke(true, isSignUp ? "Account created. You're signed in." : "Signed in successfully.");
        }

        private void SetSignedIn(LootlioPlayer user)
        {
            IsSignedIn = true;
            UserId = user.id;
            UserName = !string.IsNullOrEmpty(user.displayName) ? user.displayName : user.name;
            UserEmail = user.email;
            UserCountry = string.IsNullOrEmpty(user.country) ? null : user.country.ToUpperInvariant();
            if (UserCountry != null)
                LootlioHttp.CountryHint = UserCountry;
            SignedIn?.Invoke();
        }

        /// <summary>Reads { player } (Lootlio) or { user } (get-session). Null when there is no user.</summary>
        private static LootlioPlayer ParsePlayer(string json)
        {
            AuthResponse reply = LootlioJson.TryParse<AuthResponse>(json);
            if (reply == null)
                return null;
            LootlioPlayer player = reply.player ?? reply.user;
            return player != null && !string.IsNullOrEmpty(player.id) ? player : null;
        }

        private static string FriendlyError(ApiResult result)
        {
            return LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage);
        }
    }
}
