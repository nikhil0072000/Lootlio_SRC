using System;
using System.Collections;
using Lootlio.Api;
using Playlio.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Playlio.Auth
{
    /// <summary>
    /// Full-screen Sign In / Sign Up overlay. The look and every position come from
    /// Assets/Resources/UI/SignInScreen.prefab (open it to restyle or move things); this script only
    /// holds the behaviour. Blocks the game behind it until the player signs in, signs up or plays as guest.
    /// </summary>
    public sealed class PlaylioAuthScreen : MonoBehaviour
    {
        public const string PrefabPath = "UI/SignInScreen";
        private const int MinPasswordLength = 8;    // client-side check; the server has the final say
        private const int MaxPasswordLength = 128;
        private const float CloseDelaySeconds = 0.8f;

        public event Action Closed;

        [Header("Sign In / Sign Up tabs")]
        [SerializeField] private Button signInTab;
        [Tooltip("Shown only while Sign In is the chosen tab.")]
        [SerializeField] private GameObject signInSelected;
        [SerializeField] private Button signUpTab;
        [Tooltip("Shown only while Sign Up is the chosen tab.")]
        [SerializeField] private GameObject signUpSelected;

        [Header("Form")]
        [SerializeField] private TMP_InputField nameField;
        [SerializeField] private TMP_InputField emailField;
        [SerializeField] private TMP_InputField passwordField;
        [SerializeField] private Button primaryButton;
        [SerializeField] private TMP_Text primaryLabel;
        [SerializeField] private Button forgotButton;
        [SerializeField] private Button termsButton;
        [Tooltip("The tick shown when the terms are accepted.")]
        [SerializeField] private GameObject termsTick;

        [Header("Google / Facebook")]
        [SerializeField] private GameObject socialDivider;
        [SerializeField] private GameObject socialRow;
        [SerializeField] private Button googleButton;
        [SerializeField] private Button facebookButton;

        [Header("Other")]
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button guestButton;
        [Tooltip("Warning shown only in test builds without a server.")]
        [SerializeField] private GameObject mockTag;

        private PlaylioAuthService service;
        private bool signUpMode;
        private bool busy;
        private bool termsAccepted;

        /// <summary>Shows the screen under parent (a DontDestroyOnLoad object). Null if the prefab is missing.</summary>
        public static PlaylioAuthScreen Show(Transform parent, PlaylioAuthService authService)
        {
            var prefab = Resources.Load<PlaylioAuthScreen>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Playlio] Assets/Resources/" + PrefabPath + ".prefab is missing. Run Tools > Lootlio > Create Editable UI Prefabs.");
                return null;
            }
            PlaylioEventSystemGuard.EnsureExists();   // exactly one EventSystem; never a second
            PlaylioAuthScreen screen = Instantiate(prefab, parent, false);
            screen.name = "PlaylioAuthScreen";
            screen.service = authService;
            screen.mockTag.SetActive(authService != null && authService.IsMock);   // never mistake a test build for live
            screen.SetSocialVisible(null);   // hidden until GET /api/v1/auth/providers answers
            screen.SetMode(false);
            screen.LoadProviders();
            return screen;
        }

        private void Awake()
        {
            passwordField.characterLimit = MaxPasswordLength;
            signInTab.onClick.AddListener(() => SetMode(false));
            signUpTab.onClick.AddListener(() => SetMode(true));
            termsButton.onClick.AddListener(ToggleTerms);
            primaryButton.onClick.AddListener(Submit);
            forgotButton.onClick.AddListener(ForgotPassword);
            googleButton.onClick.AddListener(() => SocialSignIn(SocialProviders.Google));
            facebookButton.onClick.AddListener(() => SocialSignIn(SocialProviders.Facebook));
            guestButton.onClick.AddListener(Close);
        }

        // ---------------- behaviour ----------------

        private void SetMode(bool signUp)
        {
            signUpMode = signUp;
            signInSelected.SetActive(!signUp);
            signUpSelected.SetActive(signUp);
            nameField.gameObject.SetActive(signUp);
            termsButton.gameObject.SetActive(signUp);
            forgotButton.gameObject.SetActive(!signUp);
            termsTick.SetActive(termsAccepted);
            primaryLabel.text = signUp ? "Create Account" : "Sign In";
            SetStatus(signUp ? "Create your VYBELIO account." : "Welcome to VYBELIO", PlaylioNeonPalette.TextSecondary);
        }

        private void Submit()
        {
            if (busy || !Validate())
                return;

            SetBusy(true);
            string email = emailField.text.Trim();
            string password = passwordField.text;

            if (signUpMode)
            {
                SetStatus("Creating account…", PlaylioNeonPalette.Cyan);
                service.SignUp(nameField.text.Trim(), email, password, termsAccepted, OnAuthResult);
            }
            else
            {
                SetStatus("Signing in…", PlaylioNeonPalette.Cyan);
                service.SignIn(email, password, OnAuthResult);
            }
        }

        private void OnAuthResult(bool ok, string message)
        {
            if (this == null)
                return;   // screen was closed while the request ran

            if (ok)
            {
                passwordField.text = string.Empty;
                SetStatus(message, PlaylioNeonPalette.Lime);
                StartCoroutine(CloseAfterDelay());
            }
            else
            {
                SetBusy(false);
                SetStatus(message, PlaylioNeonPalette.Red);
            }
        }

        private bool Validate()
        {
            if (signUpMode && string.IsNullOrWhiteSpace(nameField.text))
            {
                SetStatus("Enter your display name.", PlaylioNeonPalette.Orange);
                return false;
            }
            if (!IsEmail(emailField.text.Trim()))
            {
                SetStatus("Enter a valid email address.", PlaylioNeonPalette.Orange);
                return false;
            }
            int length = passwordField.text.Length;
            if (length < MinPasswordLength)
            {
                SetStatus("Password must contain at least 8 characters.", PlaylioNeonPalette.Orange);
                return false;
            }
            if (length > MaxPasswordLength)
            {
                SetStatus("Password must be 128 characters or fewer.", PlaylioNeonPalette.Orange);
                return false;
            }
            if (signUpMode && !termsAccepted)
            {
                SetStatus("Please accept the terms to create an account.", PlaylioNeonPalette.Orange);
                return false;
            }
            return true;
        }

        private static bool IsEmail(string email)
        {
            int at = email.IndexOf('@');
            return at > 0 && at < email.Length - 1;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            signInTab.interactable = !value;
            signUpTab.interactable = !value;
            primaryButton.interactable = !value;
            guestButton.interactable = !value;
            termsButton.interactable = !value;
            forgotButton.interactable = !value;
            RefreshSocialButtons();
        }

        // ---------------- terms, password reset, Google / Facebook ----------------

        private void ToggleTerms()
        {
            termsAccepted = !termsAccepted;
            termsTick.SetActive(termsAccepted);
        }

        private void ForgotPassword()
        {
            if (busy)
                return;
            string email = emailField.text.Trim();
            if (!IsEmail(email))
            {
                SetStatus("Type your email above, then tap \"Forgot password?\".", PlaylioNeonPalette.Orange);
                return;
            }

            SetBusy(true);
            SetStatus("Sending reset link…", PlaylioNeonPalette.Cyan);
            service.RequestPasswordReset(email, (ok, message) =>
            {
                if (this == null)
                    return;
                SetBusy(false);
                SetStatus(message, ok ? PlaylioNeonPalette.Lime : PlaylioNeonPalette.Red);
            });
        }

        private void LoadProviders()
        {
            if (service == null)
                return;
            service.LoadProviders(providers =>
            {
                if (this != null)
                    SetSocialVisible(providers);
            });
        }

        /// <summary>Shows the buttons listed in "supported"; those not in "social" stay disabled.</summary>
        private void SetSocialVisible(ProvidersResponse providers)
        {
            bool google = providers != null && providers.supported != null && providers.supported.Contains(SocialProviders.Google);
            bool facebook = providers != null && providers.supported != null && providers.supported.Contains(SocialProviders.Facebook);
            googleButton.gameObject.SetActive(google);
            facebookButton.gameObject.SetActive(facebook);
            socialRow.SetActive(google || facebook);
            socialDivider.SetActive(google || facebook);
            RefreshSocialButtons();
        }

        private void RefreshSocialButtons()
        {
            ProvidersResponse providers = service != null ? service.Providers : null;
            googleButton.interactable = !busy && providers != null && providers.IsConfigured(SocialProviders.Google);
            facebookButton.interactable = !busy && providers != null && providers.IsConfigured(SocialProviders.Facebook);
        }

        private void SocialSignIn(string provider)
        {
            if (busy)
                return;
            if (signUpMode && !termsAccepted)
            {
                SetStatus("Please accept the terms to create an account.", PlaylioNeonPalette.Orange);
                return;
            }

            SetBusy(true);
            SetStatus(provider == SocialProviders.Facebook ? "Signing in with Facebook…" : "Signing in with Google…", PlaylioNeonPalette.Cyan);
            service.SignInWithProvider(provider, signUpMode && termsAccepted, OnAuthResult);
        }

        private void SetStatus(string message, Color color)
        {
            statusLabel.text = message;
            statusLabel.color = color;
        }

        private IEnumerator CloseAfterDelay()
        {
            yield return new WaitForSecondsRealtime(CloseDelaySeconds);
            Close();
        }

        private void Close()
        {
            Closed?.Invoke();
            Destroy(gameObject);
        }
    }
}
