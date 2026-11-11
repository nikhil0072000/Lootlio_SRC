using System;
using UnityEngine;

namespace GeoAds
{
    /// <summary>
    /// Location settings read from Assets/Resources/GeoAds/location_config.json.
    /// mode: "mock" = send the coordinates typed in "mock" (for testing anywhere),
    ///       "live" = real device GPS (the Editor has no GPS, so it uses the mock values there).
    /// Switch from the top menu: GeoAds > Location.
    /// </summary>
    [Serializable]
    public sealed class GeoLocationConfig
    {
        public const string ResourcePath = "GeoAds/location_config";
        public const string ModeMock = "mock";
        public const string ModeLive = "live";

        [Serializable]
        public sealed class MockLocation
        {
            public string label = "Bengaluru";
            public double latitude = 12.9716;
            public double longitude = 77.5946;
        }

        public string mode = ModeMock;
        public MockLocation mock = new MockLocation();

        public bool IsLive => string.Equals(mode, ModeLive, StringComparison.OrdinalIgnoreCase);

        private static GeoLocationConfig current;

        /// <summary>The settings, read once per play session (call Reload after editing the file).</summary>
        public static GeoLocationConfig Current => current ?? (current = Load());

        public static void Reload()
        {
            current = Load();
        }

        private static GeoLocationConfig Load()
        {
            var config = new GeoLocationConfig();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                Debug.LogWarning("[GeoAds] Resources/GeoAds/location_config.json not found - using mock Bengaluru.");
            }
            else
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(asset.text, config);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[GeoAds] location_config.json could not be read: " + ex.Message);
                }
            }

            config.mode = (config.mode ?? ModeMock).Trim().ToLowerInvariant();
            if (config.mock == null)
                config.mock = new MockLocation();
            if (string.IsNullOrWhiteSpace(config.mock.label))
                config.mock.label = "custom";
            if (!IsValid(config.mock.latitude, config.mock.longitude))
            {
                Debug.LogWarning("[GeoAds] location_config.json mock latitude/longitude out of range - using Bengaluru.");
                config.mock = new MockLocation();
            }
            return config;
        }

        private static bool IsValid(double lat, double lng)
        {
            return lat >= -90d && lat <= 90d && lng >= -180d && lng <= 180d && !(lat == 0d && lng == 0d);
        }
    }
}
