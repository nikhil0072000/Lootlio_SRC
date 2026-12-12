using System;
using System.Collections;
using System.Collections.Generic;
using Lootlio.Api;
using Playlio.Auth;
using UnityEngine;

namespace Lootlio.Payments
{
    /// <summary>
    /// POST /api/v1/payments/checkout (quoteOnly:true = compliance routes + tax quote; false = paymentUrl),
    /// then POST /api/v1/payments/verify { purchaseId } until fulfilled / failed / canceled / refunded.
    /// The server decides which routes are allowed (Xsolla, Google Pay, Apple Pay, ...) from platform,
    /// country and store rules; the game only shows what it returns. Mock mode never charges anything.
    /// </summary>
    public static class PaymentService
    {
        public const string CheckoutRoute = "/api/v1/payments/checkout";
        public const string VerifyRoute = "/api/v1/payments/verify";

        public static string RouteLabel(string route)
        {
            switch (route)
            {
                case "xsolla": return "Xsolla (cards, UPI, wallets)";
                case "google_pay":
                case "googlepay": return "Google Pay";
                case "google_play":
                case "google_play_billing": return "Google Play";
                case "apple_pay":
                case "applepay": return "Apple Pay";
                case "apple_iap":
                case "app_store": return "App Store";
                case "web":
                case "web_checkout": return "Pay on the web";
                default:
                    return string.IsNullOrEmpty(route) ? "Pay" : char.ToUpperInvariant(route[0]) + route.Substring(1).Replace('_', ' ');
            }
        }

        public static void Quote(ShopItemDto item, string route, Action<CheckoutResponse, string> done)
        {
            Send(item, route, true, done);
        }

        public static void Checkout(ShopItemDto item, string route, Action<CheckoutResponse, string> done)
        {
            Send(item, route, false, done);
        }

        /// <summary>Polls verify every verifyPollSeconds until a final status or verifyTimeoutSeconds.</summary>
        public static void WaitForResult(string purchaseId, Action<VerifyResponse, string> done)
        {
            LootlioRunner.Run(VerifyLoop(purchaseId, done));
        }

        /// <summary>One verify call; done(null) when the server could not be asked.</summary>
        public static void VerifyOnce(string purchaseId, Action<VerifyResponse> done)
        {
            string body = LootlioJson.ToJson(new VerifyRequest { purchaseId = purchaseId });
            LootlioRunner.Run(LootlioHttp.Send("POST", VerifyRoute, body, true, result =>
                done?.Invoke(result.success ? LootlioJson.TryParseData<VerifyResponse>(result.text) : null)));
        }

        private static void Send(ShopItemDto item, string route, bool quoteOnly, Action<CheckoutResponse, string> done)
        {
            if (!LootlioHttp.IsLive)
            {
                done?.Invoke(MockCheckout(item, route, quoteOnly), null);
                return;
            }
            if (!LootlioHttp.HasToken)
            {
                done?.Invoke(null, "Please sign in to buy.");
                return;
            }

            string profileId = PlaylioProfiles.Service != null ? PlaylioProfiles.Service.CurrentProfileId : null;
            var body = new CheckoutRequest
            {
                itemId = item.id,
                quantity = 1,
                platform = LootlioHttp.PlatformKey,
                billingRoute = string.IsNullOrEmpty(route) ? null : route,
                profileId = profileId,
                quoteOnly = quoteOnly,
            };
            List<KeyValuePair<string, string>> headers = quoteOnly ? null
                : new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("X-Idempotency-Key", LootlioHttp.NewIdempotencyKey()) };

            LootlioRunner.Run(LootlioHttp.Send("POST", CheckoutRoute, LootlioJson.ToJson(body), true, result =>
            {
                if (!result.success)
                {
                    done?.Invoke(null, CheckoutError(result));
                    return;
                }
                CheckoutResponse reply = LootlioJson.TryParseData<CheckoutResponse>(result.text);
                done?.Invoke(reply, reply == null ? "The payment reply could not be read." : null);
            }, headers));
        }

        private static string CheckoutError(ApiResult result)
        {
            if (result.errorCode == "parental_consent_required")
                return "A parent or guardian must approve purchases for this profile.";
            if (result.statusCode == 503)
                return LootlioHttp.PlatformKey == "web"
                    ? "This item cannot be bought yet. Please try again later."
                    : "Buying in the app is not open yet on phones. Please try again later.";
            return LootlioApiError.Friendly(result.errorCode, result.statusCode, result.errorMessage);
        }

        private static IEnumerator VerifyLoop(string purchaseId, Action<VerifyResponse, string> done)
        {
            LootlioGameConfig game = LootlioGameConfig.Current;
            float deadline = Time.realtimeSinceStartup + game.verifyTimeoutSeconds;
            string body = LootlioJson.ToJson(new VerifyRequest { purchaseId = purchaseId });

            while (Time.realtimeSinceStartup < deadline)
            {
                if (!LootlioHttp.IsLive)
                {
                    yield return new WaitForSecondsRealtime(1f);
                    done?.Invoke(new VerifyResponse { verified = true, status = "fulfilled", purchaseId = purchaseId }, null);
                    yield break;
                }

                VerifyResponse reply = null;
                ApiResult result = default(ApiResult);
                yield return LootlioHttp.Send("POST", VerifyRoute, body, true, r => result = r);
                if (result.success)
                    reply = LootlioJson.TryParseData<VerifyResponse>(result.text);
                if (reply != null && VerifyResponse.IsFinal(reply.status))
                {
                    done?.Invoke(reply, null);
                    yield break;
                }
                yield return new WaitForSecondsRealtime(game.verifyPollSeconds);
            }
            done?.Invoke(null, "Still waiting for the payment. If you paid, it will appear in your items shortly.");
        }

        private static CheckoutResponse MockCheckout(ShopItemDto item, string route, bool quoteOnly)
        {
            string country = Shop.ShopService.Country();
            bool india = country == "IN";
            var routes = new List<string> { "xsolla", LootlioHttp.PlatformKey == "ios" ? "apple_pay" : "google_pay" };
            long subtotal = item.displayPriceMinor;
            long tax = india ? (long)Math.Round(subtotal * 0.18) : 0;
            return new CheckoutResponse
            {
                purchaseId = quoteOnly ? null : "mock-" + Guid.NewGuid().ToString("N").Substring(0, 12),
                status = quoteOnly ? "quote" : "pending",
                selectedRoute = string.IsNullOrEmpty(route) ? routes[0] : route,
                paymentUrl = null,
                compliance = new ComplianceDto
                {
                    allowedRoutes = Newtonsoft.Json.Linq.JArray.FromObject(routes),
                    defaultRoute = routes[0],
                    complianceRuleApplied = india ? "IN: GST 18% on digital goods (mock)" : "Mock rule: no tax",
                },
                taxQuote = new TaxQuoteDto
                {
                    jurisdiction = country,
                    taxName = india ? "GST" : "Tax",
                    currency = item.displayCurrency,
                    subtotalMinor = subtotal,
                    taxMinor = tax,
                    totalMinor = subtotal + tax,
                    taxRateBps = india ? 1800 : 0,
                },
            };
        }
    }
}
