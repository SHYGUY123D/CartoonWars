using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Records what happens in a battle, and saves it as a text file ONLY when the game ends in a win or a loss.
    /// Quitting, stopping Play or restarting early saves nothing.
    /// Saved to <project>/GameLogs in the editor (not in git), or the player's data folder in a build.
    /// "YOU" = Ink (left castle), "BOT" = Smudge (right castle).
    public class GameLog
    {
        class UnitStats { public int sent, kills, deaths, topLevel = 1; public float ink, unitDamage, castleDamage; }

        class SideStats
        {
            public readonly Dictionary<string, UnitStats> units = new Dictionary<string, UnitStats>();
            public float inkSpent, towerUnitDamage, towerCastleDamage;
            public int towerKills, inkWells, testSpawns;
            public UnitStats Of(string name) { if (!units.TryGetValue(name, out var s)) units[name] = s = new UnitStats(); return s; }
        }

        readonly StringBuilder lines = new StringBuilder();
        readonly SideStats you = new SideStats(), bot = new SideStats();
        readonly Dictionary<Castle, int> castleStep = new Dictionary<Castle, int>();
        readonly BattleManager bm;
        readonly DateTime started = DateTime.Now;
        float nextSnapshot = 30f;
        bool finished;

        public string SavedPath { get; private set; }
        public List<string> Highlights { get; } = new List<string>();

        public GameLog(BattleManager bm)
        {
            this.bm = bm;
            Unit.LevelUp += OnLevelUp;
        }

        public void Dispose() => Unit.LevelUp -= OnLevelUp;

        static string Side(Team t) => t == Team.Ink ? "YOU" : "BOT";
        static string Tower(Team t) => t == Team.Ink ? "YOUR tower" : "BOT tower";
        SideStats Stats(Team t) => t == Team.Ink ? you : bot;
        static string Name(Unit u) => $"{Side(u.team)} {u.Def.displayName} #{u.Id}";
        string Clock => $"{Mathf.FloorToInt(bm.BattleTime / 60)}:{Mathf.FloorToInt(bm.BattleTime % 60):00}";
        void Add(string text) { if (!finished) lines.Append(Clock).Append("  ").AppendLine(text); }

        // ---------- Events ----------

        public void Spawned(Unit u, float inkBefore, bool testSpawn)
        {
            var s = Stats(u.team);
            var us = s.Of(u.Def.displayName);
            us.sent++;
            if (u.team == Team.Ink)
            {
                s.inkSpent += u.Def.inkCost; us.ink += u.Def.inkCost;
                Add($"YOU sent {u.Def.displayName} #{u.Id}  (ink {inkBefore:0} -> {inkBefore - u.Def.inkCost:0})");
            }
            else if (testSpawn) { s.testSpawns++; Add($"BOT got {u.Def.displayName} #{u.Id}  (test spawn by you, Shift+number)"); }
            else if (bm.Opponent != null)
            {
                s.inkSpent += u.Def.inkCost; us.ink += u.Def.inkCost;
                Add($"BOT sent {u.Def.displayName} #{u.Id}  (ink {inkBefore:0} -> {inkBefore - u.Def.inkCost:0})");
            }
            else Add($"BOT sent {u.Def.displayName} #{u.Id}");
        }

        /// Every hit that did damage. attacker null = the tower of the other side.
        public void Damaged(Combatant victim, Unit attacker, float dmg)
        {
            if (dmg <= 0 || finished) return;
            bool castle = victim is Castle;
            Team attackerTeam = victim.team == Team.Ink ? Team.Smudge : Team.Ink;
            var s = Stats(attackerTeam);
            if (attacker != null)
            {
                var us = s.Of(attacker.Def.displayName);
                if (castle) us.castleDamage += dmg; else us.unitDamage += dmg;
            }
            else if (castle) s.towerCastleDamage += dmg; else s.towerUnitDamage += dmg;

            if (castle)
            {
                var c = (Castle)victim;
                int step = Mathf.FloorToInt((1f - c.hp / c.maxHp) * 10f);   // every 10% lost
                castleStep.TryGetValue(c, out int last);
                if (step > last)
                {
                    castleStep[c] = step;
                    string who = attacker != null ? Name(attacker) : Tower(attackerTeam);
                    Add($"{(c.team == Team.Ink ? "YOUR" : "BOT")} castle down to {c.hp:0}/{c.maxHp:0} ({100 - step * 10}%)  - last hit by {who}");
                }
            }
        }

        public void Killed(Unit victim, Unit killer)
        {
            var vs = Stats(victim.team).Of(victim.Def.displayName);
            vs.deaths++;
            string by;
            if (killer != null) { Stats(killer.team).Of(killer.Def.displayName).kills++; by = Name(killer); }
            else { Stats(victim.team == Team.Ink ? Team.Smudge : Team.Ink).towerKills++; by = Tower(victim.team == Team.Ink ? Team.Smudge : Team.Ink); }
            var helpers = victim.Ledger.Entries.Where(kv => kv.Key != null && kv.Key != killer && kv.Value > 0).Select(kv => Name(kv.Key)).ToList();
            Add($"{by} killed {Name(victim)} (L{victim.Level})" + (helpers.Count > 0 ? $"  - helped by {string.Join(", ", helpers)}" : ""));
        }

        void OnLevelUp(Unit u, int level)
        {
            var us = Stats(u.team).Of(u.Def.displayName);
            us.topLevel = Mathf.Max(us.topLevel, level);
            Add($"{Name(u)} reached LEVEL {level}");
        }

        public void InkWell(Team team, int level, int cost)
        {
            var s = Stats(team);
            s.inkWells++; s.inkSpent += cost;
            Add($"{Side(team)} upgraded Ink Well to {level} (cost {cost})");
        }

        public void Tower(Team team, string what) => Add($"{Tower(team)} {what}");

        /// Call every frame: writes a snapshot of the battle every 30 seconds.
        public void Tick()
        {
            if (finished || bm.BattleTime < nextSnapshot) return;
            nextSnapshot += 30f;
            Add($"--- snapshot: YOUR castle {bm.PlayerCastle.hp:0}, BOT castle {bm.EnemyCastle.hp:0} | YOU ink {bm.ink:0}/{bm.InkCap:0}, " +
                $"Ink Well {bm.inkWellLevel} | YOUR army: {Army(Team.Ink)} | BOT army: {Army(Team.Smudge)}");
        }

        string Army(Team t)
        {
            var groups = bm.Allies(t).OfType<Unit>().Where(u => u.Alive).GroupBy(u => u.Def.displayName)
                .Select(g => $"{g.Count()} {g.Key}").ToList();
            return groups.Count == 0 ? "none" : string.Join(", ", groups);
        }

        // ---------- End of game ----------

        public void Finish(bool youWon)
        {
            if (finished) return;
            Add(youWon ? "*** YOU WIN - bot castle destroyed ***" : "*** BOT WINS - your castle destroyed ***");
            finished = true;

            var sb = new StringBuilder();
            sb.AppendLine("INKLINE SIEGE - GAME LOG");
            sb.AppendLine($"Played: {started:yyyy-MM-dd HH:mm}   Opponent: {(bm.Opponent != null ? $"Bot Level {bm.Opponent.level} ({bm.Opponent.displayName})" : "classic waves")}   " +
                          $"Result: {(youWon ? "YOU WIN" : "BOT WINS")}   Length: {Clock}");
            sb.AppendLine($"Castles at the end: YOU {bm.PlayerCastle.hp:0}/{bm.PlayerCastle.maxHp:0}, BOT {bm.EnemyCastle.hp:0}/{bm.EnemyCastle.maxHp:0}");
            sb.AppendLine();
            Summary(sb, "YOU", you, bm.PlayerEco);
            Summary(sb, "BOT", bot, bm.Opponent != null ? bm.EnemyEco : null);
            sb.AppendLine("================ TIMELINE ================");
            sb.Append(lines);

            Highlights.Clear();
            Highlights.Add(Mvp("Your", you));
            Highlights.Add(Mvp("Bot's", bot));

            try
            {
                string folder = Application.isEditor
                    ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameLogs")
                    : Path.Combine(Application.persistentDataPath, "GameLogs");
                Directory.CreateDirectory(folder);
                SavedPath = Path.Combine(folder, $"{started:yyyy-MM-dd_HH-mm-ss}_{(youWon ? "WIN" : "LOSS")}.txt");
                File.WriteAllText(SavedPath, sb.ToString());
                Debug.Log($"[GameLog] Saved {SavedPath}");
            }
            catch (Exception e) { Debug.LogWarning($"[GameLog] Could not save: {e.Message}"); }
        }

        static string Mvp(string who, SideStats s)
        {
            var best = s.units.OrderByDescending(kv => kv.Value.unitDamage + kv.Value.castleDamage).FirstOrDefault();
            return best.Value == null ? $"{who} best unit: none"
                : $"{who} best unit: {best.Key} ({best.Value.unitDamage + best.Value.castleDamage:0} damage, {best.Value.kills} kills)";
        }

        static void Summary(StringBuilder sb, string side, SideStats s, SideEconomy eco)
        {
            sb.AppendLine($"================ {side} ================");
            if (eco != null)
                sb.AppendLine($"Ink spent: {s.inkSpent:0}   Ink Well upgrades: {s.inkWells}   " +
                              $"Ink WASTED at full: {eco.inkWasted:0} ({eco.secondsAtCap:0} s sitting at max)");
            if (s.testSpawns > 0) sb.AppendLine($"(includes {s.testSpawns} test spawns made with Shift+number)");
            sb.AppendLine($"{"Unit",-18}{"Sent",6}{"Kills",7}{"Lost",6}{"Dmg units",11}{"Dmg castle",12}{"Top lvl",9}");
            foreach (var kv in s.units.OrderByDescending(k => k.Value.unitDamage + k.Value.castleDamage))
            {
                var u = kv.Value;
                sb.AppendLine($"{kv.Key,-18}{u.sent,6}{u.kills,7}{u.deaths,6}{u.unitDamage,11:0}{u.castleDamage,12:0}{u.topLevel,9}");
            }
            if (s.towerKills > 0 || s.towerUnitDamage > 0 || s.towerCastleDamage > 0)
                sb.AppendLine($"{"Tower",-18}{"",6}{s.towerKills,7}{"",6}{s.towerUnitDamage,11:0}{s.towerCastleDamage,12:0}");
            sb.AppendLine();
        }
    }
}
