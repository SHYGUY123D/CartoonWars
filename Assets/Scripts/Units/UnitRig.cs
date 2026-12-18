using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Units
{
    /// The stick figure "skeleton": legs, torso (with head and both arms on it) and a weapon in the hand.
    /// Animations are done in code by posing these bones. Later tiers can reuse the same rig.
    /// Angles: an arm/leg at 0 hangs straight down, +90 points forward, 180 points up.
    public class UnitRig
    {
        struct Pose
        {
            public float lean, front, back, legA, legB, bob, reach;
            public static Pose Lerp(Pose a, Pose b, float t) => new Pose
            {
                lean = Mathf.Lerp(a.lean, b.lean, t), front = Mathf.Lerp(a.front, b.front, t), back = Mathf.Lerp(a.back, b.back, t),
                legA = Mathf.Lerp(a.legA, b.legA, t), legB = Mathf.Lerp(a.legB, b.legB, t),
                bob = Mathf.Lerp(a.bob, b.bob, t), reach = Mathf.Lerp(a.reach, b.reach, t),
            };
        }

        const float Line = 0.06f;
        public Transform Art { get; private set; }
        Transform torso, armFront, armBack, legA, legB, hand, weapon, badge;
        float height, walkPhase;
        int facing;
        bool doorWeapon;
        AttackStyle style;

        public Vector3 HandPosition => hand.position;

        /// Box around the weapon right now (world units). False if the weapon is gone.
        public bool WeaponBox(out Rect box)
        {
            box = default;
            if (weapon == null) return false;
            bool any = false;
            Bounds b = default;
            foreach (var r in weapon.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (any) box = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
            return any;
        }

        /// How far in front of the unit's center the weapon gets during the strike (world units).
        /// Measured by playing the strike pose by pose, so it follows the drawing and the animation.
        public float MeasureReach()
        {
            float x0 = Art.parent.position.x, best = 0f;
            for (int i = 0; i <= 20; i++)
            {
                PoseAttack(1, i / 20f);
                if (WeaponBox(out var b)) best = Mathf.Max(best, facing > 0 ? b.xMax - x0 : x0 - b.xMin);
            }
            PoseIdle();
            return best;
        }

        // Rest pose of each bone, so animation adds to whatever Andrew set in the character file.
        Vector3 armFrontPos, armBackPos, artPos, weaponPos;
        Quaternion torsoRot, armFrontRot, armBackRot, legARot, legBRot;

        public static UnitRig Build(Transform root, UnitDefinition def, Color body, int facing)
        {
            var r = new UnitRig { facing = facing, height = def.height, style = def.attackStyle, doorWeapon = def.weapon == WeaponKind.Door };
            if (def.look != null) r.BuildFromLook(root, def.look, body);
            else r.BuildInCode(root, def, body);
            r.Art.localScale = new Vector3(facing * def.height, def.height, 1);
            r.Remember();

            r.badge = new GameObject("LevelBadge").transform;
            r.badge.SetParent(root, false);
            r.PoseIdle();
            return r;
        }

        void BuildInCode(Transform root, UnitDefinition def, Color body)
        {
            Art = new GameObject("Art").transform;
            Art.SetParent(root, false);
            legA = Shapes.Limb(Art, "LegA", body, new Vector2(0, 0.37f), 0.38f, Line, 10);
            legB = Shapes.Limb(Art, "LegB", body, new Vector2(0, 0.37f), 0.38f, Line, 9);
            torso = new GameObject("Torso").transform;
            torso.SetParent(Art, false);
            torso.localPosition = new Vector3(0, 0.37f, 0);
            Shapes.Add(torso, "Body", Shapes.Square, body, new Vector2(0, 0.175f), new Vector2(Line, 0.35f), 10);
            Shapes.Add(torso, "Head", Shapes.Circle, body, new Vector2(0, 0.49f), new Vector2(0.26f, 0.26f), 10);
            armBack = Shapes.Limb(torso, "ArmBack", body, new Vector2(0, 0.33f), 0.3f, Line, 9);
            armFront = Shapes.Limb(torso, "ArmFront", body, new Vector2(0, 0.33f), 0.3f, Line, 11);
            hand = new GameObject("Hand").transform;
            hand.SetParent(armFront, false);
            hand.localPosition = new Vector3(0, -0.3f, 0);
            weapon = WeaponArt.Build(doorWeapon ? torso : hand, def.weapon);
        }

        /// Uses the character file (prefab). Bones are found by name, so keep those names when editing.
        void BuildFromLook(Transform root, GameObject look, Color body)
        {
            var go = Object.Instantiate(look, root, false);
            go.name = "Art";
            Art = go.transform;
            Art.localPosition = Vector3.zero;
            Art.localRotation = Quaternion.identity;
            foreach (var t in go.GetComponentsInChildren<TeamTint>(true))
            {
                var sr = t.GetComponent<SpriteRenderer>();
                var c = body; c.a = sr.color.a; sr.color = c;
            }
            legA = Bone("LegA"); legB = Bone("LegB"); torso = Bone("Torso");
            armBack = Bone("ArmBack"); armFront = Bone("ArmFront"); hand = Bone("Hand");
            weapon = Find(Art, "Weapon");
        }

        Transform Bone(string name)
        {
            var t = Find(Art, name);
            if (t != null) return t;
            Debug.LogWarning($"Character file '{Art.name}' has no part named '{name}' - its animation part is skipped.");
            t = new GameObject(name + " (missing)").transform;
            t.SetParent(Art, false);
            return t;
        }

        static Transform Find(Transform parent, string name)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void Remember()
        {
            artPos = Art.localPosition;
            torsoRot = torso.localRotation;
            armFrontPos = armFront.localPosition; armFrontRot = armFront.localRotation;
            armBackPos = armBack.localPosition; armBackRot = armBack.localRotation;
            legARot = legA.localRotation;
            legBRot = legB.localRotation;
            if (weapon != null) weaponPos = weapon.localPosition;
        }

        // ---------- Poses ----------

        Pose Idle()
        {
            switch (style)
            {
                case AttackStyle.SlingshotPull: return new Pose { front = 90, back = 60, legA = 8, legB = -8 };
                case AttackStyle.Thrust: return new Pose { front = 80, back = 70, legA = 10, legB = -10 };
                case AttackStyle.DoorShove: return new Pose { lean = 12, front = 70, back = 60, legA = 30, legB = -20, bob = -0.04f };
                case AttackStyle.DoubleJab: return new Pose { front = 55, back = 35, legA = 10, legB = -10 };
                default: return new Pose { front = 25, back = -15, legA = 8, legB = -8 };
            }
        }

        // Wind-up end pose and strike end pose for each attack style.
        void Keys(out Pose wind, out Pose hit)
        {
            Pose i = Idle();
            wind = i; hit = i;
            wind.legA = hit.legA = 18; wind.legB = hit.legB = -18;
            switch (style)
            {
                case AttackStyle.OverheadSwing:   // Club Guy: big overhead swing, heavy thud
                    wind.front = 205; wind.lean = -10;
                    hit.front = 75; hit.lean = 15;
                    break;
                case AttackStyle.HorizontalSlash: // Swordsman: quick horizontal slash
                    wind.front = -55; wind.lean = -6;
                    hit.front = 115; hit.lean = 8;
                    break;
                case AttackStyle.SlingshotPull:   // pull the band back, release
                    wind.back = -75; wind.lean = -4;
                    hit.back = 60; hit.lean = 3;
                    break;
                case AttackStyle.Thrust:          // Pitchfork: thrust forward and pull back
                    wind.reach = -0.12f; wind.lean = -6;
                    hit.reach = 0.2f; hit.lean = 10;
                    break;
                case AttackStyle.DoorShove:       // Door Guy: shove forward with the door
                    wind.reach = -0.08f; wind.lean = 2;
                    hit.reach = 0.16f; hit.lean = 24;
                    break;
                case AttackStyle.DoubleJab:       // Runner: quick double jab
                    wind.front = 35; wind.lean = -3;
                    hit.front = 105; hit.lean = 6;
                    break;
            }
        }

        public void PoseIdle() => Apply(Idle());

        public void PoseWalk(float dt, float moveSpeed)
        {
            walkPhase += dt * (4f + moveSpeed * 0.05f);
            var p = Idle();
            float s = Mathf.Sin(walkPhase);
            p.legA = s * 30f; p.legB = -s * 30f;
            if (style != AttackStyle.SlingshotPull && style != AttackStyle.Thrust && style != AttackStyle.DoorShove)
            { p.front += s * 15f; p.back -= s * 15f; }
            p.bob += Mathf.Abs(Mathf.Cos(walkPhase)) * (moveSpeed > 100f ? 0.06f : 0.025f);
            if (moveSpeed > 100f) p.lean += 10f;
            Apply(p);
        }

        /// phase 0 = wind-up, 1 = strike, 2 = recovery. p goes 0 -> 1 through the phase.
        public void PoseAttack(int phase, float p)
        {
            p = Mathf.Clamp01(p);
            Keys(out var wind, out var hit);
            Pose idle = Idle();
            if (phase == 0) Apply(Pose.Lerp(idle, wind, 1f - (1f - p) * (1f - p)));       // ease out
            else if (phase == 1)
            {
                if (style == AttackStyle.DoubleJab)
                {
                    float sub = (p * 2f) % 1f;                                            // two jabs
                    Apply(Pose.Lerp(wind, hit, Mathf.Sin(sub * Mathf.PI)));
                }
                else Apply(Pose.Lerp(wind, hit, p * p));                                   // speeds up into the hit
            }
            else Apply(Pose.Lerp(hit, idle, Mathf.Clamp01((p - 0.4f) / 0.6f)));         // hold, then return
        }

        public void PoseStagger(float time, bool shieldHit)
        {
            var p = Idle();
            if (shieldHit)
            {
                p.reach = Mathf.Sin(time * 70f) * 0.02f;   // the door shudders, he barely moves
            }
            else
            {
                p.lean -= 18; p.front = 125; p.back = 110; p.legA = 20; p.legB = -25;
            }
            Apply(p);
        }

        /// k goes 0 -> 1: collapses toward pushDir (+1 right, -1 left).
        public void PoseDeath(float k, int pushDir)
        {
            var p = Idle();
            p.front = Mathf.Lerp(p.front, 160, k); p.back = Mathf.Lerp(p.back, 140, k);
            p.legA = Mathf.Lerp(0, 25, k); p.legB = Mathf.Lerp(0, -10, k);
            p.lean = Mathf.Lerp(0, -20, k);
            Apply(p);
            Art.localRotation = Quaternion.Euler(0, 0, -pushDir * 85f * k);
        }

        /// Straight-down "rest" pose, used when saving a character file.
        public void PoseRest() => Apply(new Pose());

        void Apply(Pose p)
        {
            torso.localRotation = torsoRot * Quaternion.Euler(0, 0, -p.lean);
            armFront.localRotation = armFrontRot * Quaternion.Euler(0, 0, p.front);
            armFront.localPosition = armFrontPos + new Vector3(p.reach, 0, 0);
            armBack.localRotation = armBackRot * Quaternion.Euler(0, 0, p.back);
            armBack.localPosition = armBackPos + new Vector3(p.reach * 0.6f, 0, 0);
            legA.localRotation = legARot * Quaternion.Euler(0, 0, p.legA);
            legB.localRotation = legBRot * Quaternion.Euler(0, 0, p.legB);
            Art.localPosition = artPos + new Vector3(0, p.bob, 0);
            if (doorWeapon && weapon != null && weapon.parent == torso)
                weapon.localPosition = weaponPos + new Vector3(p.reach, 0, 0);
        }

        // ---------- Level-up look and death ----------

        public void SetLevel(int level, float sizeMult)
        {
            Art.localScale = new Vector3(facing * height * sizeMult, height * sizeMult, 1);
            for (int i = badge.childCount - 1; i >= 0; i--) Object.Destroy(badge.GetChild(i).gameObject);
            badge.localPosition = new Vector3(0, height * sizeMult * 1.32f, 0);
            for (int i = 0; i < level - 1; i++)
                Shapes.Add(badge, "Star", Shapes.Circle, new Color(1f, 0.8f, 0.1f), new Vector2((i - (level - 2) / 2f) * 0.12f, 0), Vector2.one * 0.1f, 22);
        }

        public void DropWeapon(int pushDir, float groundY)
        {
            if (weapon == null) return;
            WeaponDrop.Drop(weapon, pushDir, groundY);
            weapon = null;
        }

        public void SetAlpha(float a)
        {
            foreach (var r in Art.GetComponentsInChildren<SpriteRenderer>()) { var c = r.color; c.a = a; r.color = c; }
            foreach (var r in badge.GetComponentsInChildren<SpriteRenderer>()) { var c = r.color; c.a = a; r.color = c; }
        }
    }
}
