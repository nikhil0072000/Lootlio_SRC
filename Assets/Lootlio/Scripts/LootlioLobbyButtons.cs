using Lootlio.Leaderboard;
using Playlio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio
{
    /// <summary>
    /// The Sign in, Shop and Ranks tabs on the menu and level list screens.
    /// The look and every position come from Assets/Resources/UI/LobbyButtons.prefab: open it and
    /// drag a tab to move it. SceneLobby calls Ensure once per show.
    /// </summary>
    public sealed class LootlioLobbyButtons : MonoBehaviour
    {
        public const string PrefabPath = "UI/LobbyButtons";
        private const string ObjectName = "LootlioLobbyButtons";

        [SerializeField] private Canvas canvas;
        [SerializeField] private Button accountButton;
        [SerializeField] private TMP_Text accountLabel;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button ranksButton;

        [Header("Level list screen")]
        [Tooltip("The object that holds the three tabs.")]
        [SerializeField] private RectTransform tabs;
        [Tooltip("On the level list screen the tabs move to this object's position and size.")]
        [SerializeField] private RectTransform levelListPosition;

        /// <summary>Adds the tabs under parent (once). They hide and show with the lobby.</summary>
        public static void Ensure(Transform parent)
        {
            if (parent == null || parent.Find(ObjectName) != null)
                return;
            var prefab = Resources.Load<LootlioLobbyButtons>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Lootlio] Assets/Resources/" + PrefabPath + ".prefab is missing. Run Tools > Lootlio > Create Editable UI Prefabs.");
                return;
            }
            LootlioLobbyButtons buttons = Instantiate(prefab, parent, false);
            buttons.name = ObjectName;
            buttons.UseLobbyCamera(parent);
            buttons.PlaceForScreen();
        }

        private void Awake()
        {
            Playlio.Common.PlaylioEventSystemGuard.EnsureExists();
            accountButton.onClick.AddListener(OpenAccount);
            shopButton.onClick.AddListener(OpenShop);
            ranksButton.onClick.AddListener(OpenRanks);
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

        /// <summary>Draws with the lobby's own camera, so the game's popups (the shop too) open on top of the tabs.</summary>
        private void UseLobbyCamera(Transform lobby)
        {
            foreach (GameObject root in lobby.gameObject.scene.GetRootGameObjects())
            {
                foreach (Canvas other in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (other == canvas || other.worldCamera == null || other.renderMode != RenderMode.ScreenSpaceCamera)
                        continue;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = other.worldCamera;
                    canvas.planeDistance = other.planeDistance;
                    return;
                }
            }
        }

        private void PlaceForScreen()
        {
            if (tabs == null || levelListPosition == null
                || MonoSingleton<SceneControlManager>.Instance.CurrentSceneType != SceneType.Lobby)
                return;
            tabs.anchorMin = levelListPosition.anchorMin;
            tabs.anchorMax = levelListPosition.anchorMax;
            tabs.pivot = levelListPosition.pivot;
            tabs.anchoredPosition = levelListPosition.anchoredPosition;
            tabs.localScale = levelListPosition.localScale;
        }

        private void RefreshAccountLabel()
        {
            if (accountLabel == null)
                return;
            bool signedIn = PlaylioAuth.Service != null && PlaylioAuth.Service.IsSignedIn;
            accountLabel.text = signedIn ? "Profiles" : "Sign in";
        }

        private static void OpenShop()
        {
            MonoSingleton<PopupManager>.Instance.Open(PopupType.PopupShopCoin);
        }

        private static void OpenRanks()
        {
            LeaderboardScreen.Show();
        }

        private static void OpenAccount()
        {
            bool signedIn = PlaylioAuth.Service != null && PlaylioAuth.Service.IsSignedIn;
            if (signedIn || PlaylioAuth.ShowSignInScreen() == null)
                PlaylioProfiles.ShowPicker();
        }
    }
}
