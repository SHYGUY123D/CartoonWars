using System;
using System.Collections;
using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Effects;
using UnityEngine;

namespace InklineSiege.Units
{
    /// One generic unit for every unit type. Its numbers come from a UnitDefinition file.
    /// State machine: Walk/Idle -> Windup -> Strike (damage lands here) -> Recovery -> Walk.
    /// Hit reactions (stagger, knockback, interrupts, hit-stop) can cut in at any time; Dead ends it.
    public class Unit : Combatant
    {
        public const float PxToUnits = 0.01f;
        public enum State { Walk, Idle, Windup, Strike, Recovery, Dead }

        /// Fired whenever any unit levels up (unit, new level). Hook for evolutions later.
        public static event Action<Unit, int> LevelUp;
        static int nextId = 1;

        public UnitDefinition Def { get; private set; }
        public int Id { get; private set; }
        public int Level { get; private set; } = 1;
        public float Xp { get; private set; }
        public DamageLedger Ledger { get; } = new DamageLedger();
        public int Facing { get; private set; }     // +1 faces right, -1 faces left
        public State Current { get; private set; }
        public Combatant Target { get; private set; }

        public string Label => $"{Def.displayName} #{Id}";
        public int NextLevelXp => Level - 1 < Def.xpThresholds.Length ? Def.xpThresholds[Level - 1] : -1;
        public float Damage => Def.damage * StatMult;
        float StatMult => Mathf.Pow(Def.levelStatMultiplier, Level - 1);
        float SizeMult => 1f + (Level - 1) * 0.07f;
        public bool IsRanged => Def.range * PxToUnits > 1.2f;
        public override Vector3 AimPoint => transform.position + Vector3.up * (Def.height * 0.55f * SizeMult);
        public override Rect Hurtbox => new Rect(X - halfWidth, transform.position.y, halfWidth * 2f, Def.height * SizeMult);
        /// How far the weapon really gets in front of this unit (measured from the drawing + strike animation).
        public float Reach { get; private set; }
        /// Melee units stop where their weapon can actually touch the enemy, even if Range is set longer.
        float StopGap => IsRanged ? Def.range * PxToUnits : Mathf.Max(0f, Mathf.Min(Def.range * PxToUnits, Reach - halfWidth - 0.04f));
        public bool WeaponBox(out Rect box) => rig.WeaponBox(out box);

        float stateTime, nextAttackAt, stagger, freeze, kbVel, kbDecel, shieldShudder;
        int hitsDone;
        UnitRig rig;
        Transform hpRoot, hpFill;

        public static Unit Spawn(UnitDefinition def, Team team, Vector3 position, Color bodyColor)
        {
            var go = new GameObject($"{team}_{def.displayName}");
            go.transform.position = position;
            var u = go.AddComponent<Unit>();
            u.Init(def, team, bodyColor);
            return u;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { nextId = 1; LevelUp = null; }

        void Init(UnitDefinition def, Team side, Color bodyColor)
        {
            Def = def;
            team = side;
            Facing = side == Team.Ink ? 1 : -1;
            Id = nextId++;
            maxHp = hp = def.hp;
            halfWidth = 0.2f * def.height;
            rig = UnitRig.Build(transform, def, bodyColor, Facing);
            Reach = rig.MeasureReach();

            hpRoot = new GameObject("HpBar").transform;
            hpRoot.SetParent(transform, false);
            Shapes.Add(hpRoot, "Back", Shapes.Square, new Color(0, 0, 0, 0.5f), Vector2.zero, new Vector2(0.5f, 0.07f), 20);
            hpFill = Shapes.Add(hpRoot, "Fill", Shapes.Square, side == Team.Ink ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.95f, 0.3f, 0.3f),
                                Vector2.zero, new Vector2(0.48f, 0.045f), 21).transform;
            Current = State.Walk;
            BattleManager.Instance.Register(this);
        }

        // ---------- Every frame ----------

        void Update()
        {
            if (Current == State.Dead) return;
            var bm = BattleManager.Instance;
            if (bm == null) return;
            float dt = Time.deltaTime;
            UpdateHpBar();
            if (bm.IsOver) { rig.PoseIdle(); return; }

            if (freeze > 0) { freeze -= dt; return; }        // hit-stop
            if (kbVel != 0)
            {
                transform.position += Vector3.right * (kbVel * dt);
                kbVel = Mathf.MoveTowards(kbVel, 0, kbDecel * dt);
            }
            KeepOnLane(bm);
            if (shieldShudder > 0) shieldShudder -= dt;
            if (stagger > 0) { stagger -= dt; rig.PoseStagger(Time.time, shieldShudder > 0); return; }

            stateTime += dt;
            switch (Current)
            {
                case State.Walk:
                case State.Idle:
                    Target = FindTarget(bm);
                    if (Target != null)
                    {
                        if (Time.time >= nextAttackAt) Enter(State.Windup);
                        else { Current = State.Idle; rig.PoseIdle(); }
                    }
                    else
                    {
                        Current = State.Walk;
                        transform.position += Vector3.right * (Facing * Def.moveSpeed * PxToUnits * dt);
                        rig.PoseWalk(dt, Def.moveSpeed);
                    }
                    break;

                case State.Windup:
                    rig.PoseAttack(0, stateTime / Def.windup);
                    if (stateTime >= Def.windup) Enter(State.Strike);
                    break;

                case State.Strike:
                    float p = Mathf.Clamp01(stateTime / Def.strike);
                    rig.PoseAttack(1, p);
                    if (IsRanged)
                    {
                        // Ranged: the pebble is let go at the end of the pull; it flies and hits for real.
                        while (Current == State.Strike && hitsDone < Def.hitsPerAttack && p >= (hitsDone + 1f) / Def.hitsPerAttack)
                        {
                            hitsDone++;
                            Release();
                        }
                    }
                    else if (hitsDone < Def.hitsPerAttack && p >= (float)hitsDone / Def.hitsPerAttack)
                    {
                        // Melee: damage lands the moment the weapon box touches an enemy body (one hit per jab).
                        var victim = WeaponContact(bm);
                        if (victim != null) { hitsDone++; Impact(victim); }
                    }
                    if (Current == State.Strike && stateTime >= Def.strike) Enter(State.Recovery);
                    break;

                case State.Recovery:
                    rig.PoseAttack(2, stateTime / Def.recovery);
                    if (stateTime >= Def.recovery) Enter(State.Walk);
                    break;
            }
        }

        void Enter(State s)
        {
            Current = s;
            stateTime = 0;
            if (s == State.Windup)
            {
                nextAttackAt = Time.time + Def.attackInterval;
                hitsDone = 0;
            }
        }

        void KeepOnLane(BattleManager bm)
        {
            float min = bm.PlayerCastle.X + Castle.Width / 2f + halfWidth;
            float max = bm.EnemyCastle.X - Castle.Width / 2f - halfWidth;
            var pos = transform.position;
            if (pos.x < min || pos.x > max) transform.position = new Vector3(Mathf.Clamp(pos.x, min, max), pos.y, 0);
        }

        void UpdateHpBar()
        {
            float f = Mathf.Clamp01(hp / maxHp);
            hpRoot.localPosition = new Vector3(0, Def.height * SizeMult * 1.15f, 0);
            hpFill.localScale = new Vector3(0.48f * f, 0.045f, 1);
            hpFill.localPosition = new Vector3(-0.24f * (1 - f), 0, 0);
        }

        /// The closest living enemy in front of this unit that is inside attack range (castle included).
        Combatant FindTarget(BattleManager bm)
        {
            float range = StopGap;
            Combatant best = null;
            float bestGap = float.MaxValue;
            foreach (var e in bm.Opponents(team))
            {
                if (e == null || !e.Alive) continue;
                float ahead = (e.X - X) * Facing;
                if (ahead < -(e.halfWidth + halfWidth)) continue;   // already behind us
                float gap = ahead - e.halfWidth - halfWidth;
                if (gap <= range && gap < bestGap) { best = e; bestGap = gap; }
            }
            return best;
        }

        // ---------- Dealing hits ----------

        void Release()
        {
            var t = Target;
            if (t == null || !t.Alive) return;                                   // target already gone
            float gap = Mathf.Abs(t.X - X) - t.halfWidth - halfWidth;
            if (gap > Def.range * PxToUnits + 0.3f) return;                      // out of range now
            Pebble.Fire(rig.HandPosition, t, new HitInfo { attacker = this, damage = Damage, type = Def.hitType, force = Def.force, direction = Facing }, team);
        }

        /// The enemy whose body the weapon is touching right now (the target first), or null.
        Combatant WeaponContact(BattleManager bm)
        {
            if (!rig.WeaponBox(out var wb)) return null;
            if (Target != null && Target.Alive && wb.Overlaps(Target.Hurtbox)) return Target;
            Combatant best = null;
            float bestDist = float.MaxValue;
            foreach (var e in bm.Opponents(team))
            {
                if (e == null || !e.Alive || !wb.Overlaps(e.Hurtbox)) continue;
                float d = Mathf.Abs(e.X - X);
                if (d < bestDist) { best = e; bestDist = d; }
            }
            return best;
        }

        void Impact(Combatant t)
        {
            var hit = new HitInfo { attacker = this, damage = Damage, type = Def.hitType, force = Def.force, direction = Facing };
            // Weapon clash: the other unit is mid-swing at us and the two weapons are touching -> clang, both recoil, no damage.
            // (Door shoves never clang: a door is pushed, not swung.)
            if (t is Unit u && u.Current == State.Strike && u.Target == this && !u.IsRanged
                && Def.hitType != HitType.Shove && u.Def.hitType != HitType.Shove
                && rig.WeaponBox(out var mine) && u.WeaponBox(out var theirs) && mine.Overlaps(theirs))
            {
                Vector3 mid = (AimPoint + u.AimPoint) / 2f;
                Fx.Spark(mid, new Color(1f, 0.85f, 0.2f), 10, 4f);
                Fx.Text("CLANG!", mid + Vector3.up * 0.4f, new Color(0.9f, 0.6f, 0.05f), 22);
                Recoil();
                u.Recoil();
                return;
            }
            t.ReceiveHit(hit);
            // Spark where the weapon touched the body.
            var hb = t.Hurtbox;
            Vector3 at = rig.WeaponBox(out var wb2)
                ? new Vector3(Mathf.Clamp(wb2.center.x, hb.xMin, hb.xMax), Mathf.Clamp(wb2.center.y, hb.yMin, hb.yMax), 0)
                : new Vector3(t.X - Facing * t.halfWidth, AimPoint.y, 0);
            if (Def.force == HitForce.Heavy) { Fx.Spark(at, new Color(1f, 0.9f, 0.6f), 7, 3.5f); Fx.Dust(new Vector3(at.x, transform.position.y, 0)); }
            else Fx.Spark(at, new Color(1f, 0.95f, 0.8f), 4, 2.5f);
        }

        void Recoil()
        {
            Enter(State.Recovery);
            Push(-Facing, 0.25f);
            Freeze(0.05f);
        }

        /// Slide distance (Unity units) in direction dir over 0.2 s, slowing down.
        void Push(int dir, float distance)
        {
            const float T = 0.2f;
            kbVel = dir * 2f * distance / T;
            kbDecel = Mathf.Abs(kbVel) / T;
        }

        public void Freeze(float seconds) => freeze = Mathf.Max(freeze, seconds);

        // ---------- Taking hits ----------

        public bool ShieldFaces(int hitDirection) => Def.frontShield && hitDirection == -Facing;

        public override float ReceiveHit(HitInfo hit)
        {
            if (!Alive) return 0;
            var bm = BattleManager.Instance;
            bool shield = ShieldFaces(hit.direction);

            float dmg = hit.damage;
            if (shield && hit.type == HitType.Projectile) dmg *= Def.shieldProjectileDamage;
            dmg = Mathf.Min(dmg, hp);            // no overkill in the XP ledger
            Ledger.Record(hit.attacker, dmg);
            hp -= dmg;
            if (bm != null) bm.Log?.Damaged(this, hit.attacker, dmg);

            var rule = bm != null && bm.Reactions != null ? bm.Reactions.Find(hit.type, hit.force) : HitReactionTable.Default;
            float kb = rule.knockback * PxToUnits, st = rule.stagger;
            if (Def.role == UnitRole.Tank && bm != null && bm.Settings != null) kb *= bm.Settings.tankKnockback;   // tanks stand their ground
            if (shield) { kb *= Def.shieldKnockback; st *= 0.3f; shieldShudder = 0.25f; }

            if (Current == State.Windup && rule.interruptsWindup && !shield)
            {
                Enter(State.Walk);   // heavy hit cancels the wind-up: start over
                Fx.Text("interrupted", AimPoint + Vector3.up * 0.5f, new Color(0.4f, 0.4f, 0.4f), 13);
            }
            if (Current != State.Strike) stagger = Mathf.Max(stagger, st);   // a swing already in motion still lands
            if (kb > 0) Push(hit.direction, kb);
            Freeze(rule.hitStop);
            if (hit.attacker != null) hit.attacker.Freeze(rule.hitStop);

            if (hp <= 0) { hp = 0; if (bm != null) bm.Log?.Killed(this, hit.attacker); Die(hit.direction); }
            return dmg;
        }

        // ---------- XP and levels ----------

        public void GainXp(float amount)
        {
            if (!Alive || amount <= 0) return;
            Xp += amount;
            Fx.Text($"+{amount:0.#} xp", AimPoint + Vector3.up * 0.55f, new Color(0.2f, 0.45f, 0.95f), 13);
            while (Level - 1 < Def.xpThresholds.Length && Xp >= Def.xpThresholds[Level - 1])
            {
                float oldMax = maxHp;
                Level++;
                maxHp = Def.hp * StatMult;
                hp *= maxHp / oldMax;
                rig.SetLevel(Level, SizeMult);
                Reach = rig.MeasureReach();   // bigger body, longer reach
                Fx.Spark(AimPoint + Vector3.up * 0.4f, new Color(1f, 0.8f, 0.1f), 12, 3f);
                Fx.Text($"LEVEL {Level}!", AimPoint + Vector3.up * 0.8f, new Color(0.95f, 0.65f, 0.05f), 22);
                LevelUp?.Invoke(this, Level);
            }
        }

        // ---------- Death ----------

        void Die(int pushDir)
        {
            Current = State.Dead;
            var bm = BattleManager.Instance;
            bm.Unregister(this);
            Ledger.PayOut(Def.XpValue);
            rig.DropWeapon(pushDir, bm.groundY);
            hpRoot.gameObject.SetActive(false);
            StartCoroutine(Collapse(pushDir));
        }

        IEnumerator Collapse(int pushDir)
        {
            float t = 0;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                rig.PoseDeath(Mathf.Clamp01(t / 0.45f), pushDir);
                if (t > 0.6f) rig.SetAlpha(Mathf.Clamp01(1f - (t - 0.6f) / 0.6f));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
