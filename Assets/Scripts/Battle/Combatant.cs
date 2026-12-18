using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Anything on the lane that can be hit: units and castles.
    public abstract class Combatant : MonoBehaviour
    {
        public Team team;
        public float maxHp = 100;
        public float hp = 100;
        public float armor;
        public ArmorClass armorClass = ArmorClass.Light;
        public float halfWidth = 0.2f;   // half its width along the lane, in Unity units

        public bool Alive => hp > 0;
        public float X => transform.position.x;
        public virtual Vector3 AimPoint => transform.position + Vector3.up * 0.5f;

        public float TakeHit(float attack, DamageType type)
        {
            if (!Alive) return 0;
            float dmg = DamageModel.Compute(attack, type, armor, armorClass);
            hp -= dmg;
            OnDamaged(dmg);
            if (hp <= 0) { hp = 0; Die(); }
            return dmg;
        }

        public void Heal(float amount) { if (Alive) hp = Mathf.Min(maxHp, hp + amount); }

        protected virtual void OnDamaged(float dmg) { }
        protected abstract void Die();
    }
}
