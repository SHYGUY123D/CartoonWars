using System.Collections.Generic;
using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace InklineSiege.World
{
    /// World 1: Hell. A Candy-Land-style board: a winding path of bright tiles across scorched ground, with
    /// five level icons on it (skull, flame, devil's pitchfork, volcano, demon castle).
    /// Your stick figure stands at the newest level you can play. After a win, the battle sends you here with
    /// WalkFrom/WalkTo set and the hero walks (hopping tile to tile) to the next level.
    /// Click an open level (or the Play button) to fight it.
    public class WorldMap : MonoBehaviour
    {
        public string worldName = "World 1: Hell";
        [Tooltip("Bot levels, easiest first (same files as the Battle).")]
        public List<BotProfile> botLevels = new List<BotProfile>();
        [Tooltip("The stick figure that walks the map.")]
        public UnitDefinition hero;
        public BattleSettings settings;

        /// Set by the battle before loading this scene: walk the hero from level WalkFrom to WalkTo (1-5). 0 = no walk.
        public static int WalkFrom, WalkTo;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { WalkFrom = WalkTo = 0; }

        // The path, as points the curve goes through (bottom-left start, snaking up to the demon castle top-right).
        static readonly Vector2[] Route =
        {
            new Vector2(-8.6f, -3.95f), new Vector2(-5.5f, -4.15f), new Vector2(-2f, -3.65f), new Vector2(1.5f, -4.15f),
            new Vector2(5f, -3.75f), new Vector2(7.9f, -2.95f), new Vector2(8.2f, -1.35f), new Vector2(5.5f, -0.65f),
            new Vector2(2f, -1.15f), new Vector2(-1.5f, -0.55f), new Vector2(-5f, -1.05f), new Vector2(-7.9f, -0.25f),
            new Vector2(-8.0f, 1.35f), new Vector2(-5.2f, 2.05f), new Vector2(-1.8f, 1.65f), new Vector2(1.6f, 2.25f),
            new Vector2(4.6f, 1.85f), new Vector2(7.5f, 2.65f),
        };
        static readonly float[] LevelAt = { 0.12f, 0.33f, 0.54f, 0.76f, 1f };   // where each level sits along the path
        static readonly Color RingColor = new Color(0.55f, 0.08f, 0.06f);
        const float NodeSize = 0.7f;   // icons drawn at 70% (Andrew: they were too big)
        const float TileStep = 0.78f, HeroScale = 0.95f, NodeRadius = 0.95f * NodeSize;

        class Node { public Transform root; public float d; public int level; public float punch; }

        readonly List<Vector2> pts = new List<Vector2>();
        readonly List<float> cum = new List<float>();
        float total;
        readonly List<Node> nodes = new List<Node>();
        Transform heroRoot, marker, fightBadge;
        UnitRig rig;
        float heroD, walkStart, walkEnd, walkT = -99f, walkDuration;   // walkT: -99 = not walking
        int arriveLevel;
        float bannerUntil;
        string banner;
        int hovered = -1;
        Camera cam;

        static int Unlocked => BattleManager.UnlockedLevel;

        void Start()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            BattleManager.PendingStart = false;
            cam = Camera.main;
            if (cam != null) cam.backgroundColor = HellTheme.SkyTop;

            BuildPath();
            BuildBackground();
            BuildTiles();
            for (int i = 0; i < 5; i++) BuildNode(i + 1);
            BuildHero();

            int from = WalkFrom, to = WalkTo;
            WalkFrom = WalkTo = 0;
            if (from >= 1 && to >= 1 && to <= 5 && to != from)
            {
                heroD = Approach(from);
                walkStart = heroD; walkEnd = Approach(to);
                walkDuration = Mathf.Clamp(Mathf.Abs(walkEnd - walkStart) / 3f, 3f, 6f);
                walkT = -0.7f;   // short pause before setting off
                arriveLevel = to;
            }
            else heroD = Approach(Mathf.Clamp(Unlocked, 1, 5));
            PlaceHero(0f);
        }

        // ---------- path ----------

        void BuildPath()
        {
            for (int i = 0; i < Route.Length - 1; i++)
            {
                Vector2 p0 = Route[Mathf.Max(0, i - 1)], p1 = Route[i], p2 = Route[i + 1], p3 = Route[Mathf.Min(Route.Length - 1, i + 2)];
                for (int k = 0; k < 24; k++)
                {
                    float t = k / 24f;
                    pts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            pts.Add(Route[Route.Length - 1]);
            cum.Add(0f);
            for (int i = 1; i < pts.Count; i++) cum.Add(cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]));
            total = cum[cum.Count - 1];
        }

        Vector2 PointAt(float d, out Vector2 tangent)
        {
            d = Mathf.Clamp(d, 0f, total);
            int lo = 0, hi = cum.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] < d) lo = mid; else hi = mid; }
            float seg = Mathf.Max(1e-5f, cum[hi] - cum[lo]);
            tangent = (pts[hi] - pts[lo]).normalized;
            return Vector2.Lerp(pts[lo], pts[hi], (d - cum[lo]) / seg);
        }

        float NodeD(int level) => LevelAt[level - 1] * total;
        float Approach(int level) => Mathf.Max(0f, NodeD(level) - 1.4f);   // the hero waits just before the icon

        // ---------- art ----------

        void BuildBackground()
        {
            var t = transform;
            Random.InitState(1666);   // same scenery every visit
            // Sky with volcanoes on the horizon.
            HellTheme.Gradient(t, 0f, 22f, 2.6f, 5.8f, -40, 8);
            var rng = new System.Random(3);
            for (float x = -11f; x < 11f; x += 2.6f + (float)rng.NextDouble() * 2f)
            {
                float h = 1.2f + (float)rng.NextDouble() * 1.4f;
                HellTheme.Volcano(t, new Vector2(x, 2.6f + h / 2f), h * 1.5f, h, HellTheme.FarRock, rng.NextDouble() < 0.5, -36);
            }
            // Scorched ground.
            Shapes.Add(t, "Ground", Shapes.Square, new Color(0.5f, 0.14f, 0.09f), new Vector2(0, -1.5f), new Vector2(22f, 8.2f), -34);
            Shapes.Add(t, "Horizon", Shapes.Square, new Color(0.3f, 0.07f, 0.05f), new Vector2(0, 2.6f), new Vector2(22f, 0.08f), -33);
            for (int i = 0; i < 26; i++)
                Shapes.Add(t, "Scorch", Shapes.Circle, new Color(0.4f, 0.1f, 0.07f, 0.8f),
                           new Vector2(Random.Range(-10f, 10f), Random.Range(-5.2f, 2.2f)), new Vector2(Random.Range(0.8f, 2.6f), Random.Range(0.4f, 1.1f)), -33);
            // A lava river winding across the board (the path crosses it like a bridge).
            for (float x = -10.5f; x < 10.5f; x += 0.35f)
            {
                float y = -2.65f + Mathf.Sin(x * 0.55f) * 0.45f;
                Shapes.Add(t, "RiverBank", Shapes.Circle, new Color(0.15f, 0.04f, 0.03f), new Vector2(x, y), new Vector2(0.95f, 0.75f), -32);
                var lava = Shapes.Add(t, "River", Shapes.Circle, HellTheme.Lava, new Vector2(x, y), new Vector2(0.75f, 0.52f), -31);
                lava.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.35f);
            }
            // Lava pools, rocks, bones and fires.
            foreach (var p in new[] { new Vector2(-3.4f, 0.3f), new Vector2(3.8f, -2.9f), new Vector2(6.4f, 0.4f), new Vector2(-6.3f, -3.0f) })
            {
                Shapes.Add(t, "PoolRim", Shapes.Circle, new Color(0.15f, 0.04f, 0.03f), p, new Vector2(1.5f, 0.7f), -32);
                var pool = Shapes.Add(t, "Pool", Shapes.Circle, HellTheme.Lava, p, new Vector2(1.25f, 0.52f), -31);
                pool.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.5f);
            }
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector2(Random.Range(-9.5f, 9.5f), Random.Range(-5f, 2.2f));
                if (NearPath(p, 0.8f)) continue;
                float h = Random.Range(0.3f, 0.7f);
                Shapes.Add(t, "Rock", Shapes.Triangle, new Color(0.22f, 0.06f, 0.05f), p, new Vector2(h * 1.1f, h), -30);
            }
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector2(Random.Range(-9.5f, 9.5f), Random.Range(-5f, 2.2f));
                if (NearPath(p, 0.9f)) continue;
                HellTheme.Flame(t, p, Random.Range(0.3f, 0.5f), -29);
            }
            var embers = new GameObject("Embers");
            embers.transform.SetParent(t, false);
            embers.AddComponent<Embers>().Init(new Rect(-10f, -5.6f, 20f, 11f), 55, -28);
        }

        bool NearPath(Vector2 p, float r)
        {
            for (int i = 0; i < pts.Count; i += 4) if ((pts[i] - p).sqrMagnitude < r * r) return true;
            return false;
        }

        void BuildTiles()
        {
            // A grim worn trail (no candy tiles - Andrew found those too playful): charred ash road with dark edges,
            // ink footprints where you've already walked, bones along the sides. Past your current level it's darker (unexplored).
            float walked = Approach(Mathf.Clamp(Unlocked, 1, 5));
            var ash = new Color(0.32f, 0.13f, 0.1f);
            var unexplored = new Color(0.22f, 0.08f, 0.07f);
            var edge = new Color(0.1f, 0.03f, 0.03f);
            for (float d = 0f; d <= total; d += 0.12f)
            {
                var p = PointAt(d, out _);
                Shapes.Add(transform, "RoadEdge", Shapes.Circle, edge, p, Vector2.one * 0.62f, -27);
                Shapes.Add(transform, "Road", Shapes.Circle, d <= walked ? ash : unexplored, p, Vector2.one * 0.48f, -26);
            }
            int step = 0;
            for (float d = 0.3f; d <= walked; d += 0.32f, step++)
            {
                var p = PointAt(d, out var tan);
                var side = new Vector2(-tan.y, tan.x) * (step % 2 == 0 ? 0.08f : -0.08f);
                Shapes.Add(transform, "Footprint", Shapes.Circle, new Color(0.04f, 0.02f, 0.02f, 0.75f), p + side,
                           new Vector2(0.13f, 0.07f), -25, Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg);
            }
            var rng = new System.Random(9);
            for (float d = 1f; d < total; d += 1.6f + (float)rng.NextDouble() * 1.8f)
            {
                var p = PointAt(d, out var tan);
                var side = new Vector2(-tan.y, tan.x) * (rng.NextDouble() < 0.5 ? 0.45f : -0.45f);
                Bone(transform, p + side, (float)rng.NextDouble() * 180f);
            }
            // START sign at the beginning.
            var s = PointAt(0f, out _);
            Shapes.Add(transform, "StartPost", Shapes.Square, CartoonUI.Ink, s + new Vector2(-0.1f, 0.45f), new Vector2(0.08f, 0.9f), 2);
            Shapes.Add(transform, "StartFlag", Shapes.Triangle, new Color(0.6f, 0.06f, 0.06f), s + new Vector2(0.16f, 0.72f), new Vector2(0.36f, 0.5f), 2, -90f);
        }

        /// A little cartoon bone lying on the ground.
        static void Bone(Transform parent, Vector2 pos, float angle)
        {
            var b = new GameObject("Bone").transform;
            b.SetParent(parent, false);
            b.localPosition = pos;
            b.localRotation = Quaternion.Euler(0, 0, angle);
            Shapes.Add(b, "Shaft", Shapes.Square, HellTheme.Bone, Vector2.zero, new Vector2(0.26f, 0.05f), -25);
            foreach (float x in new[] { -0.13f, 0.13f })
                foreach (float y in new[] { -0.035f, 0.035f })
                    Shapes.Add(b, "Knob", Shapes.Circle, HellTheme.Bone, new Vector2(x, y), Vector2.one * 0.07f, -25);
        }

        void BuildNode(int level)
        {
            var root = new GameObject("Level " + level).transform;
            root.SetParent(transform, false);
            float d = NodeD(level);
            root.localPosition = PointAt(d, out _);
            nodes.Add(new Node { root = root, d = d, level = level });

            bool locked = level > Unlocked, beaten = level < Unlocked;
            Shapes.Add(root, "Edge", Shapes.Circle, CartoonUI.Ink, Vector2.zero, Vector2.one * 2.05f, 2);
            var ring = Shapes.Add(root, "Ring", Shapes.Circle, locked ? new Color(0.3f, 0.26f, 0.26f) : RingColor, Vector2.zero, Vector2.one * 1.9f, 3);
            if (level == Mathf.Clamp(Unlocked, 1, 5)) ring.gameObject.AddComponent<Glow>().Init(RingColor, HellTheme.Lava, 0.6f);   // the level you're on glows
            Shapes.Add(root, "Inside", Shapes.Circle, new Color(0.24f, 0.07f, 0.06f), Vector2.zero, Vector2.one * 1.55f, 4);

            var icon = new GameObject("Icon").transform;
            icon.SetParent(root, false);
            icon.localScale = Vector3.one * 1.05f;
            switch (level)
            {
                case 1: Skull(icon); break;
                case 2: FlameIcon(icon); break;
                case 3: Trident(icon); break;
                case 4: VolcanoIcon(icon); break;
                default: DemonCastle(icon); break;
            }
            if (locked)
            {
                foreach (var sr in icon.GetComponentsInChildren<SpriteRenderer>())
                    sr.color = Color.Lerp(sr.color, new Color(0.35f, 0.32f, 0.32f), 0.7f);
                foreach (var f in icon.GetComponentsInChildren<Flicker>()) f.enabled = false;
                // Padlock.
                var gold = new Color(0.95f, 0.75f, 0.2f);
                Shapes.Add(root, "Shackle", Shapes.Circle, CartoonUI.Ink, new Vector2(0.52f, -0.3f), Vector2.one * 0.46f, 8);
                Shapes.Add(root, "Shackle", Shapes.Circle, gold, new Vector2(0.52f, -0.3f), Vector2.one * 0.36f, 8);
                Shapes.Add(root, "ShackleHole", Shapes.Circle, new Color(0.24f, 0.07f, 0.06f), new Vector2(0.52f, -0.3f), Vector2.one * 0.2f, 8);
                Shapes.Add(root, "LockEdge", Shapes.Square, CartoonUI.Ink, new Vector2(0.52f, -0.56f), new Vector2(0.56f, 0.44f), 8);
                Shapes.Add(root, "Lock", Shapes.Square, gold, new Vector2(0.52f, -0.56f), new Vector2(0.48f, 0.36f), 8);
                Shapes.Add(root, "Keyhole", Shapes.Circle, CartoonUI.Ink, new Vector2(0.52f, -0.53f), Vector2.one * 0.1f, 8);
            }
            else if (beaten)
            {
                // Gold check badge = already beaten.
                Shapes.Add(root, "BadgeEdge", Shapes.Circle, CartoonUI.Ink, new Vector2(0.68f, 0.68f), Vector2.one * 0.6f, 8);
                Shapes.Add(root, "Badge", Shapes.Circle, new Color(0.95f, 0.7f, 0.2f), new Vector2(0.68f, 0.68f), Vector2.one * 0.5f, 8);
                Shapes.Add(root, "Tick", Shapes.Square, new Color(0.25f, 0.04f, 0.03f), new Vector2(0.61f, 0.65f), new Vector2(0.18f, 0.08f), 9, -45f);
                Shapes.Add(root, "Tick", Shapes.Square, new Color(0.25f, 0.04f, 0.03f), new Vector2(0.72f, 0.7f), new Vector2(0.3f, 0.08f), 9, 50f);
            }
        }

        // The five level icons, drawn from shapes (about 1.2 units across).
        static void Skull(Transform t)
        {
            Shapes.Add(t, "Head", Shapes.Circle, HellTheme.Bone, new Vector2(0, 0.12f), Vector2.one * 0.95f, 5);
            Shapes.Add(t, "Jaw", Shapes.Square, HellTheme.Bone, new Vector2(0, -0.3f), new Vector2(0.55f, 0.32f), 5);
            Shapes.Add(t, "Eye", Shapes.Circle, CartoonUI.Ink, new Vector2(-0.2f, 0.12f), Vector2.one * 0.27f, 6);
            Shapes.Add(t, "Eye", Shapes.Circle, CartoonUI.Ink, new Vector2(0.2f, 0.12f), Vector2.one * 0.27f, 6);
            var glowL = Shapes.Add(t, "Glint", Shapes.Circle, HellTheme.Lava, new Vector2(-0.2f, 0.12f), Vector2.one * 0.09f, 7);
            var glowR = Shapes.Add(t, "Glint", Shapes.Circle, HellTheme.Lava, new Vector2(0.2f, 0.12f), Vector2.one * 0.09f, 7);
            glowL.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 1f);
            glowR.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 1f);
            Shapes.Add(t, "Nose", Shapes.Triangle, CartoonUI.Ink, new Vector2(0, -0.1f), new Vector2(0.14f, 0.14f), 6);
            for (int i = 0; i < 3; i++)
                Shapes.Add(t, "Tooth", Shapes.Square, CartoonUI.Ink, new Vector2(-0.14f + i * 0.14f, -0.36f), new Vector2(0.035f, 0.18f), 6);
        }

        static void FlameIcon(Transform t) => HellTheme.Flame(t, new Vector2(0, 0.05f), 0.95f, 5);

        static void Trident(Transform t)
        {
            var red = new Color(0.9f, 0.12f, 0.1f);
            Shapes.Add(t, "Shaft", Shapes.Square, red, new Vector2(0, -0.15f), new Vector2(0.11f, 1.1f), 5, -15f);
            var head = new GameObject("Head").transform;
            head.SetParent(t, false);
            head.localPosition = new Vector2(0.1f, 0.38f);
            head.localRotation = Quaternion.Euler(0, 0, -15f);
            Shapes.Add(head, "Bar", Shapes.Square, red, Vector2.zero, new Vector2(0.62f, 0.11f), 5);
            Shapes.Add(head, "Prong", Shapes.Square, red, new Vector2(-0.26f, 0.13f), new Vector2(0.1f, 0.28f), 5);
            Shapes.Add(head, "Prong", Shapes.Square, red, new Vector2(0.26f, 0.13f), new Vector2(0.1f, 0.28f), 5);
            Shapes.Add(head, "Tip", Shapes.Triangle, red, new Vector2(-0.26f, 0.35f), new Vector2(0.2f, 0.26f), 5);
            Shapes.Add(head, "Tip", Shapes.Triangle, red, new Vector2(0.26f, 0.35f), new Vector2(0.2f, 0.26f), 5);
            Shapes.Add(head, "Tip", Shapes.Triangle, red, new Vector2(0, 0.3f), new Vector2(0.22f, 0.5f), 5);
        }

        static void VolcanoIcon(Transform t)
        {
            Shapes.Add(t, "Cone", Shapes.Triangle, new Color(0.45f, 0.2f, 0.12f), new Vector2(0, -0.12f), new Vector2(1.3f, 0.95f), 5);
            var crater = Shapes.Add(t, "Lava", Shapes.Circle, HellTheme.Lava, new Vector2(0, 0.3f), new Vector2(0.4f, 0.22f), 6);
            crater.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.9f);
            Shapes.Add(t, "Drip", Shapes.Square, HellTheme.Lava, new Vector2(-0.12f, 0.08f), new Vector2(0.07f, 0.4f), 6, -20f);
            Shapes.Add(t, "Drip", Shapes.Square, HellTheme.Lava, new Vector2(0.15f, 0.02f), new Vector2(0.07f, 0.5f), 6, 25f);
            var smoke = new GameObject("Smoke").transform;
            smoke.SetParent(t, false);
            smoke.localPosition = new Vector2(0, 0.38f);
            smoke.gameObject.AddComponent<Smoke>().Init(0.14f, 6);
        }

        static void DemonCastle(Transform t)
        {
            Color stone = new Color(0.36f, 0.07f, 0.08f), dark = new Color(0.14f, 0.03f, 0.04f);
            Shapes.Add(t, "Wall", Shapes.Square, stone, new Vector2(0, -0.18f), new Vector2(0.95f, 0.75f), 5);
            for (int i = 0; i < 3; i++)
                Shapes.Add(t, "Spike", Shapes.Triangle, dark, new Vector2(-0.32f + i * 0.32f, 0.36f), new Vector2(0.28f, 0.42f), 5);
            Shapes.Add(t, "Horn", Shapes.Triangle, HellTheme.Bone, new Vector2(-0.56f, 0.38f), new Vector2(0.22f, 0.6f), 6, 25f);
            Shapes.Add(t, "Horn", Shapes.Triangle, HellTheme.Bone, new Vector2(0.56f, 0.38f), new Vector2(0.22f, 0.6f), 6, -25f);
            var gate = Shapes.Add(t, "Gate", Shapes.Square, HellTheme.Lava, new Vector2(0, -0.36f), new Vector2(0.3f, 0.4f), 6);
            gate.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.6f);
            Shapes.Add(t, "Eye", Shapes.Circle, HellTheme.LavaHot, new Vector2(-0.22f, 0.02f), new Vector2(0.18f, 0.13f), 6);
            Shapes.Add(t, "Eye", Shapes.Circle, HellTheme.LavaHot, new Vector2(0.22f, 0.02f), new Vector2(0.18f, 0.13f), 6);
        }

        void BuildHero()
        {
            heroRoot = new GameObject("Hero").transform;
            heroRoot.SetParent(transform, false);
            heroRoot.localScale = Vector3.one * HeroScale;
            if (hero != null)
                rig = UnitRig.Build(heroRoot, hero, settings != null ? settings.inkBodyColor : Color.black, 1);
            // A glowing spot under the hero and a bouncing "you are here" arrow above, so you can't miss him.
            Shapes.Add(heroRoot, "Spot", Shapes.Circle, new Color(1f, 0.95f, 0.6f, 0.75f), new Vector2(0, 0.02f), new Vector2(0.9f, 0.3f), 8);
            // Player icon: an ink drop (we are the Ink army) on a bone badge with a little pointer under it.
            marker = new GameObject("PlayerIcon").transform;
            marker.SetParent(transform, false);
            Shapes.Add(marker, "PointerEdge", Shapes.Triangle, CartoonUI.Ink, new Vector2(0, -0.34f), new Vector2(0.3f, 0.22f), 20, 180f);
            Shapes.Add(marker, "Pointer", Shapes.Triangle, HellTheme.Bone, new Vector2(0, -0.32f), new Vector2(0.2f, 0.14f), 21, 180f);
            Shapes.Add(marker, "BadgeEdge", Shapes.Circle, CartoonUI.Ink, Vector2.zero, Vector2.one * 0.66f, 20);
            Shapes.Add(marker, "Badge", Shapes.Circle, HellTheme.Bone, Vector2.zero, Vector2.one * 0.56f, 21);
            Shapes.Add(marker, "Drop", Shapes.Circle, CartoonUI.Ink, new Vector2(0, -0.06f), Vector2.one * 0.28f, 22);
            Shapes.Add(marker, "DropTip", Shapes.Triangle, CartoonUI.Ink, new Vector2(0, 0.11f), new Vector2(0.2f, 0.24f), 22);
            Shapes.Add(marker, "Shine", Shapes.Circle, new Color(1f, 1f, 1f, 0.8f), new Vector2(-0.06f, -0.02f), Vector2.one * 0.07f, 23);

            // Current-level icon: crossed swords on a blood-red badge = "your next fight is here".
            fightBadge = new GameObject("CurrentLevelIcon").transform;
            fightBadge.SetParent(transform, false);
            fightBadge.localScale = Vector3.one * 1.4f;
            Shapes.Add(fightBadge, "Edge", Shapes.Circle, CartoonUI.Ink, Vector2.zero, Vector2.one * 0.62f, 20);
            var fill = Shapes.Add(fightBadge, "Fill", Shapes.Circle, new Color(0.55f, 0.06f, 0.05f), Vector2.zero, Vector2.one * 0.52f, 21);
            fill.gameObject.AddComponent<Glow>().Init(new Color(0.55f, 0.06f, 0.05f), new Color(0.85f, 0.22f, 0.06f), 0.8f);
            foreach (float a in new[] { 45f, -45f })
            {
                var sword = new GameObject("Sword").transform;
                sword.SetParent(fightBadge, false);
                sword.localRotation = Quaternion.Euler(0, 0, a);
                Shapes.Add(sword, "Blade", Shapes.Square, new Color(0.88f, 0.88f, 0.9f), new Vector2(0, 0.04f), new Vector2(0.06f, 0.38f), 22);
                Shapes.Add(sword, "Tip", Shapes.Triangle, new Color(0.88f, 0.88f, 0.9f), new Vector2(0, 0.26f), new Vector2(0.06f, 0.08f), 22);
                Shapes.Add(sword, "Guard", Shapes.Square, CartoonUI.Ink, new Vector2(0, -0.15f), new Vector2(0.16f, 0.04f), 23);
                Shapes.Add(sword, "Grip", Shapes.Square, new Color(0.35f, 0.18f, 0.08f), new Vector2(0, -0.21f), new Vector2(0.05f, 0.1f), 23);
            }
        }

        // ---------- update ----------

        void Update()
        {
            float dt = Time.deltaTime;
            if (walkT > -10f && walkT < 1f)
            {
                walkT += Mathf.Min(dt, 0.05f) / (walkT < 0f ? 1f : walkDuration);   // capped step so a slow frame never skips the walk
                if (walkT >= 0f)
                {
                    float k = Mathf.Clamp01(walkT);
                    float e = k * k * (3f - 2f * k);   // ease in and out
                    heroD = Mathf.Lerp(walkStart, walkEnd, e);
                }
                if (walkT >= 1f) Arrive();
            }
            PlaceHero(dt);

            // Hover + click on level icons.
            hovered = -1;
            var mouse = Mouse.current;
            if (cam != null && mouse != null)
            {
                Vector2 w = cam.ScreenToWorldPoint(mouse.position.ReadValue());
                for (int i = 0; i < nodes.Count; i++)
                    if (((Vector2)nodes[i].root.position - w).sqrMagnitude < NodeRadius * NodeRadius) hovered = i;
                if (hovered >= 0 && mouse.leftButton.wasPressedThisFrame && !Busy && nodes[hovered].level <= Unlocked)
                    Play(nodes[hovered].level);
            }

            foreach (var n in nodes)
            {
                float s = 1f;
                if (n.level == Mathf.Clamp(Unlocked, 1, 5) && !Busy) s += 0.05f * Mathf.Sin(Time.time * 3f);   // current level breathes
                if (hovered >= 0 && nodes[hovered] == n && n.level <= Unlocked) s += 0.1f;
                if (n.punch > 0f) { s += Mathf.Sin(n.punch * Mathf.PI) * 0.35f; n.punch -= dt * 1.6f; }
                n.root.localScale = Vector3.one * (s * NodeSize);
            }
            if (fightBadge != null)
            {
                var cur = nodes[Mathf.Clamp(Unlocked, 1, 5) - 1];
                fightBadge.gameObject.SetActive(!Busy || cur.level != arriveLevel);   // pops in when the hero arrives
                fightBadge.localPosition = cur.root.localPosition + new Vector3(0, 1.25f + 0.08f * Mathf.Sin(Time.time * 2.5f), 0);
            }
        }

        bool Busy => walkT > -10f && walkT < 1f;

        void Arrive()
        {
            walkT = -99f;
            heroD = walkEnd;
            var n = nodes[arriveLevel - 1];
            n.punch = 1f;
            string name = arriveLevel - 1 < botLevels.Count && botLevels[arriveLevel - 1] != null ? botLevels[arriveLevel - 1].displayName : "";
            banner = $"Level {arriveLevel}: {name}!";
            bannerUntil = Time.time + 2.8f;
            HellTheme.Flame(n.root, new Vector2(-0.95f, -0.6f), 0.4f, 7);
            HellTheme.Flame(n.root, new Vector2(0.95f, -0.6f), 0.4f, 7);
        }

        void PlaceHero(float dt)
        {
            if (heroRoot == null) return;
            var p = PointAt(heroD, out var tan);
            bool walking = Busy && walkT >= 0f;
            float hop = walking ? Mathf.Abs(Mathf.Sin(heroD / TileStep * Mathf.PI)) * 0.22f : 0f;
            heroRoot.localPosition = new Vector3(p.x, p.y - 0.18f + hop, 0);
            float dir = walking ? Mathf.Sign(tan.x == 0 ? 1 : tan.x) * Mathf.Sign(walkEnd - walkStart) : 1f;
            heroRoot.localScale = new Vector3(dir * HeroScale, HeroScale, 1);
            if (marker != null) marker.localPosition = heroRoot.localPosition + new Vector3(0, 1.2f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 3f)), 0);
            if (rig == null) return;
            if (walking) rig.PoseWalk(dt, 90f); else rig.PoseIdle();
        }

        // ---------- UI ----------

        void OnGUI()
        {
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = Screen.width / s;

            CartoonUI.Outlined(new Rect(30, 14, 900, 100), worldName, 76, CartoonUI.Orange, TextAnchor.UpperLeft);
            CartoonUI.Outlined(new Rect(34, 104, 900, 40), "Beat each level to open the path to the next", 24, CartoonUI.Paper, TextAnchor.UpperLeft);

            int current = Mathf.Clamp(Unlocked, 1, 5);
            string curName = current - 1 < botLevels.Count && botLevels[current - 1] != null ? botLevels[current - 1].displayName : "";
            if (CartoonUI.Button(new Rect(W - 470, 20, 300, 100), $"Play Level {current}\n<size=22>{curName}</size>", CartoonUI.Green, 38, !Busy)) Play(current);
            if (CartoonUI.Button(new Rect(W - 155, 20, 130, 60), "< Menu", CartoonUI.Grey, 24, !Busy)) SceneManager.LoadScene("MainMenu");
            if (CartoonUI.Button(new Rect(W - 155, 92, 130, 44), "Classic", CartoonUI.Purple, 18, !Busy)) Play(0);

            // Level names under the icons.
            if (cam != null)
                foreach (var n in nodes)
                {
                    Vector3 sp = cam.WorldToScreenPoint(n.root.position + Vector3.down * (1.25f * NodeSize + 0.05f));
                    var r = new Rect(sp.x / s - 160, (Screen.height - sp.y) / s - 20, 320, 40);
                    var b = n.level - 1 < botLevels.Count ? botLevels[n.level - 1] : null;
                    bool locked = n.level > Unlocked;
                    CartoonUI.Outlined(r, locked ? $"{n.level}  ·  locked" : $"{n.level}  ·  {(b != null ? b.displayName : "")}", 26,
                                       locked ? new Color(0.75f, 0.72f, 0.72f) : CartoonUI.Paper, TextAnchor.MiddleCenter);
                }

            if (banner != null && Time.time < bannerUntil)
            {
                float a = Mathf.Clamp01((bannerUntil - Time.time) / 0.4f);
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, a);
                CartoonUI.Title(new Rect(0, 440, W, 140), banner, 96, CartoonUI.Yellow);
                GUI.color = old;
            }
        }

        void Play(int level)
        {
            BattleManager.PendingStart = true;
            BattleManager.PendingOpponent = level >= 1 && level - 1 < botLevels.Count ? botLevels[level - 1] : null;
            SceneManager.LoadScene("Battle");
        }
    }
}
