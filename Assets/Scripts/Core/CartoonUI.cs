using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Core
{
    /// Cartoon-style buttons, panels and titles for the on-screen menus (IMGUI).
    /// Chunky rounded shapes with a thick ink outline, a drop shadow and a tiny hand-drawn tilt.
    /// Buttons lift up when hovered and squish down when pressed. Font: Luckiest Guy (Apache 2.0, Resources/UI).
    public static class CartoonUI
    {
        public static readonly Color Ink = new Color(0.1f, 0.09f, 0.08f);
        public static readonly Color Paper = new Color(0.99f, 0.97f, 0.9f);
        public static readonly Color Yellow = new Color(1f, 0.84f, 0.3f);
        public static readonly Color Blue = new Color(0.5f, 0.76f, 1f);
        public static readonly Color Green = new Color(0.55f, 0.88f, 0.45f);
        public static readonly Color Orange = new Color(1f, 0.66f, 0.3f);
        public static readonly Color Pink = new Color(1f, 0.6f, 0.78f);
        public static readonly Color Red = new Color(1f, 0.45f, 0.4f);
        public static readonly Color Purple = new Color(0.75f, 0.6f, 1f);
        public static readonly Color Grey = new Color(0.82f, 0.81f, 0.78f);

        static Font font;
        static Texture2D roundTex;
        static GUIStyle shapeStyle;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("UI/LuckiestGuy");
                return font;
            }
        }

        static GUIStyle Shape
        {
            get
            {
                if (shapeStyle == null || roundTex == null)
                {
                    roundTex = MakeRounded(64, 20, 5);
                    shapeStyle = new GUIStyle { border = new RectOffset(24, 24, 24, 24) };
                    shapeStyle.normal.background = roundTex;
                }
                return shapeStyle;
            }
        }

        /// White rounded rectangle with a black outline. Tinting turns the white into any color; the outline stays ink-black.
        static Texture2D MakeRounded(int size, float radius, float outline)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Distance to the rounded-rectangle edge (negative inside).
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0))
                              + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - d);                    // shape alpha (anti-aliased)
                    float ink = Mathf.Clamp01(d + outline + 0.5f);        // 1 near the edge = outline
                    byte c = (byte)(255 * (1f - ink));
                    px[y * size + x] = new Color32(c, c, c, (byte)(255 * a));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// Linear color space makes GUI colors look pale; this keeps them as bright as chosen.
        public static Color Fix(Color c) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? new Color(c.linear.r, c.linear.g, c.linear.b, c.a) : c;

        static void DrawShape(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            // This project renders in Linear color space, which makes GUI colors look pale; convert so they stay bright.
            GUI.color = Fix(c);
            Shape.Draw(r, false, false, false, false);
            GUI.color = old;
        }

        /// Text style in the cartoon font.
        public static GUIStyle Text(int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = true)
        {
            var s = new GUIStyle(GUI.skin.label) { font = Font, fontSize = size, alignment = anchor, wordWrap = wrap, richText = true };
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = Fix(color);
            return s;
        }

        /// A plain flat bar (for small fill bars, where the rounded shape would look squashed).
        public static void Bar(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0) return;
            var old = GUI.color;
            GUI.color = Fix(c);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// A paper panel with an ink outline and a shadow.
        public static void Panel(Rect r, Color? color = null)
        {
            DrawShape(new Rect(r.x + 8, r.y + 10, r.width, r.height), new Color(0, 0, 0, 0.3f));
            DrawShape(r, color ?? Paper);
        }

        /// Darkens part of a rect from the bottom up (used for spawn cooldowns).
        public static void Shade(Rect r, float fraction)
        {
            if (fraction <= 0f) return;
            var part = new Rect(r.x, r.y + r.height * (1 - fraction), r.width, r.height * fraction);
            DrawShape(part, new Color(0, 0, 0, 0.35f));
        }

        /// Big title with a thick ink outline.
        public static void Title(Rect r, string text, int size, Color fill) => Outlined(r, text, size, fill, TextAnchor.MiddleCenter);

        /// Text with a thick ink outline, any alignment (readable on any background).
        public static void Outlined(Rect r, string text, int size, Color fill, TextAnchor anchor)
        {
            var outline = Text(size, Ink, anchor, false);
            int o = Mathf.Max(2, size / 14);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * o, r.y + dy * o, r.width, r.height), text, outline);
            GUI.Label(new Rect(r.x + o * 0.6f, r.y + o * 1.6f, r.width, r.height), text, outline);   // deeper shadow
            GUI.Label(r, text, Text(size, fill, anchor, false));
        }

        /// Up / down arrow text: the triangle if the cartoon font has it, otherwise a word.
        public static string ArrowUp => Font != null && Font.HasCharacter('\u25B2') ? "\u25B2" : "UP";
        public static string ArrowDown => Font != null && Font.HasCharacter('\u25BC') ? "\u25BC" : "DOWN";

        /// A cartoon button you HOLD (like the arrow keys). Returns true every frame it is held down.
        public static bool HoldButton(Rect r, string text, Color color, int fontSize = 24, bool enabled = true)
        {
            bool held = enabled && r.Contains(Event.current.mousePosition) && Mouse.current != null && Mouse.current.leftButton.isPressed;
            float lift = held ? 4f : 0f, shadow = held ? 3f : 8f;
            var body = new Rect(r.x, r.y + lift, r.width, r.height);
            DrawShape(new Rect(r.x + shadow * 0.6f, r.y + shadow, r.width, r.height), new Color(0, 0, 0, enabled ? 0.35f : 0.15f));
            DrawShape(body, enabled ? (held ? Color.Lerp(color, Color.white, 0.25f) : color) : Color.Lerp(color, Grey, 0.75f));
            GUI.Label(body, text, Text(fontSize, enabled ? Ink : new Color(0.35f, 0.35f, 0.35f)));
            return held;
        }

        /// The tower's big FIRE button. It throbs when ready, flickers red-hot while firing, and shows ammo inside.
        /// Returns true while held down.
        public static bool FireButton(Rect r, float ammo01, bool firing, bool enabled, string sub)
        {
            bool held = enabled && r.Contains(Event.current.mousePosition) && Mouse.current != null && Mouse.current.leftButton.isPressed;
            float t = Time.unscaledTime;
            float scale = firing || held ? 0.94f : enabled ? 1f + 0.04f * Mathf.Sin(t * 5f) : 1f;
            var oldMatrix = GUI.matrix;
            GUIUtility.ScaleAroundPivot(Vector2.one * scale, r.center);

            Color fill = !enabled ? Color.Lerp(Red, Grey, 0.7f)
                       : firing ? Color.Lerp(Red, Yellow, 0.5f + 0.5f * Mathf.Sin(t * 22f))
                       : Color.Lerp(Orange, Red, 0.5f + 0.5f * Mathf.Sin(t * 3f));
            float shadow = firing || held ? 3f : 9f;
            DrawShape(new Rect(r.x + shadow * 0.6f, r.y + shadow, r.width, r.height), new Color(0, 0, 0, 0.35f));
            DrawShape(r, fill);
            Title(new Rect(r.x, r.y + 2, r.width, r.height * 0.62f), enabled ? (firing ? "FIRING!" : "FIRE!") : "RELOAD", 44,
                  enabled ? Yellow : new Color(0.85f, 0.85f, 0.85f));
            GUI.Label(new Rect(r.x, r.y + r.height * 0.52f, r.width, 26), sub, Text(16, Ink));
            // Ammo bar
            var bar = new Rect(r.x + 18, r.yMax - 24, r.width - 36, 12);
            Bar(bar, new Color(0, 0, 0, 0.45f));
            Bar(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(ammo01), bar.height), firing ? Yellow : Blue);

            GUI.matrix = oldMatrix;
            return held;
        }

        /// Cartoon button. Returns true when clicked. Disabled buttons are greyed out.
        public static bool Button(Rect r, string text, Color color, int fontSize = 24, bool enabled = true)
        {
            var mouse = Event.current.mousePosition;
            bool hover = enabled && r.Contains(mouse);
            bool pressed = hover && Mouse.current != null && Mouse.current.leftButton.isPressed;

            // A small, steady hand-drawn tilt per button (based on its text).
            float tilt = ((Mathf.Abs(text.GetHashCode()) % 5) - 2) * 0.5f;
            var oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(tilt, r.center);

            float lift = pressed ? 4f : hover ? -3f : 0f;
            float shadow = pressed ? 3f : 8f;
            var body = new Rect(r.x, r.y + lift, r.width, r.height);
            Color fill = enabled ? (hover ? Color.Lerp(color, Color.white, 0.25f) : color) : Color.Lerp(color, Grey, 0.75f);

            DrawShape(new Rect(r.x + shadow * 0.6f, r.y + shadow, r.width, r.height), new Color(0, 0, 0, enabled ? 0.35f : 0.15f));
            DrawShape(body, fill);

            var ts = Text(fontSize, enabled ? Ink : new Color(0.35f, 0.35f, 0.35f));
            GUI.Label(new Rect(body.x + 6, body.y + 4, body.width - 12, body.height - 4), text, ts);

            GUI.matrix = oldMatrix;
            bool oldEnabled = GUI.enabled;
            GUI.enabled = enabled;
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            GUI.enabled = oldEnabled;
            return clicked && enabled;
        }
    }
}
