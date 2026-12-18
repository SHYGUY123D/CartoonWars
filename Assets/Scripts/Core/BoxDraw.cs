using UnityEngine;

namespace InklineSiege.Core
{
    /// Draws outlines of world-space boxes on screen (call from OnGUI). Used to show hitboxes.
    public static class BoxDraw
    {
        /// guiScale = the scale used in the GUI.matrix (1 if none).
        public static void World(Camera cam, Rect world, Color color, float guiScale, float thickness = 2f)
        {
            if (cam == null) return;
            Vector3 a = cam.WorldToScreenPoint(new Vector3(world.xMin, world.yMin, 0));
            Vector3 b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.yMax, 0));
            float x = a.x / guiScale, y = (Screen.height - b.y) / guiScale;
            float w = (b.x - a.x) / guiScale, h = (b.y - a.y) / guiScale;
            var old = GUI.color;
            GUI.color = color;
            var t = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(x, y, w, thickness), t);
            GUI.DrawTexture(new Rect(x, y + h - thickness, w, thickness), t);
            GUI.DrawTexture(new Rect(x, y, thickness, h), t);
            GUI.DrawTexture(new Rect(x + w - thickness, y, thickness, h), t);
            GUI.color = old;
        }

        public static readonly Color Body = new Color(0.1f, 0.7f, 0.2f, 0.9f);
        public static readonly Color Weapon = new Color(0.2f, 0.4f, 1f, 0.9f);
        public static readonly Color WeaponLive = new Color(1f, 0.15f, 0.1f, 1f);
    }
}
