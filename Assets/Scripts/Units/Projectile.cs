using InklineSiege.Battle;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Units
{
    /// An arrow / rock fired by a ranged unit. It flies to its target and always hits (no dodging yet).
    public class Projectile : MonoBehaviour
    {
        const float Speed = 11f;

        Combatant target;
        Vector3 lastAim;
        float attack;
        DamageType type;

        public static void Fire(Vector3 from, Combatant target, float attack, DamageType type, Team team, Color color)
        {
            var go = new GameObject("Projectile");
            go.transform.position = from;
            var p = go.AddComponent<Projectile>();
            p.target = target;
            p.lastAim = target.AimPoint;
            p.attack = attack;
            p.type = type;
            bool round = type == DamageType.Blast;
            Shapes.Add(go.transform, "Shape", round ? Shapes.Circle : Shapes.Square, color, Vector2.zero,
                       round ? new Vector2(0.14f, 0.14f) : new Vector2(0.3f, 0.035f), 30);
        }

        void Update()
        {
            if (target != null && target.Alive) lastAim = target.AimPoint;
            Vector3 to = lastAim - transform.position;
            float step = Speed * Time.deltaTime;
            if (to.magnitude <= step)
            {
                if (target != null && target.Alive) target.TakeHit(attack, type);
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
            transform.right = to;
        }
    }
}
