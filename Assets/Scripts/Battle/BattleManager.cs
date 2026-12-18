using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace InklineSiege.Battle
{
    /// Runs one battle: builds the lane and castles, owns Ink, the population cap, spawning,
    /// win/lose checks and the on-screen battle UI.
    public class BattleManager : MonoBehaviour
    {
        // Unity's fast "Enter Play Mode" (no domain reload) keeps static values between plays, so the
        // instance is found again if it ever goes missing, and cleared when the game starts.
        static BattleManager instance;
        public static BattleManager Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<BattleManager>();
                return instance;
            }
            private set => instance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [Header("Stage")]
        public string stageId = "stage_01";
        [Tooltip("Unit ids in the 8 loadout slots (keys 1-8).")]
        public string[] loadout = { "scribbler", "pencil_archer", "doodle_hound", "spearling", "slinger" };

        [Header("Lane")]
        public float laneLength = 46f;     // about 2.4 screens of 1920 px (was 3; Andrew wanted the castles closer)
        public float groundY = -3.2f;

        [Header("Ink")]
        public float ink = 100;
        public float inkRate = 10;
        public float inkCap = 300;
        public int inkWellLevel;
        public static readonly int[] InkWellCost = { 100, 150, 200, 250, 300, 350 };
        public const float InkWellRateBonus = 3f, InkWellCapBonus = 100f;   // per level (tuning guess)

        [Header("Game speed")]
        [Tooltip("Normal play speed (1 = real time). Andrew asked for 1.75.")]
        public float normalSpeed = 1.75f;
        [Tooltip("The speed button multiplies normal speed by this.")]
        public float fastMultiplier = 2f;

        [Header("Population")]
        public int popCap = 40;
        public int population;

        public Castle PlayerCastle { get; private set; }
        public Castle EnemyCastle { get; private set; }
        public QuillLauncher Launcher { get; private set; }
        public bool IsOver => result != Result.None;
        public float BattleTime { get; private set; }

        enum Result { None, Won, Lost }
        Result result;

        readonly List<Combatant> inkSide = new List<Combatant>();
        readonly List<Combatant> smudgeSide = new List<Combatant>();
        readonly Dictionary<string, float> readyAt = new Dictionary<string, float>();
        List<UnitDef> slots;
        StageDef stage;
        bool fast;

        public IReadOnlyList<Combatant> Opponents(Team team) => team == Team.Ink ? smudgeSide : inkSide;
        public IReadOnlyList<Combatant> Allies(Team team) => team == Team.Ink ? inkSide : smudgeSide;

        void Awake()
        {
            Instance = this;
            Time.timeScale = normalSpeed;
            Data.Load(true);
            stage = Data.Stages.TryGetValue(stageId, out var s) ? s : new StageDef { id = stageId, name = "Test" };
            slots = loadout.Where(id => Data.Units.ContainsKey(id)).Select(id => Data.Units[id]).Take(8).ToList();
            BuildLane();
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void BuildLane()
        {
            var lane = new GameObject("Lane").transform;
            // Notebook paper: faint blue lines and a red margin line, plus a black ground line.
            for (int i = 0; i < 9; i++)
                Shapes.Add(lane, "PaperLine", Shapes.Square, new Color(0.55f, 0.7f, 0.9f, 0.35f),
                           new Vector2(laneLength / 2f, groundY + 0.9f + i * 0.9f), new Vector2(laneLength + 40f, 0.03f), -10);
            Shapes.Add(lane, "Ground", Shapes.Square, new Color(0.1f, 0.1f, 0.1f), new Vector2(laneLength / 2f, groundY - 0.03f),
                       new Vector2(laneLength + 40f, 0.06f), -5);
            Shapes.Add(lane, "Dirt", Shapes.Square, new Color(0.85f, 0.82f, 0.74f), new Vector2(laneLength / 2f, groundY - 2.5f),
                       new Vector2(laneLength + 40f, 5f), -6);

            PlayerCastle = MakeCastle("PlayerCastle", Team.Ink, 1.5f, stage.playerCastleHp);
            EnemyCastle = MakeCastle("EnemyCastle", Team.Smudge, laneLength - 1.5f, stage.enemyCastleHp);

            Launcher = new GameObject("QuillLauncher").AddComponent<QuillLauncher>();
            Launcher.castle = PlayerCastle;
            gameObject.AddComponent<WaveSpawner>().Init(stage);
        }

        Castle MakeCastle(string name, Team team, float x, float hitPoints)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, groundY, 0);
            var c = go.AddComponent<Castle>();
            c.Build(team, hitPoints);
            Register(c);
            return c;
        }

        public void Register(Combatant c) { var l = c.team == Team.Ink ? inkSide : smudgeSide; if (!l.Contains(c)) l.Add(c); }

        public void Unregister(Combatant c)
        {
            (c.team == Team.Ink ? inkSide : smudgeSide).Remove(c);
            if (c is Unit u && u.team == Team.Ink) population -= u.Pop;
        }

        void Update()
        {
            if (IsOver) return;
            BattleTime += Time.deltaTime;
            ink = Mathf.Min(inkCap, ink + inkRate * Time.deltaTime);

            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 0; i < slots.Count; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) TrySpawn(i);
            if (kb.uKey.wasPressedThisFrame) TryUpgradeInkWell();
        }

        // ---------- Spawning ----------

        public bool CanSpawn(int slot, out string reason)
        {
            reason = null;
            var f = slots[slot].Form("t1");
            if (IsOver) reason = "";
            else if (Time.time < Ready(slot)) reason = "cooldown";
            else if (ink < f.ink) reason = "ink";
            else if (population + f.pop > popCap) reason = "full";
            return reason == null;
        }

        float Ready(int slot) => readyAt.TryGetValue(slots[slot].id, out var t) ? t : 0f;

        public bool TrySpawn(int slot)
        {
            if (slot < 0 || slot >= slots.Count || !CanSpawn(slot, out _)) return false;
            var def = slots[slot];
            var f = def.Form("t1");
            ink -= f.ink;
            population += f.pop;
            readyAt[def.id] = Time.time + f.cooldown;
            Unit.Spawn(def, "t1", Team.Ink, new Vector3(PlayerCastle.X + 1.5f, groundY, 0));
            return true;
        }

        public Unit SpawnEnemy(string enemyId)
        {
            if (IsOver || !Data.Enemies.TryGetValue(enemyId, out var def)) return null;
            return Unit.Spawn(def, "t1", Team.Smudge, new Vector3(EnemyCastle.X - 1.5f, groundY, 0));
        }

        public bool TryUpgradeInkWell()
        {
            if (IsOver || inkWellLevel >= InkWellCost.Length || ink < InkWellCost[inkWellLevel]) return false;
            ink -= InkWellCost[inkWellLevel];
            inkWellLevel++;
            inkRate += InkWellRateBonus;
            inkCap += InkWellCapBonus;
            return true;
        }

        public void OnCastleDestroyed(Castle c)
        {
            if (IsOver) return;
            result = c.team == Team.Smudge ? Result.Won : Result.Lost;
            fast = false;
            Time.timeScale = normalSpeed;
        }

        // ---------- UI (simple placeholder, drawn with IMGUI) ----------

        GUIStyle label, big, button, small;
        const float BarHeight = 130f;

        /// True when the mouse is over the bottom button bar (so the launcher ignores the click).
        public static bool PointerOverBar(Vector2 screenPos) => screenPos.y < BarHeight * Screen.height / 1080f;

        void OnGUI()
        {
            if (slots == null) return;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = Screen.width / s, H = 1080f;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                label.normal.textColor = new Color(0.1f, 0.1f, 0.1f);
                small = new GUIStyle(label) { fontSize = 20, fontStyle = FontStyle.Normal };
                big = new GUIStyle(label) { fontSize = 72, alignment = TextAnchor.MiddleCenter };
                button = new GUIStyle(GUI.skin.button) { fontSize = 20, wordWrap = true };
            }

            // Top: castle health, Ink, population, time, minimap.
            GUI.Label(new Rect(20, 12, 600, 36), $"Your castle  {Mathf.CeilToInt(PlayerCastle.hp)} / {PlayerCastle.maxHp}", label);
            var rt = new Rect(W - 620, 12, 600, 36);
            GUI.Label(rt, $"Enemy castle  {Mathf.CeilToInt(EnemyCastle.hp)} / {EnemyCastle.maxHp}", new GUIStyle(label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(20, 50, 700, 36), $"Ink  {Mathf.FloorToInt(ink)} / {inkCap}   (+{inkRate}/s)      Army  {population} / {popCap}", label);
            GUI.Label(new Rect(20, 86, 900, 30), $"{stage.name}   ·   {Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}   ·   drag the mouse to aim the tower, T = tower on/off   ·   arrows / A-D / right-drag to look", small);
            DrawMinimap(new Rect(W / 2 - 300, 16, 600, 26));

            // Bottom: spawn buttons.
            GUI.Box(new Rect(0, H - BarHeight, W, BarHeight), GUIContent.none);
            for (int i = 0; i < slots.Count; i++)
            {
                var f = slots[i].Form("t1");
                var r = new Rect(16 + i * 176, H - BarHeight + 12, 166, BarHeight - 24);
                bool ok = CanSpawn(i, out var why);
                GUI.enabled = ok;
                if (GUI.Button(r, $"[{i + 1}] {f.name}\n{f.ink} ink", button)) TrySpawn(i);
                GUI.enabled = true;
                float left = Ready(i) - Time.time;
                if (left > 0)
                {
                    float frac = Mathf.Clamp01(left / f.cooldown);
                    GUI.Box(new Rect(r.x, r.y + r.height * (1 - frac), r.width, r.height * frac), GUIContent.none);
                }
            }

            // Bottom right: tower toggle + ammo, Ink Well upgrade and speed toggle.
            if (Launcher != null)
            {
                var tr = new Rect(W - 640, H - BarHeight + 12, 230, BarHeight - 24);
                string state = Launcher.IsOn ? "ON" : Launcher.Ammo < Launcher.maxAmmo ? (Launcher.Recharging ? "EMPTY - charging" : "OFF - charging") : "OFF";
                if (GUI.Button(tr, $"[T] Tower: {state}\nAmmo {Mathf.FloorToInt(Launcher.Ammo)} / {Launcher.maxAmmo}", button)) Launcher.Toggle();
                float af = Mathf.Clamp01(Launcher.Ammo / Launcher.maxAmmo);
                var old = GUI.color;
                GUI.color = Launcher.IsOn ? new Color(0.2f, 0.45f, 0.95f) : new Color(0.95f, 0.55f, 0.15f);
                GUI.DrawTexture(new Rect(tr.x + 10, tr.yMax - 16, (tr.width - 20) * af, 8), Texture2D.whiteTexture);
                GUI.color = old;
            }
            var wr = new Rect(W - 400, H - BarHeight + 12, 220, BarHeight - 24);
            if (inkWellLevel < InkWellCost.Length)
            {
                GUI.enabled = !IsOver && ink >= InkWellCost[inkWellLevel];
                if (GUI.Button(wr, $"[U] Ink Well {inkWellLevel + 1}\nUpgrade: {InkWellCost[inkWellLevel]} ink", button)) TryUpgradeInkWell();
                GUI.enabled = true;
            }
            else GUI.Button(wr, "Ink Well MAX", button);
            if (GUI.Button(new Rect(W - 170, H - BarHeight + 12, 154, BarHeight - 24), fast ? "Speed 2x" : "Speed 1x", button))
            {
                fast = !fast;
                Time.timeScale = normalSpeed * (fast ? fastMultiplier : 1f);
            }

            if (IsOver)
            {
                GUI.Box(new Rect(W / 2 - 400, 300, 800, 360), GUIContent.none);
                GUI.Box(new Rect(W / 2 - 400, 300, 800, 360), GUIContent.none);
                var bs = new GUIStyle(big);
                bs.normal.textColor = result == Result.Won ? new Color(0.1f, 0.5f, 0.2f) : new Color(0.7f, 0.1f, 0.1f);
                GUI.Label(new Rect(W / 2 - 400, 330, 800, 120), result == Result.Won ? "VICTORY!" : "Castle lost...", bs);
                var ws = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                ws.normal.textColor = Color.white;
                GUI.Label(new Rect(W / 2 - 400, 450, 800, 40), $"Time {Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}", ws);
                if (GUI.Button(new Rect(W / 2 - 150, 530, 300, 90), "Play again", button))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        void DrawMinimap(Rect r)
        {
            GUI.Box(r, GUIContent.none);
            var cam = Camera.main;
            if (cam != null)
            {
                float half = cam.orthographicSize * cam.aspect;
                float a = (cam.transform.position.x - half) / laneLength, b = (cam.transform.position.x + half) / laneLength;
                GUI.Box(new Rect(r.x + r.width * a, r.y - 2, r.width * (b - a), r.height + 4), GUIContent.none);
            }
            Dot(r, inkSide, Color.black);
            Dot(r, smudgeSide, new Color(0.85f, 0.2f, 0.7f));
        }

        void Dot(Rect r, List<Combatant> list, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            foreach (var u in list)
                if (u is Unit)
                    GUI.DrawTexture(new Rect(r.x + r.width * Mathf.Clamp01(u.X / laneLength) - 3, r.y + 8, 6, 10), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
