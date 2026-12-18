using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Units
{
    /// Draws each weapon from simple shapes. Weapons are where the detail goes (bodies stay plain).
    /// Most weapons extend from the hand along the arm (local -Y). The slingshot is drawn upright,
    /// and the door is held in front of the body.
    public static class WeaponArt
    {
        static readonly Color Wood = new Color(0.52f, 0.34f, 0.17f);
        static readonly Color DarkWood = new Color(0.36f, 0.22f, 0.1f);
        static readonly Color Steel = new Color(0.68f, 0.7f, 0.73f);
        static readonly Color Rust = new Color(0.72f, 0.33f, 0.1f);
        static readonly Color Paper = new Color(0.96f, 0.94f, 0.88f);
        static readonly Color Band = new Color(0.85f, 0.72f, 0.4f);
        public static readonly Color Pebble = new Color(0.45f, 0.45f, 0.45f);

        public static Transform Build(Transform parent, WeaponKind kind)
        {
            var w = new GameObject("Weapon").transform;
            w.SetParent(parent, false);
            switch (kind)
            {
                case WeaponKind.Club:
                    Part(w, Shapes.Square, Wood, 0, -0.17f, 0.065f, 0.34f);
                    Part(w, Shapes.Circle, DarkWood, 0.01f, -0.34f, 0.14f, 0.15f);
                    Part(w, Shapes.Circle, DarkWood, -0.03f, -0.26f, 0.09f, 0.09f);
                    Part(w, Shapes.Square, Wood, 0.06f, -0.2f, 0.022f, 0.11f, 40);      // twig
                    break;

                case WeaponKind.RustySword:
                    Part(w, Shapes.Square, DarkWood, 0, -0.02f, 0.045f, 0.09f);         // grip
                    Part(w, Shapes.Square, Steel, 0, -0.08f, 0.15f, 0.035f);            // guard
                    Part(w, Shapes.Square, Steel, 0, -0.25f, 0.065f, 0.32f);            // blade
                    Part(w, Shapes.Square, Paper, 0.03f, -0.2f, 0.025f, 0.025f, 45, 13); // chips
                    Part(w, Shapes.Square, Paper, -0.03f, -0.33f, 0.02f, 0.02f, 45, 13);
                    Part(w, Shapes.Circle, Rust, 0.008f, -0.15f, 0.028f, 0.028f, 0, 13); // rust spots
                    Part(w, Shapes.Circle, Rust, -0.012f, -0.29f, 0.022f, 0.022f, 0, 13);
                    break;

                case WeaponKind.Slingshot:
                    w.localRotation = Quaternion.Euler(0, 0, -90);                      // upright when the arm points forward
                    Part(w, Shapes.Square, Wood, 0, 0.05f, 0.04f, 0.12f);
                    Part(w, Shapes.Square, Wood, -0.04f, 0.15f, 0.03f, 0.12f, 20);
                    Part(w, Shapes.Square, Wood, 0.04f, 0.15f, 0.03f, 0.12f, -20);
                    Part(w, Shapes.Square, Band, 0, 0.2f, 0.12f, 0.015f, 0, 13);
                    Part(w, Shapes.Circle, Pebble, 0, 0.18f, 0.05f, 0.05f, 0, 13);
                    break;

                case WeaponKind.Pitchfork:
                    Part(w, Shapes.Square, Wood, 0, -0.1f, 0.04f, 0.9f);                // handle (held in the middle)
                    Part(w, Shapes.Square, Steel, 0, -0.56f, 0.2f, 0.028f);
                    Part(w, Shapes.Square, Steel, -0.085f, -0.66f, 0.022f, 0.2f, -9);   // three bent tines
                    Part(w, Shapes.Square, Steel, 0, -0.67f, 0.022f, 0.21f, 4);
                    Part(w, Shapes.Square, Steel, 0.085f, -0.65f, 0.022f, 0.18f, 13);
                    break;

                case WeaponKind.Door:
                    w.localPosition = new Vector3(0.24f, 0.01f, 0);
                    for (int i = 0; i < 3; i++)
                        Part(w, Shapes.Square, i == 1 ? DarkWood : Wood, -0.075f + i * 0.075f, 0, 0.072f, 0.72f, 0, 12);
                    Part(w, Shapes.Square, DarkWood, 0, 0.2f, 0.24f, 0.045f, 0, 13);
                    Part(w, Shapes.Square, DarkWood, 0, -0.2f, 0.24f, 0.045f, 0, 13);
                    Part(w, Shapes.Circle, Steel, -0.07f, 0.02f, 0.045f, 0.045f, 0, 14);  // handle
                    Part(w, Shapes.Square, new Color(0.25f, 0.25f, 0.25f), 0.11f, 0.27f, 0.04f, 0.06f, 0, 14); // the one hinge left
                    break;

                case WeaponKind.Stick:
                    Part(w, Shapes.Square, Wood, 0, -0.12f, 0.03f, 0.25f);
                    Part(w, Shapes.Square, Wood, 0.015f, -0.32f, 0.03f, 0.18f, 8);
                    break;
            }
            return w;
        }

        static void Part(Transform parent, Sprite s, Color c, float x, float y, float w, float h, float angle = 0, int order = 12)
            => Shapes.Add(parent, "Part", s, c, new Vector2(x, y), new Vector2(w, h), order, angle);
    }

    /// A weapon that fell out of a dead unit's hand: tumbles, bounces on the ground, fades.
    public class WeaponDrop : MonoBehaviour
    {
        Vector2 v;
        float spin, groundY, t;
        SpriteRenderer[] parts;

        public static void Drop(Transform weapon, int pushDir, float groundY)
        {
            weapon.SetParent(null, true);
            var d = weapon.gameObject.AddComponent<WeaponDrop>();
            d.v = new Vector2(pushDir * Random.Range(1f, 2.5f), Random.Range(2f, 4f));
            d.spin = Random.Range(-500f, 500f);
            d.groundY = groundY;
            d.parts = weapon.GetComponentsInChildren<SpriteRenderer>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            v.y -= 12f * dt;
            transform.position += (Vector3)(v * dt);
            transform.Rotate(0, 0, spin * dt);
            if (transform.position.y < groundY + 0.05f && v.y < 0)
            {
                transform.position = new Vector3(transform.position.x, groundY + 0.05f, 0);
                v = new Vector2(v.x * 0.5f, -v.y * 0.4f);
                spin *= 0.5f;
                if (v.y < 0.4f) { v = Vector2.zero; spin = 0; }
            }
            if (t > 2f)
            {
                float a = Mathf.Clamp01(1f - (t - 2f) / 0.8f);
                foreach (var p in parts) { var c = p.color; c.a = a; p.color = c; }
                if (a <= 0) Destroy(gameObject);
            }
        }
    }
}
