using System;
using System.Collections.Generic;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// One stage's enemy waves. Each stage is a file in Assets/GameData/Stages.
    [CreateAssetMenu(menuName = "Inkline Siege/Stage", fileName = "Stage_00", order = 3)]
    public class StageDefinition : ScriptableObject
    {
        public string displayName = "Stage";

        [Serializable]
        public class Wave
        {
            [Tooltip("Seconds after the battle starts.")]
            [Min(0)] public float time;
            [Tooltip("Drag a unit file here.")]
            public UnitDefinition unit;
            [Min(1)] public int count = 1;
            [Tooltip("Seconds between each unit in this wave.")]
            [Min(0)] public float spacing = 1f;
        }

        [Tooltip("The scripted part of the stage.")]
        public List<Wave> waves = new List<Wave>();

        [Header("After the script: random enemies forever")]
        public List<UnitDefinition> randomPool = new List<UnitDefinition>();
        [Tooltip("When the random enemies start (seconds).")]
        [Min(0)] public float poolStart = 45f;
        [Tooltip("Seconds between random enemies at first.")]
        [Min(0.2f)] public float poolEvery = 5f;
        [Tooltip("They never come faster than this.")]
        [Min(0.2f)] public float poolEveryMin = 2f;
        [Tooltip("Seconds taken off the gap after each one (makes it harder over time).")]
        [Min(0)] public float poolRamp = 0.1f;
    }
}
