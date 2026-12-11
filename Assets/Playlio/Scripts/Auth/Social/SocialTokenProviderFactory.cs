namespace Playlio.Auth.Social
{
    /// <summary>Builds the live-mode social token source: native Google bridge + Facebook SDK.</summary>
    public static class SocialTokenProviderFactory
    {
        public static CompositeSocialTokenProvider CreateLive(PlaylioAuthConfig config)
        {
            PlaylioAuthConfig.SocialSettings social = config != null ? config.social : null;
            string webClientId = social != null ? social.googleWebClientId : string.Empty;
            string iosClientId = social != null ? social.googleIosClientId : string.Empty;

            return new CompositeSocialTokenProvider()
                .Add(SocialProviders.Google, new GoogleNativeTokenProvider(webClientId, iosClientId))
                .Add(SocialProviders.Facebook, new FacebookTokenProvider());
        }
    }
}
