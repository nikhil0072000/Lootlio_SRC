using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Playlio.Profiles
{
    /// <summary>
    /// Full-screen "Who's watching?" picker, built entirely in code (no scene or prefab wiring).
    /// Normal mode: tap a tile to play as that profile. "+ Add Profile" adds one.
    /// MANAGE PROFILES: tiles show a pencil; tap one to edit or delete it. DONE goes back.
    /// </summary>
    public sealed class ProfilePickerScreen : MonoBehaviour
    {
        private const int SortingOrder = 1001;   // above the sign-in screen (1000)
        private const float TileSize = 330f;
        private const float TileHeight = 420f;
        private static readonly WaitForSecondsRealtime EventSystemCheck = new WaitForSecondsRealtime(0.5f);

        public event Action Closed;

        private PlaylioProfileService service;
        private bool manageMode;
        private bool loaded;

        private TextMeshProUGUI titleLabel;
        private TextMeshProUGUI statusLabel;
        private RectTransform grid;
        private Button manageButton;
        private TextMeshProUGUI manageLabel;
        private ProfileEditPanel editPanel;

        /// <summary>Creates the picker under parent (a DontDestroyOnLoad object) and loads the profiles.</summary>
        public static ProfilePickerScreen Show(Transform parent, PlaylioProfileService profileService, string defaultName)
        {
            var root = new GameObject("ProfilePickerScreen", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var screen = root.AddComponent<ProfilePickerScreen>();
            screen.service = profileService;
            if (profileService != null)
                profileService.ProfilesChanged += screen.Refresh;
            screen.Build();
            screen.Load(defaultName);
            return screen;
        }

        private void OnEnable()
        {
            StartCoroutine(KeepEventSystem());
        }

        private void OnDestroy()
        {
            if (service != null)
                service.ProfilesChanged -= Refresh;
        }

        // The overlay survives scene changes; make sure some EventSystem exists so it stays clickable.
        private IEnumerator KeepEventSystem()
        {
            while (true)
            {
                if (EventSystem.current == null)
                {
                    var eventSystem = new GameObject("EventSystem (PlaylioProfiles)");
                    eventSystem.AddComponent<EventSystem>();
                    eventSystem.AddComponent<StandaloneInputModule>();
                }
                yield return EventSystemCheck;
            }
        }

        // ---------------- building ----------------

        private void Build()
        {
            ProfileUi.MakeOverlay(gameObject, SortingOrder, ProfileUi.ScreenBlack);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(transform, false);
            var rect = (RectTransform)content.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1000f, 0f);

            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 50f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            titleLabel = ProfileUi.CreateText(content.transform, "Who's watching?", 80, FontStyles.Normal, Color.white);
            ProfileUi.SetSize(titleLabel.gameObject, 1000f, 140f);

            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(content.transform, false);
            var gridLayout = gridGo.GetComponent<GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(TileSize, TileHeight);
            gridLayout.spacing = new Vector2(70f, 40f);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 2;
            gridLayout.childAlignment = TextAnchor.UpperCenter;
            grid = (RectTransform)gridGo.transform;

            statusLabel = ProfileUi.CreateText(content.transform, "Loading profiles…", 38, FontStyles.Normal, ProfileUi.TextGrey);
            ProfileUi.SetSize(statusLabel.gameObject, 1000f, 70f);

            manageButton = ProfileUi.CreateOutlinedButton(content.transform, "MANAGE PROFILES", out manageLabel);
            ProfileUi.SetSize(manageButton.gameObject, 560f, 110f);
            manageButton.onClick.AddListener(ToggleManage);
            manageButton.gameObject.SetActive(false);
        }

        private void Load(string defaultName)
        {
            if (service == null || !service.IsReady)
            {
                SetStatus("Profiles are not set up.", ProfileUi.ErrorRed);
                return;
            }

            if (service.Profiles.Count > 0)
            {
                loaded = true;
                Refresh();
                return;
            }

            service.Load(defaultName, (ok, message) =>
            {
                if (this == null)
                    return;
                loaded = ok;
                if (ok)
                    Refresh();
                else
                    SetStatus(message + "\nTap to try again.", ProfileUi.ErrorRed, () => Load(defaultName));
            });
        }

        /// <summary>Rebuilds the tiles from the service (only when something changed, never per frame).</summary>
        private void Refresh()
        {
            if (this == null || !loaded)
                return;

            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                GameObject old = grid.GetChild(i).gameObject;
                old.SetActive(false);   // the grid ignores it at once; Destroy happens at frame end
                Destroy(old);
            }

            string lastId = service.LastSelectedId;
            IReadOnlyList<PlayerProfile> profiles = service.Profiles;
            for (int i = 0; i < profiles.Count; i++)
                CreateProfileTile(profiles[i], profiles[i].id == lastId);

            if (!manageMode && service.CanAdd)
                CreateAddTile();

            titleLabel.text = manageMode ? "Manage Profiles" : "Who's watching?";
            manageLabel.text = manageMode ? "DONE" : "MANAGE PROFILES";
            manageButton.gameObject.SetActive(true);
            SetStatus(manageMode ? "Tap a profile to edit it." : string.Empty, ProfileUi.TextGrey);
        }

        private void CreateProfileTile(PlayerProfile profile, bool lastChosen)
        {
            Button tile = CreateTile(profile.name, out RectTransform avatarHolder);
            RectTransform avatar = ProfileAvatarView.Create(avatarHolder, TileSize, profile);

            if (lastChosen && !manageMode)
                ProfileUi.AddOutline(avatar.gameObject, Color.white, 6f);

            if (manageMode)
            {
                Image dim = ProfileUi.CreateImage(avatar, "Dim", new Color(0f, 0f, 0f, 0.55f));
                ProfileUi.Stretch(dim.rectTransform);
                ProfileAvatarView.CreatePencil(avatar, TileSize * 0.36f);
            }

            PlayerProfile target = profile;
            tile.onClick.AddListener(() => OnProfileTapped(target));
        }

        private void CreateAddTile()
        {
            Button tile = CreateTile("Add Profile", out RectTransform avatarHolder);
            ProfileAvatarView.CreateAddIcon(avatarHolder, TileSize);
            tile.onClick.AddListener(() => OpenEditor(null));
        }

        private Button CreateTile(string caption, out RectTransform avatarHolder)
        {
            var go = new GameObject("Tile", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(grid, false);
            var hit = go.GetComponent<Image>();
            hit.color = Color.clear;   // invisible, but catches the tap on the whole tile
            var button = go.GetComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;

            var holder = new GameObject("AvatarHolder", typeof(RectTransform));
            holder.transform.SetParent(go.transform, false);
            avatarHolder = (RectTransform)holder.transform;
            avatarHolder.anchorMin = avatarHolder.anchorMax = new Vector2(0.5f, 1f);
            avatarHolder.pivot = new Vector2(0.5f, 1f);
            avatarHolder.sizeDelta = new Vector2(TileSize, TileSize);
            avatarHolder.anchoredPosition = Vector2.zero;

            TextMeshProUGUI label = ProfileUi.CreateText(go.transform, caption, 40, FontStyles.Normal, ProfileUi.TextGrey);
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(0f, TileHeight - TileSize - 10f);
            labelRect.anchoredPosition = Vector2.zero;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return button;
        }

        // ---------------- behaviour ----------------

        private void OnProfileTapped(PlayerProfile profile)
        {
            if (editPanel != null)
                return;
            if (manageMode)
            {
                OpenEditor(profile);
                return;
            }
            service.Select(profile);
            Close();
        }

        private void OpenEditor(PlayerProfile profileOrNull)
        {
            if (editPanel != null)
                return;
            editPanel = ProfileEditPanel.Show(transform, service, profileOrNull);
            editPanel.Closed += () => editPanel = null;
        }

        private void ToggleManage()
        {
            if (editPanel != null)
                return;
            manageMode = !manageMode;
            Refresh();
        }

        private void SetStatus(string message, Color color, Action onTap = null)
        {
            statusLabel.text = message;
            statusLabel.color = color;
            statusLabel.raycastTarget = onTap != null;
            Button retry = statusLabel.GetComponent<Button>();
            if (onTap != null)
            {
                if (retry == null)
                    retry = statusLabel.gameObject.AddComponent<Button>();
                retry.onClick.RemoveAllListeners();
                retry.onClick.AddListener(() => { SetStatus("Loading profiles…", ProfileUi.TextGrey); onTap(); });
            }
            else if (retry != null)
            {
                retry.onClick.RemoveAllListeners();
            }
        }

        private void Close()
        {
            Closed?.Invoke();
            Destroy(gameObject);
        }
    }

    /// <summary>Small code-built UI helpers shared by the profile screens (Netflix-like dark style).</summary>
    internal static class ProfileUi
    {
        public static readonly Color ScreenBlack = new Color(0.08f, 0.08f, 0.08f, 1f);     // #141414
        public static readonly Color TextGrey = new Color(0.70f, 0.70f, 0.70f, 1f);
        public static readonly Color OutlineGrey = new Color(0.50f, 0.50f, 0.50f, 1f);
        public static readonly Color LinkBlue = new Color(0.31f, 0.64f, 1f, 1f);
        public static readonly Color ErrorRed = new Color(0.90f, 0.30f, 0.30f, 1f);
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        public static void MakeOverlay(GameObject go, int sortingOrder, Color background)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            var backdrop = go.AddComponent<Image>();
            backdrop.color = background;
            backdrop.raycastTarget = true;   // blocks taps on the game behind

            // a panel nested under another overlay (edit panel) must still fill the screen
            Stretch((RectTransform)go.transform);
        }

        public static TextMeshProUGUI CreateText(Transform parent, string text, float size, FontStyles style, Color color)
        {
            GameObject go = TMP_DefaultControls.CreateText(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        public static Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Button CreateOutlinedButton(Transform parent, string text, out TextMeshProUGUI label)
        {
            // grey border = grey rectangle with a black one inset by 3 px on top
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var border = go.GetComponent<Image>();
            border.color = OutlineGrey;
            var button = go.GetComponent<Button>();
            button.targetGraphic = border;

            Image fill = CreateImage(go.transform, "Fill", ScreenBlack);
            Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(3f, 3f);
            fill.rectTransform.offsetMax = new Vector2(-3f, -3f);

            label = CreateText(go.transform, text, 40, FontStyles.Normal, TextGrey);
            label.characterSpacing = 12f;
            Stretch(label.rectTransform);
            return button;
        }

        public static Button CreateFilledButton(Transform parent, string text, Color fill, Color textColor, out TextMeshProUGUI label)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = fill;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            button.colors = colors;

            label = CreateText(go.transform, text, 44, FontStyles.Bold, textColor);
            Stretch(label.rectTransform);
            return button;
        }

        public static void AddOutline(GameObject go, Color color, float width)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
            var second = go.AddComponent<Outline>();   // second pass closes the gaps on the other side
            second.effectColor = color;
            second.effectDistance = new Vector2(-width, width);
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void SetSize(GameObject go, float width, float height)
        {
            LayoutElement element = go.GetComponent<LayoutElement>();
            if (element == null)
                element = go.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = height;
        }
    }

    /// <summary>
    /// Draws a profile avatar from plain UI shapes: a coloured square with a white smiley face
    /// (or "KIDS" for a Kids profile). The two small sprites are generated once and shared.
    /// </summary>
    internal static class ProfileAvatarView
    {
        private static Sprite circle;
        private static Sprite smile;

        public static RectTransform Create(RectTransform parent, float size, PlayerProfile profile)
        {
            Image square = ProfileUi.CreateImage(parent, "Avatar", ProfileColors.Get(profile.colorIndex));
            RectTransform rect = square.rectTransform;
            ProfileUi.Stretch(rect);
            Fill(rect, size, profile.isKids);
            return rect;
        }

        /// <summary>Redraws an existing avatar (used by the edit panel preview).</summary>
        public static void Redraw(RectTransform avatar, float size, int colorIndex, bool isKids)
        {
            for (int i = avatar.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(avatar.GetChild(i).gameObject);
            avatar.GetComponent<Image>().color = ProfileColors.Get(colorIndex);
            Fill(avatar, size, isKids);
        }

        private static void Fill(RectTransform avatar, float size, bool isKids)
        {
            if (isKids)
            {
                TextMeshProUGUI kids = ProfileUi.CreateText(avatar, "KIDS", size * 0.26f, FontStyles.Bold, Color.white);
                ProfileUi.Stretch(kids.rectTransform);
                return;
            }

            float eye = size * 0.09f;
            Place(ProfileUi.CreateImage(avatar, "EyeLeft", Color.white), CircleSprite(), new Vector2(-size * 0.17f, size * 0.10f), new Vector2(eye, eye));
            Place(ProfileUi.CreateImage(avatar, "EyeRight", Color.white), CircleSprite(), new Vector2(size * 0.17f, size * 0.10f), new Vector2(eye, eye));
            Place(ProfileUi.CreateImage(avatar, "Smile", Color.white), SmileSprite(), new Vector2(0f, -size * 0.12f), new Vector2(size * 0.42f, size * 0.21f));
        }

        public static void CreateAddIcon(RectTransform parent, float size)
        {
            Image disc = ProfileUi.CreateImage(parent, "AddDisc", new Color(0.45f, 0.45f, 0.45f, 1f));
            Place(disc, CircleSprite(), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            float bar = size * 0.07f;
            float len = size * 0.28f;
            Place(ProfileUi.CreateImage(disc.rectTransform, "PlusH", ProfileUi.ScreenBlack), null, Vector2.zero, new Vector2(len, bar));
            Place(ProfileUi.CreateImage(disc.rectTransform, "PlusV", ProfileUi.ScreenBlack), null, Vector2.zero, new Vector2(bar, len));
        }

        /// <summary>Pencil badge for manage mode: a white disc with a slanted pencil.</summary>
        public static void CreatePencil(RectTransform avatar, float size)
        {
            Image badge = ProfileUi.CreateImage(avatar, "PencilBadge", new Color(1f, 1f, 1f, 0.95f));
            Place(badge, CircleSprite(), Vector2.zero, new Vector2(size, size));

            var pencil = new GameObject("Pencil", typeof(RectTransform));
            pencil.transform.SetParent(badge.transform, false);
            var pencilRect = (RectTransform)pencil.transform;
            pencilRect.sizeDelta = new Vector2(size, size);
            pencilRect.localRotation = Quaternion.Euler(0f, 0f, -45f);

            Color ink = ProfileUi.ScreenBlack;
            Place(ProfileUi.CreateImage(pencilRect, "Body", ink), null, new Vector2(0f, size * 0.06f), new Vector2(size * 0.14f, size * 0.46f));
            Place(ProfileUi.CreateImage(pencilRect, "Tip", ink), null, new Vector2(0f, -size * 0.24f), new Vector2(size * 0.07f, size * 0.09f));
        }

        private static void Place(Image image, Sprite sprite, Vector2 position, Vector2 size)
        {
            image.sprite = sprite;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Sprite CircleSprite()
        {
            if (circle != null)
                return circle;
            const int n = 64;
            var tex = NewTexture(n, n);
            var pixels = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }

        /// <summary>A smile: the lower part of a thick ring, generated once.</summary>
        private static Sprite SmileSprite()
        {
            if (smile != null)
                return smile;
            const int w = 128;
            const int h = 64;
            var tex = NewTexture(w, h);
            var pixels = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h + 8f;          // ring centre sits above the texture: only the bottom arc shows
            float outer = 62f;
            float inner = 50f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    float side = Mathf.Clamp01((0.80f - Mathf.Abs(dx) / Mathf.Max(d, 0.001f)) * 12f);   // round off the ends
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(ring * side * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            smile = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return smile;
        }

        private static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
        }
    }
}
