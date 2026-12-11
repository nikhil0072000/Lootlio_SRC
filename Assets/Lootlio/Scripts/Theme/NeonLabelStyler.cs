using Playlio.Auth;
using TMPro;
using UnityEngine;

namespace Lootlio.Theme
{
    /// <summary>Code-built neon labels (TextMeshPro), optionally with a gradient fill. From the Lootlio theme.</summary>
    public static class NeonLabelStyler
    {
        public static TextMeshProUGUI Create(Transform parent, string text, float size, Color color,
            bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            GameObject go = TMP_DefaultControls.CreateText(new TMP_DefaultControls.Resources());
            go.name = "Label";
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>Glowing two-colour title text.</summary>
        public static void ApplyGradient(TMP_Text label, Color start, Color end)
        {
            if (label == null)
                return;
            label.enableVertexGradient = true;
            label.color = Color.white;
            label.colorGradient = new VertexGradient(start, end, start, end);
        }

        public static TextMeshProUGUI CreateTitle(Transform parent, string text, float size = 72f)
        {
            TextMeshProUGUI label = Create(parent, text, size, Color.white, true);
            ApplyGradient(label, PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Magenta);
            return label;
        }
    }
}
