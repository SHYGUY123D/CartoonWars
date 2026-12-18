using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using InklineSiege.Effects;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace InklineSiege.Battle
{
    /// Runs one battle: builds the lane and castles, owns Ink, the population cap, spawning,
    /// win/lose checks, the on-screen battle UI and the debug overlay.
    /// All its numbers come from the files dragged into its slots (BattleSettings, Stage, HitReactions, units).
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

        [Header("Game data (drag files from Assets/GameData)")]
        [SerializeField] BattleSettings settings;
        [SerializeField] StageDefinition stage;
        [SerializeField] HitReactionTable reactions;
        [Tooltip("Units on your spawn bar. Order = their 'Slot Order' number.")]
        [SerializeField] List<UnitDefinition> loadout = new List<UnitDefinition>();

        public BattleSettings Settings => settings;
        public HitReactionTable Reactions => reactions;
        public StageDefinition Stage => stage;
        /// Records the battle; saved to GameLogs only if the game ends in a win or loss.
        public GameLog Log { get; private set; }
        public float groundY => -3.2f;
        public float laneLength => settings.laneLength;

        public float ink;
        public int inkWellLevel;
        public int population;
        public float InkRate => settings.inkPerSecond + inkWellLevel * settings.inkWellRateBonus;
        public float InkCap => settings.inkCap + inkWellLevel * settings.inkWellCapBonus;

        public Castle PlayerCastle { get; private set; }
        public Castle EnemyCastle { get; private set; }
        public QuillLauncher Launcher { get; private set; }
        public bool IsOver => result != Result.None;
        public float BattleTime { get; private set; }
        public bool ShowDebug { get; set; } = true;

        enum Result { None, Won, Lost }
        Result result;

        readonly List<Combatant> inkSide = new List<Combatant>();
        readonly List<Combatant> smudgeSide = new List<Combatant>();
        readonly Dictionary<UnitDefinition, float> readyAt = new Dictionary<UnitDefinition, float>();
        List<UnitDefinition> slots = new List<UnitDefinition>();
        bool fast;

        public IReadOnlyList<Combatant> Opponents(Team team) => team == Team.Ink ? smudgeSide : inkSide;
        public IReadOnlyList<Combatant> Allies(Team team) => team == Team.Ink ? inkSide : smudgeSide;
        public IReadOnlyList<UnitDefinition> Slots => slots;

        void Awake()
        {
            Instance = this;
            Log = new GameLog(this);
            if (settings == null)
            {
                Debug.LogError("[Battle] No Battle Settings file in the BattleManager's slot. Using defaults.");
                settings = ScriptableObject.CreateInstance<BattleSettings>();
            }
            slots = loadout.Where(u => u != null).OrderBy(u => u.slotOrder).Take(8).ToList();
            ink = settings.startInk;
            FloatingText.Items.Clear();
            Time.timeScale = settings.normalSpeed;
            BuildLane();
        }

        void OnDestroy() { Log?.Dispose(); if (instance == this) instance = null; }

        void BuildLane()
        {
            var lane = new GameObject("Lane").transform;
            // Notebook paper: faint blue lines, plus a black ground line.
            for (int i = 0; i < 9; i++)
                Shapes.Add(lane, "PaperLine", Shapes.Square, new Color(0.55f, 0.7f, 0.9f, 0.35f),
                           new Vector2(laneLength / 2f, groundY + 0.9f + i * 0.9f), new Vector2(laneLength + 40f, 0.03f), -10);
            Shapes.Add(lane, "Ground", Shapes.Square, new Color(0.1f, 0.1f, 0.1f), new Vector2(laneLength / 2f, groundY - 0.03f),
                       new Vector2(laneLength + 40f, 0.06f), -5);
            Shapes.Add(lane, "Dirt", Shapes.Square, new Color(0.85f, 0.82f, 0.74f), new Vector2(laneLength / 2f, groundY - 2.5f),
                       new Vector2(laneLength + 40f, 5f), -6);

            PlayerCastle = MakeCastle("PlayerCastle", Team.Ink, 1.5f, settings.playerCastleHp);
            EnemyCastle = MakeCastle("EnemyCastle", Team.Smudge, laneLength - 1.5f, settings.enemyCastleHp);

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
            if (c is Unit u && u.team == Team.Ink) population -= u.Def.pop;
        }

        void Update()
        {
            if (IsOver) return;
            Time.timeScale = settings.normalSpeed * (fast ? settings.fastMultiplier : 1f);
            BattleTime += Time.deltaTime;
            Log.Tick();
            ink = Mathf.Min(InkCap, ink + InkRate * Time.deltaTime);

            var kb = Keyboard.current;
            if (kb == null) return;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            for (int i = 0; i < slots.Count; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame)
                {
                    if (shift) SpawnEnemy(slots[i], true);   // test: Shift + number sends that unit for the ENEMY
                    else TrySpawn(i);
                }
            if (kb.uKey.wasPressedThisFrame) TryUpgradeInkWell();
            if (kb.f1Key.wasPressedThisFrame) ShowDebug = !ShowDebug;
        }

        // ---------- Spawning ----------

        public bool CanSpawn(int slot)
        {
            var d = slots[slot];
            return !IsOver && Time.time >= Ready(d) && ink >= d.inkCost && population + d.pop <= settings.popCap;
        }

        float Ready(UnitDefinition d) => readyAt.TryGetValue(d, out var t) ? t : 0f;

        public bool TrySpawn(int slot)
        {
            if (slot < 0 || slot >= slots.Count || !CanSpawn(slot)) return false;
            var d = slots[slot];
            float inkBefore = ink;
            ink -= d.inkCost;
            population += d.pop;
            readyAt[d] = Time.time + d.spawnCooldown;
            var u = Unit.Spawn(d, Team.Ink, new Vector3(PlayerCastle.X + 1.5f, groundY, 0), settings.inkBodyColor);
            Log.Spawned(u, inkBefore, false);
            return true;
        }

        /// testSpawn = sent with Shift+number for testing (marked in the game log).
        public Unit SpawnEnemy(UnitDefinition d, bool testSpawn = false)
        {
            if (IsOver || d == null) return null;
            var u = Unit.Spawn(d, Team.Smudge, new Vector3(EnemyCastle.X - 1.5f, groundY, 0), settings.smudgeBodyColor);
            Log.Spawned(u, 0, testSpawn);
            return u;
        }

        public bool TryUpgradeInkWell()
        {
            var costs = settings.inkWellCosts;
            if (IsOver || inkWellLevel >= costs.Length || ink < costs[inkWellLevel]) return false;
            ink -= costs[inkWellLevel];
            inkWellLevel++;
            Log.InkWell(inkWellLevel, costs[inkWellLevel - 1]);
            return true;
        }

        public void OnCastleDestroyed(Castle c)
        {
            if (IsOver) return;
            result = c.team == Team.Smudge ? Result.Won : Result.Lost;
            Log.Finish(result == Result.Won);
            fast = false;
            Time.timeScale = settings.normalSpeed;
        }

        // ---------- UI (simple placeholder, drawn with IMGUI) ----------

        GUIStyle label, big, button, small, debugStyle;
        const float BarHeight = 130f;

        /// True when the mouse is over the bottom button bar (so the tower aim ignores the click).
        public static bool PointerOverBar(Vector2 screenPos) => screenPos.y < BarHeight * Screen.height / 1080f;

        void OnGUI()
        {
            if (settings == null || PlayerCastle == null) return;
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
                debugStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, wordWrap = false };
                debugStyle.normal.textColor = Color.white;
            }

            if (ShowDebug) DrawDebugOverlay(s);
            FloatingText.Draw(Camera.main, s);

            // Top: castle health, Ink, army, time, minimap.
            GUI.Label(new Rect(20, 12, 600, 36), $"Your castle  {Mathf.CeilToInt(PlayerCastle.hp)} / {PlayerCastle.maxHp}", label);
            GUI.Label(new Rect(W - 620, 12, 600, 36), $"Enemy castle  {Mathf.CeilToInt(EnemyCastle.hp)} / {EnemyCastle.maxHp}", new GUIStyle(label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(20, 50, 800, 36), $"Ink  {Mathf.FloorToInt(ink)} / {InkCap}   (+{InkRate}/s)      Army  {population} / {settings.popCap}", label);
            string stageName = stage != null ? stage.displayName : "No stage";
            GUI.Label(new Rect(20, 86, 1400, 30), $"{stageName}  ·  {Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}  ·  drag = aim tower, T = tower on/off  ·  Shift+number = send for ENEMY  ·  F1 = debug info", small);
            DrawMinimap(new Rect(W / 2 - 300, 16, 600, 26));

            // Bottom: spawn buttons.
            GUI.Box(new Rect(0, H - BarHeight, W, BarHeight), GUIContent.none);
            for (int i = 0; i < slots.Count; i++)
            {
                var d = slots[i];
                var r = new Rect(16 + i * 150, H - BarHeight + 12, 142, BarHeight - 24);
                GUI.enabled = CanSpawn(i);
                if (GUI.Button(r, $"[{i + 1}] {d.displayName}\n{d.inkCost} ink", button)) TrySpawn(i);
                GUI.enabled = true;
                float left = Ready(d) - Time.time;
                if (left > 0 && d.spawnCooldown > 0)
                {
                    float frac = Mathf.Clamp01(left / d.spawnCooldown);
                    GUI.Box(new Rect(r.x, r.y + r.height * (1 - frac), r.width, r.height * frac), GUIContent.none);
                }
            }

            // Bottom right: tower toggle + ammo, Ink Well upgrade, speed toggle, debug toggle.
            if (Launcher != null)
            {
                var tr = new Rect(W - 700, H - BarHeight + 12, 220, BarHeight - 24);
                string state = Launcher.IsOn ? "ON" : Launcher.Ammo < Launcher.MaxAmmo ? (Launcher.Recharging ? "EMPTY - charging" : "OFF - charging") : "OFF";
                if (GUI.Button(tr, $"[T] Tower: {state}\nAmmo {Mathf.FloorToInt(Launcher.Ammo)} / {Launcher.MaxAmmo}", button)) Launcher.Toggle();
                var old = GUI.color;
                GUI.color = Launcher.IsOn ? new Color(0.2f, 0.45f, 0.95f) : new Color(0.95f, 0.55f, 0.15f);
                GUI.DrawTexture(new Rect(tr.x + 10, tr.yMax - 16, (tr.width - 20) * Mathf.Clamp01(Launcher.Ammo / Launcher.MaxAmmo), 8), Texture2D.whiteTexture);
                GUI.color = old;
            }
            var costs = settings.inkWellCosts;
            var wr = new Rect(W - 470, H - BarHeight + 12, 200, BarHeight - 24);
            if (inkWellLevel < costs.Length)
            {
                GUI.enabled = !IsOver && ink >= costs[inkWellLevel];
                if (GUI.Button(wr, $"[U] Ink Well {inkWellLevel + 1}\nUpgrade: {costs[inkWellLevel]} ink", button)) TryUpgradeInkWell();
                GUI.enabled = true;
            }
            else GUI.Button(wr, "Ink Well MAX", button);
            if (GUI.Button(new Rect(W - 260, H - BarHeight + 12, 120, BarHeight - 24), fast ? "Speed 2x" : "Speed 1x", button)) fast = !fast;
            if (GUI.Button(new Rect(W - 130, H - BarHeight + 12, 114, BarHeight - 24), ShowDebug ? "[F1]\nDebug ON" : "[F1]\nDebug OFF", button)) ShowDebug = !ShowDebug;

            if (IsOver)
            {
                GUI.Box(new Rect(W / 2 - 400, 300, 800, 360), GUIContent.none);
                GUI.Box(new Rect(W / 2 - 400, 300, 800, 360), GUIContent.none);
                var bs = new GUIStyle(big);
                bs.normal.textColor = result == Result.Won ? new Color(0.1f, 0.5f, 0.2f) : new Color(0.7f, 0.1f, 0.1f);
                GUI.Label(new Rect(W / 2 - 400, 330, 800, 120), result == Result.Won ? "VICTORY!" : "Castle lost...", bs);
                var ws = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                ws.normal.textColor = Color.white;
                GUI.Label(new Rect(W / 2 - 400, 440, 800, 40), $"Time {Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}", ws);
                var hs = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
                hs.normal.textColor = Color.white;
                for (int i = 0; i < Log.Highlights.Count; i++)
                    GUI.Label(new Rect(W / 2 - 400, 485 + i * 30, 800, 30), Log.Highlights[i], hs);
                if (Log.SavedPath != null)
                    GUI.Label(new Rect(W / 2 - 400, 550, 800, 30), "Game log saved: GameLogs/" + System.IO.Path.GetFileName(Log.SavedPath), hs);
                if (GUI.Button(new Rect(W / 2 - 150, 590, 300, 60), "Play again", button))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        /// Shows each unit's level, HP, XP and damage ledger above its head (F1 to hide).
        void DrawDebugOverlay(float s)
        {
            var cam = Camera.main;
            if (cam == null) return;
            // Hitboxes: green = body, blue = weapon, red = weapon during the strike (when it can deal damage).
            foreach (var list in new[] { inkSide, smudgeSide })
                foreach (var c in list)
                {
                    if (c == null || !c.Alive) continue;
                    BoxDraw.World(cam, c.Hurtbox, BoxDraw.Body, s);
                    if (c is Unit wu && !wu.IsRanged && wu.WeaponBox(out var wb))
                        BoxDraw.World(cam, wb, wu.Current == Unit.State.Strike ? BoxDraw.WeaponLive : BoxDraw.Weapon, s);
                }
            foreach (var list in new[] { inkSide, smudgeSide })
                foreach (var c in list)
                {
                    if (!(c is Unit u) || !u.Alive) continue;
                    var sp = cam.WorldToScreenPoint(u.transform.position + Vector3.up * (u.Def.height * 1.45f + 0.25f));
                    if (sp.z < 0 || sp.x < 0 || sp.x > Screen.width) continue;
                    string next = u.NextLevelXp > 0 ? u.NextLevelXp.ToString() : "max";
                    var text = $"{u.Def.displayName} #{u.Id}  L{u.Level}\nHP {u.hp:0}/{u.maxHp:0}  XP {u.Xp:0.#}/{next}";
                    foreach (var kv in u.Ledger.Entries.OrderByDescending(k => k.Value).Take(3))
                        text += $"\n  {(kv.Key != null ? $"{kv.Key.Def.displayName} #{kv.Key.Id}" : "(gone)")}: {kv.Value:0}";
                    var size = debugStyle.CalcSize(new GUIContent(text));
                    float x = sp.x / s - size.x / 2f, y = (Screen.height - sp.y) / s - size.y;
                    GUI.Box(new Rect(x, y, size.x, size.y), text, debugStyle);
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
