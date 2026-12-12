using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace GeoAds.Editor
{
    /// <summary>
    /// Top menu GeoAds > Location: switch between the mock location (coordinates typed in
    /// location_config.json) and the real device GPS, or open the config to edit the coordinates.
    /// </summary>
    public static class GeoLocationMenu
    {
        private const string ConfigPath = "Assets/Resources/GeoAds/location_config.json";
        private const string MockItem = "GeoAds/Location/Use Mock Location";
        private const string LiveItem = "GeoAds/Location/Use Real Device Location";
        private const string EditItem = "GeoAds/Location/Edit Location Config";
        private static readonly Regex ModeRegex = new Regex("\"mode\"\\s*:\\s*\"[^\"]*\"");

        [MenuItem(MockItem, false, 1)]
        private static void UseMock() => SetMode(GeoLocationConfig.ModeMock);

        [MenuItem(LiveItem, false, 2)]
        private static void UseLive() => SetMode(GeoLocationConfig.ModeLive);

        [MenuItem(MockItem, true)]
        private static bool UseMockCheck()
        {
            UnityEditor.Menu.SetChecked(MockItem, !GeoLocationConfig.Current.IsLive);
            return true;
        }

        [MenuItem(LiveItem, true)]
        private static bool UseLiveCheck()
        {
            UnityEditor.Menu.SetChecked(LiveItem, GeoLocationConfig.Current.IsLive);
            return true;
        }

        [MenuItem(EditItem, false, 20)]
        private static void EditConfig()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath);
            if (asset == null)
            {
                EditorUtility.DisplayDialog("Location config", ConfigPath + " was not found.", "OK");
                return;
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            AssetDatabase.OpenAsset(asset);   // opens in the code editor: change label/latitude/longitude, save
        }

        private static void SetMode(string mode)
        {
            if (!File.Exists(ConfigPath))
            {
                EditorUtility.DisplayDialog("Location config", ConfigPath + " was not found.", "OK");
                return;
            }

            string json = File.ReadAllText(ConfigPath);
            string updated = ModeRegex.IsMatch(json)
                ? ModeRegex.Replace(json, "\"mode\": \"" + mode + "\"", 1)
                : json.Insert(json.IndexOf('{') + 1, "\n  \"mode\": \"" + mode + "\",");
            File.WriteAllText(ConfigPath, updated);
            AssetDatabase.ImportAsset(ConfigPath);
            GeoLocationConfig.Reload();

            Debug.Log(mode == GeoLocationConfig.ModeLive
                ? "[GeoAds] Location: REAL device GPS (in the Editor the mock values are still used - build to a phone)."
                : "[GeoAds] Location: MOCK (" + GeoLocationConfig.Current.mock.label + " "
                  + GeoLocationConfig.Current.mock.latitude + "," + GeoLocationConfig.Current.mock.longitude + ").");
        }
    }
}
