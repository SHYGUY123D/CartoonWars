using System.Collections.Generic;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// One side's money and army: ink, Ink Well level, army size and spawn cooldowns.
    /// Both sides (you and the bot) follow exactly the same rules.
    public class SideEconomy
    {
        readonly BattleSettings s;
        public float ink;
        public int inkWellLevel;
        public int population;
        public readonly Dictionary<UnitDefinition, float> readyAt = new Dictionary<UnitDefinition, float>();

        /// Seconds spent sitting at full ink, and ink lost because the cap was full ("use your ink!").
        public float secondsAtCap, inkWasted;
        public float inkSpent;
        /// Ink-worth of enemy units this side destroyed (how well it trades).
        public float killedValue;

        public SideEconomy(BattleSettings settings) { s = settings; ink = settings.startInk; }

        public float InkRate => s.inkPerSecond + inkWellLevel * s.inkWellRateBonus;
        public float InkCap => s.inkCap + inkWellLevel * s.inkWellCapBonus;
        public int NextWellCost => inkWellLevel < s.inkWellCosts.Length ? s.inkWellCosts[inkWellLevel] : -1;
        public float Ready(UnitDefinition d) => readyAt.TryGetValue(d, out var t) ? t : 0f;

        public void Tick(float dt)
        {
            float gain = InkRate * dt;
            if (ink + gain > InkCap) { inkWasted += ink + gain - InkCap; secondsAtCap += dt; }
            ink = Mathf.Min(InkCap, ink + gain);
        }
    }
}
