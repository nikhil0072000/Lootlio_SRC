using System;
using System.IO;
using Lootlio.Payments;
using Lootlio.Shop;
using Playlio.Auth;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lootlio.EditorTools
{
    /// <summary>
    /// Tools > Lootlio > Create Editable UI Prefabs
    ///
    /// Creates the sign-in, checkout and lobby tab prefabs in Assets/Resources/UI with the project's own
    /// artwork, and connects the booster rows in the game's shop popup. It only makes what is missing:
    /// a prefab that already exists is never changed, so hand edits are safe. To get the default look of
    /// one screen back, delete its prefab and run the menu item again.
    /// </summary>
    public static class EditableUiBuilder
    {
        public const string SignInPath = Folder + "/SignInScreen.prefab";
        public const string CheckoutPath = Folder + "/CheckoutScreen.prefab";
        public const string LobbyPath = Folder + "/LobbyButtons.prefab";
        public const string ShopPath = "Assets/Prefab/UIPopupShopCoin 2.prefab";

        private const string LogPrefix = "[Lootlio] ";
        private const string Folder = "Assets/Resources/UI";
        private const string OldShopScreen = "Assets/Lootlio/Scripts/Shop/ShopScreen.cs";
        private const string Art = "Assets/EM_Sprites/BG/";
        private const string GameArt = "Assets/DM_Sprites/";
        private const int UILayer = 5;
        private const float CanvasPixelsPerUnit = 100f;

        private static readonly Vector2 ScreenSize = new Vector2(1080f, 1920f);
        private static readonly Vector2 LobbySize = new Vector2(720f, 1280f);   // same as the game's lobby canvas
        private static readonly Color PanelColor = new Color(0.03f, 0.04f, 0.1f, 0.88f);

        /// <summary>Entry for the agent workflow (menu or Unity CLI -executeMethod).</summary>
        [MenuItem("Agent/CreateEditableUi")]
        public static void Run()
        {
            Build();
        }

        [MenuItem("Tools/Lootlio/Create Editable UI Prefabs")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "stop Play mode first. Nothing was changed.");
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Resources", "UI");

            CreateIfMissing(SignInPath, BuildSignIn);
            CreateIfMissing(CheckoutPath, BuildCheckout);
            CreateIfMissing(LobbyPath, BuildLobby);
            ConnectShopPopup();
            if (File.Exists(OldShopScreen) && AssetDatabase.DeleteAsset(OldShopScreen))
                Debug.Log(LogPrefix + "removed the old code-built shop: " + OldShopScreen);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "editable UI is ready.");
        }

        private static void CreateIfMissing(string path, Func<GameObject> build)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                Debug.Log(LogPrefix + "kept the existing " + path);
                return;
            }
            GameObject root = build();
            try
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = UILayer;
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved)
                    throw new InvalidOperationException("Could not save " + path);
                Debug.Log(LogPrefix + "created " + path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ sign in

        private static GameObject BuildSignIn()
        {
            GameObject root = CreateScreen("SignInScreen", 1000);
            CreateImage(root.transform, "Logo", Load(Art + "VYBELIO Neon Emoji Badge.png"), new Vector2(0f, 745f), new Vector2(520f, 340f)).preserveAspect = true;
            TMP_Text mockTag = CreateLabel(root.transform, "MockTag", "MOCK MODE: no server", 34f, PlaylioNeonPalette.Orange, new Vector2(0f, 540f), new Vector2(900f, 50f));
            RectTransform panel = CreatePanel(root.transform, new Vector2(0f, -130f), new Vector2(940f, 1270f));

            GameObject signInSelected;
            GameObject signUpSelected;
            Button signInTab = CreateTab(panel, "SignInTab", "Sign In", new Vector2(-215f, 540f), out signInSelected);
            Button signUpTab = CreateTab(panel, "SignUpTab", "Sign Up", new Vector2(215f, 540f), out signUpSelected);
            TMP_InputField email = CreateInput(panel, "EmailField", "Email", TMP_InputField.ContentType.EmailAddress, 410f);
            TMP_InputField password = CreateInput(panel, "PasswordField", "Password (8+ characters)", TMP_InputField.ContentType.Password, 280f);

            // Sign Up shows the name field and the terms; Sign In shows "Forgot password?" in the same place.
            TMP_InputField displayName = CreateInput(panel, "NameField", "Display name", TMP_InputField.ContentType.Standard, 150f);
            Button forgot = CreateFlatButton(panel, "ForgotButton", "Forgot password?", PlaylioNeonPalette.CyanSoft, new Vector2(0f, 150f), new Vector2(840f, 90f), 36f);
            Button terms = CreateFlatButton(panel, "TermsButton", "I accept the Terms & Privacy Policy", PlaylioNeonPalette.TextSecondary, new Vector2(0f, 35f), new Vector2(840f, 90f), 34f);
            Image tickBox = CreateImage(terms.transform, "TickBox", UiSprite(), new Vector2(-370f, 0f), new Vector2(56f, 56f));
            tickBox.type = Image.Type.Sliced;
            tickBox.color = PlaylioNeonPalette.Border;
            Image tick = CreateImage(tickBox.transform, "Tick", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"), Vector2.zero, new Vector2(48f, 48f));
            tick.color = PlaylioNeonPalette.Lime;

            Button primary = CreateArtButton(panel, "PrimaryButton", "Sign In", "SR_button_green.png", new Vector2(0f, -95f), new Vector2(840f, 135f), 50f);
            TMP_Text divider = CreateLabel(panel, "SocialDivider", "or continue with", 34f, PlaylioNeonPalette.TextSecondary, new Vector2(0f, -205f), new Vector2(840f, 50f));
            RectTransform social = CreateRow(panel, "SocialRow", new Vector2(0f, -295f), new Vector2(840f, 110f));
            Button google = CreateColorButton(social, "GoogleButton", "Google", PlaylioNeonPalette.GoogleStart);
            Button facebook = CreateColorButton(social, "FacebookButton", "Facebook", PlaylioNeonPalette.FacebookStart);
            TMP_Text status = CreateLabel(panel, "StatusLabel", "Welcome to VYBELIO", 36f, PlaylioNeonPalette.TextSecondary, new Vector2(0f, -420f), new Vector2(840f, 115f));
            Button guest = CreateFlatButton(panel, "GuestButton", "Play as guest", PlaylioNeonPalette.TextPrimary, new Vector2(0f, -545f), new Vector2(840f, 100f), 42f);

            Wire(root.AddComponent<PlaylioAuthScreen>(),
                "signInTab", signInTab, "signInSelected", signInSelected,
                "signUpTab", signUpTab, "signUpSelected", signUpSelected,
                "nameField", displayName, "emailField", email, "passwordField", password,
                "primaryButton", primary, "primaryLabel", primary.GetComponentInChildren<TMP_Text>(true),
                "forgotButton", forgot, "termsButton", terms, "termsTick", tick.gameObject,
                "socialDivider", divider.gameObject, "socialRow", social.gameObject,
                "googleButton", google, "facebookButton", facebook,
                "statusLabel", status, "guestButton", guest, "mockTag", mockTag.gameObject);
            return root;
        }

        // ------------------------------------------------------------------ checkout

        private static GameObject BuildCheckout()
        {
            GameObject root = CreateScreen("CheckoutScreen", 1200);
            CreateImage(root.transform, "Logo", Load(Art + "VYBELIO Neon Emoji Badge.png"), new Vector2(0f, 745f), new Vector2(520f, 340f)).preserveAspect = true;
            RectTransform panel = CreatePanel(root.transform, new Vector2(0f, -100f), new Vector2(940f, 1250f));

            CreateLabel(panel, "Heading", "Checkout", 60f, PlaylioNeonPalette.Cyan, new Vector2(0f, 545f), new Vector2(640f, 90f));
            Image cross = CreateImage(panel, "CloseButton", Load(GameArt + "SR_button_cancel.png"), new Vector2(395f, 545f), new Vector2(100f, 112f));
            Button close = AddButton(cross);

            TMP_Text title = CreateLabel(panel, "ItemTitle", "Item name", 48f, PlaylioNeonPalette.TextPrimary, new Vector2(0f, 420f), new Vector2(840f, 70f));
            TMP_Text subtitle = CreateLabel(panel, "ItemSubtitle", "Item description", 32f, PlaylioNeonPalette.TextSecondary, new Vector2(0f, 355f), new Vector2(840f, 60f));
            CreateLabel(panel, "MethodHeading", "Payment method", 36f, PlaylioNeonPalette.TextSecondary, new Vector2(0f, 265f), new Vector2(840f, 56f));

            RectTransform row = CreateRow(panel, "MethodRow", new Vector2(0f, 170f), new Vector2(840f, 105f));
            Button normal = CreateFlatButton(row, "MethodNormal", "Method", PlaylioNeonPalette.TextSecondary, Vector2.zero, new Vector2(260f, 105f), 32f);
            Button selected = CreateArtButton(row, "MethodSelected", "Method", "SR_button_bule.png", Vector2.zero, new Vector2(260f, 105f), 32f);
            normal.gameObject.SetActive(false);
            selected.gameObject.SetActive(false);

            TMP_Text quote = CreateLabel(panel, "PriceLabel", "Price and tax", 40f, PlaylioNeonPalette.TextPrimary, new Vector2(0f, -70f), new Vector2(800f, 320f));
            quote.alignment = TextAlignmentOptions.TopLeft;
            Button pay = CreateArtButton(panel, "PayButton", "Pay", "SR_button_green.png", new Vector2(0f, -330f), new Vector2(840f, 140f), 48f);
            TMP_Text status = CreateLabel(panel, "StatusLabel", string.Empty, 36f, PlaylioNeonPalette.TextSecondary, new Vector2(0f, -500f), new Vector2(840f, 170f));

            Wire(root.AddComponent<PaymentScreen>(),
                "titleLabel", title, "subtitleLabel", subtitle, "quoteLabel", quote, "statusLabel", status,
                "payButton", pay, "payLabel", pay.GetComponentInChildren<TMP_Text>(true), "closeButton", close,
                "routeRow", row, "routeTemplate", normal, "routeSelectedTemplate", selected);
            return root;
        }

        // ------------------------------------------------------------------ lobby tabs

        private static GameObject BuildLobby()
        {
            GameObject root = CreateCanvas("LobbyButtons", 50, LobbySize, CanvasScaler.ScreenMatchMode.MatchWidthOrHeight);

            // No layout group: every tab can be dragged on its own.
            RectTransform tabs = CreateRect(root.transform, "Tabs", new Vector2(0f, 30f), new Vector2(690f, 110f));
            Button account = CreateLobbyTab(tabs, "SignInTab", "Sign in", -230f);
            Button shop = CreateLobbyTab(tabs, "ShopTab", "Shop", 0f);
            Button ranks = CreateLobbyTab(tabs, "RanksTab", "Ranks", 230f);

            // Free strip under the level list.
            RectTransform listPosition = CreateRect(root.transform, "LevelListPosition", new Vector2(0f, 48f), new Vector2(690f, 110f));
            listPosition.anchorMin = listPosition.anchorMax = new Vector2(0.5f, 0f);
            listPosition.anchoredPosition = new Vector2(0f, 48f);
            listPosition.localScale = new Vector3(0.8f, 0.8f, 1f);

            Wire(root.AddComponent<LootlioLobbyButtons>(),
                "canvas", root.GetComponent<Canvas>(),
                "accountButton", account, "accountLabel", account.GetComponentInChildren<TMP_Text>(true),
                "shopButton", shop, "ranksButton", ranks, "tabs", tabs, "levelListPosition", listPosition);
            return root;
        }

        private static Button CreateLobbyTab(RectTransform parent, string name, string text, float x)
        {
            // the empty neon frame the menu's Level button uses
            Image frame = CreateImage(parent, name, Load(Art + "spritesheet2.png", "spritesheet2_3"), new Vector2(x, 0f), new Vector2(205f, 106f));
            frame.raycastTarget = true;
            TMP_Text label = CreateLabel(frame.transform, "Label", text, 34f, PlaylioNeonPalette.TextPrimary, Vector2.zero, new Vector2(175f, 60f));
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 34f;
            return AddButton(frame);
        }

        // ------------------------------------------------------------------ the game's shop popup

        private static void ConnectShopPopup()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ShopPath);
            try
            {
                if (root.GetComponentInChildren<BoosterShopRow>(true) != null)
                {
                    Debug.Log(LogPrefix + "kept the existing booster rows in " + ShopPath);
                    return;
                }

                // Unity cannot save a prefab with "Missing (Script)" slots; they do nothing, so clear them.
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);
                    if (removed > 0)
                        Debug.Log(LogPrefix + "cleared " + removed + " missing script slot(s) on " + child.name);
                }

                var popup = root.GetComponent<PopupShopCoin>();
                Transform list = Find(root.transform, "ShopList");
                AddShopBackground(Find(root.transform, "PanelBack"));
                Find(root.transform, "TextLevel").GetComponent<Text>().text = "Shop";
                Find(list, "RemoveAds").gameObject.SetActive(false);
                Find(list, "Restore").gameObject.SetActive(false);

                var types = new[]
                {
                    Booster.BoosterType.Hammer, Booster.BoosterType.CandyPack, Booster.BoosterType.Shuffle,
                    Booster.BoosterType.HBomb, Booster.BoosterType.VBomb
                };
                var icons = new[] { "Reward_Hammer.png", "Reward_Candy.png", "Reward_Shuffle.png", "Reward_HBomb.png", "Reward_VBomb.png" };

                var so = new SerializedObject(popup);
                SerializedProperty rows = so.FindProperty("boosterRows");
                rows.arraySize = types.Length;
                for (int i = 0; i < types.Length; i++)
                {
                    Transform row = Find(list, "0" + (i + 1));
                    row.SetSiblingIndex(i);
                    rows.GetArrayElementAtIndex(i).objectReferenceValue = ConnectRow(row, popup, i, types[i], Load(GameArt + icons[i]));
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ShopPath, out bool saved);
                if (!saved)
                    throw new InvalidOperationException("Could not save " + ShopPath);
                Debug.Log(LogPrefix + "connected five boosters to " + ShopPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static BoosterShopRow ConnectRow(Transform row, PopupShopCoin popup, int index, Booster.BoosterType type, Sprite icon)
        {
            Transform iconObject = Find(row, "Icon_Coin");
            Transform nameObject = Find(row, "Text_Price2");
            Transform buyObject = Find(row, "Button_Buy");
            foreach (Transform child in row)
            {
                // coin-pack badges ("MORE!", "x2", "Best value") do not belong to boosters
                bool keep = child == iconObject || child == nameObject || child == buyObject || child.name == "ListBg";
                child.gameObject.SetActive(keep && (child.name != "ListBg" || child.gameObject.activeSelf));
            }

            var image = iconObject.GetComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            ((RectTransform)iconObject).anchoredPosition = new Vector2(20f, 0f);

            var nameLabel = nameObject.GetComponent<Text>();
            GameObject ownedObject = Object.Instantiate(nameObject.gameObject, row, false);
            ownedObject.name = "Text_Owned";
            var ownedLabel = ownedObject.GetComponent<Text>();
            PlaceRowText(nameLabel, 15f, 46f, 32);
            PlaceRowText(ownedLabel, -23f, 30f, 20);
            nameLabel.text = BoosterCatalog.Name(type);
            ownedLabel.text = "You have 0";

            var button = buyObject.GetComponent<Button>();
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddIntPersistentListener(button.onClick, popup.MakeBuyProduct, index);

            var component = row.gameObject.AddComponent<BoosterShopRow>();
            var so = new SerializedObject(component);
            so.FindProperty("boosterType").intValue = (int)type;
            so.ApplyModifiedPropertiesWithoutUndo();
            Wire(component, "nameLabel", nameLabel, "ownedLabel", ownedLabel,
                "priceLabel", buyObject.GetComponentInChildren<Text>(true), "buyButton", button);
            return component;
        }

        private static void PlaceRowText(Text label, float y, float height, int size)
        {
            var rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(-31f, y);
            rect.sizeDelta = new Vector2(207f, height);
            label.alignment = TextAnchor.MiddleLeft;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = size;
            label.fontSize = size;
        }

        /// <summary>The neon city picture inside the shop window, behind the rows.</summary>
        private static void AddShopBackground(Transform panel)
        {
            RectTransform window = CreateRect(panel, "ArtBackground", Vector2.zero, Vector2.zero);
            Stretch(window);
            window.offsetMin = new Vector2(38f, 38f);
            window.offsetMax = new Vector2(-38f, -110f);
            window.gameObject.AddComponent<RectMask2D>();
            AddCover(window, new Color(0.65f, 0.65f, 0.75f, 1f));
            window.SetAsFirstSibling();
            foreach (Transform child in window.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = panel.gameObject.layer;
        }

        // ------------------------------------------------------------------ building blocks

        private static GameObject CreateCanvas(string name, int sortingOrder, Vector2 size, CanvasScaler.ScreenMatchMode match)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = size;
            scaler.screenMatchMode = match;
            scaler.matchWidthOrHeight = 0f;
            scaler.referencePixelsPerUnit = CanvasPixelsPerUnit;
            return root;
        }

        /// <summary>A full-screen page: the neon city picture, always fully visible on phones and on wide web pages.</summary>
        private static GameObject CreateScreen(string name, int sortingOrder)
        {
            GameObject root = CreateCanvas(name, sortingOrder, ScreenSize, CanvasScaler.ScreenMatchMode.Expand);
            var backdrop = root.AddComponent<Image>();   // blocks taps on the game behind
            backdrop.color = PlaylioNeonPalette.Canvas;
            AddCover(root.transform, new Color(0.8f, 0.8f, 0.85f, 1f));
            return root;
        }

        /// <summary>BG.png filling its parent without stretching.</summary>
        private static void AddCover(Transform parent, Color tint)
        {
            Sprite city = Load(Art + "BG.png");
            Image image = CreateImage(parent, "Background", city, Vector2.zero, city.rect.size);
            image.color = tint;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = city.rect.width / city.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        private static RectTransform CreatePanel(Transform parent, Vector2 position, Vector2 size)
        {
            Image image = CreateImage(parent, "Panel", UiSprite(), position, size);
            image.type = Image.Type.Sliced;
            image.color = PanelColor;
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = PlaylioNeonPalette.Cyan;
            outline.effectDistance = new Vector2(3f, -3f);
            return image.rectTransform;
        }

        private static RectTransform CreateRow(Transform parent, string name, Vector2 position, Vector2 size)
        {
            RectTransform rect = CreateRect(parent, name, position, size);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            return rect;
        }

        /// <summary>Dark tab with a bright copy on top ("Selected") that the screen switches on and off.</summary>
        private static Button CreateTab(Transform parent, string name, string text, Vector2 position, out GameObject selected)
        {
            var size = new Vector2(410f, 110f);
            Button button = CreateFlatButton(parent, name, text, PlaylioNeonPalette.TextSecondary, position, size, 44f);
            Image bright = CreateArtImage(button.transform, "Selected", "SR_button_bule.png", Vector2.zero, size);
            bright.raycastTarget = false;
            CreateLabel(bright.transform, "Label", text, 44f, PlaylioNeonPalette.TextPrimary, Vector2.zero, new Vector2(380f, 90f));
            selected = bright.gameObject;
            return button;
        }

        private static Button CreateFlatButton(Transform parent, string name, string text, Color textColor, Vector2 position, Vector2 size, float fontSize)
        {
            Image image = CreateImage(parent, name, UiSprite(), position, size);
            image.type = Image.Type.Sliced;
            image.color = PlaylioNeonPalette.Elevated;
            return FinishButton(image, text, textColor, size, fontSize);
        }

        private static Button CreateColorButton(Transform parent, string name, string text, Color fill)
        {
            var size = new Vector2(410f, 110f);
            Image image = CreateImage(parent, name, UiSprite(), Vector2.zero, size);
            image.type = Image.Type.Sliced;
            image.color = fill;
            return FinishButton(image, text, PlaylioNeonPalette.TextPrimary, size, 42f);
        }

        private static Button CreateArtButton(Transform parent, string name, string text, string art, Vector2 position, Vector2 size, float fontSize)
        {
            return FinishButton(CreateArtImage(parent, name, art, position, size), text, PlaylioNeonPalette.TextPrimary, size, fontSize);
        }

        private static Button FinishButton(Image image, string text, Color textColor, Vector2 size, float fontSize)
        {
            TMP_Text label = CreateLabel(image.transform, "Label", text, fontSize, textColor, Vector2.zero, Vector2.zero);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(16f, 6f);
            label.rectTransform.offsetMax = new Vector2(-16f, -6f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = fontSize;
            return AddButton(image);
        }

        private static Button AddButton(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        /// <summary>One of the game's own button pictures, corners kept at their real size.</summary>
        private static Image CreateArtImage(Transform parent, string name, string art, Vector2 position, Vector2 size)
        {
            Sprite sprite = Load(GameArt + art);
            Image image = CreateImage(parent, name, sprite, position, size);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CanvasPixelsPerUnit / sprite.pixelsPerUnit;
            return image;
        }

        private static TMP_InputField CreateInput(Transform parent, string name, string hintText, TMP_InputField.ContentType type, float y)
        {
            GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { inputField = UiSprite() });
            go.name = name;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(840f, 110f);
            go.GetComponent<Image>().color = PlaylioNeonPalette.Elevated;

            var field = go.GetComponent<TMP_InputField>();
            field.contentType = type;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = 128;
            field.textComponent.fontSize = 42f;
            field.textComponent.color = PlaylioNeonPalette.TextPrimary;
            var hint = (TMP_Text)field.placeholder;
            hint.text = hintText;
            hint.fontSize = 42f;
            Color faded = PlaylioNeonPalette.TextSecondary;
            faded.a = 0.6f;
            hint.color = faded;
            return field;
        }

        private static TMP_Text CreateLabel(Transform parent, string name, string text, float size, Color color, Vector2 position, Vector2 area)
        {
            RectTransform rect = CreateRect(parent, name, position, area);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
        {
            var image = CreateRect(parent, name, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Sprite UiSprite()
        {
            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        }

        /// <summary>Loads a picture, or one named piece of a sprite sheet. Stops the build when it is missing.</summary>
        private static Sprite Load(string path, string piece = null)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var sprite = asset as Sprite;
                if (sprite != null && (piece == null || sprite.name == piece))
                    return sprite;
            }
            throw new FileNotFoundException("Picture not found: " + path + (piece == null ? string.Empty : " (" + piece + ")"));
        }

        private static Transform Find(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            throw new InvalidOperationException("\"" + name + "\" was not found under " + parent.name);
        }

        /// <summary>Fills Inspector slots: name, object, name, object...</summary>
        private static void Wire(Component target, params object[] namesAndObjects)
        {
            var so = new SerializedObject(target);
            for (int i = 0; i < namesAndObjects.Length; i += 2)
            {
                SerializedProperty slot = so.FindProperty((string)namesAndObjects[i]);
                if (slot == null)
                    throw new InvalidOperationException(target.GetType().Name + " has no slot " + namesAndObjects[i]);
                slot.objectReferenceValue = (Object)namesAndObjects[i + 1];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
