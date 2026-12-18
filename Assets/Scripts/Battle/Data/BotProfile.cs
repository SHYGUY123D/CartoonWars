using System;
using System.Collections.Generic;
using System.Linq;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// One troop in a block: which unit and how many.
    [Serializable]
    public class BlockEntry
    {
        public UnitDefinition unit;
        [Range(1, 8)] public int count = 1;
    }

    /// A "block": a little script of troops the bot sends together, e.g. "1 Door Guy + 2 Pitchfork Farmers".
    [Serializable]
    public class TroopBlock
    {
        public string name = "Block";
        [Tooltip("How often this block gets picked compared to the others.")]
        [Range(0.05f, 5f)] public float weight = 1f;
        public List<BlockEntry> troops = new List<BlockEntry>();

        /// Names the block after what is in it, e.g. "2 Door Guy + 1 Slingshot Kid".
        public void AutoName()
        {
            var parts = troops.Where(t => t.unit != null).GroupBy(t => t.unit)
                .Select(g => $"{g.Sum(t => t.count)} {g.Key.displayName}").ToList();
            name = parts.Count > 0 ? string.Join(" + ", parts) : "Empty block";
        }

        public int InkCost => troops.Where(t => t.unit != null).Sum(t => t.unit.inkCost * t.count);
        public TroopBlock Copy() => new TroopBlock
        {
            name = name, weight = weight,
            troops = troops.Select(t => new BlockEntry { unit = t.unit, count = t.count }).ToList()
        };
        public override string ToString() =>
            $"{name} (x{weight:0.0}): " + string.Join(" + ", troops.Where(t => t.unit != null).Select(t => $"{t.count} {t.unit.displayName}"));
    }

    /// One bot opponent: its troop blocks plus a few habits. Each difficulty level is one of these files (GameData/Bots).
    /// The trainer (bot-vs-bot tournaments) mixes the blocks and tunes the numbers; you can also edit them by hand.
    [CreateAssetMenu(menuName = "Inkline Siege/Bot Profile", fileName = "Bot")]
    public class BotProfile : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Bot";
        [Tooltip("Difficulty 1 (easiest) to 5 (hardest). Set by the trainer's ranking.")]
        [Range(1, 5)] public int level = 3;
        [TextArea(2, 6)] public string notes;

        [Header("Troop blocks (what it sends)")]
        public List<TroopBlock> blocks = new List<TroopBlock>();

        [Header("Thinking")]
        [Tooltip("Seconds between decisions. Lower = reacts faster.")]
        [Range(0.2f, 4f)] public float thinkInterval = 1f;
        [Tooltip("Chance a decision is a random (bad) pick.")]
        [Range(0f, 1f)] public float mistakeChance = 0.1f;
        [Tooltip("How much it picks blocks that counter what you are sending (0 = ignores you).")]
        [Range(0f, 2f)] public float counterSkill = 1f;

        [Header("Ink - rule #1: use your ink")]
        [Tooltip("It MUST spend once its ink passes this part of the cap (0.8 = 80% full).")]
        [Range(0.2f, 1f)] public float inkFloatLimit = 0.8f;
        [Tooltip("When safe, waits until it can pay for the whole block, then sends it all at once.")]
        public bool sendWholeBlock = true;
        [Tooltip("Chance to buy an Ink Well upgrade when it is safe and affordable.")]
        [Range(0f, 1f)] public float inkWellPriority = 0.5f;
        [Tooltip("Stops upgrading the Ink Well after this many upgrades.")]
        [Range(0, 6)] public int maxInkWell = 3;

        [Header("Defense and tower")]
        [Tooltip("Enemies closer than this part of the lane (from its castle) count as a threat.")]
        [Range(0.1f, 0.7f)] public float threatZone = 0.35f;
        [Tooltip("When threatened, buys the cheapest troops it can right away (outside its blocks).")]
        public bool panicBuy = true;
        [Tooltip("Uses its tower at all.")]
        public bool useTower = true;
        [Tooltip("Tower aim: 1 = perfect, 0 = very sloppy.")]
        [Range(0f, 1f)] public float towerSkill = 0.6f;
        [Tooltip("Turns the tower on only when at least this many enemies are in range.")]
        [Range(1, 6)] public int towerMinTargets = 2;

        public BotProfile Clone(string newName)
        {
            var c = Instantiate(this);
            c.name = newName;
            c.displayName = newName;
            c.blocks = blocks.Select(b => b.Copy()).ToList();
            return c;
        }

        /// A slightly changed copy, used by the trainer: shuffles block contents, counts and weights. strength 0..1.
        public BotProfile Mutate(string newName, float strength, System.Random rng, IList<UnitDefinition> units)
        {
            var c = Clone(newName);
            float R(float v, float lo, float hi, float span) =>
                Mathf.Clamp(v + (float)(rng.NextDouble() * 2 - 1) * span * strength, lo, hi);
            bool Chance(double p) => rng.NextDouble() < p * strength;
            UnitDefinition AnyUnit() => units[rng.Next(units.Count)];

            c.thinkInterval = R(thinkInterval, 0.2f, 4f, 0.6f);
            c.mistakeChance = R(mistakeChance, 0f, 1f, 0.1f);
            c.counterSkill = R(counterSkill, 0f, 2f, 0.5f);
            c.inkFloatLimit = R(inkFloatLimit, 0.2f, 1f, 0.2f);
            if (Chance(0.15)) c.sendWholeBlock = !sendWholeBlock;
            c.inkWellPriority = R(inkWellPriority, 0f, 1f, 0.3f);
            if (Chance(0.4)) c.maxInkWell = Mathf.Clamp(maxInkWell + rng.Next(-1, 2), 0, 6);
            c.threatZone = R(threatZone, 0.1f, 0.7f, 0.12f);
            if (Chance(0.1)) c.panicBuy = !panicBuy;
            if (Chance(0.08)) c.useTower = !useTower;
            c.towerSkill = R(towerSkill, 0f, 1f, 0.25f);
            if (Chance(0.3)) c.towerMinTargets = Mathf.Clamp(towerMinTargets + rng.Next(-1, 2), 1, 6);

            foreach (var b in c.blocks)
            {
                b.weight = R(b.weight, 0.05f, 5f, 1f);
                foreach (var t in b.troops)
                {
                    if (Chance(0.35)) t.count = Mathf.Clamp(t.count + (rng.Next(2) == 0 ? -1 : 1), 1, 8);
                    if (Chance(0.12)) t.unit = AnyUnit();
                }
                if (Chance(0.15) && b.troops.Count < 4) b.troops.Add(new BlockEntry { unit = AnyUnit(), count = 1 + rng.Next(3) });
                if (Chance(0.12) && b.troops.Count > 1) b.troops.RemoveAt(rng.Next(b.troops.Count));
            }
            if (Chance(0.15) && c.blocks.Count < 7)
                c.blocks.Add(new TroopBlock { name = "Block " + (c.blocks.Count + 1), weight = 1f,
                    troops = new List<BlockEntry> { new BlockEntry { unit = AnyUnit(), count = 1 + rng.Next(3) } } });
            if (Chance(0.1) && c.blocks.Count > 2) c.blocks.RemoveAt(rng.Next(c.blocks.Count));
            foreach (var b in c.blocks) b.AutoName();
            return c;
        }

        public string Describe() =>
            $"think {thinkInterval:0.00}s, mistakes {mistakeChance:P0}, counter {counterSkill:0.0}, must-spend at {inkFloatLimit:P0}, " +
            $"{(sendWholeBlock ? "sends whole blocks" : "sends troops one by one")}, ink well {inkWellPriority:P0} (max {maxInkWell}), " +
            $"threat zone {threatZone:P0}, {(panicBuy ? "panic-buys" : "no panic")}, " +
            $"tower {(useTower ? $"on (skill {towerSkill:0.0}, min {towerMinTargets})" : "off")}\n    " +
            string.Join("\n    ", blocks.Select(b => b.ToString()));
    }
}
