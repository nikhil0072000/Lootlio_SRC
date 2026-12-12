namespace Playlio.Auth.Social
{
    /// <summary>Builds the live-mode social token source: Google (native bridge, or the browser on WebGL) + Facebook SDK.</summary>
    public static class SocialTokenProviderFactory
    {
        public static CompositeSocialTokenProvider CreateLive(PlaylioAuthConfig config)
        {
            PlaylioAuthConfig.SocialSettings social = config != null ? config.social : null;
            string webClientId = social != null ? social.googleWebClientId : string.Empty;
            string iosClientId = social != null ? social.googleIosClientId : string.Empty;

            return new CompositeSocialTokenProvider()
                .Add(SocialProviders.Google, CreateGoogle(webClientId, iosClientId))
                .Add(SocialProviders.Facebook, new FacebookTokenProvider());
        }

        private static ISocialTokenProvider CreateGoogle(string webClientId, string iosClientId)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new GoogleWebTokenProvider(webClientId);
#else
            return new GoogleNativeTokenProvider(webClientId, iosClientId);
#endif
        }
    }
}
