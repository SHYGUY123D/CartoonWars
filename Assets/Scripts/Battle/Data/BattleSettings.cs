using UnityEngine;

namespace InklineSiege.Battle
{
    /// All the general battle numbers in one editable file: Assets/GameData/BattleSettings.
    [CreateAssetMenu(menuName = "Inkline Siege/Battle Settings", fileName = "BattleSettings", order = 1)]
    public class BattleSettings : ScriptableObject
    {
        [Header("Lane")]
        [Tooltip("Distance between the castles, in Unity units (one screen is about 19).")]
        [Min(10)] public float laneLength = 46f;

        [Header("Game speed")]
        [Tooltip("Normal play speed. 1 = real time.")]
        [Range(0.25f, 4f)] public float normalSpeed = 1.75f;
        [Tooltip("The Speed button multiplies normal speed by this.")]
        [Range(1f, 4f)] public float fastMultiplier = 2f;

        [Header("Castles")]
        [Min(1)] public float playerCastleHp = 1500;
        [Min(1)] public float enemyCastleHp = 1500;

        [Header("Ink")]
        [Min(0)] public float startInk = 30;
        [Tooltip("Ink gained per second.")]
        [Min(0)] public float inkPerSecond = 5;
        [Min(1)] public float inkCap = 150;
        [Tooltip("Cost of each Ink Well upgrade, in order.")]
        public int[] inkWellCosts = { 40, 60, 80, 100, 120, 140 };
        [Tooltip("Extra Ink per second from each Ink Well level.")]
        public float inkWellRateBonus = 2f;
        [Tooltip("Extra Ink cap from each Ink Well level.")]
        public float inkWellCapBonus = 50f;

        [Header("Army")]
        [Min(1)] public int popCap = 40;

        [Header("Tower (Quill Launcher)")]
        [Tooltip("Seconds between shots while the tower is ON.")]
        [Min(0.05f)] public float towerFireInterval = 0.5f;
        [Min(0)] public float towerDamage = 10f;
        [Tooltip("Splash radius in Unity units.")]
        [Min(0)] public float towerSplashRadius = 0.8f;
        [Min(1)] public int towerMaxAmmo = 60;
        [Tooltip("Seconds (while OFF) to get 1 shot back.")]
        [Min(0.01f)] public float towerRechargeSeconds = 0.5f;
        [Tooltip("Farthest the tower can shoot, as a fraction of the castle-to-castle distance.")]
        [Range(0.1f, 1f)] public float towerMaxRange = 0.75f;
        [Tooltip("Seconds for the Up/Down aim to sweep from the closest to the farthest spot.")]
        [Min(0.2f)] public float towerAimSweepSeconds = 2.5f;

        [Header("Tanks")]
        [Tooltip("Tank-class units (Door Guy...) only get pushed back this much by ANY hit (0.4 = 40%). " +
                 "Door Guy's shield cuts front hits even more on top of this.")]
        [Range(0f, 1f)] public float tankKnockback = 0.4f;

        [Header("Team colors")]
        public Color inkBodyColor = new Color(0.08f, 0.08f, 0.08f);
        public Color smudgeBodyColor = new Color(0.85f, 0.2f, 0.6f);
    }
}
