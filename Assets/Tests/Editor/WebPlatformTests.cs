using System.Collections;
using System.IO;
using Lootlio.Api;
using Lootlio.Payments;
using Lootlio.Shop;
using NUnit.Framework;
using Playlio.Auth;
using Playlio.Auth.Social;

namespace Lootlio.Tests
{
    /// <summary>WebGL build: platform name, Google web sign-in fallbacks, payment link safety.</summary>
    public sealed class WebPlatformTests
    {
        private const string BridgePath = "Assets/Plugins/WebGL/PlaylioWebBridge.jslib";

        private static string AskForError(ISocialTokenProvider provider, string name)
        {
            string token = null;
            string error = null;
            int calls = 0;
            IEnumerator routine = provider.GetIdToken(name, (t, e) => { token = t; error = e; calls++; });
            while (routine.MoveNext()) { }
            Assert.AreEqual(1, calls, "done must run exactly once");
            Assert.IsNull(token);
            return error;
        }

        [Test, Category("GameLogic")]
        public void PlatformKey_MatchesTheBuildTarget_AndIsUsedByTheShop()
        {
#if UNITY_WEBGL
            const string expected = "web";
#elif UNITY_IOS
            const string expected = "ios";
#else
            const string expected = "android";
#endif
            Assert.AreEqual(expected, LootlioHttp.PlatformKey);
            StringAssert.Contains("platform=" + expected + "&", ShopService.ItemsPath("booster"));
        }

        [Test, Category("GameLogic")]
        public void PaymentLink_OnlyHttpsIsSafe()
        {
            Assert.IsTrue(PaymentPageOpener.IsSafe("https://secure.xsolla.com/paystation4/?token=abc"));
            Assert.IsFalse(PaymentPageOpener.IsSafe("http://secure.xsolla.com/paystation4/"));
            Assert.IsFalse(PaymentPageOpener.IsSafe("javascript:alert(1)"));
            Assert.IsFalse(PaymentPageOpener.IsSafe("secure.xsolla.com"));
            Assert.IsFalse(PaymentPageOpener.IsSafe(""));
            Assert.IsFalse(PaymentPageOpener.IsSafe(null));
        }

        [Test, Category("GameLogic")]
        public void PaymentOpener_RefusesUnsafeLink_AndReportsIt()
        {
            bool? opened = null;
            PaymentPageOpener.Open("http://example.com/pay", ok => opened = ok);
            Assert.AreEqual(false, opened);
        }

        [Test, Category("GameLogic")]
        public void GoogleWeb_ExplainsMissingClient_AndRefusesOtherProviders()
        {
            var provider = new GoogleWebTokenProvider("  ");
            Assert.IsTrue(provider.Supports(SocialProviders.Google));
            Assert.IsFalse(provider.Supports(SocialProviders.Facebook));
            Assert.AreEqual(GoogleNativeTokenProvider.MissingClientMessage, AskForError(provider, SocialProviders.Google));
            Assert.AreEqual(CompositeSocialTokenProvider.NotSupportedMessage, AskForError(provider, SocialProviders.Facebook));
        }

        [Test, Category("GameLogic")]
        public void GoogleWeb_OutsideABrowser_SaysSo()
        {
            Assert.AreEqual(GoogleWebTokenProvider.BrowserOnlyMessage,
                AskForError(new GoogleWebTokenProvider("123.apps.googleusercontent.com"), SocialProviders.Google));
        }

        [Test, Category("Regression")]
        public void WebBridge_HasEveryFunctionTheGameCalls()
        {
            Assert.IsTrue(File.Exists(BridgePath), BridgePath + " is missing");
            string script = File.ReadAllText(BridgePath);
            string[] names =
            {
                "PlaylioWeb_GoogleStart", "PlaylioWeb_GoogleState", "PlaylioWeb_GoogleTakeToken", "PlaylioWeb_GoogleCancel",
                "PlaylioWeb_PaymentStart", "PlaylioWeb_PaymentState",
            };
            foreach (string name in names)
                StringAssert.Contains(name + ": function", script);
            StringAssert.DoesNotContain("console.", script, "tokens must never be logged");
        }
    }
}
