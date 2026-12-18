using System;
using System.Collections.Generic;
using UnityEngine;

namespace InklineSiege.Units
{
    /// How a unit reacts when it gets hit, for each hit type + force. One file: Assets/GameData/HitReactions.
    /// New units and tiers plug into these rules without code changes.
    [CreateAssetMenu(menuName = "Inkline Siege/Hit Reaction Table", fileName = "HitReactions", order = 2)]
    public class HitReactionTable : ScriptableObject
    {
        [Serializable]
        public class Rule
        {
            [Tooltip("Just a name for you, e.g. 'Club smash'.")]
            public string label;
            public HitType hitType;
            public HitForce force;
            [Tooltip("Seconds the victim is stunned (can't walk or attack).")]
            [Min(0)] public float stagger = 0.12f;
            [Tooltip("How far the victim slides back, in pixels.")]
            [Min(0)] public float knockback = 10f;
            [Tooltip("If the victim is winding up an attack, it is cancelled and must start over.")]
            public bool interruptsWindup;
            [Tooltip("Attacker and victim freeze for this many seconds on impact (hit-stop). Makes hits feel heavy.")]
            [Range(0f, 0.15f)] public float hitStop = 0.03f;
            [Tooltip("Shake the camera a little.")]
            public bool screenShake;
        }

        public List<Rule> rules = new List<Rule>();

        public static readonly Rule Default = new Rule { label = "fallback", stagger = 0.1f, knockback = 8f, hitStop = 0.02f };

        public Rule Find(HitType type, HitForce force)
        {
            Rule sameType = null;
            foreach (var r in rules)
            {
                if (r.hitType != type) continue;
                if (r.force == force) return r;
                sameType ??= r;
            }
            return sameType ?? Default;
        }
    }
}
