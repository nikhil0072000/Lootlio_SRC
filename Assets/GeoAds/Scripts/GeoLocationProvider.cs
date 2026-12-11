using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace GeoAds
{
    /// <summary>
    /// Resolves the user's location from Resources/GeoAds/location_config.json:
    /// - "mock": the configured latitude/longitude (customise them for testing).
    /// - "live" on a device: Input.location permission flow, then GPS; falls back to
    ///   featured ads (no location) after a timeout so the feature always degrades safely.
    /// - "live" in the Editor: the Editor has no GPS, so the mock values are used (one warning).
    /// </summary>
    public static class GeoLocationProvider
    {
        public const double MockLatitude = 12.9716;   // default mock (Bengaluru); the config overrides it
        public const double MockLongitude = 77.5946;
        private static bool editorLiveWarned;
        private const float MaxWaitSeconds = 12f;
        private const float DesiredAccuracyMeters = 50f;
#if UNITY_ANDROID
        private const float PermissionWaitSeconds = 60f;
        private static bool androidPermissionAsked;
#endif

        /// <summary>
        /// Yields exactly one LocationResult. never throws.
        /// </summary>
        public struct LocationResult
        {
            public bool hasLocation;
            public double latitude;
            public double longitude;
            public string error;
            public bool isMock;
            public string source;   // "mock: <label>" or "gps"
        }

        /// <summary>Old signature: useMock = true forces the mock location; false follows the config.</summary>
        public static IEnumerator GetLocation(bool useMock, Action<LocationResult> onDone)
        {
            if (useMock)
            {
                onDone?.Invoke(MockResult(GeoLocationConfig.Current));
                return Empty();
            }
            return GetLocation(onDone);
        }

        /// <summary>Location as set in location_config.json. Yields exactly one result, never throws.</summary>
        public static IEnumerator GetLocation(Action<LocationResult> onDone)
        {
            GeoLocationConfig config = GeoLocationConfig.Current;

            // 1) Mock mode, or live mode in the Editor (no GPS there): the configured coordinates.
            if (!config.IsLive || Application.isEditor)
            {
                if (config.IsLive && !editorLiveWarned)
                {
                    editorLiveWarned = true;
                    Debug.LogWarning("[GeoAds] location mode is \"live\", but the Editor has no GPS - using the mock location ("
                        + config.mock.label + "). Build to a phone to send the real location.");
                }
                onDone?.Invoke(MockResult(config));
                yield break;
            }

            // 2) Device: permission flow via Input.location.
#if UNITY_ANDROID
            // Android never prompts by itself: ask once, then wait for the player's answer.
            if (!androidPermissionAsked && !Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                androidPermissionAsked = true;
                bool answered = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => answered = true;
                callbacks.PermissionDenied += _ => answered = true;
                Permission.RequestUserPermission(Permission.FineLocation, callbacks);

                float waited = 0f;
                while (!answered && waited < PermissionWaitSeconds)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
#endif
            if (!Input.location.isEnabledByUser)
            {
                onDone?.Invoke(new LocationResult { hasLocation = false, error = "location-disabled" });
                yield break;
            }

            Input.location.Start(DesiredAccuracyMeters, DesiredAccuracyMeters);
            if (Input.location.status == LocationServiceStatus.Failed)
            {
                Input.location.Stop();
                onDone?.Invoke(new LocationResult { hasLocation = false, error = "start-failed" });
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < MaxWaitSeconds && Input.location.status == LocationServiceStatus.Initializing)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (Input.location.status != LocationServiceStatus.Running)
            {
                Input.location.Stop();
                onDone?.Invoke(new LocationResult { hasLocation = false, error = "timeout" });
                yield break;
            }

            LocationInfo info = Input.location.lastData;
            Input.location.Stop();

            onDone?.Invoke(new LocationResult
            {
                hasLocation = info.latitude != 0d || info.longitude != 0d,
                latitude = info.latitude,
                longitude = info.longitude,
                source = "gps",
            });
        }

        private static LocationResult MockResult(GeoLocationConfig config)
        {
            return new LocationResult
            {
                hasLocation = true,
                latitude = config.mock.latitude,
                longitude = config.mock.longitude,
                isMock = true,
                source = "mock: " + config.mock.label,
            };
        }

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
