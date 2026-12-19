using System.Collections.Generic;
using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Tools
{
    /// Shows every character side by side and plays their animations on a loop.
    /// Press Play in the CharacterViewer scene. Edit a character file (GameData/Characters) at the same
    /// time and the viewer redraws it as soon as the change is saved.
    public class CharacterViewer : MonoBehaviour
    {
        enum Anim { Idle, Walk, Attack, Hit, Death }

        [Tooltip("The characters to show, left to right.")]
        public List<UnitDefinition> units = new List<UnitDefinition>();
        [Tooltip("Gives the team colors.")]
        public BattleSettings settings;
        [Tooltip("Space between characters.")]
        public float spacing = 1.4f;

        class Entry { public UnitDefinition def; public Transform root; public UnitRig rig; public string sig; public bool striking; public float reach; }
        readonly List<Entry> entries = new List<Entry>();
        Anim anim = Anim.Attack;
        float speed = 1f, clock;
        bool enemyColors;
        int facing = 1, level = 1, focus = -1;   // focus -1 = show everyone
        Transform ground;
        bool dirty, showBoxes = true;

        void OnEnable()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.PrefabStage.prefabSaved += OnPrefabSaved;
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.PrefabStage.prefabSaved -= OnPrefabSaved;
#endif
        }

        void OnPrefabSaved(GameObject _) => dirty = true;

        void Start()
        {
            Time.timeScale = 1f;
            ground = Shapes.Add(transform, "Ground", Shapes.Square, new Color(0.3f, 0.3f, 0.3f), new Vector2(0, -0.02f),
                                new Vector2(40f, 0.03f), 0).transform;
            RebuildAll();
        }

        static string Signature(UnitDefinition d) =>
            d == null ? "" : $"{(d.look != null ? d.look.name : "-")}|{d.height}|{d.weapon}|{d.attackStyle}";

        void RebuildAll()
        {
            foreach (var e in entries) if (e.root != null) Destroy(e.root.gameObject);
            entries.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] == null) continue;
                var root = new GameObject(units[i].displayName).transform;
                root.SetParent(transform, false);
                entries.Add(new Entry { def = units[i], root = root });
            }
            for (int i = 0; i < entries.Count; i++) BuildOne(entries[i], i);
            clock = 0f;
        }

        void BuildOne(Entry e, int index)
        {
            for (int c = e.root.childCount - 1; c >= 0; c--) Destroy(e.root.GetChild(c).gameObject);
            e.root.localPosition = new Vector3((index - (entries.Count - 1) / 2f) * spacing, 0, 0);
            e.rig = UnitRig.Build(e.root, e.def, BodyColor, facing);
            if (level > 1) e.rig.SetLevel(level, 1f + (level - 1) * 0.07f);
            e.reach = e.rig.MeasureReach();
            e.sig = Signature(e.def);
        }

        Color BodyColor => settings == null ? Color.black : (enemyColors ? settings.smudgeBodyColor : settings.inkBodyColor);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) dirty = true;
            if (dirty) { dirty = false; RebuildAll(); }
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].sig != Signature(entries[i].def)) BuildOne(entries[i], i);   // height / look changed in the Inspector

            float dt = Time.deltaTime * speed;
            clock += dt;
            foreach (var e in entries)
            {
                e.root.gameObject.SetActive(focus < 0 || entries[focus] == e);
                Animate(e, dt);
            }
            PlaceCamera();
        }

        void Animate(Entry e, float dt)
        {
            var d = e.def;
            var rig = e.rig;
            rig.Art.localRotation = Quaternion.identity;
            e.striking = false;
            switch (anim)
            {
                case Anim.Idle: rig.PoseIdle(); break;
                case Anim.Walk: rig.PoseWalk(dt, d.moveSpeed); break;
                case Anim.Attack:
                {
                    float t = clock % (d.windup + d.strike + d.recovery + 0.5f);
                    if (t < d.windup) rig.PoseAttack(0, t / d.windup);
                    else if ((t -= d.windup) < d.strike) { rig.PoseAttack(1, t / d.strike); e.striking = true; }
                    else if ((t -= d.strike) < d.recovery) rig.PoseAttack(2, t / d.recovery);
                    else rig.PoseIdle();
                    break;
                }
                case Anim.Hit:
                {
                    float t = clock % 1f;
                    if (t < 0.35f) rig.PoseStagger(clock, d.frontShield); else rig.PoseIdle();
                    break;
                }
                case Anim.Death:
                {
                    float t = clock % 1.8f;
                    rig.PoseDeath(Mathf.Clamp01(t / 0.45f), -facing);
                    break;
                }
            }
        }

        void PlaceCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (focus >= 0 && focus < entries.Count)
            {
                cam.orthographicSize = 0.9f * Mathf.Max(1f, entries[focus].def.height);
                cam.transform.position = new Vector3(entries[focus].root.position.x, 0.6f, -10f);
            }
            else
            {
                float width = Mathf.Max(1, entries.Count) * spacing + 1f;
                cam.orthographicSize = Mathf.Max(1.6f, width / cam.aspect / 2f);
                cam.transform.position = new Vector3(0, cam.orthographicSize * 0.55f, -10f);
            }
        }

        // ---------- On-screen buttons ----------

        void OnGUI()
        {
            float s = Screen.height / 720f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float w = Screen.width / s;
            var label = CartoonUI.Text(15, CartoonUI.Ink);

            float x = 10, y = 10, h = 38;
            foreach (Anim a in System.Enum.GetValues(typeof(Anim)))
            {
                if (Toggle(new Rect(x, y, 84, h), anim == a, a.ToString()) && anim != a) { anim = a; clock = 0; }
                x += 90;
            }
            x += 16;
            foreach (var sp in new[] { 1f, 0.5f, 0.25f })
            {
                if (Toggle(new Rect(x, y, 64, h), Mathf.Approximately(speed, sp), sp == 1f ? "1x" : sp + "x")) speed = sp;
                x += 70;
            }
            if (CartoonUI.Button(new Rect(w - 150, y, 140, h), "Main menu", CartoonUI.Yellow, 16))
            {
                if (Application.CanStreamedLevelBeLoaded("MainMenu")) UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            }

            x = 10; y = 56;
            if (CartoonUI.Button(new Rect(x, y, 140, h), enemyColors ? "Team: Enemy" : "Team: Yours", enemyColors ? CartoonUI.Pink : CartoonUI.Yellow, 16)) { enemyColors = !enemyColors; dirty = true; }
            x += 146;
            if (CartoonUI.Button(new Rect(x, y, 140, h), facing > 0 ? "Facing: Right" : "Facing: Left", CartoonUI.Yellow, 16)) { facing = -facing; dirty = true; }
            x += 146;
            if (CartoonUI.Button(new Rect(x, y, 104, h), "Level " + level, CartoonUI.Yellow, 16)) { level = level % 4 + 1; dirty = true; }
            x += 110;
            if (CartoonUI.Button(new Rect(x, y, 124, h), "Redraw (R)", CartoonUI.Green, 16)) dirty = true;
            x += 130;
            if (Toggle(new Rect(x, y, 120, h), showBoxes, "Hitboxes")) showBoxes = !showBoxes;
            x += 126;
            if (focus >= 0 && CartoonUI.Button(new Rect(x, y, 120, h), "Show all", CartoonUI.Orange, 16)) focus = -1;

            GUI.Label(new Rect(10, 102, w - 20, 24),
                      (focus < 0 ? "Click a name to zoom in on that character." : "Zoomed in. Click \"Show all\" to go back.")
                      + (showBoxes ? "   Hitboxes: green = body, blue = weapon, red = weapon can hurt" : ""), label);

            var cam = Camera.main;
            if (cam == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (focus >= 0 && focus != i) continue;
                var p = cam.WorldToScreenPoint(entries[i].root.position + Vector3.down * 0.12f);
                var r = new Rect(p.x / s - 80, (Screen.height - p.y) / s, 160, 32);
                if (CartoonUI.Button(r, entries[i].def.displayName, CartoonUI.Yellow, 15)) focus = i;
                if (!showBoxes) continue;
                var e = entries[i];
                float size = 1f + (level - 1) * 0.07f, hw = 0.2f * e.def.height;
                var pos = e.root.position;
                BoxDraw.World(cam, new Rect(pos.x - hw, pos.y, hw * 2f, e.def.height * size), BoxDraw.Body, s);
                bool ranged = e.def.range > 120f;
                if (!ranged && e.rig.WeaponBox(out var wb)) BoxDraw.World(cam, wb, e.striking ? BoxDraw.WeaponLive : BoxDraw.Weapon, s);
                string info = ranged ? $"Range {e.def.range:0} (shoots)"
                                     : $"Weapon reach {(e.reach - hw) * 100f:0} · Range {e.def.range:0}" + ((e.reach - hw) * 100f < e.def.range ? "  (walks closer)" : "");
                var small = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
                small.normal.textColor = CartoonUI.Ink;
                GUI.Label(new Rect(r.x - 60, r.yMax + 4, 280, 22), info, small);
            }
        }

        static bool Toggle(Rect r, bool on, string text) => CartoonUI.Button(r, text, on ? CartoonUI.Blue : CartoonUI.Grey, 16);
    }
}
