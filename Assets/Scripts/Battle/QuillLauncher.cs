using System.Collections.Generic;
using System.Linq;
using InklineSiege.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Battle
{
    /// The castle's manual cannon. Press and drag the left mouse button (pull back like a slingshot),
    /// see the arc, release to fire. Reloads every 1.5 s. Hits ground and air.
    public class QuillLauncher : MonoBehaviour
    {
        public Castle castle;
        public float reload = 1.5f;
        public float damage = 40f;
        public float splashRadius = 0.8f;
        public float power = 2.2f;      // world units/sec of launch speed per world unit dragged
        public float maxSpeed = 17f;
        public const float Gravity = -9.8f;

        float readyAt;
        bool aiming;
        Vector2 pressScreen;
        readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
        SpriteRenderer reloadBar;

        void Start()
        {
            for (int i = 0; i < 16; i++)
            {
                var d = Shapes.Add(transform, "AimDot", Shapes.Circle, new Color(0.1f, 0.1f, 0.1f, 0.7f), Vector2.zero, Vector2.one * 0.1f, 40);
                d.enabled = false;
                dots.Add(d);
            }
            transform.position = castle.LauncherPoint;
            Shapes.Add(transform, "Barrel", Shapes.Circle, new Color(0.15f, 0.15f, 0.15f), Vector2.zero, new Vector2(0.45f, 0.45f), 3);
            reloadBar = Shapes.Add(transform, "Reload", Shapes.Square, new Color(0.2f, 0.4f, 0.9f), new Vector2(0, -0.4f), new Vector2(0.6f, 0.06f), 4);
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            var mouse = Mouse.current;
            var cam = Camera.main;
            float left = Mathf.Clamp01((readyAt - Time.time) / reload);
            reloadBar.transform.localScale = new Vector3(0.6f * (1 - left), 0.06f, 1);
            if (bm == null || bm.IsOver || mouse == null || cam == null) { ShowDots(false); aiming = false; return; }

            Vector2 pos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && !BattleManager.PointerOverBar(pos))
            {
                aiming = true;
                pressScreen = pos;
            }
            if (!aiming) return;

            float unitsPerPixel = 2f * cam.orthographicSize / Screen.height;
            Vector2 v = (pressScreen - pos) * unitsPerPixel * power;
            if (v.magnitude > maxSpeed) v = v.normalized * maxSpeed;

            if (mouse.leftButton.isPressed)
            {
                ShowArc(v, Time.time >= readyAt);
            }
            else
            {
                aiming = false;
                ShowDots(false);
                if (Time.time >= readyAt && v.magnitude > 1.5f)
                {
                    readyAt = Time.time + reload;
                    LauncherShell.Fire(transform.position, v, damage, splashRadius);
                }
            }
        }

        void ShowArc(Vector2 v, bool ready)
        {
            Vector2 p = transform.position;
            for (int i = 0; i < dots.Count; i++)
            {
                float t = (i + 1) * 0.09f;
                dots[i].transform.position = p + v * t + 0.5f * Gravity * t * t * Vector2.up;
                dots[i].color = ready ? new Color(0.1f, 0.1f, 0.1f, 0.7f) : new Color(0.5f, 0.5f, 0.5f, 0.4f);
                dots[i].enabled = true;
            }
        }

        void ShowDots(bool on) { foreach (var d in dots) d.enabled = on; }
    }

    /// The Quill Launcher's shot: flies in an arc and splashes ink on the first enemy or the ground.
    public class LauncherShell : MonoBehaviour
    {
        Vector2 velocity;
        float damage, radius;

        public static void Fire(Vector3 from, Vector2 velocity, float damage, float radius)
        {
            var go = new GameObject("LauncherShell");
            go.transform.position = from;
            var s = go.AddComponent<LauncherShell>();
            s.velocity = velocity;
            s.damage = damage;
            s.radius = radius;
            Shapes.Add(go.transform, "Ink", Shapes.Circle, new Color(0.05f, 0.05f, 0.05f), Vector2.zero, new Vector2(0.26f, 0.26f), 35);
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            if (bm == null) { Destroy(gameObject); return; }
            velocity += Vector2.up * QuillLauncher.Gravity * Time.deltaTime;
            transform.position += (Vector3)(velocity * Time.deltaTime);

            bool hitEnemy = bm.Opponents(Team.Ink).Any(e => e != null && e.Alive &&
                            Mathf.Abs(e.X - transform.position.x) < e.halfWidth + 0.1f &&
                            transform.position.y < e.AimPoint.y + 0.6f && transform.position.y > bm.groundY);
            if (hitEnemy || transform.position.y <= bm.groundY || transform.position.x > bm.laneLength + 15f)
                Explode(bm);
        }

        void Explode(BattleManager bm)
        {
            foreach (var e in bm.Opponents(Team.Ink).ToArray())
            {
                if (e == null || !e.Alive) continue;
                float gap = Mathf.Abs(e.X - transform.position.x) - e.halfWidth;
                if (gap <= radius && transform.position.y < e.AimPoint.y + 1.5f)
                    e.TakeHit(damage, DamageType.Blast);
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
