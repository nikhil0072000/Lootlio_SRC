using System;
using System.Collections;
using System.Collections.Generic;

namespace Playlio.Auth.Social
{
    /// <summary>Routes each sign-in request to the provider registered for its name ("google", "facebook").</summary>
    public sealed class CompositeSocialTokenProvider : ISocialTokenProvider
    {
        public const string NotSupportedMessage = "This sign-in method is not supported.";

        private readonly Dictionary<string, ISocialTokenProvider> providers =
            new Dictionary<string, ISocialTokenProvider>(StringComparer.OrdinalIgnoreCase);

        public CompositeSocialTokenProvider Add(string provider, ISocialTokenProvider source)
        {
            if (!string.IsNullOrEmpty(provider) && source != null)
                providers[provider] = source;
            return this;
        }

        public bool Supports(string provider)
        {
            return !string.IsNullOrEmpty(provider) && providers.ContainsKey(provider);
        }

        public IEnumerator GetIdToken(string provider, Action<string, string> done)
        {
            ISocialTokenProvider source;
            if (string.IsNullOrEmpty(provider) || !providers.TryGetValue(provider, out source))
            {
                done?.Invoke(null, NotSupportedMessage);
                return Empty();
            }
            return source.GetIdToken(provider, done);
        }

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
