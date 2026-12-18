using System.Collections;
using InklineSiege.Battle;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Units
{
    /// One generic unit for every unit and enemy type. It reads its stats from data (UnitDef + FormDef).
    /// States: Walk -> Attack -> Die. Placeholder art is a stick figure (or a four-legged doodle) made in code.
    public class Unit : Combatant
    {
        public const float PxToUnits = 0.01f;

        public UnitDef Def { get; private set; }
        public FormDef Form { get; private set; }
        public int Pop => Form.pop;

        enum State { Walk, Attack, Dead }
        State state = State.Walk;
        int dir;            // +1 walks right (Ink), -1 walks left (Smudge)
        float atkTimer, animTime, swing;
        float height;
        Color color;

        Transform art, legA, legB, legC, legD, arm;
        SpriteRenderer hpFill;

        public override Vector3 AimPoint => transform.position + Vector3.up * (height * 0.55f);
        bool IsRanged => Form.range * PxToUnits > 1f;

        public static Unit Spawn(UnitDef def, string formId, Team team, Vector3 position)
        {
            var go = new GameObject($"{team}_{def.id}");
            go.transform.position = position;
            var u = go.AddComponent<Unit>();
            u.Init(def, def.Form(formId), team);
            return u;
        }

        void Init(UnitDef def, FormDef form, Team side)
        {
            Def = def;
            Form = form;
            team = side;
            dir = side == Team.Ink ? 1 : -1;
            maxHp = hp = form.hp;
            armor = form.armor;
            armorClass = form.ArmorClass;
            height = def.height;
            color = def.Color;
            halfWidth = def.body == "quadruped" ? 0.35f * height : 0.2f * height;
            atkTimer = 0.2f;
            BuildArt();
            BattleManager.Instance.Register(this);
        }

        void BuildArt()
        {
            art = new GameObject("Art").transform;
            art.SetParent(transform, false);
            art.localScale = new Vector3(dir * height, height, 1);
            float t = 0.07f;   // line thickness
            if (Def.body == "quadruped")
            {
                Shapes.Add(art, "Body", Shapes.Square, color, new Vector2(0, 0.38f), new Vector2(0.6f, t * 1.6f), 10);
                Shapes.Add(art, "Head", Shapes.Circle, color, new Vector2(0.36f, 0.5f), new Vector2(0.22f, 0.22f), 10);
                Shapes.Add(art, "Ear", Shapes.Square, color, new Vector2(0.33f, 0.63f), new Vector2(0.05f, 0.12f), 10, 20);
                Shapes.Add(art, "Tail", Shapes.Square, color, new Vector2(-0.36f, 0.46f), new Vector2(0.05f, 0.18f), 10, 45);
                legA = Shapes.Limb(art, "LegFrontA", color, new Vector2(0.24f, 0.38f), 0.38f, t, 10);
                legB = Shapes.Limb(art, "LegFrontB", color, new Vector2(0.20f, 0.38f), 0.38f, t, 9);
                legC = Shapes.Limb(art, "LegBackA", color, new Vector2(-0.24f, 0.38f), 0.38f, t, 10);
                legD = Shapes.Limb(art, "LegBackB", color, new Vector2(-0.20f, 0.38f), 0.38f, t, 9);
                arm = new GameObject("Bite").transform;
                arm.SetParent(art, false);
            }
            else
            {
                Shapes.Add(art, "Head", Shapes.Circle, color, new Vector2(0, 0.86f), new Vector2(0.26f, 0.26f), 10);
                Shapes.Add(art, "Body", Shapes.Square, color, new Vector2(0, 0.55f), new Vector2(t, 0.38f), 10);
                legA = Shapes.Limb(art, "LegA", color, new Vector2(0, 0.37f), 0.38f, t, 10);
                legB = Shapes.Limb(art, "LegB", color, new Vector2(0, 0.37f), 0.38f, t, 9);
                Shapes.Limb(art, "BackArm", color, new Vector2(0, 0.7f), 0.3f, t, 9).localRotation = Quaternion.Euler(0, 0, -25);
                arm = Shapes.Limb(art, "Arm", color, new Vector2(0, 0.7f), 0.3f, t, 11);
                AddWeapon(t);
            }

            Shapes.Add(transform, "HpBack", Shapes.Square, new Color(0, 0, 0, 0.5f), new Vector2(0, height * 1.12f), new Vector2(0.5f, 0.07f), 20);
            hpFill = Shapes.Add(transform, "HpFill", Shapes.Square, team == Team.Ink ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.95f, 0.3f, 0.3f),
                                new Vector2(0, height * 1.12f), new Vector2(0.48f, 0.045f), 21);
        }

        void AddWeapon(float t)
        {
            // Weapons hang off the end of the arm (arm bar ends at y = -0.3 in arm space).
            switch (Def.role)
            {
                case "ranged":
                case "ranged_aa":
                    Shapes.Add(arm, "Bow", Shapes.Square, color, new Vector2(0.03f, -0.3f), new Vector2(0.04f, 0.42f), 11);
                    break;
                case "frontline":
                    if (Form.DamageType == DamageType.Pierce)
                        Shapes.Add(arm, "Spear", Shapes.Square, color, new Vector2(0, -0.32f), new Vector2(0.035f, 0.8f), 11, 90);
                    else
                    {
                        Shapes.Add(arm, "Sword", Shapes.Square, color, new Vector2(0.17f, -0.3f), new Vector2(0.34f, 0.04f), 11);
                        Shapes.Add(art, "Shield", Shapes.Circle, color, new Vector2(0.1f, 0.55f), new Vector2(0.08f, 0.3f), 12);
                    }
                    break;
                default:
                    Shapes.Add(arm, "Club", Shapes.Square, color, new Vector2(0.12f, -0.3f), new Vector2(0.24f, 0.07f), 11);
                    break;
            }
        }

        void Update()
        {
            if (state == State.Dead) return;
            var bm = BattleManager.Instance;
            if (bm == null || bm.IsOver) { Animate(false); return; }

            float dt = Time.deltaTime;
            Combatant target = FindTarget(bm);
            if (target != null)
            {
                state = State.Attack;
                atkTimer -= dt;
                if (atkTimer <= 0)
                {
                    atkTimer = 1f / Mathf.Max(0.05f, Form.atkSpeed);
                    Attack(target);
                }
            }
            else
            {
                state = State.Walk;
                atkTimer = Mathf.Min(atkTimer, 0.25f);
                transform.position += new Vector3(dir * Form.move * PxToUnits * dt, 0, 0);
            }
            Animate(state == State.Walk);

            float f = Mathf.Clamp01(hp / maxHp);
            hpFill.transform.localScale = new Vector3(0.48f * f, 0.045f, 1);
            hpFill.transform.localPosition = new Vector3(-0.24f * (1 - f), height * 1.12f, 0);
        }

        /// The closest living enemy in front of this unit that is inside attack range (castle included).
        Combatant FindTarget(BattleManager bm)
        {
            float range = Form.range * PxToUnits;
            Combatant best = null;
            float bestGap = float.MaxValue;
            foreach (var e in bm.Opponents(team))
            {
                if (e == null || !e.Alive) continue;
                float ahead = (e.X - X) * dir;
                if (ahead < -(e.halfWidth + halfWidth)) continue;  // already behind us
                float gap = ahead - e.halfWidth - halfWidth;
                if (gap <= range && gap < bestGap) { best = e; bestGap = gap; }
            }
            return best;
        }

        void Attack(Combatant target)
        {
            swing = 1f;
            if (IsRanged)
                Projectile.Fire(arm.position, target, Form.atk, Form.DamageType, team, color);
            else
                target.TakeHit(Form.atk, Form.DamageType);
        }

        void Animate(bool walking)
        {
            float dt = Time.deltaTime;
            animTime += walking ? dt * (4f + Form.move * 0.04f) : 0;
            float legSwing = walking ? Mathf.Sin(animTime) * 30f : 0f;
            legA.localRotation = Quaternion.Euler(0, 0, legSwing);
            legB.localRotation = Quaternion.Euler(0, 0, -legSwing);
            if (legC != null)
            {
                legC.localRotation = Quaternion.Euler(0, 0, -legSwing);
                legD.localRotation = Quaternion.Euler(0, 0, legSwing);
            }
            swing = Mathf.MoveTowards(swing, 0, dt * 5f);
            float armAngle = IsRanged ? 90f - swing * 15f : 30f + Mathf.Sin(swing * Mathf.PI) * 100f;
            if (Def.body == "quadruped")
                art.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(swing * Mathf.PI) * -12f * dir);
            else
                arm.localRotation = Quaternion.Euler(0, 0, armAngle);
        }

        protected override void Die()
        {
            state = State.Dead;
            BattleManager.Instance.Unregister(this);
            StartCoroutine(FallOver());
        }

        IEnumerator FallOver()
        {
            var renderers = GetComponentsInChildren<SpriteRenderer>();
            float t = 0;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                art.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, -85f * dir, Mathf.Clamp01(t * 3f)));
                foreach (var r in renderers) { var c = r.color; c.a = Mathf.Clamp01(1.4f - t * 1.75f); r.color = c; }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
