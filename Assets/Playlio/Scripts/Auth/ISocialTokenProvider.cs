using System;
using System.Collections;

namespace Playlio.Auth
{
    /// <summary>
    /// Gets a provider ID token from the native Google / Facebook SDK (native ID-token flow).
    /// done(token, null) on success, done(null, message) on failure or cancel.
    /// Google: request the ID token for the WEB OAuth client ID (the server's GOOGLE_CLIENT_ID;
    ///   on Android this is the "server client ID").
    /// Facebook: iOS = Limited Login authentication token (JWT); Android = access token.
    /// Instagram is not supported (Meta retired Instagram consumer login in Dec 2024).
    /// </summary>
    public interface ISocialTokenProvider
    {
        bool Supports(string provider);
        IEnumerator GetIdToken(string provider, Action<string, string> done);
    }

    public static class SocialProviders
    {
        public const string Google = "google";
        public const string Facebook = "facebook";
    }
}
