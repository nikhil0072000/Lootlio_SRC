using System;
using System.Collections;
using System.Collections.Generic;
using Lootlio.Api;
using Newtonsoft.Json.Linq;
using Playlio.Auth;
using UnityEngine;

namespace GeoAds
{
    /// <summary>
    /// Sends the device location to Lootlio and turns the reply's offers into carousel cards:
    ///   POST /api/v1/player/location { latitude, longitude, country, category, limit }
    ///   -> { synced, market, location, offers[], popup, totalOffers }
    /// The same location is not sent again until the player moves more than
    /// game_api.json "locationMinMoveKm" (the last answer is reused for up to 30 minutes).
    /// category / limit come from Resources/GeoAds/location_config.json (optional keys).
    /// </summary>
    public sealed class LootlioLocationSource : IGeoAdSource
    {
        public const string Route = "/api/v1/player/location";
        private const double ReuseSeconds = 1800d;
        private const int DefaultLimit = 12;

        private static bool hasLast;
        private static double lastLat;
        private static double lastLng;
        private static double lastTime;
        private static GeoAdResponse lastResponse;

        public IEnumerator FetchOffers(double lat, double lng, double radiusKm, Action<GeoAdResponse> onSuccess, Action<string> onError)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (hasLast && lastResponse != null && now - lastTime < ReuseSeconds
                && DistanceKm(lat, lng, lastLat, lastLng) < LootlioGameConfig.Current.locationMinMoveKm)
            {
                onSuccess?.Invoke(lastResponse);
                yield break;
            }

            string category;
            int limit;
            ReadOptions(out category, out limit);

            var body = new LocationRequest
            {
                latitude = lat,
                longitude = lng,
                country = string.IsNullOrEmpty(LootlioHttp.CountryHint) ? null : LootlioHttp.CountryHint,
                category = category,
                limit = limit,
            };

            ApiResult result = default(ApiResult);
            yield return LootlioHttp.Send("POST", Route, LootlioJson.ToJson(body), true, r => result = r);

            if (!result.success)
            {
                onError?.Invoke(LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage));
                yield break;
            }

            LocationResponse reply = LootlioJson.TryParseData<LocationResponse>(result.text);
            if (reply == null)
            {
                onError?.Invoke("The location reply could not be read.");
                yield break;
            }

            GeoAdResponse converted = Convert(reply);
            hasLast = true;
            lastLat = lat;
            lastLng = lng;
            lastTime = now;
            lastResponse = converted;
            Debug.Log("[GeoAds] Lootlio location synced=" + reply.synced + ", offers " + converted.offers.Length + "/" + reply.totalOffers);
            onSuccess?.Invoke(converted);
        }

        /// <summary>Server offers -> carousel offers (affiliate deals open in the browser).</summary>
        public static GeoAdResponse Convert(LocationResponse reply)
        {
            var offers = new List<GeoAdOffer>();
            if (reply != null && reply.offers != null)
            {
                foreach (LocationOfferDto dto in reply.offers)
                {
                    if (dto == null)
                        continue;
                    string link = !string.IsNullOrEmpty(dto.affiliateUrl) ? dto.affiliateUrl : dto.url;
                    bool coupon = !string.IsNullOrEmpty(dto.couponCode);
                    offers.Add(new GeoAdOffer
                    {
                        id = dto.id,
                        title = dto.title,
                        description = dto.description,
                        imageUrl = dto.imageUrl,
                        productImageUrl = dto.imageUrl,
                        businessLogoUrl = dto.logoUrl,
                        latitude = dto.latitude,
                        longitude = dto.longitude,
                        distanceKm = dto.distanceKm,
                        storeName = !string.IsNullOrEmpty(dto.merchantName) ? dto.merchantName : dto.brand,
                        isCoupon = coupon,
                        coupon = coupon ? new GeoCouponData { code = dto.couponCode, discountText = dto.discountText } : null,
                        type = "affiliate",
                        category = dto.category,
                        ctaText = coupon ? "Copy Code & Shop" : "View Deal",
                        actionUrl = link,
                        isAffiliate = !string.IsNullOrEmpty(link),
                        affiliateUrl = link,
                    });
                }
            }

            return new GeoAdResponse
            {
                offers = offers.ToArray(),
                source = "lootlio",
                fetchedAt = DateTime.UtcNow.ToString("o"),
            };
        }

        private static void ReadOptions(out string category, out int limit)
        {
            category = null;
            limit = DefaultLimit;
            TextAsset asset = Resources.Load<TextAsset>("GeoAds/location_config");
            if (asset == null)
                return;
            try
            {
                JObject root = JObject.Parse(asset.text);
                string c = (string)root["category"];
                category = string.IsNullOrWhiteSpace(c) || c == "all" ? null : c.Trim();
                JToken l = root["limit"];
                if (l != null && l.Type == JTokenType.Integer)
                    limit = Mathf.Clamp((int)l, 1, 50);
            }
            catch (Exception)
            {
                // keep the defaults
            }
        }

        private static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
        {
            const double R = 6371d;
            double dLat = (lat2 - lat1) * Math.PI / 180d;
            double dLng = (lng2 - lng1) * Math.PI / 180d;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(lat1 * Math.PI / 180d) * Math.Cos(lat2 * Math.PI / 180d) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
            return 2d * R * Math.Asin(Math.Min(1d, Math.Sqrt(a)));
        }
    }
}
