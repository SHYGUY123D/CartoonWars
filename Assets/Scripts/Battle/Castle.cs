using InklineSiege.Core;
using InklineSiege.Units;
using InklineSiege.World;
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

        public void Build(Team side, float hitPoints)
        {
            team = side;
            maxHp = hp = hitPoints;
            halfWidth = Width / 2f;

            if (side == Team.Smudge) BuildHellFortress();
            else BuildInkCastle(side);

            var t = transform;
            Shapes.Add(t, "HpBack", Shapes.Square, new Color(0, 0, 0, 0.6f), new Vector2(0, Height + 2.2f), new Vector2(Width + 0.1f, 0.25f), 5);
            hpFill = Shapes.Add(t, "HpFill", Shapes.Square, new Color(0.2f, 0.75f, 0.3f), new Vector2(0, Height + 2.2f), new Vector2(Width, 0.17f), 6);
        }

        void BuildInkCastle(Team side)
        {
            Color wall = side == Team.Ink ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.62f, 0.18f, 0.75f);
            Color flag = side == Team.Ink ? new Color(0.9f, 0.9f, 0.85f) : new Color(1f, 0.85f, 0.1f);
            var t = transform;
            Shapes.Add(t, "Wall", Shapes.Square, wall, new Vector2(0, Height / 2f), new Vector2(Width, Height), 1);
            for (int i = 0; i < 4; i++)
                Shapes.Add(t, "Battlement", Shapes.Square, wall, new Vector2(-Width / 2f + 0.3f + i * 0.6f, Height + 0.2f), new Vector2(0.35f, 0.4f), 1);
            Shapes.Add(t, "Door", Shapes.Square, new Color(0.96f, 0.94f, 0.88f), new Vector2(0, 0.55f), new Vector2(0.7f, 1.1f), 2);
            Shapes.Add(t, "Pole", Shapes.Square, wall, new Vector2(0, Height + 1.1f), new Vector2(0.06f, 1.4f), 1);
            Shapes.Add(t, "Flag", Shapes.Square, flag, new Vector2(side == Team.Ink ? 0.3f : -0.3f, Height + 1.55f), new Vector2(0.6f, 0.4f), 1);
        }

        /// The enemy base in World 1: a demon fortress. Same size and hitbox as a normal castle.
        void BuildHellFortress()
        {
            var t = transform;
            Color stone = new Color(0.32f, 0.06f, 0.07f), dark = new Color(0.16f, 0.03f, 0.04f), outline = new Color(0.05f, 0.01f, 0.01f);
            // Body with an ink outline and darker bricks.
            Shapes.Add(t, "Outline", Shapes.Square, outline, new Vector2(0, Height / 2f), new Vector2(Width + 0.12f, Height + 0.06f), 0);
            Shapes.Add(t, "Wall", Shapes.Square, stone, new Vector2(0, Height / 2f), new Vector2(Width, Height), 1);
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                {
                    float x = -Width / 2f + 0.45f + col * 0.75f + (row % 2) * 0.3f;
                    if (x > Width / 2f - 0.3f) continue;
                    Shapes.Add(t, "Brick", Shapes.Square, dark, new Vector2(x, 0.35f + row * 0.6f), new Vector2(0.4f, 0.06f), 2);
                }
            // Spiked top.
            for (int i = 0; i < 5; i++)
                Shapes.Add(t, "Spike", Shapes.Triangle, dark, new Vector2(-Width / 2f + 0.24f + i * 0.48f, Height + 0.3f), new Vector2(0.42f, 0.65f), 1);
            // Big bone horns on the top corners, curving out.
            Shapes.Add(t, "Horn", Shapes.Triangle, HellTheme.Bone, new Vector2(-Width / 2f - 0.15f, Height + 0.55f), new Vector2(0.45f, 1.25f), 3, 28f);
            Shapes.Add(t, "Horn", Shapes.Triangle, HellTheme.Bone, new Vector2(Width / 2f + 0.15f, Height + 0.55f), new Vector2(0.45f, 1.25f), 3, -28f);
            // Glowing eye windows.
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                Shapes.Add(t, "EyeSocket", Shapes.Circle, outline, new Vector2(x, Height - 0.75f), new Vector2(0.5f, 0.42f), 2);
                var eye = Shapes.Add(t, "Eye", Shapes.Circle, HellTheme.Lava, new Vector2(x, Height - 0.75f), new Vector2(0.36f, 0.28f), 3);
                eye.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.8f);
            }
            // Lava-filled gate (a mouth with fangs).
            Shapes.Add(t, "GateRim", Shapes.Square, outline, new Vector2(0, 0.6f), new Vector2(0.95f, 1.25f), 2);
            var gate = Shapes.Add(t, "Gate", Shapes.Square, HellTheme.Lava, new Vector2(0, 0.57f), new Vector2(0.75f, 1.1f), 3);
            gate.gameObject.AddComponent<Glow>().Init(HellTheme.Lava, HellTheme.LavaHot, 0.5f);
            for (int i = 0; i < 3; i++)
                Shapes.Add(t, "Fang", Shapes.Triangle, HellTheme.Bone, new Vector2(-0.25f + i * 0.25f, 1.02f), new Vector2(0.18f, 0.3f), 4, 180f);
            // Pole with a black banner and a red eye.
            Shapes.Add(t, "Pole", Shapes.Square, outline, new Vector2(0, Height + 1.1f), new Vector2(0.06f, 1.6f), 1);
            Shapes.Add(t, "Banner", Shapes.Square, new Color(0.08f, 0.02f, 0.02f), new Vector2(-0.32f, Height + 1.6f), new Vector2(0.62f, 0.45f), 1);
            Shapes.Add(t, "BannerEye", Shapes.Circle, new Color(0.9f, 0.1f, 0.1f), new Vector2(-0.32f, Height + 1.6f), new Vector2(0.2f, 0.2f), 2);
            // Torches on both sides.
            HellTheme.Flame(t, new Vector2(-Width / 2f - 0.35f, 1.3f), 0.35f, 4);
            HellTheme.Flame(t, new Vector2(Width / 2f + 0.35f, 1.3f), 0.35f, 4);
        }

        void Update()
        {
            float f = Mathf.Clamp01(hp / maxHp);
            hpFill.transform.localScale = new Vector3(Width * f, 0.17f, 1);
            hpFill.transform.localPosition = new Vector3(-Width * (1 - f) / 2f, Height + 2.2f, 0);
            hpFill.color = f > 0.3f ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.9f, 0.25f, 0.2f);
        }

        public override float ReceiveHit(HitInfo hit)
        {
            if (!Alive) return 0;
            float dmg = Mathf.Min(hit.damage, hp);
            hp -= dmg;
            BattleManager.Instance?.Log?.Damaged(this, hit.attacker, dmg);
            if (hp <= 0)
            {
                hp = 0;
                BattleManager.Instance.OnCastleDestroyed(this);
            }
            return dmg;
        }
    }
}
