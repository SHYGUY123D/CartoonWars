using InklineSiege.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InklineSiege.EditorTools
{
    /// Sets up Assets/Scenes/Battle.unity: paper-colored camera with BattleCamera, and a "Battle" object
    /// with BattleManager (which builds the lane, castles and launcher when the game starts).
    /// Menu: Inkline Siege > Set Up Battle Scene. Headless:
    ///   Unity -batchmode -quit -projectPath <project> -executeMethod InklineSiege.EditorTools.BattleSceneSetup.Run
    public static class BattleSceneSetup
    {
        const string ScenePath = "Assets/Scenes/Battle.unity";

        [MenuItem("Inkline Siege/Set Up Battle Scene")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;   // 1080 px tall at 100 px per unit
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.94f, 0.88f);   // off-white paper
            if (cam.GetComponent<BattleCamera>() == null) cam.gameObject.AddComponent<BattleCamera>();

            var battle = GameObject.Find("Battle") ?? new GameObject("Battle");
            if (battle.GetComponent<BattleManager>() == null) battle.AddComponent<BattleManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[BattleSceneSetup] Battle scene ready.");
        }
    }
}
