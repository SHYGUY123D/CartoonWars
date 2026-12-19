using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InklineSiege.Battle
{
    /// Teaches the bot by bot-vs-bot tournaments (editor only, in Play mode):
    ///  1. Evolve: the champion plays a slightly changed copy of itself (both sides). If the copy wins, it becomes the champion.
    ///  2. Rank: five bots of different strength play each other; the results set Levels 1-5.
    /// Saves GameData/Bots/Bot_Level1..5 and writes Docs/Bot Training Report.md.
    public class BotTrainer : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static string Status = "";

        float minutes;
        bool fromExisting;   // continue from the saved Bot_Level1..5 instead of starting from scratch
        float startReal;
        int matches;
        System.Random rng;
        List<UnitDefinition> units;
        readonly StringBuilder report = new StringBuilder();
        string progressPath;

        public static void Begin(float minutes, int seed = 12345, bool fromExisting = false)
        {
            if (Running) return;
            var go = new GameObject("BotTrainer");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<BotTrainer>();
            t.minutes = minutes;
            t.fromExisting = fromExisting;
            t.rng = new System.Random(seed);
            t.StartCoroutine(t.Main());
        }

        float Elapsed => (Time.realtimeSinceStartup - startReal) / 60f;

        IEnumerator Main()
        {
            Running = true;
            startReal = Time.realtimeSinceStartup;
            units = LoadUnits();
            string root = Path.GetDirectoryName(Application.dataPath);
            Directory.CreateDirectory(Path.Combine(root, "BotTraining"));
            progressPath = Path.Combine(root, "BotTraining", "progress.txt");
            report.AppendLine("# Bot Training Report").AppendLine();
            report.AppendLine($"Started {DateTime.Now:yyyy-MM-dd HH:mm}, budget {minutes:0} minutes. Bots fight each other at full speed with nothing drawn.").AppendLine();

            // ---------- Phase 1: evolve a champion ----------
            var old = fromExisting ? LoadExisting() : null;
            if (old != null) report.AppendLine("**Continued training:** started from the saved Levels 1-5; the old Level 5 is the starting champion.").AppendLine();
            var seed = old != null ? old[4] : SeedBot("Seed");
            var champion = seed;
            var history = new List<BotProfile> { seed };
            float evolveUntil = minutes * 0.6f;
            int round = 0;
            report.AppendLine("## Phase 1 - evolving (champion vs a changed copy, both sides)").AppendLine();
            while (Elapsed < evolveUntil)
            {
                round++;
                float strength = old != null ? Mathf.Lerp(0.6f, 0.25f, Elapsed / evolveUntil)   // fine-tuning a trained bot
                                             : Mathf.Lerp(1f, 0.4f, Elapsed / evolveUntil);
                var challenger = champion.Mutate($"Gen{round}", strength, rng, units);
                float score = 0f;
                ArenaResult r = default;
                yield return Play(challenger, champion, x => r = x);
                score += Score(r, +1);
                yield return Play(champion, challenger, x => r = x);
                score += Score(r, -1);
                bool won = score > 0.05f;
                string line = $"Round {round}: challenger {(won ? "WINS" : "loses")} (score {score:+0.00;-0.00})";
                if (won) { champion = challenger; history.Add(challenger); line += $" -> new champion {challenger.name}"; }
                report.AppendLine("- " + line);
                Progress(line);
            }
            report.AppendLine().AppendLine($"Champion after {round} rounds ({history.Count - 1} improvements): **{champion.name}**").AppendLine();

            // ---------- Phase 2: pick five bots and rank them ----------
            var candidates = new List<BotProfile>
            {
                WeakBot(),
                seed,
                history.Count >= 4 ? history[history.Count / 3] : Handicap(champion, "Champion (slowed)", 0.3f, 1.2f),
                history.Count >= 4 ? history[2 * history.Count / 3] : Handicap(champion, "Champion (careless)", 0.15f, 0.5f),
                champion,
            };
            if (old != null)
            {
                // Keep the ladder easy at the bottom (old Level 1 and 3), the old best, and the new champions.
                candidates = new List<BotProfile>
                {
                    old[0], old[2], old[4],
                    history.Count >= 3 ? history[history.Count / 2] : old[3],
                    champion,
                };
                if (champion == old[4]) candidates[4] = old[1];   // no improvement: just re-rank the old five
            }
            candidates = candidates.Distinct().ToList();
            while (candidates.Count < 5) candidates.Insert(2, Handicap(champion, "Champion (weak " + candidates.Count + ")", 0.4f, 1.5f));

            var points = candidates.ToDictionary(c => c, c => 0f);
            var margin = candidates.ToDictionary(c => c, c => 0f);
            var played = candidates.ToDictionary(c => c, c => 0);
            var pairs = new List<(BotProfile, BotProfile)>();
            for (int i = 0; i < candidates.Count; i++)
                for (int j = i + 1; j < candidates.Count; j++) pairs.Add((candidates[i], candidates[j]));
            report.AppendLine("## Phase 2 - ranking tournament (round robin)").AppendLine();
            int leg = 0;
            while (Elapsed < minutes - 0.3f || leg == 0)
            {
                foreach (var (a0, b0) in pairs)
                {
                    if (Elapsed >= minutes + 1.5f) break;   // hard stop
                    var (a, b) = leg % 2 == 0 ? (a0, b0) : (b0, a0);
                    ArenaResult r = default;
                    yield return Play(a, b, x => r = x);
                    float pa = r.winner == 1 ? 1f : r.winner == 0 ? 0.5f : 0f;
                    points[a] += pa; points[b] += 1f - pa;
                    margin[a] += r.inkCastle - r.smudgeCastle; margin[b] += r.smudgeCastle - r.inkCastle;
                    played[a]++; played[b]++;
                    string line = $"{a.name} (left) vs {b.name} (right): {(r.winner == 1 ? a.name + " wins" : r.winner == -1 ? b.name + " wins" : "draw")} " +
                                  $"in {r.time / 60f:0.0} min{(r.timedOut ? $" (time limit, judged on castles + trades: {r.inkKilled:0} vs {r.smudgeKilled:0} ink destroyed)" : "")}";
                    report.AppendLine("- " + line);
                    Progress(line);
                }
                leg++;
                if (Elapsed >= minutes - 0.3f) break;
            }

            // ---------- Results: sort weakest -> strongest = Level 1 -> 5 ----------
            var ranked = candidates.OrderBy(c => points[c] / Mathf.Max(1, played[c])).ThenBy(c => margin[c]).ToList();
            string[] names = { "Doodler", "Scribbler", "Inker", "Pen Master", "Ink General" };
            report.AppendLine().AppendLine("## Final levels").AppendLine();
            report.AppendLine("| Level | Name | From | Win rate | Games |").AppendLine("|---|---|---|---|---|");
            var final = new List<BotProfile>();
            for (int i = 0; i < ranked.Count; i++)
            {
                var src = ranked[i];
                var lvl = src.Clone(names[Mathf.Min(i, names.Length - 1)]);
                lvl.level = i + 1;
                lvl.notes = $"Trained {DateTime.Now:yyyy-MM-dd}. Came from '{src.name}'. Tournament win rate " +
                            $"{points[src] / Mathf.Max(1, played[src]):P0} over {played[src]} games.";
                final.Add(lvl);
                report.AppendLine($"| {i + 1} | {lvl.displayName} | {src.name} | {points[src] / Mathf.Max(1, played[src]):P0} | {played[src]} |");
            }
            report.AppendLine().AppendLine("### What each level does").AppendLine();
            foreach (var b in final) report.AppendLine($"**Level {b.level} - {b.displayName}:** {b.Describe()}").AppendLine();
            report.AppendLine($"Matches played: {matches} in {Elapsed:0.0} minutes.");

            Save(final);
            Running = false;
            BotArena.Active = false;
            BotArena.Finished = null;
            Time.captureDeltaTime = 0f;
            QualitySettings.vSyncCount = 1;
            Progress("DONE");
            SceneManager.LoadScene("Battle");
            Destroy(gameObject);
        }

        /// Score for the bot on `side` (+1 = left/Ink, -1 = right/Smudge).
        static float Score(ArenaResult r, int side)
        {
            float win = r.winner * side;                                   // +1 / 0 / -1
            float castle = side > 0 ? r.inkCastle - r.smudgeCastle : r.smudgeCastle - r.inkCastle;
            float killed = side > 0 ? r.inkKilled - r.smudgeKilled : r.smudgeKilled - r.inkKilled;
            castle += 0.5f * killed / Mathf.Max(50f, r.inkKilled + r.smudgeKilled);
            float waste = (side > 0 ? r.inkWasted : r.smudgeWasted) / 2000f; // rule #1: wasted ink costs points
            return win + castle * 0.5f - waste;
        }

        IEnumerator Play(BotProfile left, BotProfile right, Action<ArenaResult> done)
        {
            bool finished = false;
            ArenaResult result = default;
            BotArena.Active = true;
            BotArena.Ink = left;
            BotArena.Smudge = right;
            BotArena.Finished = r => { result = r; finished = true; };
            SceneManager.LoadScene("Battle");
            yield return null;
            while (!finished) yield return null;
            matches++;
            Status = $"match {matches}, {Elapsed:0.0} / {minutes:0} min";
            done(result);
        }

        void Progress(string line)
        {
            try { File.AppendAllText(progressPath, $"[{Elapsed:0.0} min, match {matches}] {line}\n"); } catch { }
        }

        // ---------- Starting bots ----------

        UnitDefinition U(string n) => units.FirstOrDefault(u => u.name == n) ?? units[0];

        TroopBlock B(string name, float w, params (string unit, int count)[] t) => new TroopBlock
        {
            name = name, weight = w,
            troops = t.Select(x => new BlockEntry { unit = U(x.unit), count = x.count }).ToList()
        };

        BotProfile SeedBot(string n)
        {
            var b = ScriptableObject.CreateInstance<BotProfile>();
            b.name = b.displayName = n;
            b.blocks = new List<TroopBlock>
            {
                B("Club wall", 1f, ("ClubGuy", 3)),
                B("Sword pair", 1f, ("RustySwordsman", 2)),
                B("Clubs + sling", 1f, ("ClubGuy", 2), ("SlingshotKid", 1)),
                B("Door + forks", 1f, ("DoorGuy", 1), ("PitchforkFarmer", 2)),
                B("Runner rush", 0.7f, ("StickRunner", 4)),
                B("Door push", 0.7f, ("DoorGuy", 1), ("SlingshotKid", 1), ("RustySwordsman", 1)),
            };
            b.thinkInterval = 0.8f; b.mistakeChance = 0.05f; b.counterSkill = 1f;
            b.inkFloatLimit = 0.7f; b.sendWholeBlock = true; b.inkWellPriority = 0.6f; b.maxInkWell = 3;
            b.threatZone = 0.35f; b.panicBuy = true; b.useTower = true; b.towerSkill = 0.7f; b.towerMinTargets = 2;
            return b;
        }

        BotProfile WeakBot()
        {
            var b = SeedBot("Weak (hand-made)");
            b.thinkInterval = 3f; b.mistakeChance = 0.6f; b.counterSkill = 0f;
            b.inkFloatLimit = 1f; b.sendWholeBlock = false; b.inkWellPriority = 0.1f; b.maxInkWell = 1;
            b.panicBuy = false; b.useTower = false;
            return b;
        }

        /// The saved Bot_Level1..5, copied and renamed "Old L1 Doodler" etc. Null if any is missing.
        static List<BotProfile> LoadExisting()
        {
#if UNITY_EDITOR
            var list = new List<BotProfile>();
            for (int i = 1; i <= 5; i++)
            {
                var b = UnityEditor.AssetDatabase.LoadAssetAtPath<BotProfile>($"Assets/GameData/Bots/Bot_Level{i}.asset");
                if (b == null) return null;
                list.Add(b.Clone($"Old L{i} {b.displayName}"));
            }
            return list;
#else
            return null;
#endif
        }

        static BotProfile Handicap(BotProfile from, string n, float extraMistakes, float extraThink)
        {
            var b = from.Clone(n);
            b.mistakeChance = Mathf.Clamp01(b.mistakeChance + extraMistakes);
            b.thinkInterval = Mathf.Clamp(b.thinkInterval + extraThink, 0.2f, 4f);
            b.towerSkill = Mathf.Clamp01(b.towerSkill - extraMistakes);
            return b;
        }

        static List<UnitDefinition> LoadUnits()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.FindAssets("t:UnitDefinition", new[] { "Assets/GameData/Units" })
                .Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<UnitDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
                .Where(u => u != null).OrderBy(u => u.slotOrder).ToList();
#else
            return new List<UnitDefinition>();
#endif
        }

        void Save(List<BotProfile> final)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            try { File.WriteAllText(Path.Combine(root, "Docs", "Bot Training Report.md"), report.ToString()); } catch (Exception e) { Debug.LogWarning(e.Message); }
#if UNITY_EDITOR
            const string folder = "Assets/GameData/Bots";
            if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) UnityEditor.AssetDatabase.CreateFolder("Assets/GameData", "Bots");
            foreach (var b in final)
            {
                string path = $"{folder}/Bot_Level{b.level}.asset";
                var copy = Instantiate(b);
                copy.name = $"Bot_Level{b.level}";
                UnityEditor.AssetDatabase.DeleteAsset(path);
                UnityEditor.AssetDatabase.CreateAsset(copy, path);
            }
            UnityEditor.AssetDatabase.SaveAssets();
#endif
            Debug.Log("[BotTrainer] Done. Levels saved to GameData/Bots, report in Docs/Bot Training Report.md");
        }
    }
}
