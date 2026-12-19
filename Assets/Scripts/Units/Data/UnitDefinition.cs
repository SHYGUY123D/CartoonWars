using UnityEngine;

namespace InklineSiege.Units
{
    /// One unit type (Club Guy, Rusty Swordsman, ...). Each one is a file in Assets/GameData/Units.
    /// Click the file in Unity's Project window and change any number in the Inspector.
    /// Changes made while the game is playing take effect right away AND are kept after you stop.
    [CreateAssetMenu(menuName = "Inkline Siege/Unit", fileName = "NewUnit", order = 0)]
    public class UnitDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "New Unit";
        [Tooltip("Where it sits on the spawn bar. 1 = first button (key 1).")]
        public int slotOrder = 1;
        [Tooltip("The unit's job. Tank = takes less knockback (how much: Battle Settings > Tank Knockback).")]
        public UnitRole role = UnitRole.Melee;
        [TextArea(2, 4)] public string notes;

        [Header("Cost & XP")]
        [Tooltip("Ink it costs to send this unit.")]
        [Min(0)] public int inkCost = 20;
        [Tooltip("XP this unit is worth when it dies, split between everyone who hurt it. On = same as Ink cost (the spec's rule).")]
        public bool xpValueEqualsInkCost = true;
        [Tooltip("Only used when the box above is off.")]
        [Min(0)] public int xpValueOverride = 20;
        [Tooltip("Total XP needed to reach level 2, level 3 and level 4.")]
        public int[] xpThresholds = { 30, 80, 160 };
        [Tooltip("Placeholder until real evolved forms exist: each level multiplies HP and damage by this.")]
        [Range(1f, 2f)] public float levelStatMultiplier = 1.15f;

        [Header("Combat (level 1)")]
        [Min(1)] public float hp = 80;
        [Tooltip("Damage per hit.")]
        [Min(0)] public float damage = 12;
        [Tooltip("Seconds from the start of one attack to the start of the next. Slow ~1.6, normal ~1.1, fast ~0.7.")]
        [Min(0.1f)] public float attackInterval = 1.1f;
        [Tooltip("Reach in pixels (100 px = 1 Unity unit). Melee ~40, short reach ~75, long ~300.")]
        [Min(5)] public float range = 40;
        [Tooltip("Walk speed in pixels per second. Slow ~40, normal ~60, very fast ~130.")]
        [Min(0)] public float moveSpeed = 60;
        [Tooltip("Seconds before this spawn button can be used again.")]
        [Min(0)] public float spawnCooldown = 1.5f;
        [Tooltip("Army slots it uses.")]
        [Min(1)] public int pop = 1;

        [Header("Hits it deals")]
        public HitType hitType = HitType.Slash;
        public HitForce force = HitForce.Light;
        [Tooltip("Hits per attack (the Runner's double jab = 2).")]
        [Range(1, 3)] public int hitsPerAttack = 1;

        [Header("Defense")]
        [Tooltip("Door Guy: hits from the FRONT land on his door. He barely moves and pebbles bounce off.")]
        public bool frontShield;
        [Tooltip("Damage a pebble still does when it hits the shield (0.25 = a quarter).")]
        [Range(0f, 1f)] public float shieldProjectileDamage = 0.25f;
        [Tooltip("How much knockback still gets through the shield (0.2 = a fifth).")]
        [Range(0f, 1f)] public float shieldKnockback = 0.2f;

        [Header("Attack animation (seconds)")]
        public AttackStyle attackStyle = AttackStyle.HorizontalSlash;
        [Tooltip("Weapon pulls back. Telegraphs the hit.")]
        [Min(0.02f)] public float windup = 0.4f;
        [Tooltip("The fast swing. Damage lands at the end of it.")]
        [Min(0.02f)] public float strike = 0.15f;
        [Tooltip("Holds the end pose, then back to normal.")]
        [Min(0.02f)] public float recovery = 0.3f;

        [Header("Look")]
        public WeaponKind weapon = WeaponKind.RustySword;
        [Tooltip("Size of the stick figure. 1 = normal.")]
        [Range(0.6f, 2f)] public float height = 1f;
        [Tooltip("The character drawing (a prefab in GameData/Characters). Double-click it to move, resize or recolor its lines. " +
                 "Empty = drawn by code from the Weapon choice above.")]
        public GameObject look;

        public int XpValue => xpValueEqualsInkCost ? inkCost : xpValueOverride;

        void OnValidate()
        {
            // The attack can't be shorter than its own animation.
            attackInterval = Mathf.Max(attackInterval, windup + strike + recovery);
            if (xpThresholds == null) xpThresholds = new int[0];
            for (int i = 1; i < xpThresholds.Length; i++)
                xpThresholds[i] = Mathf.Max(xpThresholds[i], xpThresholds[i - 1] + 1);
        }
    }
}
