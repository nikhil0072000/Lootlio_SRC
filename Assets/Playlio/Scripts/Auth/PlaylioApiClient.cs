using System;
using System.Collections;
using Lootlio.Api;

namespace Playlio.Auth
{
    /// <summary>Outcome of one HTTP call. Text is the response body (or the transport error).</summary>
    public struct ApiResult
    {
        public bool success;
        public long statusCode;
        public string text;
        /// <summary>Parsed "error" code for failed calls (either API error style), else null.</summary>
        public string errorCode;
        /// <summary>Parsed "message" for failed calls, else null.</summary>
        public string errorMessage;
        /// <summary>The "set-auth-token" response header (social sign-in), else null.</summary>
        public string headerToken;
    }

    /// <summary>
    /// Talks to the real Lootlio server through LootlioHttp. Routes come from auth_config.json "endpoints":
    ///   POST /api/v1/auth/sign-up, POST /api/v1/auth/sign-in, POST /api/auth/sign-in/social,
    ///   GET /api/v1/auth/providers, GET /api/auth/get-session, POST /api/auth/sign-out,
    ///   POST /api/auth/request-password-reset.
    /// Successful sign-in replies carry a session token, which is stored (ObscuredPrefs) and sent as
    /// "Authorization: Bearer" on every later call. The token is never logged.
    /// </summary>
    public sealed class PlaylioApiClient : IAuthBackend
    {
        private readonly PlaylioAuthConfig.Endpoints endpoints;
        private readonly ISessionStore sessionStore;

        public PlaylioApiClient(PlaylioAuthConfig config, ISessionStore store)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            sessionStore = store ?? throw new ArgumentNullException(nameof(store));
            endpoints = config.endpoints ?? new PlaylioAuthConfig.Endpoints();

            // Builds before the Lootlio API kept a Better Auth cookie: it cannot be used any more.
            if (string.IsNullOrEmpty(sessionStore.ReadToken()) && !string.IsNullOrEmpty(sessionStore.ReadCookie()))
                sessionStore.Clear();
        }

        public bool HasStoredSession => !string.IsNullOrEmpty(sessionStore.ReadToken());

        public void ClearSession() => sessionStore.Clear();

        public IEnumerator GetProviders(Action<ApiResult> done)
        {
            yield return LootlioHttp.Send("GET", endpoints.providers, null, false, done);
        }

        public IEnumerator SignUpEmail(string displayName, string email, string password, bool acceptedTerms, Action<ApiResult> done)
        {
            string body = LootlioJson.ToJson(new SignUpRequest
            {
                email = email,
                password = password,
                displayName = displayName,
                acceptedTerms = acceptedTerms,
            });
            yield return LootlioHttp.Send("POST", endpoints.signUp, body, false, result => StoreToken(result, done));
        }

        public IEnumerator SignInEmail(string email, string password, Action<ApiResult> done)
        {
            string body = LootlioJson.ToJson(new SignInRequest { email = email, password = password });
            yield return LootlioHttp.Send("POST", endpoints.signIn, body, false, result => StoreToken(result, done));
        }

        public IEnumerator SignInSocial(string provider, string idToken, bool requestSignUp, Action<ApiResult> done)
        {
            string body = LootlioJson.ToJson(new SocialSignInRequest
            {
                provider = provider,
                idToken = new IdTokenDto { token = idToken },
                requestSignUp = requestSignUp ? true : (bool?)null,
            });
            yield return LootlioHttp.Send("POST", endpoints.social, body, false, result => StoreToken(result, done));
        }

        public IEnumerator RequestPasswordReset(string email, Action<ApiResult> done)
        {
            string body = LootlioJson.ToJson(new PasswordResetRequest { email = email, redirectTo = endpoints.passwordResetRedirect });
            yield return LootlioHttp.Send("POST", endpoints.passwordReset, body, false, done);
        }

        public IEnumerator GetSession(Action<ApiResult> done)
        {
            yield return LootlioHttp.Send("GET", endpoints.session, null, true, done);
        }

        public IEnumerator SignOut(Action<ApiResult> done)
        {
            yield return LootlioHttp.Send("POST", endpoints.signOut, "{}", true, result =>
            {
                sessionStore.Clear();
                done?.Invoke(result);
            });
        }

        /// <summary>Keeps the session token from the body ("token") or the "set-auth-token" header.</summary>
        private void StoreToken(ApiResult result, Action<ApiResult> done)
        {
            if (result.success)
            {
                AuthResponse reply = LootlioJson.TryParse<AuthResponse>(result.text);
                string token = reply != null && !string.IsNullOrEmpty(reply.token) ? reply.token : result.headerToken;
                if (!string.IsNullOrEmpty(token))
                    sessionStore.WriteToken(token);
            }
            done?.Invoke(result);
        }
    }
}
