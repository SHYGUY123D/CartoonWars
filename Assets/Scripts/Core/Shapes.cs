using UnityEngine;

namespace InklineSiege.Core
{
    /// Placeholder art: makes plain squares and circles in code so we need no image files yet.
    /// Both sprites are 1 x 1 Unity unit with the pivot in the center.
    public static class Shapes
    {
        static Sprite square, circle, triangle;

        public static Sprite Square => square != null ? square : (square = Make(false));
        public static Sprite Circle => circle != null ? circle : (circle = Make(true));
        /// A triangle pointing up (apex at the top), 1 x 1 unit, pivot in the center. For flames, spikes, horns, mountains.
        public static Sprite Triangle => triangle != null ? triangle : (triangle = MakeTriangle());

        static Sprite MakeTriangle()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fy = (y + 0.5f) / n;                 // 0 bottom .. 1 top
                    float half = (1f - fy) * 0.5f * n;         // half width of the triangle at this row
                    float d = half - Mathf.Abs(x + 0.5f - n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        static Sprite Make(bool round)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    byte a = 255;
                    if (round)
                    {
                        float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                        a = (byte)(Mathf.Clamp01(r - d) * 255);
                    }
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        /// Adds a colored shape as a child. size is in Unity units.
        public static SpriteRenderer Add(Transform parent, string name, Sprite sprite, Color color,
                                         Vector2 localPos, Vector2 size, int order, float angle = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0, 0, angle);
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        /// A "limb": a thin bar hanging down from a pivot, so rotating the pivot swings it.
        public static Transform Limb(Transform parent, string name, Color color, Vector2 pivotPos,
                                     float length, float thickness, int order)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            Add(pivot, "Bar", Square, color, new Vector2(0, -length / 2f), new Vector2(thickness, length), order);
            return pivot;
        }
    }
}
