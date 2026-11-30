using UnityEngine;
using UnityEngine.UI;

namespace WallGame
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PolicyEmblem : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            mesh.AddVert(rect.center, color, new Vector2(.5f, .5f));
            const int sides = 32;
            for (int i = 0; i < sides; i++)
            {
                float angle = -i * 2f * Mathf.PI / sides;
                var uv = new Vector2(.5f + .5f * Mathf.Cos(angle), .5f + .5f * Mathf.Sin(angle));
                mesh.AddVert(rect.min + Vector2.Scale(rect.size, uv), color, uv);
            }
            for (int i = 0; i < sides; i++)
                mesh.AddTriangle(0, 1 + i, 1 + (i + 1) % sides);
        }
    }
}
