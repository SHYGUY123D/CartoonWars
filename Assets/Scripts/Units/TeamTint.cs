using UnityEngine;

namespace InklineSiege.Units
{
    /// Put this on a line of a character drawing to give it the team color in battle
    /// (black for your side, pink for the enemy). Remove it to keep the line's own color.
    [RequireComponent(typeof(SpriteRenderer))]
    [AddComponentMenu("Inkline Siege/Team Tint")]
    public class TeamTint : MonoBehaviour { }
}
