using System.IO;
using System.Reflection;
using Lootlio.Api;
using NUnit.Framework;
using Playlio.Auth;
using UnityEngine;

namespace Lootlio.Tests
{
    /// <summary>The small fixes (start text, BGM) and the shipped config files.</summary>
    public sealed class LootlioConfigAndRecheckTests
    {
        [Test, Category("ReCheck")]
        public void ReCheck_LevelStartText_IsCompleteTheMission()
        {
            string prefab = File.ReadAllText("Assets/Prefab/UIPopupGameMessageStart.prefab");
            StringAssert.Contains("m_Text: Complete the Mission", prefab);
            StringAssert.DoesNotContain("Mission the Goal", prefab);
        }

        [Test, Category("ReCheck")]
        public void ReCheck_Bgm_RestartsPerLevelAndStartsAtLaunch()
        {
            MethodInfo restart = typeof(GameMain).GetMethod("RestartBgm", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(restart, "GameMain.RestartBgm() is missing");

            System.Type launch = typeof(GameMain).Assembly.GetType("DMScripts.Audio.BgmAppLaunch");
            Assert.IsNotNull(launch, "BgmAppLaunch is missing");
            bool hasHook = false;
            foreach (MethodInfo method in launch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                foreach (object attribute in method.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false))
                    hasHook |= ((RuntimeInitializeOnLoadMethodAttribute)attribute).loadType == RuntimeInitializeLoadType.AfterSceneLoad;
            }
            Assert.IsTrue(hasHook, "BgmAppLaunch needs a RuntimeInitializeOnLoadMethod(AfterSceneLoad) start-up hook");
        }

        [Test, Category("Regression")]
        public void AuthConfig_ValidModeWithV1Routes()
        {
            PlaylioAuthConfig config = PlaylioAuthConfig.Load();
            Assert.That(config.mode, Is.EqualTo(PlaylioAuthConfig.ModeMock).Or.EqualTo(PlaylioAuthConfig.ModeLive),
                "auth_config.json mode must be \"mock\" or \"live\"");
            if (!config.IsMock)
                StringAssert.StartsWith("http", config.apiBaseUrl, "live mode needs a server address");
            Assert.AreEqual("/api/v1/auth/sign-up", config.endpoints.signUp);
            Assert.AreEqual("/api/v1/auth/sign-in", config.endpoints.signIn);
            Assert.AreEqual("/api/v1/auth/providers", config.endpoints.providers);
            Assert.AreEqual(6, config.profiles.maxProfiles);
            StringAssert.StartsWith("/api/v1/player/profiles", config.profiles.list);
        }

        [Test, Category("Regression")]
        public void GameConfig_UsesVybelioSlug()
        {
            LootlioGameConfig game = LootlioGameConfig.Load();
            Assert.AreEqual("vybelio", game.gameSlug.ToLowerInvariant(), "game slug should be VYBELIO (any letter case)");
            Assert.AreEqual(2, game.defaultCountry.Length);
            Assert.That(game.leaderboardLimit, Is.InRange(5, 100));
        }

        [Test, Category("Regression")]
        public void LocationConfig_StillReadableByGeoAds()
        {
            TextAsset asset = Resources.Load<TextAsset>("GeoAds/location_config");
            Assert.IsNotNull(asset);
            StringAssert.Contains("\"mode\"", asset.text);
            StringAssert.Contains("\"limit\"", asset.text);
        }
    }
}
