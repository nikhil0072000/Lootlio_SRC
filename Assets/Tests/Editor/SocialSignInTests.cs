using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Playlio.Auth;
using Playlio.Auth.Social;
using Playlio.EditorTools;
using UnityEngine;

namespace Lootlio.Tests
{
    /// <summary>Real Google / Facebook sign-in wiring: routing, Editor fallbacks, defines, config, dependencies.</summary>
    public sealed class SocialSignInTests
    {
        private const string DependenciesPath = "Assets/Playlio/Editor/PlaylioSignInDependencies.xml";

        /// <summary>Runs a coroutine to the end in EditMode (nested IEnumerators included).</summary>
        private static void Drain(IEnumerator routine)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(routine);
            int guard = 0;
            while (stack.Count > 0 && guard++ < 10000)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                if (top.Current is IEnumerator nested)
                    stack.Push(nested);
            }
            Assert.Less(guard, 10000, "coroutine did not finish");
        }

        private static void Ask(ISocialTokenProvider provider, string name, out string token, out string error)
        {
            string t = null;
            string e = null;
            bool called = false;
            Drain(provider.GetIdToken(name, (tok, err) => { t = tok; e = err; called = true; }));
            Assert.IsTrue(called, "done callback was not called for " + name);
            token = t;
            error = e;
        }

        [Test, Category("GameLogic")]
        public void Composite_RoutesGoogleAndFacebook_RefusesInstagram()
        {
            CompositeSocialTokenProvider live = SocialTokenProviderFactory.CreateLive(null);
            Assert.IsTrue(live.Supports(SocialProviders.Google));
            Assert.IsTrue(live.Supports(SocialProviders.Facebook));
            Assert.IsFalse(live.Supports("instagram"));

            Ask(live, "instagram", out string token, out string error);
            Assert.IsNull(token);
            Assert.AreEqual(CompositeSocialTokenProvider.NotSupportedMessage, error);
        }

        [Test, Category("GameLogic")]
        public void Google_InEditor_ExplainsMissingClientOrDeviceOnly()
        {
            Ask(new GoogleNativeTokenProvider("", ""), SocialProviders.Google, out string token, out string error);
            Assert.IsNull(token);
            Assert.AreEqual(GoogleNativeTokenProvider.MissingClientMessage, error);

            Ask(new GoogleNativeTokenProvider("123-abc.apps.googleusercontent.com", ""), SocialProviders.Google,
                out token, out error);
            Assert.IsNull(token);
            Assert.AreEqual(GoogleNativeTokenProvider.DeviceOnlyMessage, error);
        }

        [Test, Category("GameLogic")]
        public void Facebook_WithoutSdk_AsksForTheSdk()
        {
            if (PlaylioSdkDefines.FacebookSdkPresent())
                Assert.Ignore("Facebook SDK is imported - the no-SDK message no longer applies.");

            Ask(new FacebookTokenProvider(), SocialProviders.Facebook, out string token, out string error);
            Assert.IsNull(token);
            Assert.AreEqual(FacebookTokenProvider.MissingSdkMessage, error);
        }

        [Test, Category("GameLogic")]
        public void SdkDefines_AddAndRemoveFacebookSymbol_KeepOthers()
        {
            const string sym = PlaylioSdkDefines.FacebookSymbol;
            Assert.AreEqual("ENABLE_ANTI_CHEAT;FACEBOOK_SDK",
                PlaylioSdkDefines.UpdateDefines("ENABLE_ANTI_CHEAT", sym, true));
            Assert.AreEqual("ENABLE_ANTI_CHEAT;FACEBOOK_SDK",
                PlaylioSdkDefines.UpdateDefines("ENABLE_ANTI_CHEAT;FACEBOOK_SDK", sym, true));
            Assert.AreEqual("ENABLE_ANTI_CHEAT",
                PlaylioSdkDefines.UpdateDefines("FACEBOOK_SDK; ENABLE_ANTI_CHEAT;FACEBOOK_SDK", sym, false));
            Assert.AreEqual("FACEBOOK_SDK", PlaylioSdkDefines.UpdateDefines("", sym, true));
            Assert.AreEqual("", PlaylioSdkDefines.UpdateDefines(null, sym, false));
        }

        [Test, Category("GameLogic")]
        public void AuthConfig_ParsesSocialBlock()
        {
            var config = new PlaylioAuthConfig();
            JsonUtility.FromJsonOverwrite(
                "{\"mode\":\"live\",\"social\":{\"googleWebClientId\":\" web.apps.googleusercontent.com \",\"googleIosClientId\":\"\"}}",
                config);
            config.Normalize();
            Assert.AreEqual("web.apps.googleusercontent.com", config.social.googleWebClientId);
            Assert.IsTrue(config.social.HasGoogleClient);

            var empty = new PlaylioAuthConfig();
            empty.Normalize();
            Assert.IsNotNull(empty.social);
            Assert.IsFalse(empty.social.HasGoogleClient);

            PlaylioAuthConfig shipped = PlaylioAuthConfig.Load();
            Assert.IsNotNull(shipped.social, "auth_config.json should have a \"social\" block");
        }

        [Test, Category("Regression")]
        public void SignInDependencies_ListCredentialManagerAndGoogleSignInPod()
        {
            Assert.IsTrue(File.Exists(DependenciesPath), DependenciesPath + " is missing");
            string xml = File.ReadAllText(DependenciesPath);
            StringAssert.Contains("androidx.credentials:credentials:", xml);
            StringAssert.Contains("androidx.credentials:credentials-play-services-auth:", xml);
            StringAssert.Contains("com.google.android.libraries.identity.googleid:googleid:", xml);
            StringAssert.Contains("iosPod name=\"GoogleSignIn\"", xml);
            Assert.IsTrue(File.Exists("Assets/Plugins/Android/PlaylioGoogleSignIn/GoogleSignInBridge.java"));
            Assert.IsTrue(File.Exists("Assets/Plugins/iOS/PlaylioGoogleSignIn.mm"));
        }

        [Test, Category("Regression")]
        public void MockMode_StillUsesMockProvider_AndReturnsMockToken()
        {
            var go = new GameObject("PlaylioAuthServiceTest");
            try
            {
                PlaylioAuthService service = go.AddComponent<PlaylioAuthService>();
                var mockConfig = new PlaylioAuthConfig();
                mockConfig.Normalize();
                service.Initialize(new MockAuthBackend(mockConfig, new MemorySessionStore()));
                Assert.IsTrue(service.IsMock);

                FieldInfo field = typeof(PlaylioAuthService).GetField("socialTokens",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(field);
                Assert.IsInstanceOf<MockSocialTokenProvider>(field.GetValue(service));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            Ask(new MockSocialTokenProvider(true, 0f), SocialProviders.Google, out string token, out string error);
            Assert.IsNull(error);
            StringAssert.StartsWith("mock-google-", token);
        }
    }
}
