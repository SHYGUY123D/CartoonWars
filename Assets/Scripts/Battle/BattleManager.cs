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
        static void ResetStatics() { instance = null; PendingStart = false; PendingOpponent = null; }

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
        /// Set by the main menu (or "Play again"): start right away against PendingOpponent (null = classic waves).
        public static bool PendingStart;
        public static BotProfile PendingOpponent;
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
            else if (PendingStart)
            {
                lastChoice = PendingOpponent == null ? -1 : botLevels.IndexOf(PendingOpponent);
                StartBattle(PendingOpponent);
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
            // Andrew: the enemy has no tower any more (EnemyLauncher stays null; the bot plays without one).
            new GameObject("Bot (enemy)").AddComponent<BotPlayer>().Init(this, Team.Smudge, opponent, null);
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
            // World 1 = Hell: red sky, volcanoes, lava ground, fires, embers. (Skipped in bot training: nothing is drawn.)
            if (!BotArena.Active)
            {
                World.HellTheme.BuildBattle(lane, 0f, laneLength, groundY);
                if (Camera.main != null) Camera.main.backgroundColor = World.HellTheme.SkyTop;
            }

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
                if (Opponent.level >= 5) unlockMessage = "You conquered World 1: Hell!";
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

        GUIStyle label, small, debugStyle;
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
                label = CartoonUI.Text(30, CartoonUI.Ink, TextAnchor.UpperLeft, false);
                small = new GUIStyle(GUI.skin.label) { fontSize = 20 };
                small.normal.textColor = new Color(1f, 0.9f, 0.75f);   // light: on the dark hell sky
                debugStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, wordWrap = false };
                debugStyle.normal.textColor = Color.white;
            }

            if (!Started)
            {
                int pick = LevelSelect.Draw(W, botLevels, lastChoice, true, out bool back);
                if (back) GoToMenu();
                else if (pick == LevelSelect.Classic) { lastChoice = -1; StartBattle(null); }
                else if (pick >= 0) { lastChoice = pick; StartBattle(botLevels[pick]); }
                return;
            }
            if (ShowDebug) DrawDebugOverlay(s);
            FloatingText.Draw(Camera.main, s);

            // Top: castle health, Ink, army, time, minimap, menu.
            // (Outlined light text: the hell sky behind it is dark.)
            CartoonUI.Outlined(new Rect(20, 8, 700, 44), $"Your castle  {Mathf.CeilToInt(PlayerCastle.hp)} / {PlayerCastle.maxHp}", 30, CartoonUI.Paper, TextAnchor.UpperLeft);
            CartoonUI.Outlined(new Rect(W - 720, 8, 700, 44), $"Enemy castle  {Mathf.CeilToInt(EnemyCastle.hp)} / {EnemyCastle.maxHp}", 30, CartoonUI.Paper, TextAnchor.UpperRight);
            CartoonUI.Outlined(new Rect(W - 820, 52, 800, 36), Opponent != null ? $"World 1 · Level {Opponent.level} {Opponent.displayName}   (ink {EnemyEco.ink:0})" : "Classic waves",
                               20, CartoonUI.Yellow, TextAnchor.UpperRight);
            CartoonUI.Outlined(new Rect(20, 50, 900, 44), $"Ink  {Mathf.FloorToInt(ink)} / {InkCap}   (+{InkRate}/s)     Army  {population} / {settings.popCap}", 30, CartoonUI.Paper, TextAnchor.UpperLeft);
            GUI.Label(new Rect(20, 92, 1400, 30), $"{Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}  ·  Up/Down = aim tower, hold Space or FIRE = shoot  ·  Shift+number = send for ENEMY  ·  F1 = debug info", small);
            DrawMinimap(new Rect(W / 2 - 300, 16, 600, 26));
            if (!IsOver && CartoonUI.Button(new Rect(W / 2 + 320, 8, 120, 50), Opponent != null ? "Map" : "Menu", CartoonUI.Grey, 22))
            { if (Opponent != null) GoToMap(0, 0); else GoToMenu(); }

            // Bottom: a paper strip with the spawn buttons.
            CartoonUI.Panel(new Rect(-30, H - BarHeight, W + 60, BarHeight + 40));
            float bh = BarHeight - 30;
            for (int i = 0; i < slots.Count; i++)
            {
                var d = slots[i];
                var r = new Rect(16 + i * 152, H - BarHeight + 14, 142, bh);
                if (CartoonUI.Button(r, $"{i + 1}  {d.displayName}\n<size=18>{d.inkCost} ink</size>", CartoonUI.Yellow, 19, CanSpawn(i))) TrySpawn(i);
                float left = PlayerEco.Ready(d) - Time.time;
                if (left > 0 && d.spawnCooldown > 0) CartoonUI.Shade(r, Mathf.Clamp01(left / d.spawnCooldown));
            }

            // Bottom right: tower aim arrows + big FIRE button, Ink Well upgrade, speed, debug.
            if (Launcher != null && !IsOver)
            {
                float ax = W - 822;
                bool up = CartoonUI.HoldButton(new Rect(ax, H - BarHeight + 10, 90, 50), CartoonUI.ArrowUp + " far", CartoonUI.Blue, 20);
                bool down = CartoonUI.HoldButton(new Rect(ax, H - BarHeight + 66, 90, 50), CartoonUI.ArrowDown + " near", CartoonUI.Blue, 20);
                var fr = new Rect(W - 720, H - BarHeight - 40, 230, BarHeight + 26);   // pokes up out of the bar
                bool fire = CartoonUI.FireButton(fr, Launcher.Ammo / Launcher.MaxAmmo, Launcher.IsOn, Launcher.Ammo >= 1f,
                                                 $"Space  ·  ammo {Mathf.FloorToInt(Launcher.Ammo)} / {Launcher.MaxAmmo}");
                if (Event.current.type == EventType.Repaint)
                {
                    if (fire) Launcher.hudFire = true;
                    if (up) Launcher.hudAim = 1; else if (down) Launcher.hudAim = -1;
                }
            }
            var costs = settings.inkWellCosts;
            var wr = new Rect(W - 478, H - BarHeight + 14, 210, bh);
            if (inkWellLevel < costs.Length)
            {
                if (CartoonUI.Button(wr, $"Ink Well {inkWellLevel + 1}\n<size=17>U  ·  upgrade {costs[inkWellLevel]} ink</size>", CartoonUI.Green, 24,
                                     !IsOver && ink >= costs[inkWellLevel])) TryUpgradeInkWell();
            }
            else CartoonUI.Button(wr, "Ink Well MAX", CartoonUI.Green, 24, false);
            if (CartoonUI.Button(new Rect(W - 256, H - BarHeight + 14, 120, bh), fast ? "Speed\n2x" : "Speed\n1x", CartoonUI.Purple, 24)) fast = !fast;
            if (CartoonUI.Button(new Rect(W - 128, H - BarHeight + 14, 112, bh), ShowDebug ? "Debug\n<size=17>F1 · on</size>" : "Debug\n<size=17>F1 · off</size>",
                                 CartoonUI.Grey, 22)) ShowDebug = !ShowDebug;

            if (IsOver) DrawGameOver(W);
        }

        void DrawGameOver(float W)
        {
            bool won = result == Result.Won;
            var panel = new Rect(W / 2 - 430, 170, 860, 640);
            CartoonUI.Panel(panel);
            CartoonUI.Title(new Rect(panel.x, panel.y + 25, panel.width, 120), won ? "VICTORY!" : "CASTLE LOST...", 96,
                            won ? CartoonUI.Yellow : CartoonUI.Red);
            var text = CartoonUI.Text(28, CartoonUI.Ink);
            GUI.Label(new Rect(panel.x, panel.y + 160, panel.width, 40), $"Time {Mathf.FloorToInt(BattleTime / 60)}:{Mathf.FloorToInt(BattleTime % 60):00}", text);
            var line = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
            line.normal.textColor = new Color(0.15f, 0.15f, 0.15f);   // dark: on the paper panel
            for (int i = 0; i < Log.Highlights.Count; i++)
                GUI.Label(new Rect(panel.x, panel.y + 210 + i * 34, panel.width, 34), Log.Highlights[i], line);
            if (Log.SavedPath != null)
                GUI.Label(new Rect(panel.x, panel.y + 285, panel.width, 30), "Game log saved: GameLogs/" + System.IO.Path.GetFileName(Log.SavedPath),
                          new GUIStyle(line) { fontSize = 17 });
            if (unlockMessage != null)
                CartoonUI.Title(new Rect(panel.x, panel.y + 325, panel.width, 60), unlockMessage, 42, CartoonUI.Orange);

            float y = panel.y + 420;
            var next = won && Opponent != null ? NextLevel() : null;
            if (next != null)
            {
                // Walk to the next level on the World 1 map.
                if (CartoonUI.Button(new Rect(W / 2 - 390, y, 250, 110), $"Next level >\n<size=20>to Level {next.level} on the map</size>", CartoonUI.Yellow, 30))
                    GoToMap(Opponent.level, next.level);
                if (CartoonUI.Button(new Rect(W / 2 - 125, y, 250, 110), "Play again", CartoonUI.Green, 32)) Restart(Opponent);
                if (CartoonUI.Button(new Rect(W / 2 + 140, y, 250, 110), "World map", CartoonUI.Blue, 32)) GoToMap(0, 0);
            }
            else if (Opponent != null)
            {
                if (CartoonUI.Button(new Rect(W / 2 - 300, y, 280, 110), "Play again", CartoonUI.Green, 34)) Restart(Opponent);
                if (CartoonUI.Button(new Rect(W / 2 + 20, y, 280, 110), "World map", CartoonUI.Blue, 34)) GoToMap(0, 0);
            }
            else
            {
                if (CartoonUI.Button(new Rect(W / 2 - 300, y, 280, 110), "Play again", CartoonUI.Green, 34)) Restart(Opponent);
                if (CartoonUI.Button(new Rect(W / 2 + 20, y, 280, 110), "Main menu", CartoonUI.Blue, 34)) GoToMenu();
            }
        }

        BotProfile NextLevel()
        {
            foreach (var b in botLevels)
                if (b != null && b.level == Opponent.level + 1 && b.level <= UnlockedLevel) return b;
            return null;
        }

        /// Reloads the battle and starts it right away against this opponent (null = classic waves).
        void Restart(BotProfile opponent)
        {
            PendingStart = true;
            PendingOpponent = opponent;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// Back to the World 1 map. from/to > 0 = walk the hero from level `from` to level `to` when it opens.
        void GoToMap(int from, int to)
        {
            PendingStart = false;
            Time.timeScale = 1f;
            World.WorldMap.WalkFrom = from;
            World.WorldMap.WalkTo = to;
            if (Application.CanStreamedLevelBeLoaded("WorldMap")) SceneManager.LoadScene("WorldMap");
            else GoToMenu();
        }

        void GoToMenu()
        {
            PendingStart = false;
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded("MainMenu")) SceneManager.LoadScene("MainMenu");
            else Debug.LogWarning("MainMenu scene is not in the build list.");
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
