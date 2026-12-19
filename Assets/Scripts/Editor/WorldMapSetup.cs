using System.Collections.Generic;
using System.Linq;
using InklineSiege.Battle;
using InklineSiege.Units;
using InklineSiege.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace InklineSiege.EditorTools
{
    /// Makes Assets/Scenes/WorldMap.unity (World 1: Hell) and puts it in the build list right after MainMenu.
    /// Menu: Inkline Siege > Set Up World Map.
    public static class WorldMapSetup
    {
        const string Path = "Assets/Scenes/WorldMap.unity";

        [MenuItem("Inkline Siege/Set Up World Map")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HellTheme.SkyTop;
            camGo.transform.position = new Vector3(0, 0, -10);
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;

            var map = new GameObject("World Map").AddComponent<WorldMap>();
            map.botLevels = Find<BotProfile>("Assets/GameData/Bots").OrderBy(b => b.level).ToList();
            map.settings = Find<BattleSettings>("Assets/GameData").FirstOrDefault();
            map.hero = Find<UnitDefinition>("Assets/GameData/Units").FirstOrDefault(u => u.name == "RustySwordsman");
            EditorSceneManager.SaveScene(scene, Path);

            var list = EditorBuildSettings.scenes.Where(s => s.path != Path).ToList();
            int menu = list.FindIndex(s => s.path.EndsWith("MainMenu.unity"));
            list.Insert(menu + 1, new EditorBuildSettingsScene(Path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[WorldMapSetup] World map ready. Build order: " + string.Join(", ", list.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))));
        }

        static T[] Find<T>(string folder) where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(x => x != null).ToArray();
    }
}
