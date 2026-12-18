using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Anything on the lane that can be hit: units and castles.
    public abstract class Combatant : MonoBehaviour
    {
        public Team team;
        public float maxHp = 100;
        public float hp = 100;
        public float halfWidth = 0.2f;   // half its width along the lane, in Unity units

        public bool Alive => hp > 0;
        public float X => transform.position.x;
        public virtual Vector3 AimPoint => transform.position + Vector3.up * 0.5f;
        /// The body box weapons have to touch to deal damage (world units, bottom-left corner + size).
        public virtual Rect Hurtbox => new Rect(X - halfWidth, transform.position.y, halfWidth * 2f, 1f);

        /// Applies a hit and returns the damage actually dealt (never more than the HP left).
        public abstract float ReceiveHit(HitInfo hit);
    }
}
