using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Plays one side by the same rules as you: its own ink, cooldowns, army size, Ink Well and tower.
    /// What it sends comes from its troop blocks (BotProfile). Rule #1: use your ink.
    public class BotPlayer : MonoBehaviour
    {
        BattleManager bm;
        Team team;
        BotProfile p;
        QuillLauncher tower;
        SideEconomy eco;
        float nextThink;
        readonly Queue<UnitDefinition> queue = new Queue<UnitDefinition>();
        TroopBlock current;

        int Dir => team == Team.Ink ? 1 : -1;
        Castle Mine => team == Team.Ink ? bm.PlayerCastle : bm.EnemyCastle;
        Castle Theirs => team == Team.Ink ? bm.EnemyCastle : bm.PlayerCastle;

        public void Init(BattleManager battle, Team side, BotProfile profile, QuillLauncher launcher)
        {
            bm = battle; team = side; p = profile; tower = launcher;
            eco = bm.Economy(team);
            if (tower != null && !p.useTower) tower.SetOn(false);
        }

        void Update()
        {
            if (bm == null || p == null || !bm.Started || bm.IsOver) return;
            if (Time.time < nextThink) return;
            nextThink = Time.time + p.thinkInterval;
            Think();
        }

        void Think()
        {
            var enemies = bm.Opponents(team).OfType<Unit>().Where(u => u != null && u.Alive).ToList();
            float lane = Mathf.Abs(Theirs.X - Mine.X);
            bool threatened = enemies.Any(e => Mathf.Abs(e.X - Mine.X) < p.threatZone * lane);

            UseTower(enemies, threatened);

            // Economy: upgrade the Ink Well when safe.
            if (!threatened && eco.inkWellLevel < p.maxInkWell && eco.NextWellCost > 0 && eco.ink >= eco.NextWellCost
                && Random.value < p.inkWellPriority)
                bm.TryUpgradeInkWell(team);

            // Under attack: buy the cheapest troops right now.
            if (threatened && p.panicBuy)
            {
                var cheap = bm.Slots.Where(d => bm.CanSpawn(team, d)).OrderBy(d => d.inkCost).FirstOrDefault();
                if (cheap != null) bm.Buy(team, cheap);
            }

            if (queue.Count == 0) PickBlock(enemies);
            if (current == null) return;

            float mustSpend = eco.InkCap * p.inkFloatLimit;
            bool wait = p.sendWholeBlock && !threatened && eco.ink < Mathf.Min(QueueCost(), mustSpend);
            if (wait) return;

            // Send the block's troops (as many as ink, cooldowns and army size allow).
            int guard = 16;
            while (queue.Count > 0 && guard-- > 0)
            {
                var d = queue.Peek();
                if (bm.Buy(team, d) != null) { queue.Dequeue(); continue; }
                if (eco.ink < d.inkCost && eco.ink < mustSpend) break;          // save up for it
                // Blocked (cooldown / army full / too expensive while ink is piling up): rotate and try the next one.
                if (queue.Count > 1) { queue.Enqueue(queue.Dequeue()); if (!queue.Any(x => bm.CanSpawn(team, x))) break; }
                else break;
            }

            // Rule #1: never sit on a full ink bar. Dump extra ink into whatever is affordable.
            if (eco.ink >= mustSpend)
            {
                var any = bm.Slots.Where(d => bm.CanSpawn(team, d)).OrderByDescending(d => d.inkCost).FirstOrDefault();
                if (any != null) bm.Buy(team, any);
            }
        }

        float QueueCost() => queue.Sum(d => d.inkCost);

        void PickBlock(List<Unit> enemies)
        {
            var blocks = p.blocks.Where(b => b.troops.Any(t => t.unit != null)).ToList();
            if (blocks.Count == 0) { current = null; return; }

            TroopBlock pick;
            if (Random.value < p.mistakeChance) pick = blocks[Random.Range(0, blocks.Count)];
            else
            {
                var scores = blocks.Select(b => b.weight * (1f + p.counterSkill * Counter(b, enemies))).ToList();
                float r = Random.value * scores.Sum();
                pick = blocks[blocks.Count - 1];
                for (int i = 0; i < blocks.Count; i++) { r -= scores[i]; if (r <= 0) { pick = blocks[i]; break; } }
            }
            current = pick;
            foreach (var t in pick.troops)
                if (t.unit != null)
                    for (int i = 0; i < t.count; i++) queue.Enqueue(t.unit);
        }

        /// 0..~1: how well this block answers what the enemy has on the field.
        static float Counter(TroopBlock b, List<Unit> enemies)
        {
            if (enemies.Count == 0) return 0f;
            float n = enemies.Count;
            float ranged = enemies.Count(e => e.IsRanged) / n;
            float heavy = enemies.Count(e => e.Def.force == HitForce.Heavy && !e.Def.frontShield) / n;
            float shield = enemies.Count(e => e.Def.frontShield) / n;
            float swarm = enemies.Count(e => e.Def.inkCost <= 10) / n;
            float total = 0f; int count = 0;
            foreach (var t in b.troops)
            {
                var d = t.unit;
                if (d == null) continue;
                float s = 0f;
                if (d.frontShield || d.moveSpeed > 100f) s += ranged;                     // shields / rushers beat ranged
                if (d.range > 60f && d.range <= 150f) s += heavy;                          // long reach pokes heavy hitters
                if (d.force == HitForce.Heavy || d.hitType == HitType.Pierce) s += shield; // heavy / pierce for shields
                if (d.hitsPerAttack > 1 || d.force == HitForce.Heavy) s += swarm * 0.6f;   // fast or heavy hits for swarms
                if (d.range > 150f) s += (1f - shield) * 0.5f;                             // ranged behind a wall
                total += s * t.count; count += t.count;
            }
            return count > 0 ? total / count : 0f;
        }

        void UseTower(List<Unit> enemies, bool threatened)
        {
            if (tower == null) return;
            if (!p.useTower) { tower.SetOn(false); return; }
            var inRange = enemies.Where(e => (e.X - tower.MaxX) * Dir <= 0f).ToList();
            bool worth = inRange.Count >= p.towerMinTargets || (threatened && inRange.Count > 0);
            if (!worth || tower.Ammo < 1f) { tower.SetOn(false); return; }

            // Aim at the biggest clump, leading it a little toward our castle.
            Unit best = null; int bestN = -1;
            foreach (var e in inRange)
            {
                int n = inRange.Count(o => Mathf.Abs(o.X - e.X) < 1.2f);
                if (n > bestN) { best = e; bestN = n; }
            }
            float lead = -Dir * 0.5f * p.towerSkill;
            tower.AimAt(best.X + lead, (1f - p.towerSkill) * 2.5f);
            tower.SetOn(true);
        }
    }
}
