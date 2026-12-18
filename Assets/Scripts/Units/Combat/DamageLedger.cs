using System.Collections.Generic;

namespace InklineSiege.Units
{
    /// Lives on the victim. Remembers how much damage each attacker dealt.
    /// When the victim dies, its XP value is split by damage share:
    ///   attackerXP = victim.xpValue * (attackerDamage / totalDamageTaken)
    /// Attackers that already died get nothing (their share is dropped, not redistributed).
    /// Damage from the tower counts toward the total but pays nobody.
    public class DamageLedger
    {
        readonly Dictionary<Unit, float> byAttacker = new Dictionary<Unit, float>();

        public float TotalDamageTaken { get; private set; }
        public IReadOnlyDictionary<Unit, float> Entries => byAttacker;

        /// damage must already be capped at the victim's remaining HP (no overkill).
        public void Record(Unit attacker, float damage)
        {
            if (damage <= 0) return;
            TotalDamageTaken += damage;
            if (attacker == null) return;
            byAttacker.TryGetValue(attacker, out var d);
            byAttacker[attacker] = d + damage;
        }

        public void PayOut(int xpValue)
        {
            if (TotalDamageTaken <= 0) return;
            foreach (var kv in byAttacker)
                if (kv.Key != null && kv.Key.Alive)
                    kv.Key.GainXp(xpValue * kv.Value / TotalDamageTaken);
        }
    }
}
