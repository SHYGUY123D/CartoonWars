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
        [Header("Bot opponents (GameData/Bots), easiest first")]
        [SerializeField] List<BotProfile> botLevels = new List<BotProfile>();

        public BattleSettings Settings => settings;
        public HitReactionTable Reactions => reactions;
        public StageDefinition Stage => stage;
        /// Records the battle; saved to GameLogs only if the game ends in a win or loss.
        public GameLog Log { get; private set; }
        public float groundY => -3.2f;
        public float laneLength => settings.laneLength;

        // Each side has its own ink, Ink Well and army (same rules for you and the bot).
        public SideEconomy PlayerEco { get; private set; }
        public SideEconomy EnemyEco { get; private set; }
        public SideEconomy Economy(Team t) => t == Team.Ink ? PlayerEco : EnemyEco;
        public float ink { get => PlayerEco.ink; set => PlayerEco.ink = value; }
        public int inkWellLevel => PlayerEco.inkWellLevel;
        public int population => PlayerEco.population;
        public float InkRate => PlayerEco.InkRate;
        public float InkCap => PlayerEco.InkCap;

        /// The bot you are playing against (null = the classic scripted waves).
        public BotProfile Opponent { get; private set; }
        public IReadOnlyList<BotProfile> BotLevels => botLevels;
        /// False while the "choose your opponent" menu is showing.
        public bool Started { get; private set; }
        static int lastChoice = -2;   // remembered between games in one session (-1 = classic waves)

        // Play-through: beat Level N to unlock Level N+1. Saved on this computer.
        const string UnlockKey = "InklineSiege.BotLevelUnlocked";
        public static int UnlockedLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(UnlockKey, 1), 1, 5);
            set { PlayerPrefs.SetInt(UnlockKey, Mathf.Clamp(value, 1, 5)); PlayerPrefs.Save(); }
        }
        string unlockMessage;

        public Castle PlayerCastle { get; private set; }
        public Castle EnemyCastle { get; private set; }
        public QuillLauncher Launcher { get; private set; }
        public QuillLauncher EnemyLauncher { get; private set; }
        public bool IsOver => result != Result.None;
        public float BattleTime { get; private set; }
        public bool ShowDebug { get; set; } = true;

        enum Result { None, Won, Lost }
        Result result;

        readonly List<Combatant> inkSide = new List<Combatant>();
        readonly List<Combatant> smudgeSide = new List<Combatant>();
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
            PlayerEco = new SideEconomy(settings);
            EnemyEco = new SideEconomy(settings);
            FloatingText.Items.Clear();
            Time.timeScale = settings.normalSpeed;
            BuildLane();
            if (BotArena.Active)
            {
                // Bot-vs-bot training: draw nothing and run as fast as the computer can.
                var cam = Camera.main;
                if (cam != null) cam.cullingMask = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Time.captureDeltaTime = 1f / 30f;
                ShowDebug = false;
                StartBattle(BotArena.Smudge);
            }
        }

        /// Starts the fight against a bot (or the classic waves when opponent is null).
        public void StartBattle(BotProfile opponent)
        {
            if (Started) return;
            Started = true;
            Opponent = opponent;
            if (opponent == null)
            {
                gameObject.AddComponent<WaveSpawner>().Init(stage);
                return;
            }
            EnemyLauncher = new GameObject("EnemyQuillLauncher").AddComponent<QuillLauncher>();
            EnemyLauncher.castle = EnemyCastle;
            EnemyLauncher.playerControlled = false;
            new GameObject("Bot (enemy)").AddComponent<BotPlayer>().Init(this, Team.Smudge, opponent, EnemyLauncher);
            if (BotArena.Active)
            {
                Launcher.playerControlled = false;
                new GameObject("Bot (left)").AddComponent<BotPlayer>().Init(this, Team.Ink, BotArena.Ink, Launcher);
            }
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
            if (c is Unit u)
            {
                Economy(u.team).population -= u.Def.pop;
                Economy(u.team == Team.Ink ? Team.Smudge : Team.Ink).killedValue += u.Def.inkCost;
            }
        }

        void Update()
        {
            if (IsOver) return;
            if (!Started) { Time.timeScale = 0f; return; }
            Time.timeScale = settings.normalSpeed * (fast ? settings.fastMultiplier : 1f);
            BattleTime += Time.deltaTime;
            Log.Tick();
            PlayerEco.Tick(Time.deltaTime);
            EnemyEco.Tick(Time.deltaTime);
            if (BotArena.Active)
            {
                if (BattleTime >= BotArena.TimeLimit) FinishArena(true);
                return;
            }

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

        /// Can this side buy this unit right now? (ink, cooldown, army size)
        public bool CanSpawn(Team team, UnitDefinition d)
        {
            var e = Economy(team);
            return Started && !IsOver && d != null && Time.time >= e.Ready(d) && e.ink >= d.inkCost && e.population + d.pop <= settings.popCap;
        }

        /// Buys a unit for this side (you or the bot). Returns null if it can't.
        public Unit Buy(Team team, UnitDefinition d)
        {
            if (!CanSpawn(team, d)) return null;
            var e = Economy(team);
            float inkBefore = e.ink;
            e.ink -= d.inkCost;
            e.inkSpent += d.inkCost;
            e.population += d.pop;
            e.readyAt[d] = Time.time + d.spawnCooldown;
            var c = team == Team.Ink ? PlayerCastle : EnemyCastle;
            var u = Unit.Spawn(d, team, new Vector3(c.X + (team == Team.Ink ? 1.5f : -1.5f), groundY, 0),
                               team == Team.Ink ? settings.inkBodyColor : settings.smudgeBodyColor);
            Log.Spawned(u, inkBefore, false);
            return u;
        }

        public bool CanSpawn(int slot) => slot >= 0 && slot < slots.Count && CanSpawn(Team.Ink, slots[slot]);

        public bool TrySpawn(int slot) => !BotArena.Active && slot >= 0 && slot < slots.Count && Buy(Team.Ink, slots[slot]) != null;

        /// testSpawn = sent with Shift+number for testing (marked in the game log).
        public Unit SpawnEnemy(UnitDefinition d, bool testSpawn = false)
        {
            if (IsOver || d == null) return null;
            var u = Unit.Spawn(d, Team.Smudge, new Vector3(EnemyCastle.X - 1.5f, groundY, 0), settings.smudgeBodyColor);
            EnemyEco.population += d.pop;
            Log.Spawned(u, 0, testSpawn);
            return u;
        }

        public bool TryUpgradeInkWell() => !BotArena.Active && TryUpgradeInkWell(Team.Ink);

        public bool TryUpgradeInkWell(Team team)
        {
            var e = Economy(team);
            int cost = e.NextWellCost;
            if (!Started || IsOver || cost < 0 || e.ink < cost) return false;
            e.ink -= cost;
            e.inkSpent += cost;
            e.inkWellLevel++;
            Log.InkWell(team, e.inkWellLevel, cost);
            return true;
        }

        public void OnCastleDestroyed(Castle c)
        {
            if (IsOver) return;
            result = c.team == Team.Smudge ? Result.Won : Result.Lost;
            if (BotArena.Active) { FinishArena(false); return; }
            Log.Finish(result == Result.Won);
            if (result == Result.Won && Opponent != null)
            {
                if (Opponent.level >= 5) unlockMessage = "You beat the hardest bot!";
                else if (Opponent.level >= UnlockedLevel) { UnlockedLevel = Opponent.level + 1; unlockMessage = $"Level {UnlockedLevel} unlocked!"; }
            }
            fast = false;
            Time.timeScale = settings.normalSpeed;
        }

        void FinishArena(bool timedOut)
        {
            if (timedOut)
            {
                float a = PlayerCastle.hp / PlayerCastle.maxHp, b = EnemyCastle.hp / EnemyCastle.maxHp;
                result = a >= b ? Result.Won : Result.Lost;   // just so IsOver is true
            }
            int winner = 0;
            if (!timedOut) winner = result == Result.Won ? 1 : -1;
            else
            {
                // Time's up: castle damage counts most, then how well each side traded units.
                float a = PlayerCastle.hp / PlayerCastle.maxHp, b = EnemyCastle.hp / EnemyCastle.maxHp;
                float trade = (PlayerEco.killedValue - EnemyEco.killedValue) / Mathf.Max(50f, PlayerEco.killedValue + EnemyEco.killedValue);
                float edge = (a - b) * 2f + trade;
                winner = Mathf.Abs(edge) < 0.05f ? 0 : (edge > 0 ? 1 : -1);
            }
            BotArena.Finished?.Invoke(new ArenaResult
            {
                winner = winner, timedOut = timedOut, time = BattleTime,
                inkCastle = PlayerCastle.hp / PlayerCastle.maxHp, smudgeCastle = EnemyCastle.hp / EnemyCastle.maxHp,
                inkWasted = PlayerEco.inkWasted, smudgeWasted = EnemyEco.inkWasted,
                inkKilled = PlayerEco.killedValue, smudgeKilled = EnemyEco.killedValue,
            });
        }

        // ---------- UI (simple placeholder, drawn with IMGUI) ----------

        GUIStyle label, big, button, small, debugStyle;
        const float BarHeight = 130f;

        /// True when the mouse is over the bottom button bar (so the tower aim ignores the click).
        public static bool PointerOverBar(Vector2 screenPos) => screenPos.y < BarHeight * Screen.height / 1080f;

        void OnGUI()
        {
            if (settings == null || PlayerCastle == null || BotArena.Active) return;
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

            if (!Started) { DrawOpponentPicker(W); return; }
            if (ShowDebug) DrawDebugOverlay(s);
            FloatingText.Draw(Camera.main, s);

            // Top: castle health, Ink, army, time, minimap.
            GUI.Label(new Rect(20, 12, 600, 36), $"Your castle  {Mathf.CeilToInt(PlayerCastle.hp)} / {PlayerCastle.maxHp}", label);
            GUI.Label(new Rect(W - 620, 12, 600, 36), $"Enemy castle  {Mathf.CeilToInt(EnemyCastle.hp)} / {EnemyCastle.maxHp}", new GUIStyle(label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(W - 820, 50, 800, 36), Opponent != null ? $"Bot: Level {Opponent.level} {Opponent.displayName}   (ink {EnemyEco.ink:0})" : "Classic waves",
                      new GUIStyle(small) { alignment = TextAnchor.UpperRight });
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
                float left = PlayerEco.Ready(d) - Time.time;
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
                if (unlockMessage != null)
                {
                    var us = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 34 };
                    us.normal.textColor = new Color(1f, 0.8f, 0.2f);
                    GUI.Label(new Rect(W / 2 - 400, 655, 800, 50), unlockMessage, us);
                }
                if (Log.SavedPath != null)
                    GUI.Label(new Rect(W / 2 - 400, 550, 800, 30), "Game log saved: GameLogs/" + System.IO.Path.GetFileName(Log.SavedPath), hs);
                if (GUI.Button(new Rect(W / 2 - 150, 590, 300, 60), "Play again", button))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        void DrawOpponentPicker(float W)
        {
            GUI.Box(new Rect(W / 2 - 380, 160, 760, 760), GUIContent.none);
            GUI.Box(new Rect(W / 2 - 380, 160, 760, 760), GUIContent.none);
            var title = new GUIStyle(big) { fontSize = 52 };
            title.normal.textColor = Color.white;
            GUI.Label(new Rect(W / 2 - 380, 180, 760, 80), "Choose your opponent", title);
            float y = 290;
            for (int i = 0; i < botLevels.Count; i++)
            {
                var b = botLevels[i];
                if (b == null) continue;
                bool locked = b.level > UnlockedLevel;
                string text = locked ? $"Level {b.level}  -  locked (beat Level {b.level - 1})" : $"Level {b.level}  -  {b.displayName}";
                if (lastChoice == i) text = "> " + text + " <";
                GUI.enabled = !locked;
                if (GUI.Button(new Rect(W / 2 - 300, y, 600, 80), text, button)) { lastChoice = i; StartBattle(b); }
                GUI.enabled = true;
                y += 95;
            }
            string classic = "Classic waves (scripted, no ink)";
            if (lastChoice == -1) classic = "> " + classic + " <";
            if (GUI.Button(new Rect(W / 2 - 300, y + 10, 600, 70), classic, button)) { lastChoice = -1; StartBattle(null); }
            // Small testing helpers.
            if (GUI.Button(new Rect(W / 2 - 300, y + 95, 290, 40), "Unlock all (testing)", new GUIStyle(button) { fontSize = 16 })) UnlockedLevel = 5;
            if (GUI.Button(new Rect(W / 2 + 10, y + 95, 290, 40), "Reset progress", new GUIStyle(button) { fontSize = 16 })) UnlockedLevel = 1;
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
