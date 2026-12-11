using System;
using System.Collections;
using UnityEngine;
#if FACEBOOK_SDK
using System.Collections.Generic;
using Facebook.Unity;
#endif

namespace Playlio.Auth.Social
{
    /// <summary>
    /// Facebook token from the Facebook SDK for Unity (compiled in when FACEBOOK_SDK is defined;
    /// PlaylioSdkDefines adds it automatically once the SDK is imported).
    /// iOS = Limited Login authentication token (JWT); Android = access token. Tokens are never logged.
    /// done(token, null) on success; done(null, "") when the player cancels; done(null, message) on errors.
    /// </summary>
    public sealed class FacebookTokenProvider : ISocialTokenProvider
    {
        public const string MissingSdkMessage = "Facebook sign-in needs the Facebook SDK (Assets > Import Package).";
        public const string InitFailedMessage = "Facebook could not start. Check Facebook > Edit Settings (App Id, Client Token).";
        public const string NoTokenMessage = "Facebook did not return a sign-in token.";
        private const float InitTimeoutSeconds = 15f;

        public bool Supports(string provider)
        {
            return provider == SocialProviders.Facebook;
        }

        public IEnumerator GetIdToken(string provider, Action<string, string> done)
        {
            if (!Supports(provider))
            {
                done?.Invoke(null, CompositeSocialTokenProvider.NotSupportedMessage);
                yield break;
            }

#if FACEBOOK_SDK
            if (!FB.IsInitialized)
            {
                bool initDone = false;
                FB.Init(() => initDone = true);
                float started = Time.realtimeSinceStartup;
                while (!initDone && Time.realtimeSinceStartup - started < InitTimeoutSeconds)
                    yield return null;
                if (!FB.IsInitialized)
                {
                    done?.Invoke(null, InitFailedMessage);
                    yield break;
                }
                FB.ActivateApp();
            }

            bool finished = false;
            string token = null;
            string error = null;
            var permissions = new List<string> { "public_profile", "email" };
            FacebookDelegate<ILoginResult> onLogin = result =>
            {
                if (result == null || result.Cancelled)
                {
                    error = string.Empty;   // cancelled
                }
                else if (!string.IsNullOrEmpty(result.Error))
                {
                    error = "Facebook sign-in failed. Please try again.";
                    Debug.LogWarning("[Playlio] Facebook login error: " + result.Error);
                }
                else
                {
                    token = TokenFrom(result);
                    if (string.IsNullOrEmpty(token))
                        error = NoTokenMessage;
                }
                finished = true;
            };

#if UNITY_IOS && !UNITY_EDITOR
            // Limited Login gives an OpenID Connect JWT the server can verify without the Graph API.
            FB.Mobile.LoginWithTrackingPreference(LoginTracking.LIMITED, permissions, Guid.NewGuid().ToString("N"), onLogin);
#else
            FB.LogInWithReadPermissions(permissions, onLogin);
#endif
            while (!finished)
                yield return null;

            done?.Invoke(string.IsNullOrEmpty(token) ? null : token, string.IsNullOrEmpty(token) ? error : null);
#else
            done?.Invoke(null, MissingSdkMessage);
            yield break;
#endif
        }

#if FACEBOOK_SDK
        private static string TokenFrom(ILoginResult result)
        {
#if UNITY_IOS && !UNITY_EDITOR
            AuthenticationToken jwt = result.AuthenticationToken ?? FB.Mobile.CurrentAuthenticationToken();
            if (jwt != null && !string.IsNullOrEmpty(jwt.TokenString))
                return jwt.TokenString;
#endif
            AccessToken access = result.AccessToken ?? AccessToken.CurrentAccessToken;
            return access != null ? access.TokenString : null;
        }
#endif
    }
}
