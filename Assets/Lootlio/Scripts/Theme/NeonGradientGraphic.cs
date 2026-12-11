using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio.Theme
{
    /// <summary>
    /// Two-colour neon gradient on any uGUI Graphic (Image, TMP text...). Mesh effect: recolours the
    /// vertices once when the graphic is rebuilt, so it costs nothing per frame. From the Lootlio theme.
    /// </summary>
    [AddComponentMenu("Lootlio/UI/Neon Gradient Graphic")]
    public sealed class NeonGradientGraphic : BaseMeshEffect
    {
        [SerializeField] private Color startColor = new Color32(0, 217, 232, 255);
        [SerializeField] private Color endColor = new Color32(139, 92, 246, 255);
        [SerializeField] private bool horizontal = true;

        private readonly List<UIVertex> vertices = new List<UIVertex>(64);

        public void SetColors(Color start, Color end, bool isHorizontal = true)
        {
            startColor = start;
            endColor = end;
            horizontal = isHorizontal;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
                return;

            vertices.Clear();
            vh.GetUIVertexStream(vertices);

            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < vertices.Count; i++)
            {
                float axis = horizontal ? vertices[i].position.x : vertices[i].position.y;
                if (axis < min) min = axis;
                if (axis > max) max = axis;
            }

            float span = Mathf.Max(0.0001f, max - min);
            for (int i = 0; i < vertices.Count; i++)
            {
                UIVertex v = vertices[i];
                float axis = horizontal ? v.position.x : v.position.y;
                v.color = Color.Lerp(startColor, endColor, (axis - min) / span) * v.color;
                vertices[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(vertices);
        }
    }
}
