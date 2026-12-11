using Lootlio.Leaderboard;
using Lootlio.Shop;
using Lootlio.Theme;
using Playlio.Auth;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio
{
    /// <summary>
    /// Three small neon buttons on the right edge of the lobby: Shop, Ranks (leaderboard), Account
    /// (sign in, or switch profile when signed in). Built in code; SceneLobby calls Ensure once per show.
    /// </summary>
    public sealed class LootlioLobbyButtons : MonoBehaviour
    {
        private const string ObjectName = "LootlioLobbyButtons";
        private const int SortingOrder = 50;   // above the lobby, below every Lootlio / Playlio screen

        private Button accountButton;

        /// <summary>Adds the buttons under parent (once). They hide and show with the lobby.</summary>
        public static void Ensure(Transform parent)
        {
            if (parent == null || parent.Find(ObjectName) != null)
                return;
            var go = new GameObject(ObjectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<LootlioLobbyButtons>().Build();
        }

        private void Build()
        {
            Playlio.Common.PlaylioEventSystemGuard.EnsureExists();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            RectTransform safe = NeonLayout.CreateSafeArea(transform);
            RectTransform column = NeonLayout.CreateVertical(safe, "Column", 18f, new RectOffset());
            column.anchorMin = column.anchorMax = new Vector2(1f, 0.5f);
            column.pivot = new Vector2(1f, 0.5f);
            column.sizeDelta = new Vector2(230f, 390f);
            column.anchoredPosition = new Vector2(-20f, 0f);

            Button shop = NeonButtonStyler.Create(column, "Shop", PlaylioNeonPalette.Magenta, PlaylioNeonPalette.Violet,
                PlaylioNeonPalette.TextPrimary, 110f, 38f);
            shop.onClick.AddListener(() => ShopScreen.Show());

            Button ranks = NeonButtonStyler.Create(column, "Ranks", PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Violet,
                PlaylioNeonPalette.Canvas, 110f, 38f);
            ranks.onClick.AddListener(() => LeaderboardScreen.Show());

            accountButton = NeonButtonStyler.Create(column, "Account", PlaylioNeonPalette.Lime, PlaylioNeonPalette.Cyan,
                PlaylioNeonPalette.Canvas, 110f, 38f);
            accountButton.onClick.AddListener(OpenAccount);
            RefreshAccountLabel();

            if (PlaylioAuth.Service != null)
            {
                PlaylioAuth.Service.SignedIn += RefreshAccountLabel;
                PlaylioAuth.Service.SignedOut += RefreshAccountLabel;
            }
        }

        private void OnDestroy()
        {
            if (PlaylioAuth.Service != null)
            {
                PlaylioAuth.Service.SignedIn -= RefreshAccountLabel;
                PlaylioAuth.Service.SignedOut -= RefreshAccountLabel;
            }
        }

        private void RefreshAccountLabel()
        {
            if (accountButton == null)
                return;
            bool signedIn = PlaylioAuth.Service != null && PlaylioAuth.Service.IsSignedIn;
            NeonButtonStyler.SetLabel(accountButton, signedIn ? "Profiles" : "Sign in");
        }

        private static void OpenAccount()
        {
            bool signedIn = PlaylioAuth.Service != null && PlaylioAuth.Service.IsSignedIn;
            if (signedIn || PlaylioAuth.ShowSignInScreen() == null)
                PlaylioProfiles.ShowPicker();
        }
    }
}
