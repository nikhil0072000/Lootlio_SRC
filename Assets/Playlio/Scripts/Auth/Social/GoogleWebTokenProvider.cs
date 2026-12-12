using System;
using System.Collections;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;
#endif

namespace Playlio.Auth.Social
{
    /// <summary>
    /// Google ID token in a WebGL build, through Google Identity Services
    /// (Assets/Plugins/WebGL/PlaylioWebBridge.jslib shows Google's own button above the game).
    /// The site address must be listed under "Authorized JavaScript origins" of the web client ID.
    /// done(token, null) on success; done(null, "") when the player cancels; done(null, message) on errors.
    /// Tokens are never logged.
    /// </summary>
    public sealed class GoogleWebTokenProvider : ISocialTokenProvider
    {
        public const string BrowserOnlyMessage = "This Google sign-in works in the web build only.";
        public const string FailedMessage = "Google sign-in could not start. Check your connection and try again.";

        private readonly string webClientId;

        public GoogleWebTokenProvider(string webClient)
        {
            webClientId = (webClient ?? string.Empty).Trim();
        }

        public bool Supports(string provider)
        {
            return provider == SocialProviders.Google;
        }

        public IEnumerator GetIdToken(string provider, Action<string, string> done)
        {
            if (!Supports(provider))
            {
                done?.Invoke(null, CompositeSocialTokenProvider.NotSupportedMessage);
                yield break;
            }
            if (webClientId.Length == 0)
            {
                done?.Invoke(null, GoogleNativeTokenProvider.MissingClientMessage);
                yield break;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            PlaylioWeb_GoogleStart(webClientId);
            float started = Time.realtimeSinceStartup;
            int state;
            while ((state = PlaylioWeb_GoogleState()) == StateWaiting)
            {
                if (Time.realtimeSinceStartup - started > TimeoutSeconds)
                {
                    PlaylioWeb_GoogleCancel();
                    done?.Invoke(null, GoogleNativeTokenProvider.TimeoutMessage);
                    yield break;
                }
                yield return null;
            }

            string token = state == StateDone ? PlaylioWeb_GoogleTakeToken() : null;
            if (!string.IsNullOrEmpty(token))
                done?.Invoke(token, null);
            else
                done?.Invoke(null, state == StateCancelled ? string.Empty : FailedMessage);
#else
            done?.Invoke(null, BrowserOnlyMessage);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private const float TimeoutSeconds = 180f;
        private const int StateWaiting = 0;
        private const int StateDone = 1;
        private const int StateCancelled = 2;

        [DllImport("__Internal")]
        private static extern void PlaylioWeb_GoogleStart(string clientId);

        [DllImport("__Internal")]
        private static extern int PlaylioWeb_GoogleState();

        [DllImport("__Internal")]
        private static extern string PlaylioWeb_GoogleTakeToken();

        [DllImport("__Internal")]
        private static extern void PlaylioWeb_GoogleCancel();
#endif
    }
}
