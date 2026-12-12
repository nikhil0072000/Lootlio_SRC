using System.Collections.Generic;
using Lootlio.Api;
using Playlio.Auth;
using Playlio.Common;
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
    /// The look and every position come from Assets/Resources/UI/CheckoutScreen.prefab.
    /// </summary>
    public sealed class PaymentScreen : MonoBehaviour
    {
        public const string PrefabPath = "UI/CheckoutScreen";
        private const string Rupee = "₹";

        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text subtitleLabel;
        [SerializeField] private TMP_Text quoteLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button payButton;
        [SerializeField] private TMP_Text payLabel;
        [SerializeField] private Button closeButton;

        [Header("Payment methods (copied once per method)")]
        [SerializeField] private RectTransform routeRow;
        [Tooltip("Look of a payment method that is not chosen. Keep it switched off.")]
        [SerializeField] private Button routeTemplate;
        [Tooltip("Look of the chosen payment method. Keep it switched off.")]
        [SerializeField] private Button routeSelectedTemplate;

        private ShopItemDto item;
        private string route;
        private bool busy;
        private readonly List<Button> routeButtons = new List<Button>();
        private int quoteVersion;

        /// <summary>Opens the checkout for an item. Null if the prefab is missing.</summary>
        public static PaymentScreen Show(ShopItemDto shopItem)
        {
            var prefab = Resources.Load<PaymentScreen>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Lootlio] Assets/Resources/" + PrefabPath + ".prefab is missing. Run Tools > Lootlio > Create Editable UI Prefabs.");
                return null;
            }
            PlaylioEventSystemGuard.EnsureExists();
            PaymentScreen screen = Instantiate(prefab);
            screen.name = "PaymentScreen";
            DontDestroyOnLoad(screen.gameObject);
            screen.item = shopItem;
            screen.Fill();
            screen.RequestQuote();
            return screen;
        }

        private void Awake()
        {
            payButton.onClick.AddListener(Pay);
            closeButton.onClick.AddListener(Close);
        }

        private void Fill()
        {
            routeTemplate.gameObject.SetActive(false);
            routeSelectedTemplate.gameObject.SetActive(false);
            titleLabel.text = item.title;
            subtitleLabel.text = item.subtitle ?? string.Empty;
            payButton.interactable = false;
            SetStatus(LootlioHttp.IsLive ? string.Empty : "Mock mode: nothing will be charged.", PlaylioNeonPalette.Orange);
        }

        /// <summary>Writes "Rs " when the label's font has no rupee sign (it would show as an empty box).</summary>
        private string Readable(string price)
        {
            bool missing = quoteLabel.font != null && !quoteLabel.font.HasCharacter(Rupee[0], true, true);
            return missing ? price.Replace(Rupee, "Rs ") : price;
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
                quoteLabel.text = Readable(
                    "Price:  " + LootlioJson.FormatMinor(tax.Subtotal, currency) + "\n"
                    + taxName + rate + ":  " + LootlioJson.FormatMinor(tax.Tax, currency) + "\n"
                    + "<b><color=#9EF01A>Total:  " + LootlioJson.FormatMinor(tax.Total, currency) + "</color></b>\n"
                    + "<size=70%><color=#B7C1D6>" + (compliance.complianceRuleApplied ?? string.Empty)
                    + (string.IsNullOrEmpty(tax.jurisdiction) ? string.Empty : "  ·  " + tax.jurisdiction) + "</color></size>");
            }
            else
            {
                quoteLabel.text = "Total:  " + Readable(item.DisplayPrice) + "\n<size=70%><color=#B7C1D6>Tax is added at payment if it applies.</color></size>";
            }

            bool blocked = compliance.parentalConsentRequired || (!LootlioHttp.IsLive && IsMinorProfile());
            if (compliance.parentalConsentRequired)
                SetStatus("A parent or guardian must approve purchases for this profile.", PlaylioNeonPalette.Orange);
            payButton.interactable = !busy && !blocked && !string.IsNullOrEmpty(route);
            payLabel.text = route != null ? "Pay with " + PaymentService.RouteLabel(route) : "No payment method available";
        }

        private void BuildRouteButtons(List<string> allowed)
        {
            foreach (Button old in routeButtons)
            {
                old.gameObject.SetActive(false);   // leaves the row now; Destroy waits for the end of the frame
                Destroy(old.gameObject);
            }
            routeButtons.Clear();
            foreach (string name in allowed)
            {
                string target = name;
                Button button = Instantiate(name == route ? routeSelectedTemplate : routeTemplate, routeRow, false);
                button.name = "Method " + name;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                    label.text = PaymentService.RouteLabel(name);
                button.onClick.AddListener(() => PickRoute(target));
                button.interactable = !busy;
                button.gameObject.SetActive(true);
                routeButtons.Add(button);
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
