using System.Collections.Generic;
using Lootlio.Api;
using Lootlio.Theme;
using Playlio.Auth;
using Playlio.Profiles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio.Payments
{
    /// <summary>
    /// Checkout page: the item, the payment methods the server allows for this platform / country
    /// (Xsolla, Google Pay, Apple Pay, ...), the tax quote (subtotal, tax, total, rule applied) and Pay.
    /// Pay opens the secure payment page in the browser, then waits for the server to confirm.
    /// </summary>
    public sealed class PaymentScreen : MonoBehaviour
    {
        private const int SortingOrder = 1200;

        private ShopItemDto item;
        private string route;
        private bool busy;
        private RectTransform routeRow;
        private readonly List<Button> routeButtons = new List<Button>();
        private readonly List<string> routes = new List<string>();
        private TextMeshProUGUI quoteLabel;
        private TextMeshProUGUI statusLabel;
        private Button payButton;
        private int quoteVersion;

        public static PaymentScreen Show(ShopItemDto shopItem)
        {
            var go = new GameObject("PaymentScreen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            var screen = go.AddComponent<PaymentScreen>();
            screen.item = shopItem;
            screen.Build();
            screen.RequestQuote();
            return screen;
        }

        private void Build()
        {
            RectTransform body = NeonLayout.CreateScreen(gameObject, SortingOrder, "Checkout", Close);

            Color start;
            Color end;
            PlaylioNeonPalette.Gradient(item.accentTheme, out start, out end);
            RectTransform card = NeonLayout.CreateCard(body, start, 170f);
            TextMeshProUGUI title = NeonLabelStyler.Create(card, "<b>" + item.title + "</b>\n<size=70%><color=#B7C1D6>"
                + (item.subtitle ?? string.Empty) + "</color></size>", 42f, PlaylioNeonPalette.TextPrimary);
            NeonLayout.Stretch(title.rectTransform, 24f, 24f, 10f, 10f);

            TextMeshProUGUI methods = NeonLabelStyler.Create(body, "Payment method", 36f, PlaylioNeonPalette.TextSecondary);
            NeonLayout.SetHeight(methods.gameObject, 56f);
            routeRow = NeonLayout.CreateRow(body, 100f, 12f);

            quoteLabel = NeonLabelStyler.Create(body, string.Empty, 38f, PlaylioNeonPalette.TextPrimary, false, TextAlignmentOptions.TopLeft);
            NeonLayout.SetHeight(quoteLabel.gameObject, 330f);

            payButton = NeonButtonStyler.Create(body, "Pay", PlaylioNeonPalette.Lime, PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Canvas, 130f, 46f);
            payButton.onClick.AddListener(Pay);
            payButton.interactable = false;

            statusLabel = NeonLabelStyler.Create(body, string.Empty, 36f, PlaylioNeonPalette.TextSecondary);
            NeonLayout.SetHeight(statusLabel.gameObject, 150f);

            if (!LootlioHttp.IsLive)
                SetStatus("Mock mode: nothing will be charged.", PlaylioNeonPalette.Orange);
        }

        private void RequestQuote()
        {
            if (IsMinorProfile() && !LootlioHttp.IsLive)
            {
                // mock mode mirrors the server rule: minors need a parent's approval
                SetStatus("A parent or guardian must approve purchases for this profile.", PlaylioNeonPalette.Orange);
            }

            quoteLabel.text = "Getting price and tax…";
            int version = ++quoteVersion;
            PaymentService.Quote(item, route, (quote, error) =>
            {
                if (this == null || version != quoteVersion)
                    return;
                if (quote == null)
                {
                    quoteLabel.text = string.Empty;
                    SetStatus(error, PlaylioNeonPalette.Red);
                    payButton.interactable = false;
                    return;
                }
                ShowQuote(quote);
            });
        }

        private void ShowQuote(CheckoutResponse quote)
        {
            ComplianceDto compliance = quote.compliance ?? new ComplianceDto();
            List<string> allowed = compliance.RouteNames;
            if (allowed.Count == 0 && !string.IsNullOrEmpty(item.defaultBillingRoute))
                allowed.Add(item.defaultBillingRoute);
            if (string.IsNullOrEmpty(route) || !allowed.Contains(route))
                route = !string.IsNullOrEmpty(quote.selectedRoute) && allowed.Contains(quote.selectedRoute) ? quote.selectedRoute
                    : !string.IsNullOrEmpty(compliance.defaultRoute) ? compliance.defaultRoute
                    : allowed.Count > 0 ? allowed[0] : null;
            BuildRouteButtons(allowed);

            TaxQuoteDto tax = quote.taxQuote;
            string currency = tax != null && !string.IsNullOrEmpty(tax.currency) ? tax.currency : item.displayCurrency;
            if (tax != null)
            {
                string taxName = string.IsNullOrEmpty(tax.taxName) ? "Tax" : tax.taxName;
                string rate = tax.RatePercent > 0 ? " (" + tax.RatePercent.ToString("0.##") + "%)" : string.Empty;
                quoteLabel.text =
                    "Price:  " + LootlioJson.FormatMinor(tax.Subtotal, currency) + "\n"
                    + taxName + rate + ":  " + LootlioJson.FormatMinor(tax.Tax, currency) + "\n"
                    + "<b><color=#9EF01A>Total:  " + LootlioJson.FormatMinor(tax.Total, currency) + "</color></b>\n"
                    + "<size=70%><color=#B7C1D6>" + (compliance.complianceRuleApplied ?? string.Empty)
                    + (string.IsNullOrEmpty(tax.jurisdiction) ? string.Empty : "  ·  " + tax.jurisdiction) + "</color></size>";
            }
            else
            {
                quoteLabel.text = "Total:  " + item.DisplayPrice + "\n<size=70%><color=#B7C1D6>Tax is added at payment if it applies.</color></size>";
            }

            bool blocked = compliance.parentalConsentRequired || (!LootlioHttp.IsLive && IsMinorProfile());
            if (compliance.parentalConsentRequired)
                SetStatus("A parent or guardian must approve purchases for this profile.", PlaylioNeonPalette.Orange);
            payButton.interactable = !busy && !blocked && !string.IsNullOrEmpty(route);
            NeonButtonStyler.SetLabel(payButton, route != null ? "Pay with " + PaymentService.RouteLabel(route) : "No payment method available");
        }

        private void BuildRouteButtons(List<string> allowed)
        {
            bool same = allowed.Count == routes.Count;
            for (int i = 0; same && i < allowed.Count; i++)
                same = allowed[i] == routes[i];
            if (!same)
            {
                NeonLayout.DestroyChildren(routeRow);
                routeButtons.Clear();
                routes.Clear();
                foreach (string name in allowed)
                {
                    string target = name;
                    Button button = NeonButtonStyler.Create(routeRow, PaymentService.RouteLabel(name), PlaylioNeonPalette.Cyan,
                        PlaylioNeonPalette.Violet, PlaylioNeonPalette.Canvas, 100f, 30f);
                    button.onClick.AddListener(() => PickRoute(target));
                    routeButtons.Add(button);
                    routes.Add(name);
                }
            }
            for (int i = 0; i < routeButtons.Count; i++)
            {
                if (routes[i] == route)
                    NeonButtonStyler.Apply(routeButtons[i], PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Violet, PlaylioNeonPalette.Canvas);
                else
                    NeonButtonStyler.ApplyFlat(routeButtons[i], PlaylioNeonPalette.TextSecondary);
                routeButtons[i].interactable = !busy;
            }
        }

        private void PickRoute(string name)
        {
            if (busy || name == route)
                return;
            route = name;
            RequestQuote();   // tax and rules can differ per route
        }

        private void Pay()
        {
            if (busy || string.IsNullOrEmpty(route))
                return;
            SetBusy(true);
            SetStatus("Starting secure payment…", PlaylioNeonPalette.Cyan);

            PaymentService.Checkout(item, route, (checkout, error) =>
            {
                if (this == null)
                    return;
                if (checkout == null)
                {
                    SetBusy(false);
                    SetStatus(error, PlaylioNeonPalette.Red);
                    return;
                }

                if (string.IsNullOrEmpty(checkout.purchaseId))
                {
                    SetBusy(false);
                    SetStatus("The payment could not be started.", PlaylioNeonPalette.Red);
                    return;
                }

                // Saved before the page opens, so a late payment still gives the boosters.
                BoosterPurchases.Default.Record(checkout.purchaseId, item.sku);
                if (string.IsNullOrEmpty(checkout.paymentUrl))
                {
                    WaitForPayment(checkout.purchaseId);
                    return;
                }

                SetStatus("Your payment page is ready.", PlaylioNeonPalette.Cyan);
                PaymentPageOpener.Open(checkout.paymentUrl, opened =>
                {
                    if (opened)
                    {
                        WaitForPayment(checkout.purchaseId);
                        return;
                    }
                    if (this == null)
                        return;
                    SetBusy(false);
                    SetStatus("The payment page was not opened. You were not charged.", PlaylioNeonPalette.Orange);
                });
            });
        }

        private void WaitForPayment(string purchaseId)
        {
            if (this != null)
                SetStatus("Waiting for payment confirmation…\nFinish paying on the page that opened, then come back.", PlaylioNeonPalette.Cyan);
            PaymentService.WaitForResult(purchaseId, (result, error) =>
            {
                // Also when this screen was closed: the player has paid.
                if (result != null)
                    BoosterPurchases.Default.Settle(purchaseId, result.status);
                OnVerified(result, error);
            });
        }

        private void OnVerified(VerifyResponse result, string error)
        {
            if (this == null)
                return;
            SetBusy(false);
            if (result == null)
            {
                SetStatus(error, PlaylioNeonPalette.Orange);
                return;
            }
            switch (result.status)
            {
                case "fulfilled":
                    SetStatus("Purchase complete! " + item.title + (IsBooster() ? " was added to your boosters." : " is yours.") + (string.IsNullOrEmpty(result.orderNumber) ? string.Empty : "\nOrder " + result.orderNumber), PlaylioNeonPalette.Lime);
                    payButton.interactable = false;
                    break;
                case "canceled":
                    SetStatus("Payment canceled. You were not charged.", PlaylioNeonPalette.Orange);
                    break;
                case "refunded":
                    SetStatus("This payment was refunded.", PlaylioNeonPalette.Orange);
                    break;
                default:
                    SetStatus("The payment failed. You were not charged.", PlaylioNeonPalette.Red);
                    break;
            }
        }

        private bool IsBooster()
        {
            Booster.BoosterType type;
            int amount;
            return Lootlio.Shop.BoosterCatalog.TryParse(item.sku, out type, out amount);
        }

        private static bool IsMinorProfile()
        {
            PlayerProfile profile = PlaylioProfiles.Service != null ? PlaylioProfiles.Service.CurrentProfile : null;
            return profile != null && profile.age > 0 && profile.age < 18;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            payButton.interactable = !value && !string.IsNullOrEmpty(route);
            for (int i = 0; i < routeButtons.Count; i++)
                routeButtons[i].interactable = !value;
        }

        private void SetStatus(string message, Color color)
        {
            statusLabel.text = message;
            statusLabel.color = color;
        }

        private void Close()
        {
            Destroy(gameObject);
        }
    }
}
