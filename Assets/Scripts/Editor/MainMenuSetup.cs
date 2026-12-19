using System.Linq;
using InklineSiege.Battle;
using InklineSiege.Tools;
using InklineSiege.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace InklineSiege.EditorTools
{
    /// Makes Assets/Scenes/MainMenu.unity and puts the scenes in the build list:
    /// MainMenu (first), Battle, CharacterViewer. Menu: Inkline Siege > Set Up Main Menu.
    public static class MainMenuSetup
    {
        const string Path = "Assets/Scenes/MainMenu.unity";

        [MenuItem("Inkline Siege/Set Up Main Menu")]
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.94f, 0.88f);
            camGo.transform.position = new Vector3(0, 0, -10);
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;

            var menu = new GameObject("Main Menu").AddComponent<MainMenu>();
            menu.marchers = Find<UnitDefinition>("Assets/GameData/Units").OrderBy(u => u.slotOrder).ToList();
            menu.settings = Find<BattleSettings>("Assets/GameData").FirstOrDefault();
            menu.botLevels = Find<BotProfile>("Assets/GameData/Bots").OrderBy(b => b.level).ToList();
            EditorSceneManager.SaveScene(scene, Path);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Path, true),
                new EditorBuildSettingsScene("Assets/Scenes/Battle.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/CharacterViewer.unity", true),
            };
            Debug.Log("[MainMenuSetup] Main menu ready; build order: MainMenu, Battle, CharacterViewer.");
        }

        static T[] Find<T>(string folder) where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(x => x != null).ToArray();
    }
}
