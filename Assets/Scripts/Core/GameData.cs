using System;
using System.Collections.Generic;
using UnityEngine;

namespace InklineSiege.Core
{
    public enum Team { Ink, Smudge }
    public enum DamageType { Slash, Pierce, Blast, None }
    public enum ArmorClass { Light, Heavy, Beast, Construct, Air }

    /// One form of a unit (Tier I, Tier II, Tier III-A, Tier III-B). Numbers are design-doc units:
    /// range and move are in pixels (100 px = 1 Unity unit).
    [Serializable]
    public class FormDef
    {
        public string form = "t1";
        public string name;
        public float hp;
        public float atk;
        public float atkSpeed = 1f;
        public float range = 40f;
        public float move = 60f;
        public float armor;
        public string armorClass = "light";
        public string dmgType = "slash";
        public int ink = 50;
        public float cooldown = 2f;
        public int pop = 1;

        public DamageType DamageType => Data.ParseEnum(dmgType, DamageType.Slash);
        public ArmorClass ArmorClass => Data.ParseEnum(armorClass, ArmorClass.Light);
    }

    /// A unit (player) or enemy type, loaded from one JSON file in Resources/Data/Units or Resources/Data/Enemies.
    [Serializable]
    public class UnitDef
    {
        public string id;
        public string family;
        public string role;
        public string body = "biped";     // biped or quadruped (placeholder art)
        public string color = "#111111";  // placeholder art color
        public float height = 1f;         // placeholder art size, in Unity units
        public int unlockStage = 1;
        public FormDef[] forms;

        public FormDef Form(string formId)
        {
            foreach (var f in forms) if (f.form == formId) return f;
            return forms[0];
        }

        public Color Color => ColorUtility.TryParseHtmlString(color, out var c) ? c : Color.black;
    }

    [Serializable]
    public class WaveEntry
    {
        public float time;      // seconds after battle start
        public string enemy;
        public int count = 1;
        public float spacing = 1f;
    }

    /// A stage's wave script (Resources/Data/Stages/stage_XX.json).
    [Serializable]
    public class StageDef
    {
        public string id;
        public string name;
        public float playerCastleHp = 2000;
        public float enemyCastleHp = 2000;
        public WaveEntry[] waves;
        public string[] pool;          // after the script, random enemies from this pool keep coming
        public float poolStart = 40f;
        public float poolEvery = 6f;
        public float poolEveryMin = 2.5f;
        public float poolRamp = 0.1f;  // seconds removed from poolEvery after each pool spawn
    }

    /// Reads every JSON file at startup and keeps lookup tables.
    public static class Data
    {
        static Dictionary<string, UnitDef> units, enemies;
        static Dictionary<string, StageDef> stages;

        public static IReadOnlyDictionary<string, UnitDef> Units { get { Load(); return units; } }
        public static IReadOnlyDictionary<string, UnitDef> Enemies { get { Load(); return enemies; } }
        public static IReadOnlyDictionary<string, StageDef> Stages { get { Load(); return stages; } }

        public static void Load(bool force = false)
        {
            if (units != null && !force) return;
            units = LoadAll<UnitDef>("Data/Units", u => u.id);
            enemies = LoadAll<UnitDef>("Data/Enemies", u => u.id);
            stages = LoadAll<StageDef>("Data/Stages", s => s.id);
        }

        static Dictionary<string, T> LoadAll<T>(string folder, Func<T, string> key)
        {
            var d = new Dictionary<string, T>();
            foreach (var ta in Resources.LoadAll<TextAsset>(folder))
            {
                try
                {
                    var item = JsonUtility.FromJson<T>(ta.text);
                    d[key(item)] = item;
                }
                catch (Exception e) { Debug.LogError($"[Data] Could not read {folder}/{ta.name}.json: {e.Message}"); }
            }
            return d;
        }

        public static T ParseEnum<T>(string s, T fallback) where T : struct
            => Enum.TryParse(s, true, out T v) ? v : fallback;
    }

    /// Damage = Attack x type multiplier - Armor, at least 10% of Attack (design doc).
    public static class DamageModel
    {
        public static float Multiplier(DamageType type, ArmorClass armor)
        {
            switch (type)
            {
                case DamageType.Slash:
                    if (armor == ArmorClass.Light) return 1.5f;
                    if (armor == ArmorClass.Heavy) return 0.75f;
                    break;
                case DamageType.Pierce:
                    if (armor == ArmorClass.Air || armor == ArmorClass.Beast) return 1.5f;
                    if (armor == ArmorClass.Construct) return 0.75f;
                    break;
                case DamageType.Blast:
                    if (armor == ArmorClass.Heavy || armor == ArmorClass.Construct) return 1.5f;
                    if (armor == ArmorClass.Air) return 0.75f;
                    break;
            }
            return 1f;
        }

        public static float Compute(float attack, DamageType type, float targetArmor, ArmorClass targetClass)
            => Mathf.Max(attack * Multiplier(type, targetClass) - targetArmor, attack * 0.1f);
    }
}
