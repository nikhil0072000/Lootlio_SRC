using System;
using System.Collections;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Playlio.Auth.Social
{
    /// <summary>
    /// Google ID token from the native bridge (no third-party Unity plugin):
    /// Android = Credential Manager + googleid (Assets/Plugins/Android/PlaylioGoogleSignIn),
    /// iOS = GoogleSignIn pod (Assets/Plugins/iOS/PlaylioGoogleSignIn.mm).
    /// The token is requested for the WEB client ID (the server's GOOGLE_CLIENT_ID). Tokens are never logged.
    /// done(token, null) on success; done(null, "") when the player cancels; done(null, message) on errors.
    /// </summary>
    public sealed class GoogleNativeTokenProvider : ISocialTokenProvider
    {
        public const string MissingClientMessage = "Google sign-in is not set up yet (missing client ID).";
        public const string DeviceOnlyMessage = "Google sign-in works on an Android or iPhone build.";
        public const string TimeoutMessage = "Google sign-in took too long. Please try again.";
        private const float TimeoutSeconds = 180f;

        private readonly string webClientId;
        private readonly string iosClientId;

        public GoogleNativeTokenProvider(string webClient, string iosClient)
        {
            webClientId = (webClient ?? string.Empty).Trim();
            iosClientId = (iosClient ?? string.Empty).Trim();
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
            if (string.IsNullOrEmpty(webClientId))
            {
                done?.Invoke(null, MissingClientMessage);
                yield break;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            var pending = new PendingResult();
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.playlio.auth.GoogleSignInBridge"))
                {
                    bridge.CallStatic("signIn", activity, webClientId, new AndroidCallback(pending));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Playlio] Google sign-in bridge failed to start: " + ex.GetType().Name);
                done?.Invoke(null, "Google sign-in is not available on this phone.");
                yield break;
            }
            yield return Wait(pending, done);
#elif UNITY_IOS && !UNITY_EDITOR
            if (string.IsNullOrEmpty(iosClientId))
            {
                done?.Invoke(null, MissingClientMessage);
                yield break;
            }
            var pending = new PendingResult();
            int requestId = IosBridge.Start(pending, iosClientId, webClientId);
            yield return Wait(pending, done);
            IosBridge.Forget(requestId);
#else
            done?.Invoke(null, DeviceOnlyMessage);
            yield break;
#endif
        }

        /// <summary>Result written by a native callback (any thread), read by the coroutine (main thread).</summary>
        private sealed class PendingResult
        {
            private readonly object gate = new object();
            private bool finished;
            private string token;
            private string error;

            public void Complete(string idToken, string message)
            {
                lock (gate)
                {
                    if (finished)
                        return;
                    token = idToken;
                    error = message;
                    finished = true;
                }
            }

            public bool TryTake(out string idToken, out string message)
            {
                lock (gate)
                {
                    idToken = token;
                    message = error;
                    return finished;
                }
            }
        }

        private static IEnumerator Wait(PendingResult pending, Action<string, string> done)
        {
            float started = Time.realtimeSinceStartup;
            string token;
            string error;
            while (!pending.TryTake(out token, out error))
            {
                if (Time.realtimeSinceStartup - started > TimeoutSeconds)
                {
                    pending.Complete(null, TimeoutMessage);
                    pending.TryTake(out token, out error);
                    break;
                }
                yield return null;
            }

            if (string.IsNullOrEmpty(token))
                done?.Invoke(null, error ?? string.Empty);   // "" = cancelled
            else
                done?.Invoke(token, null);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Implements com.playlio.auth.GoogleSignInCallback (called on the Android UI thread).</summary>
        private sealed class AndroidCallback : AndroidJavaProxy
        {
            private readonly PendingResult pending;

            public AndroidCallback(PendingResult result) : base("com.playlio.auth.GoogleSignInCallback")
            {
                pending = result;
            }

            // Names must match the Java interface.
            public void onToken(string idToken)
            {
                pending.Complete(idToken, null);
            }

            public void onError(string message)
            {
                pending.Complete(null, message ?? string.Empty);
            }
        }
#endif

#if UNITY_IOS && !UNITY_EDITOR
        private static class IosBridge
        {
            private delegate void NativeCallback(int requestId, string idToken, string error);

            [DllImport("__Internal")]
            private static extern void PlaylioGoogleSignIn_Start(int requestId, string clientId, string serverClientId,
                NativeCallback callback);

            private static readonly System.Collections.Generic.Dictionary<int, PendingResult> Requests =
                new System.Collections.Generic.Dictionary<int, PendingResult>();
            private static int nextId;

            public static int Start(PendingResult pending, string clientId, string serverClientId)
            {
                int id;
                lock (Requests)
                {
                    id = ++nextId;
                    Requests[id] = pending;
                }
                PlaylioGoogleSignIn_Start(id, clientId, serverClientId, OnNative);
                return id;
            }

            public static void Forget(int id)
            {
                lock (Requests)
                    Requests.Remove(id);
            }

            [AOT.MonoPInvokeCallback(typeof(NativeCallback))]
            private static void OnNative(int requestId, string idToken, string error)
            {
                PendingResult pending;
                lock (Requests)
                {
                    if (!Requests.TryGetValue(requestId, out pending))
                        return;
                }
                pending.Complete(string.IsNullOrEmpty(idToken) ? null : idToken, error ?? string.Empty);
            }
        }
#endif
    }
}
