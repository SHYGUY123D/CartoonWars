using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// A castle at one end of the lane. Placeholder art: a block with battlements and a flag.
    public class Castle : Combatant
    {
        public const float Width = 2.4f, Height = 3.2f;
        public Vector3 LauncherPoint => transform.position + new Vector3(team == Team.Ink ? 0.6f : -0.6f, Height + 0.4f, 0);
        public override Vector3 AimPoint => transform.position + Vector3.up * (Height * 0.5f);
        public override Rect Hurtbox => new Rect(X - Width / 2f, transform.position.y, Width, Height);

        SpriteRenderer hpFill;
        float shake, baseX;

        public void Build(Team side, float hitPoints)
        {
            baseX = transform.localPosition.x;
            team = side;
            maxHp = hp = hitPoints;
            halfWidth = Width / 2f;

            Color wall = side == Team.Ink ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.62f, 0.18f, 0.75f);
            Color flag = side == Team.Ink ? new Color(0.9f, 0.9f, 0.85f) : new Color(1f, 0.85f, 0.1f);
            var t = transform;
            Shapes.Add(t, "Wall", Shapes.Square, wall, new Vector2(0, Height / 2f), new Vector2(Width, Height), 1);
            for (int i = 0; i < 4; i++)
                Shapes.Add(t, "Battlement", Shapes.Square, wall, new Vector2(-Width / 2f + 0.3f + i * 0.6f, Height + 0.2f), new Vector2(0.35f, 0.4f), 1);
            Shapes.Add(t, "Door", Shapes.Square, new Color(0.96f, 0.94f, 0.88f), new Vector2(0, 0.55f), new Vector2(0.7f, 1.1f), 2);
            Shapes.Add(t, "Pole", Shapes.Square, wall, new Vector2(0, Height + 1.1f), new Vector2(0.06f, 1.4f), 1);
            Shapes.Add(t, "Flag", Shapes.Square, flag, new Vector2(side == Team.Ink ? 0.3f : -0.3f, Height + 1.55f), new Vector2(0.6f, 0.4f), 1);

            Shapes.Add(t, "HpBack", Shapes.Square, new Color(0, 0, 0, 0.6f), new Vector2(0, Height + 2.2f), new Vector2(Width + 0.1f, 0.25f), 5);
            hpFill = Shapes.Add(t, "HpFill", Shapes.Square, new Color(0.2f, 0.75f, 0.3f), new Vector2(0, Height + 2.2f), new Vector2(Width, 0.17f), 6);
        }

        void Update()
        {
            float f = Mathf.Clamp01(hp / maxHp);
            hpFill.transform.localScale = new Vector3(Width * f, 0.17f, 1);
            hpFill.transform.localPosition = new Vector3(-Width * (1 - f) / 2f, Height + 2.2f, 0);
            hpFill.color = f > 0.3f ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.9f, 0.25f, 0.2f);
            if (shake > 0)
            {
                shake -= Time.deltaTime;
                float x = shake > 0 ? baseX + Mathf.Sin(shake * 80f) * 0.04f : baseX;
                transform.localPosition = new Vector3(x, transform.localPosition.y, 0);
            }
        }

        public override float ReceiveHit(HitInfo hit)
        {
            if (!Alive) return 0;
            float dmg = Mathf.Min(hit.damage, hp);
            hp -= dmg;
            shake = 0.15f;
            if (hp <= 0)
            {
                hp = 0;
                BattleManager.Instance.OnCastleDestroyed(this);
            }
            return dmg;
        }
    }
}
