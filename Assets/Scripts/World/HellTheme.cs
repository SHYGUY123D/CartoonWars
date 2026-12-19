using System.Collections.Generic;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.World
{
    /// World 1 = Hell. Builds the hellish backdrop out of simple shapes: a red sky that glows orange at the horizon,
    /// hazy volcanoes, rock spires, dark basalt ground with lava cracks, flickering flames and rising embers.
    /// Everything stays bright behind the units so the black stick figures are easy to see.
    /// (Gentle flicker and drifting only. Nothing ever shakes.)
    public static class HellTheme
    {
        public static readonly Color SkyTop = new Color(0.22f, 0.03f, 0.05f);
        public static readonly Color SkyHigh = new Color(0.42f, 0.06f, 0.06f);
        public static readonly Color SkyMid = new Color(0.72f, 0.17f, 0.07f);
        public static readonly Color Horizon = new Color(0.99f, 0.62f, 0.25f);
        public static readonly Color FarRock = new Color(0.6f, 0.2f, 0.11f);    // dark red-brown, but still much lighter than the black units
        public static readonly Color MidRock = new Color(0.62f, 0.2f, 0.1f);
        public static readonly Color Basalt = new Color(0.17f, 0.07f, 0.06f);
        public static readonly Color Lava = new Color(1f, 0.45f, 0.08f);
        public static readonly Color LavaHot = new Color(1f, 0.85f, 0.3f);
        public static readonly Color Bone = new Color(0.93f, 0.88f, 0.76f);

        /// The whole battle backdrop. x from xMin to xMax, ground at groundY.
        public static void BuildBattle(Transform parent, float xMin, float xMax, float groundY, int seed = 7)
        {
            var rng = new System.Random(seed);
            float center = (xMin + xMax) / 2f, span = xMax - xMin;

            // Sky: follows the camera so the gradient always fills the screen.
            var sky = Layer(parent, "Sky", 1f, center);
            Gradient(sky.transform, center, 26f, groundY, groundY + 11f, -40);

            // Far volcanoes (move a little when the camera pans = far away).
            var far = Layer(parent, "Far volcanoes", 0.8f, center);
            float farSpan = 24f + span * 0.2f;
            for (float x = center - farSpan / 2f; x < center + farSpan / 2f; x += 3.2f + (float)rng.NextDouble() * 2.5f)
            {
                float h = 2.2f + (float)rng.NextDouble() * 2.2f, w = h * (1.3f + (float)rng.NextDouble() * 0.5f);
                Volcano(far.transform, new Vector2(x, groundY + h / 2f), w, h, FarRock, rng.NextDouble() < 0.45, -36);
            }
            // Lava haze right above the ground (keeps the area behind the units bright).
            var haze = Layer(parent, "Haze", 1f, center);
            for (int i = 0; i < 4; i++)
                Shapes.Add(haze.transform, "Haze", Shapes.Square, new Color(Horizon.r, Horizon.g, Horizon.b, 0.45f - i * 0.1f),
                           new Vector2(center, groundY + 0.35f + i * 0.45f), new Vector2(30f, 0.5f), -33);

            // Mid rock spires.
            var mid = Layer(parent, "Rock spires", 0.45f, center);
            float midSpan = 24f + span * 0.6f;
            for (float x = center - midSpan / 2f; x < center + midSpan / 2f; x += 4f + (float)rng.NextDouble() * 4f)
            {
                float h = 1.2f + (float)rng.NextDouble() * 1.8f;
                Shapes.Add(mid.transform, "Spire", Shapes.Triangle, MidRock, new Vector2(x, groundY + h / 2f), new Vector2(0.7f + h * 0.25f, h), -30);
                Shapes.Add(mid.transform, "Spire", Shapes.Triangle, MidRock, new Vector2(x + 0.45f, groundY + h * 0.3f), new Vector2(0.5f, h * 0.6f), -30);
            }

            // Ground: basalt with a dark crust line and glowing lava cracks.
            Shapes.Add(parent, "Basalt", Shapes.Square, Basalt, new Vector2(center, groundY - 2.5f), new Vector2(span + 40f, 5f), -6);
            Shapes.Add(parent, "Crust", Shapes.Square, new Color(0.05f, 0.02f, 0.02f), new Vector2(center, groundY - 0.03f), new Vector2(span + 40f, 0.07f), -5);
            for (float x = xMin - 10f; x < xMax + 10f; x += 1.2f + (float)rng.NextDouble() * 2f)
            {
                var crack = Shapes.Add(parent, "LavaCrack", Shapes.Square, Lava, new Vector2(x, groundY - 0.15f - (float)rng.NextDouble() * 0.2f),
                                       new Vector2(0.5f + (float)rng.NextDouble() * 0.9f, 0.05f), -5, (float)rng.NextDouble() * 30f - 15f);
                crack.gameObject.AddComponent<Glow>().Init(Lava, LavaHot, 0.6f + (float)rng.NextDouble());
            }

            // Little fires along the back of the lane (behind the units).
            for (float x = xMin - 6f; x < xMax + 6f; x += 2.5f + (float)rng.NextDouble() * 3.5f)
                Flame(parent, new Vector2(x, groundY + 0.25f), 0.35f + (float)rng.NextDouble() * 0.3f, -8, rng);

            // Embers drifting up across the screen.
            var embers = Layer(parent, "Embers", 1f, center);
            embers.gameObject.AddComponent<Embers>().Init(new Rect(center - 11f, groundY - 0.5f, 22f, 11f), 45, -7);
        }

        /// Vertical color bands from SkyTop (top) to Horizon (bottom).
        public static void Gradient(Transform parent, float x, float width, float yBottom, float yTop, int order, int bands = 14)
        {
            float h = (yTop - yBottom) / bands;
            for (int i = 0; i < bands; i++)
            {
                float t = (i + 0.5f) / bands;   // 0 bottom .. 1 top
                Color c = t < 0.35f ? Color.Lerp(Horizon, SkyMid, t / 0.35f)
                        : t < 0.7f ? Color.Lerp(SkyMid, SkyHigh, (t - 0.35f) / 0.35f)
                        : Color.Lerp(SkyHigh, SkyTop, (t - 0.7f) / 0.3f);
                Shapes.Add(parent, "Sky", Shapes.Square, c, new Vector2(x, yBottom + h * (i + 0.5f)), new Vector2(width, h + 0.02f), order);
            }
            Shapes.Add(parent, "SkyTopFill", Shapes.Square, SkyTop, new Vector2(x, yTop + 5f), new Vector2(width, 10f), order);
        }

        /// A volcano: cone + optional glowing crater, lava streak and smoke puffs.
        public static void Volcano(Transform parent, Vector2 center, float w, float h, Color rock, bool active, int order)
        {
            Shapes.Add(parent, "Volcano", Shapes.Triangle, rock, center, new Vector2(w, h), order);
            if (!active) return;
            Vector2 top = center + new Vector2(0, h * 0.42f);
            // A glowing blob in the crater (narrower than the peak there, so it sits inside the cone) and a lava run down one side.
            var crater = Shapes.Add(parent, "Crater", Shapes.Circle, Lava, top, new Vector2(w * 0.12f, h * 0.07f), order + 1);
            crater.gameObject.AddComponent<Glow>().Init(Lava, LavaHot, 0.7f);
            float slope = Mathf.Atan2(w * 0.5f, h) * Mathf.Rad2Deg;   // angle of the cone's right side from vertical
            var streak = Shapes.Add(parent, "LavaStreak", Shapes.Square, Lava, top + new Vector2(w * 0.06f, -h * 0.16f),
                                    new Vector2(Mathf.Max(0.05f, w * 0.025f), h * 0.32f), order + 1, slope * 0.8f);
            streak.gameObject.AddComponent<Glow>().Init(Lava, LavaHot, 0.9f);
            var smoke = new GameObject("Smoke").transform;
            smoke.SetParent(parent, false);
            smoke.localPosition = top;
            smoke.gameObject.AddComponent<Smoke>().Init(Mathf.Min(0.35f, w * 0.06f), order - 1);
        }

        /// A flickering flame (three nested layers: red, orange, yellow).
        public static Transform Flame(Transform parent, Vector2 pos, float size, int order, System.Random rng = null)
        {
            var root = new GameObject("Flame").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            Color[] cols = { new Color(0.85f, 0.12f, 0.05f), Lava, LavaHot };
            float[] k = { 1f, 0.68f, 0.38f };
            for (int i = 0; i < 3; i++)
            {
                Shapes.Add(root, "Tongue", Shapes.Triangle, cols[i], new Vector2(0, size * (0.15f - 0.08f * i)), new Vector2(size * k[i], size * 1.5f * k[i]), order + i);
                Shapes.Add(root, "Base", Shapes.Circle, cols[i], new Vector2(0, -size * 0.45f * k[i] + size * (0.0f - 0.08f * i)), Vector2.one * size * k[i], order + i);
            }
            root.gameObject.AddComponent<Flicker>().Init(rng != null ? (float)rng.NextDouble() * 10f : Random.value * 10f);
            return root;
        }

        static Parallax Layer(Transform parent, string name, float factor, float refX)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Parallax>();
            p.factor = factor; p.refX = refX;
            return p;
        }
    }

    /// Moves a background layer with the camera: factor 1 = glued to the camera (sky), 0 = still (ground).
    [DefaultExecutionOrder(1000)]   // after the camera has moved this frame
    public class Parallax : MonoBehaviour
    {
        public float factor, refX;
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var p = transform.position;
            transform.position = new Vector3((cam.transform.position.x - refX) * factor, p.y, p.z);
        }
    }

    /// Flame flicker: stretches and squashes a little, never moves sideways.
    public class Flicker : MonoBehaviour
    {
        float seed; Vector3 baseScale;
        public void Init(float s) { seed = s; baseScale = transform.localScale; }
        void Update()
        {
            float t = Time.time * 6f + seed;
            float n = Mathf.PerlinNoise(seed, t * 0.5f);
            transform.localScale = new Vector3(baseScale.x * (0.92f + 0.12f * n), baseScale.y * (0.85f + 0.3f * Mathf.PerlinNoise(t * 0.7f, seed)), 1f);
        }
    }

    /// Lava glow: fades between two colors.
    public class Glow : MonoBehaviour
    {
        SpriteRenderer sr; Color a, b; float speed, phase;
        public void Init(Color from, Color to, float spd) { sr = GetComponent<SpriteRenderer>(); a = from; b = to; speed = spd; phase = Random.value * 6f; }
        void Update() { if (sr != null) sr.color = Color.Lerp(a, b, 0.5f + 0.5f * Mathf.Sin(Time.time * speed * 2f + phase)); }
    }

    /// Smoke puffs rising from a volcano and fading.
    public class Smoke : MonoBehaviour
    {
        readonly List<SpriteRenderer> puffs = new List<SpriteRenderer>();
        readonly List<float> age = new List<float>();
        float size;
        public void Init(float s, int order)
        {
            size = s;
            for (int i = 0; i < 4; i++)
            {
                puffs.Add(Shapes.Add(transform, "Puff", Shapes.Circle, new Color(0.3f, 0.15f, 0.14f, 0.35f), Vector2.zero, Vector2.one * s, order));
                age.Add(i / 4f);
            }
        }
        void Update()
        {
            for (int i = 0; i < puffs.Count; i++)
            {
                age[i] = (age[i] + Time.deltaTime / 4f) % 1f;
                float a = age[i];
                puffs[i].transform.localPosition = new Vector3(Mathf.Sin(a * 4f + i) * size * 0.6f, a * size * 7f, 0);
                puffs[i].transform.localScale = Vector3.one * size * (1f + a * 1.6f);
                puffs[i].color = new Color(0.3f, 0.15f, 0.14f, 0.35f * (1f - a));
            }
        }
    }

    /// Glowing embers floating up inside an area (local to this object), then starting again at the bottom.
    public class Embers : MonoBehaviour
    {
        class E { public SpriteRenderer sr; public float x, y, speed, sway, phase, life; }
        readonly List<E> list = new List<E>();
        Rect area;

        public void Init(Rect localArea, int count, int order)
        {
            area = localArea;
            for (int i = 0; i < count; i++)
            {
                var e = new E { sr = Shapes.Add(transform, "Ember", Shapes.Circle, HellTheme.Lava, Vector2.zero, Vector2.one * Random.Range(0.05f, 0.12f), order) };
                Reset(e, true);
                list.Add(e);
            }
        }

        void Reset(E e, bool anywhere)
        {
            e.x = Random.Range(area.xMin, area.xMax);
            e.y = anywhere ? Random.Range(area.yMin, area.yMax) : area.yMin;
            e.speed = Random.Range(0.4f, 1.1f);
            e.sway = Random.Range(0.1f, 0.4f);
            e.phase = Random.value * 6f;
            e.life = 0f;
        }

        void Update()
        {
            foreach (var e in list)
            {
                e.y += e.speed * Time.deltaTime;
                e.life += Time.deltaTime;
                if (e.y > area.yMax) Reset(e, false);
                float k = Mathf.InverseLerp(area.yMin, area.yMax, e.y);
                e.sr.transform.localPosition = new Vector3(e.x + Mathf.Sin(e.life * 1.5f + e.phase) * e.sway, e.y, 0);
                var c = Color.Lerp(HellTheme.LavaHot, HellTheme.Lava, k);
                c.a = Mathf.Clamp01((1f - k) * 1.2f) * (0.6f + 0.4f * Mathf.Sin(e.life * 8f + e.phase));
                e.sr.color = c;
            }
        }
    }
}
