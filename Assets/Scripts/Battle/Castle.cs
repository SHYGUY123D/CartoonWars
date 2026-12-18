using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// A castle at one end of the lane. Placeholder art: a block with battlements and a flag.
    public class Castle : Combatant
    {
        public const float Width = 2.4f, Height = 3.2f;
        public Vector3 LauncherPoint => transform.position + new Vector3(team == Team.Ink ? 0.6f : -0.6f, Height + 0.4f, 0);
        public override Vector3 AimPoint => transform.position + Vector3.up * (Height * 0.5f);

        SpriteRenderer hpFill;
        float flash, baseX;

        public void Build(Team side, float hitPoints)
        {
            baseX = transform.localPosition.x;
            team = side;
            maxHp = hp = hitPoints;
            armor = 0;
            armorClass = ArmorClass.Construct;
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
            if (flash > 0)
            {
                flash -= Time.deltaTime;
                transform.localPosition = new Vector3(baseX + Mathf.Sin(flash * 80f) * 0.04f, transform.localPosition.y, 0);
                if (flash <= 0) transform.localPosition = new Vector3(baseX, transform.localPosition.y, 0);
            }
        }

        protected override void OnDamaged(float dmg) => flash = 0.15f;

        protected override void Die() => BattleManager.Instance.OnCastleDestroyed(this);
    }
}
