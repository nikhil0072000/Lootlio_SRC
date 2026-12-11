using System;
using System.Collections;
using UnityEngine;

namespace Playlio.Auth
{
    /// <summary>
    /// Social token source used until the Google Sign-In / Facebook SDK adapters are installed.
    /// Mock mode: returns a fake token after a short delay, so the whole sign-in flow can be tested.
    /// Live mode: reports that the SDK is not installed yet (the server needs a real provider token).
    /// To add a real SDK later, write a class implementing ISocialTokenProvider and pass it to
    /// PlaylioAuthService.SetSocialTokenProvider(...).
    /// </summary>
    public sealed class MockSocialTokenProvider : ISocialTokenProvider
    {
        private readonly bool mock;
        private readonly float delaySeconds;

        public MockSocialTokenProvider(bool isMock, float delay)
        {
            mock = isMock;
            delaySeconds = Mathf.Max(0f, delay);
        }

        public bool Supports(string provider)
        {
            return provider == SocialProviders.Google || provider == SocialProviders.Facebook;
        }

        public IEnumerator GetIdToken(string provider, Action<string, string> done)
        {
            if (!Supports(provider))
            {
                done?.Invoke(null, "This sign-in method is not supported.");
                yield break;
            }

            if (!mock)
            {
                done?.Invoke(null, Title(provider) + " sign-in needs the " + Title(provider)
                    + " SDK, which is not installed in this build yet.");
                yield break;
            }

            if (delaySeconds > 0f)
                yield return new WaitForSecondsRealtime(delaySeconds);
            done?.Invoke("mock-" + provider + "-id-token-" + Guid.NewGuid().ToString("N"), null);
        }

        private static string Title(string provider)
        {
            return provider == SocialProviders.Facebook ? "Facebook" : "Google";
        }
    }
}
