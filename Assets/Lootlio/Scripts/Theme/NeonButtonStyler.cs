using System;
using Playlio.Auth;
using Playlio.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lootlio.Theme
{
    /// <summary>
    /// Code-built neon buttons: gradient fill (NeonGradientGraphic), glow outline, press scale.
    /// From the Lootlio theme (NeonButtonStyler), adapted to screens built in code.
    /// </summary>
    public static class NeonButtonStyler
    {
        public static Button Create(Transform parent, string text, Color start, Color end, Color textColor,
            float height = 110f, float fontSize = 40f)
        {
            GameObject go = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
            go.name = "Button " + text;
            go.transform.SetParent(parent, false);
            var button = go.GetComponent<Button>();
            TextMeshProUGUI label = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.text = text;
                label.fontSize = fontSize;
                label.fontStyle = FontStyles.Bold;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
            go.AddComponent<NeonPressScale>();
            Apply(button, start, end, textColor);
            NeonLayout.SetHeight(go, height);
            return button;
        }

        /// <summary>Re-colours a button (gradient, glow, label colour).</summary>
        public static void Apply(Button button, Color start, Color end, Color textColor)
        {
            if (button == null)
                return;

            var image = button.targetGraphic as Image;
            if (image != null)
            {
                image.color = Color.white;
                NeonGradientGraphic gradient = image.GetComponent<NeonGradientGraphic>();
                if (gradient == null)
                    gradient = image.gameObject.AddComponent<NeonGradientGraphic>();
                gradient.SetColors(start, end);

                Outline glow = image.GetComponent<Outline>();
                if (glow == null)
                    glow = image.gameObject.AddComponent<Outline>();
                Color glowColor = start;
                glowColor.a = 0.55f;
                glow.effectColor = glowColor;
                glow.effectDistance = new Vector2(3f, -3f);
            }

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.92f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.35f, 0.38f, 0.45f, 0.55f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            button.colors = colors;

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
                label.color = textColor;
        }

        /// <summary>Flat dark button (secondary actions, inactive tabs).</summary>
        public static void ApplyFlat(Button button, Color textColor)
        {
            Apply(button, PlaylioNeonPalette.Elevated, PlaylioNeonPalette.Raised, textColor);
        }

        public static void SetLabel(Button button, string text)
        {
            TextMeshProUGUI label = button != null ? button.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (label != null)
                label.text = text;
        }
    }

    /// <summary>Shrinks a button slightly while pressed (event-driven, no Update).</summary>
    public sealed class NeonPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float pressedScale = 0.96f;

        public void OnPointerDown(PointerEventData eventData)
        {
            transform.localScale = Vector3.one * pressedScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            transform.localScale = Vector3.one;
        }

        private void OnDisable()
        {
            transform.localScale = Vector3.one;
        }
    }

    /// <summary>Layout helpers shared by the code-built Lootlio screens.</summary>
    public static class NeonLayout
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        /// <summary>Makes go a full-screen overlay canvas with a dark backdrop that blocks taps behind it.</summary>
        public static void MakeOverlayCanvas(GameObject go, int sortingOrder, float backdropAlpha = 0.97f)
        {
            PlaylioEventSystemGuard.EnsureExists();
            var rect = go.GetComponent<RectTransform>();
            if (rect == null)
                rect = go.AddComponent<RectTransform>();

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
            Color c = PlaylioNeonPalette.Canvas;
            backdrop.color = new Color(c.r, c.g, c.b, backdropAlpha);
            backdrop.raycastTarget = true;
        }

        /// <summary>A rect inside the device safe area (notch / home bar), stretched to fill it.</summary>
        public static RectTransform CreateSafeArea(Transform parent)
        {
            var go = new GameObject("SafeArea", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Rect safe = Screen.safeArea;
            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            rect.anchorMin = new Vector2(safe.xMin / w, safe.yMin / h);
            rect.anchorMax = new Vector2(safe.xMax / w, safe.yMax / h);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform CreateVertical(Transform parent, string name, float spacing, RectOffset padding)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = padding ?? new RectOffset();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        public static RectTransform CreateRow(Transform parent, float height, float spacing = 16f)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            SetHeight(go, height);
            return (RectTransform)go.transform;
        }

        /// <summary>A vertical scroll list; returns the content rect children go into.</summary>
        public static RectTransform CreateScrollList(Transform parent, float spacing)
        {
            var viewportGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect), typeof(LayoutElement));
            viewportGo.transform.SetParent(parent, false);
            viewportGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            viewportGo.GetComponent<Mask>().showMaskGraphic = false;
            var element = viewportGo.GetComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.minHeight = 300f;

            RectTransform content = CreateVertical(viewportGo.transform, "Content", spacing, new RectOffset(8, 8, 8, 8));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewportGo.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = (RectTransform)viewportGo.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return content;
        }

        /// <summary>A dark rounded-look card with a neon outline.</summary>
        public static RectTransform CreateCard(Transform parent, Color outline, float height)
        {
            var go = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = PlaylioNeonPalette.Raised;
            var glow = go.GetComponent<Outline>();
            Color c = outline;
            c.a = 0.75f;
            glow.effectColor = c;
            glow.effectDistance = new Vector2(2f, -2f);
            if (height > 0f)
                SetHeight(go, height);
            return (RectTransform)go.transform;
        }

        public static void SetHeight(GameObject go, float height)
        {
            LayoutElement element = go.GetComponent<LayoutElement>();
            if (element == null)
                element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
        }

        public static void SetWidth(GameObject go, float width)
        {
            LayoutElement element = go.GetComponent<LayoutElement>();
            if (element == null)
                element = go.AddComponent<LayoutElement>();
            element.minWidth = width;
            element.preferredWidth = width;
            element.flexibleWidth = 0f;
        }

        public static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static void DestroyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }

        /// <summary>
        /// Standard full-screen neon page: overlay canvas on go, safe area, gradient title, close "X",
        /// and a vertical body (returned) that children are added to.
        /// </summary>
        public static RectTransform CreateScreen(GameObject go, int sortingOrder, string title, Action onClose)
        {
            MakeOverlayCanvas(go, sortingOrder);
            RectTransform safe = CreateSafeArea(go.transform);
            RectTransform body = CreateVertical(safe, "Body", 20f, new RectOffset(40, 40, 40, 40));
            Stretch(body);
            TextMeshProUGUI heading = NeonLabelStyler.CreateTitle(body, title, 70f);
            SetHeight(heading.gameObject, 120f);
            AddCloseButton(safe, onClose);
            return body;
        }

        /// <summary>Adds a closing "X" button to the top-right of a screen.</summary>
        public static Button AddCloseButton(Transform parent, Action onClose)
        {
            Button close = NeonButtonStyler.Create(parent, "X", PlaylioNeonPalette.Red, PlaylioNeonPalette.Magenta,
                PlaylioNeonPalette.TextPrimary, 100f, 46f);
            var rect = (RectTransform)close.transform;
            UnityEngine.Object.Destroy(close.GetComponent<LayoutElement>());
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(100f, 100f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            close.onClick.AddListener(() => onClose?.Invoke());
            return close;
        }
    }
}
