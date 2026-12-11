using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Playlio.Auth;
using Playlio.Auth.Social;
using UnityEngine;

namespace Lootlio.Tests
{
    /// <summary>PlaylioAuthService picks the right social token source for live and mock mode.</summary>
    public sealed class SocialSignInServiceTests
    {
        private GameObject host;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("SocialSignInServiceTests");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
        }

        private static object SocialTokensOf(PlaylioAuthService service)
        {
            FieldInfo field = typeof(PlaylioAuthService).GetField("socialTokens",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "PlaylioAuthService.socialTokens is missing");
            return field.GetValue(service);
        }

        private static PlaylioAuthConfig LiveConfig()
        {
            var config = new PlaylioAuthConfig();
            JsonUtility.FromJsonOverwrite("{\"mode\":\"live\",\"environment\":\"production\"}", config);
            config.Normalize();
            return config;
        }

        [Test, Category("GameLogic")]
        public void LiveMode_UsesRealProviders_GoogleAndFacebook()
        {
            PlaylioAuthService service = host.AddComponent<PlaylioAuthService>();
            service.Initialize(new PlaylioApiClient(LiveConfig(), new MemorySessionStore()));

            Assert.IsFalse(service.IsMock);
            var tokens = SocialTokensOf(service) as CompositeSocialTokenProvider;
            Assert.IsNotNull(tokens, "live mode should use CompositeSocialTokenProvider, not the mock");
            Assert.IsTrue(tokens.Supports(SocialProviders.Google));
            Assert.IsTrue(tokens.Supports(SocialProviders.Facebook));
        }

        [Test, Category("GameLogic")]
        public void SetSocialTokenProvider_ReplacesSource_NullIsIgnored()
        {
            PlaylioAuthService service = host.AddComponent<PlaylioAuthService>();
            service.Initialize(new PlaylioApiClient(LiveConfig(), new MemorySessionStore()));

            var custom = new CompositeSocialTokenProvider();
            service.SetSocialTokenProvider(custom);
            Assert.AreSame(custom, SocialTokensOf(service));

            service.SetSocialTokenProvider(null);
            Assert.AreSame(custom, SocialTokensOf(service), "null must not clear the provider");
        }

        [Test, Category("GameLogic")]
        public void Providers_WrongName_AnswerNotSupported_WithoutThrowing()
        {
            ISocialTokenProvider[] sources =
            {
                new GoogleNativeTokenProvider("web.apps.googleusercontent.com", ""),
                new FacebookTokenProvider()
            };
            foreach (ISocialTokenProvider source in sources)
            {
                string token = "x";
                string error = null;
                IEnumerator routine = source.GetIdToken("instagram", (t, e) => { token = t; error = e; });
                while (routine.MoveNext()) { }
                Assert.IsNull(token);
                Assert.AreEqual(CompositeSocialTokenProvider.NotSupportedMessage, error);
            }
        }
    }
}
