using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Effects;
using UnityEngine;

namespace InklineSiege.Units
{
    /// A real pebble: flies in an arc, hits the first enemy in its path (not always the one it aimed at),
    /// bounces off Door Guy's door, then drops and bounces on the ground.
    public class Pebble : MonoBehaviour
    {
        const float G = -9.8f;
        HitInfo hit;
        Team team;
        Vector2 v;
        bool spent;
        int bounces;
        float life;
        SpriteRenderer sr;

        public static void Fire(Vector3 from, Combatant target, HitInfo hit, Team team)
        {
            var go = new GameObject("Pebble");
            go.transform.position = from;
            var p = go.AddComponent<Pebble>();
            p.hit = hit;
            p.hit.type = HitType.Projectile;
            p.team = team;
            Vector3 to = target.AimPoint;
            float dx = to.x - from.x, dy = to.y - from.y;
            float t = Mathf.Clamp(Mathf.Abs(dx) / 7f, 0.3f, 0.9f);
            p.v = new Vector2(dx / t, (dy - 0.5f * G * t * t) / t);
            p.sr = Shapes.Add(go.transform, "Stone", Shapes.Circle, WeaponArt.Pebble, Vector2.zero, Vector2.one * 0.08f, 30);
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            if (bm == null) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            life += dt;
            v.y += G * dt;
            transform.position += (Vector3)(v * dt);

            if (!spent)
            {
                Combatant victim = null;
                Vector3 pos = transform.position;
                foreach (var e in bm.Opponents(team))
                {
                    if (e == null || !e.Alive) continue;
                    float top = e is Castle ? e.transform.position.y + Castle.Height : e.AimPoint.y + 0.55f;
                    if (Mathf.Abs(e.X - pos.x) < e.halfWidth + 0.06f && pos.y > e.transform.position.y && pos.y < top)
                    { victim = e; break; }
                }
                if (victim != null)
                {
                    spent = true;
                    bool deflect = victim is Unit u && u.ShieldFaces(hit.direction);
                    victim.ReceiveHit(hit);
                    if (deflect)
                    {
                        v = new Vector2(-v.x * 0.35f, 3f);
                        Fx.Text("thunk", pos + Vector3.up * 0.3f, new Color(0.45f, 0.3f, 0.15f), 15);
                        Fx.Spark(pos, new Color(0.6f, 0.45f, 0.25f), 4, 2f);
                    }
                    else v = new Vector2(-v.x * 0.15f, 1.2f);
                }
            }

            if (transform.position.y <= bm.groundY + 0.04f && v.y < 0)
            {
                transform.position = new Vector3(transform.position.x, bm.groundY + 0.04f, 0);
                spent = true;
                bounces++;
                v = new Vector2(v.x * 0.45f, -v.y * 0.35f);
                if (v.y < 0.3f) v = Vector2.zero;
            }
            if (life > 1.5f) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, Mathf.Clamp01(1f - (life - 1.5f) / 0.5f));
            if (life > 2f) Destroy(gameObject);
        }
    }
}
