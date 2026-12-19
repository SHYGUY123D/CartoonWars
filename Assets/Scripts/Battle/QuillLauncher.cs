using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Battle
{
    /// The castle's tower (Quill Launcher). It throws big spear-arrows.
    /// - Player: Up/Down arrows (or W/S, or the on-screen arrow buttons) move the aim farther/closer.
    ///   HOLD the big FIRE button (or Space) to shoot along the aim line, using ammo.
    /// - Ammo only recharges while you are not firing. Empty = it stops until it has ammo again.
    /// - The bot turns it on/off and aims with AimAt (same rules, same ammo).
    /// - Shots can never land farther than maxRangeFraction (75%) of the way from your castle to the enemy castle.
    public class QuillLauncher : MonoBehaviour
    {
        public Castle castle;
        [Tooltip("On = you aim and toggle it. Off = a bot controls it.")]
        public bool playerControlled = true;
        int Dir => castle.team == Team.Ink ? 1 : -1;
        public float power = 2.2f;          // launch speed per Unity unit dragged
        public float maxSpeed = 17f;
        public const float Gravity = -9.8f;

        // Numbers come from the Battle Settings file, read live so edits in play mode work right away.
        static BattleSettings S => BattleManager.Instance.Settings;
        public int MaxAmmo => S.towerMaxAmmo;

        public bool IsOn { get; private set; } = false;   // starts OFF; press T (or the button) to turn it on
        public float Ammo { get; private set; }
        public bool Recharging { get; private set; }
        public float MaxX { get; private set; }

        Vector2 aim;   // launch velocity
        float nextShot;

        // Player aim: where the shot lands (x). Moved by Up/Down.
        public float AimX { get; private set; }
        public float MinX => castle.X + Dir * 2f;
        /// Set by the battle screen each frame: FIRE button held, arrow buttons (+1 farther, -1 closer).
        [System.NonSerialized] public bool hudFire;
        [System.NonSerialized] public int hudAim;
        int shotsThisVolley;
        readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
        SpriteRenderer ammoFill;
        const float BarWidth = 0.8f;

        void Start()
        {
            for (int i = 0; i < 60; i++)
            {
                var d = Shapes.Add(transform, "AimDot", Shapes.Circle, Color.black, Vector2.zero, Vector2.one * 0.09f, 40);
                d.enabled = false;
                dots.Add(d);
            }
            transform.position = castle.LauncherPoint;
            Ammo = MaxAmmo;
            Shapes.Add(transform, "Barrel", Shapes.Circle, new Color(0.15f, 0.15f, 0.15f), Vector2.zero, new Vector2(0.45f, 0.45f), 3);
            Shapes.Add(transform, "AmmoBack", Shapes.Square, new Color(0, 0, 0, 0.5f), new Vector2(0, -0.45f), new Vector2(BarWidth + 0.06f, 0.14f), 4);
            ammoFill = Shapes.Add(transform, "AmmoFill", Shapes.Square, new Color(0.2f, 0.45f, 0.95f), new Vector2(0, -0.45f), new Vector2(BarWidth, 0.09f), 5);

            var bm = BattleManager.Instance;
            var other = castle.team == Team.Ink ? bm.EnemyCastle : bm.PlayerCastle;
            MaxX = castle.X + S.towerMaxRange * (other.X - castle.X);
            if (!playerControlled) ammoFill.color = new Color(0.75f, 0.25f, 0.55f);
            AimX = Mathf.Lerp(MinX, MaxX, 0.5f);
            AimAt(AimX, 0f);
            // Dashed marker on the ground showing your tower's farthest reach.
            if (playerControlled)
            for (int i = 0; i < 6; i++)
                Shapes.Add(bm.transform, "TowerRangeMark", Shapes.Square, new Color(0.2f, 0.45f, 0.95f, 0.45f),
                           new Vector2(MaxX, bm.groundY + 0.15f + i * 0.3f), new Vector2(0.05f, 0.16f), -4);
        }

        public void Toggle()
        {
            IsOn = !IsOn; Recharging = false;
            if (playerControlled) BattleManager.Instance?.Log?.Tower(castle.team, IsOn ? $"turned ON (ammo {Ammo:0})" : $"turned OFF (ammo {Ammo:0})");
        }

        /// For the bot: switch on or off.
        public void SetOn(bool on) { if (on != IsOn) Toggle(); }

        /// For the bot: aim so the shot lands near x (error = how far off it may be, in Unity units).
        public void AimAt(float x, float error)
        {
            x += Random.Range(-error, error);
            float ang = 55f * Mathf.Deg2Rad;
            var dirV = new Vector2(Dir * Mathf.Cos(ang), Mathf.Sin(ang));
            float lo = 0.5f, hi = maxSpeed;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) / 2f;
                if ((LandingX(dirV * mid) - x) * Dir < 0) lo = mid; else hi = mid;
            }
            aim = ClampToRange(dirV * lo);
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            var cam = Camera.main;
            UpdateAmmoBar();
            if (bm == null || bm.IsOver || !bm.Started) { ShowDots(false); hudFire = false; hudAim = 0; return; }

            if (playerControlled) PlayerInput(bm);

            // Recharge only while OFF.
            if (!IsOn && Ammo < MaxAmmo) Ammo = Mathf.Min(MaxAmmo, Ammo + Time.deltaTime / S.towerRechargeSeconds);
            if (Recharging && Ammo >= MaxAmmo) Recharging = false;

            bool canFire = IsOn && Ammo >= 1f;
            if (canFire && Time.time >= nextShot)
            {
                nextShot = Time.time + S.towerFireInterval;
                Ammo -= 1f;
                LauncherShell.Fire(transform.position, aim, S.towerDamage, S.towerSplashRadius, MaxX, castle.team);
                shotsThisVolley++;
                if (Ammo < 1f)   // empty: switch off and start recharging
                {
                    IsOn = false; Recharging = true;
                    if (playerControlled) bm.Log?.Tower(castle.team, $"fired {shotsThisVolley + 1} spears, ran out of ammo");
                    shotsThisVolley = -1;
                }
            }
            if (playerControlled) ShowArc(aim, canFire); else ShowDots(false);
        }

        void PlayerInput(BattleManager bm)
        {
            var kb = Keyboard.current;
            int step = hudAim;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) step = 1;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) step = -1;
            }
            if (step != 0)
            {
                float speed = Mathf.Abs(MaxX - MinX) / S.towerAimSweepSeconds;
                float lo = Mathf.Min(MinX, MaxX), hi = Mathf.Max(MinX, MaxX);
                AimX = Mathf.Clamp(AimX + step * Dir * speed * Time.unscaledDeltaTime, lo, hi);
                AimAt(AimX, 0f);
            }

            bool fire = hudFire || (kb != null && kb.spaceKey.isPressed);
            if (fire && Ammo < 1f) fire = false;
            if (fire != IsOn)
            {
                if (fire) { IsOn = true; Recharging = false; shotsThisVolley = 0; }
                else
                {
                    IsOn = false;
                    if (shotsThisVolley > 0) bm.Log?.Tower(castle.team, $"fired {shotsThisVolley} spears (ammo left {Ammo:0})");
                    shotsThisVolley = 0;
                }
            }
            hudFire = false; hudAim = 0;   // the battle screen sets them again next frame
        }

        /// Where a shot fired with velocity v would hit the ground.
        float LandingX(Vector2 v)
        {
            var bm = BattleManager.Instance;
            Vector2 p = transform.position;
            float h = p.y - bm.groundY;
            float t = (v.y + Mathf.Sqrt(v.y * v.y + 2f * -Gravity * h)) / -Gravity;
            return p.x + v.x * t;
        }

        /// Shrinks the launch speed (same angle) until the shot lands inside the tower's range.
        Vector2 ClampToRange(Vector2 v)
        {
            if ((LandingX(v) - MaxX) * Dir <= 0) return v;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 20; i++)
            {
                float mid = (lo + hi) / 2f;
                if ((LandingX(v * mid) - MaxX) * Dir <= 0) lo = mid; else hi = mid;
            }
            return v * lo;
        }

        void ShowArc(Vector2 v, bool live)
        {
            var bm = BattleManager.Instance;
            Vector2 p = transform.position;
            Color c = live ? new Color(1f, 0.92f, 0.6f, 0.9f) : new Color(1f, 0.95f, 0.85f, 0.45f);   // light dots: the hell sky is dark
            bool done = false;
            for (int i = 0; i < dots.Count; i++)
            {
                float t = (i + 1) * 0.07f;
                Vector2 q = p + v * t + 0.5f * Gravity * t * t * Vector2.up;
                if (done || q.y < bm.groundY) { done = true; dots[i].enabled = false; continue; }
                dots[i].transform.position = q;
                dots[i].color = c;
                dots[i].enabled = true;
            }
        }

        void UpdateAmmoBar()
        {
            float f = Mathf.Clamp01(Ammo / MaxAmmo);
            ammoFill.transform.localScale = new Vector3(BarWidth * f, 0.09f, 1);
            ammoFill.transform.localPosition = new Vector3(-BarWidth * (1 - f) / 2f, -0.45f, 0);
            ammoFill.color = IsOn ? new Color(0.2f, 0.45f, 0.95f) : new Color(0.95f, 0.55f, 0.15f);   // blue = firing, orange = charging
        }

        void ShowDots(bool on) { foreach (var d in dots) d.enabled = on; }
    }

    /// The Quill Launcher's shot: flies in an arc and splashes ink on the first enemy or the ground.
    public class LauncherShell : MonoBehaviour
    {
        Vector2 velocity;
        float damage, radius, maxX;
        Team team;
        int Dir => team == Team.Ink ? 1 : -1;

        public static void Fire(Vector3 from, Vector2 velocity, float damage, float radius, float maxX, Team team)
        {
            var go = new GameObject("LauncherShell");
            go.transform.position = from;
            var s = go.AddComponent<LauncherShell>();
            s.velocity = velocity;
            s.damage = damage;
            s.radius = radius;
            s.maxX = maxX;
            s.team = team;
            // A big spear-arrow: wooden shaft, iron tip, team-colored feathers. It points where it flies.
            var bm = BattleManager.Instance;
            Color feathers = bm != null && bm.Settings != null
                ? (team == Team.Ink ? new Color(0.2f, 0.45f, 0.95f) : bm.Settings.smudgeBodyColor) : Color.grey;
            var shaft = new Color(0.45f, 0.3f, 0.15f);
            var tip = new Color(0.2f, 0.2f, 0.22f);
            Shapes.Add(go.transform, "Shaft", Shapes.Square, shaft, Vector2.zero, new Vector2(1.4f, 0.08f), 35);
            // Arrowhead: a small diamond plus two swept-back barbs.
            var head = Shapes.Add(go.transform, "Tip", Shapes.Square, tip, new Vector2(0.7f, 0f), new Vector2(0.13f, 0.13f), 36);
            head.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            var b1 = Shapes.Add(go.transform, "Barb", Shapes.Square, tip, new Vector2(0.67f, 0.06f), new Vector2(0.26f, 0.07f), 36);
            b1.transform.localRotation = Quaternion.Euler(0, 0, -35f);
            var b2 = Shapes.Add(go.transform, "Barb", Shapes.Square, tip, new Vector2(0.67f, -0.06f), new Vector2(0.26f, 0.07f), 36);
            b2.transform.localRotation = Quaternion.Euler(0, 0, 35f);
            var f1 = Shapes.Add(go.transform, "Feather", Shapes.Square, feathers, new Vector2(-0.6f, 0.07f), new Vector2(0.28f, 0.07f), 34);
            f1.transform.localRotation = Quaternion.Euler(0, 0, 25f);
            var f2 = Shapes.Add(go.transform, "Feather", Shapes.Square, feathers, new Vector2(-0.6f, -0.07f), new Vector2(0.28f, 0.07f), 34);
            f2.transform.localRotation = Quaternion.Euler(0, 0, -25f);
            s.Point();
        }

        void Point() => transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);

        void Update()
        {
            var bm = BattleManager.Instance;
            if (bm == null) { Destroy(gameObject); return; }
            velocity += Vector2.up * QuillLauncher.Gravity * Time.deltaTime;
            transform.position += (Vector3)(velocity * Time.deltaTime);
            Point();

            bool hitEnemy = bm.Opponents(team).Any(e => e != null && e.Alive &&
                            Mathf.Abs(e.X - transform.position.x) < e.halfWidth + 0.1f &&
                            transform.position.y < e.AimPoint.y + 0.6f && transform.position.y > bm.groundY);
            if (hitEnemy || transform.position.y <= bm.groundY || (transform.position.x - maxX) * Dir > 0)
                Explode(bm, !hitEnemy && transform.position.y <= bm.groundY);
        }

        void Explode(BattleManager bm, bool landed)
        {
            foreach (var e in bm.Opponents(team).ToArray())
            {
                if (e == null || !e.Alive) continue;
                float gap = Mathf.Abs(e.X - transform.position.x) - e.halfWidth;
                if (gap <= radius && transform.position.y < e.AimPoint.y + 1.5f)
                    e.ReceiveHit(new HitInfo { attacker = null, damage = damage, type = HitType.Spear, force = HitForce.Light, direction = Dir });
            }
            Splat.At(new Vector3(transform.position.x, Mathf.Max(transform.position.y, bm.groundY + 0.1f), 0), radius * 0.6f);
            if (!landed) { Destroy(gameObject); return; }
            // Missed everyone: leave the spear stuck in the ground (tip just under it) for a moment, then fade it out.
            Vector3 fwd = transform.right;
            var p = transform.position;
            transform.position = new Vector3(p.x, bm.groundY, p.z) - fwd * 0.6f;
            gameObject.AddComponent<StuckSpear>();
            Destroy(this);
        }
    }

    /// A spent spear sticking out of the ground: stays a moment, then fades away.
    public class StuckSpear : MonoBehaviour
    {
        float t;
        SpriteRenderer[] parts;
        Color[] start;
        void Start() { parts = GetComponentsInChildren<SpriteRenderer>(); start = parts.Select(r => r.color).ToArray(); }
        void Update()
        {
            t += Time.deltaTime;
            float a = Mathf.Clamp01(1.5f - t);   // 0.5 s solid, then a 1 s fade
            for (int i = 0; i < parts.Length; i++) { var c = start[i]; c.a *= a; parts[i].color = c; }
            if (t >= 1.5f) Destroy(gameObject);
        }
    }

    /// A quick ink-splat puff that grows and fades.
    public class Splat : MonoBehaviour
    {
        float t;
        float size;
        SpriteRenderer sr;

        public static void At(Vector3 pos, float radius)
        {
            var go = new GameObject("Splat");
            go.transform.position = pos;
            var s = go.AddComponent<Splat>();
            s.size = radius * 2f;
            s.sr = Shapes.Add(go.transform, "Ink", Shapes.Circle, new Color(0.05f, 0.05f, 0.05f, 0.8f), Vector2.zero, Vector2.one * 0.2f, 36);
        }

        void Update()
        {
            t += Time.deltaTime / 0.35f;
            sr.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, size, t);
            sr.color = new Color(0.05f, 0.05f, 0.05f, Mathf.Lerp(0.8f, 0f, t));
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
