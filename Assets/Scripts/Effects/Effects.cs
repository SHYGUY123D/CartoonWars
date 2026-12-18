using System.Collections.Generic;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Effects
{
    /// Little hit effects: sparks, dust puffs and floating text.
    public static class Fx
    {
        public static void Spark(Vector3 pos, Color color, int count = 6, float speed = 3f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var v = new Vector2(Mathf.Cos(a), Mathf.Abs(Mathf.Sin(a)) * 0.8f + 0.2f) * Random.Range(speed * 0.5f, speed);
                Particle.Make(pos, v, color, 0.07f, 0.25f, -6f, false);
            }
        }

        public static void Dust(Vector3 pos, int count = 4)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new Vector2(Random.Range(-1f, 1f), Random.Range(0.2f, 0.8f));
                Particle.Make(pos, v, new Color(0.55f, 0.5f, 0.42f, 0.6f), 0.18f, 0.45f, 0f, true);
            }
        }

        public static void Text(string text, Vector3 pos, Color color, float size = 18f)
            => FloatingText.Show(text, pos, color, size);
    }

    /// One tiny moving shape that fades out.
    public class Particle : MonoBehaviour
    {
        Vector2 v;
        float life, t, gravity, size;
        bool grow;
        SpriteRenderer sr;
        Color c;

        public static void Make(Vector3 pos, Vector2 velocity, Color color, float size, float life, float gravity, bool grow)
        {
            var go = new GameObject("Fx");
            go.transform.position = pos;
            var p = go.AddComponent<Particle>();
            p.v = velocity; p.life = life; p.gravity = gravity; p.size = size; p.grow = grow; p.c = color;
            p.sr = Shapes.Add(go.transform, "Dot", grow ? Shapes.Circle : Shapes.Square, color, Vector2.zero, Vector2.one * size, 45);
        }

        void Update()
        {
            t += Time.deltaTime;
            v.y += gravity * Time.deltaTime;
            transform.position += (Vector3)(v * Time.deltaTime);
            float k = t / life;
            sr.transform.localScale = Vector3.one * size * (grow ? 1f + k * 1.5f : 1f - k * 0.5f);
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
            if (t >= life) Destroy(gameObject);
        }
    }

    /// Text that floats up from a spot in the world and fades. Drawn by the battle HUD.
    public static class FloatingText
    {
        public class Item { public string text; public Vector3 pos; public Color color; public float size; public float born; }
        public static readonly List<Item> Items = new List<Item>();

        public static void Show(string text, Vector3 pos, Color color, float size)
        {
            Items.Add(new Item { text = text, pos = pos, color = color, size = size, born = Time.time });
            if (Items.Count > 60) Items.RemoveAt(0);
        }

        public static void Draw(Camera cam, float guiScale)
        {
            if (cam == null) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                var it = Items[i];
                float age = Time.time - it.born;
                if (age > 1.1f || age < 0) { Items.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(it.pos + Vector3.up * age * 0.6f);
                if (sp.z < 0) continue;
                style.fontSize = Mathf.RoundToInt(it.size);
                style.normal.textColor = new Color(it.color.r, it.color.g, it.color.b, 1f - age / 1.1f);
                float x = sp.x / guiScale, y = (Screen.height - sp.y) / guiScale;
                GUI.Label(new Rect(x - 100, y - 15, 200, 30), it.text, style);
            }
        }
    }
}
