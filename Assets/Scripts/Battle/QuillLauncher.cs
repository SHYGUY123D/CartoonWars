using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Battle
{
    /// The castle's tower cannon (Quill Launcher).
    /// - The aim line is always shown. Press and drag the left mouse (pull back like a slingshot) to change the aim;
    ///   the aim stays where you leave it.
    /// - Turn the tower ON/OFF with T or the button. While ON it fires by itself along the aim line, using ammo.
    /// - Ammo only recharges while the tower is OFF. When the ammo runs out the tower turns itself OFF
    ///   (so it starts recharging); turn it back ON whenever you like.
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
        bool aiming;
        Vector2 pressScreen, aimAtPress;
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
            aim = new Vector2(8f * Dir, 6f);
            Ammo = MaxAmmo;
            Shapes.Add(transform, "Barrel", Shapes.Circle, new Color(0.15f, 0.15f, 0.15f), Vector2.zero, new Vector2(0.45f, 0.45f), 3);
            Shapes.Add(transform, "AmmoBack", Shapes.Square, new Color(0, 0, 0, 0.5f), new Vector2(0, -0.45f), new Vector2(BarWidth + 0.06f, 0.14f), 4);
            ammoFill = Shapes.Add(transform, "AmmoFill", Shapes.Square, new Color(0.2f, 0.45f, 0.95f), new Vector2(0, -0.45f), new Vector2(BarWidth, 0.09f), 5);

            var bm = BattleManager.Instance;
            var other = castle.team == Team.Ink ? bm.EnemyCastle : bm.PlayerCastle;
            MaxX = castle.X + S.towerMaxRange * (other.X - castle.X);
            if (!playerControlled) ammoFill.color = new Color(0.75f, 0.25f, 0.55f);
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
            if (bm == null || bm.IsOver || !bm.Started) { ShowDots(false); aiming = false; return; }

            if (playerControlled)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.tKey.wasPressedThisFrame) Toggle();
                if (cam != null) HandleAimInput(cam);
            }

            // Recharge only while OFF.
            if (!IsOn && Ammo < MaxAmmo) Ammo = Mathf.Min(MaxAmmo, Ammo + Time.deltaTime / S.towerRechargeSeconds);
            if (Recharging && Ammo >= MaxAmmo) Recharging = false;

            bool canFire = IsOn && Ammo >= 1f;
            if (canFire && Time.time >= nextShot)
            {
                nextShot = Time.time + S.towerFireInterval;
                Ammo -= 1f;
                LauncherShell.Fire(transform.position, aim, S.towerDamage, S.towerSplashRadius, MaxX, castle.team);
                if (Ammo < 1f)   // empty: switch off and start recharging
                {
                    IsOn = false; Recharging = true;
                    if (playerControlled) bm.Log?.Tower(castle.team, "ran out of ammo - switched off to recharge");
                }
            }
            if (playerControlled) ShowArc(aim, canFire); else ShowDots(false);
        }

        void HandleAimInput(Camera cam)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 pos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && !BattleManager.PointerOverBar(pos))
            {
                aiming = true;
                pressScreen = pos;
                aimAtPress = aim;
            }
            if (!aiming) return;
            if (!mouse.leftButton.isPressed) { aiming = false; return; }

            float unitsPerPixel = 2f * cam.orthographicSize / Screen.height;
            Vector2 drag = (pressScreen - pos) * unitsPerPixel * power;
            // Small drags nudge the current aim; a long drag sets a brand new aim.
            Vector2 v = drag.magnitude > 1.5f ? drag : aimAtPress;
            if (v.magnitude > maxSpeed) v = v.normalized * maxSpeed;
            aim = ClampToRange(v);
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
            Color c = live ? new Color(0.1f, 0.1f, 0.1f, 0.75f) : new Color(0.45f, 0.45f, 0.45f, 0.35f);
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
            Shapes.Add(go.transform, "Ink", Shapes.Circle, new Color(0.05f, 0.05f, 0.05f), Vector2.zero, new Vector2(0.26f, 0.26f), 35);
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            if (bm == null) { Destroy(gameObject); return; }
            velocity += Vector2.up * QuillLauncher.Gravity * Time.deltaTime;
            transform.position += (Vector3)(velocity * Time.deltaTime);

            bool hitEnemy = bm.Opponents(team).Any(e => e != null && e.Alive &&
                            Mathf.Abs(e.X - transform.position.x) < e.halfWidth + 0.1f &&
                            transform.position.y < e.AimPoint.y + 0.6f && transform.position.y > bm.groundY);
            if (hitEnemy || transform.position.y <= bm.groundY || (transform.position.x - maxX) * Dir > 0)
                Explode(bm);
        }

        void Explode(BattleManager bm)
        {
            foreach (var e in bm.Opponents(team).ToArray())
            {
                if (e == null || !e.Alive) continue;
                float gap = Mathf.Abs(e.X - transform.position.x) - e.halfWidth;
                if (gap <= radius && transform.position.y < e.AimPoint.y + 1.5f)
                    e.ReceiveHit(new HitInfo { attacker = null, damage = damage, type = HitType.Blunt, force = HitForce.Heavy, direction = Dir });
            }
            Splat.At(new Vector3(transform.position.x, Mathf.Max(transform.position.y, bm.groundY + 0.1f), 0), radius);
            Destroy(gameObject);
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
