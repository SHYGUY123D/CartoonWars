using System;
using InklineSiege.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InklineSiege.EditorTools
{
    /// Runs bot training with no window (headless), as fast as the computer allows:
    ///   Unity -batchmode -projectPath <project> -executeMethod InklineSiege.EditorTools.BotTrainingCLI.Run -trainMinutes 20
    /// (no -quit: Unity closes itself when training is done). Also: menu Inkline Siege > Bots > Train (in this window).
    [InitializeOnLoad]
    public static class BotTrainingCLI
    {
        const string Key = "InklineSiege.TrainMinutes";
        const string Started = "InklineSiege.TrainStarted";

        static BotTrainingCLI()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watch;
        }

        public static void Run()
        {
            float minutes = 20f;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-trainMinutes") float.TryParse(args[i + 1], out minutes);
            Debug.Log($"[BotTrainingCLI] Training for {minutes} minutes (headless).");
            SessionState.SetFloat(Key, minutes);
            EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity");
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Inkline Siege/Bots/Train for 5 minutes (keep Unity in front)")]
        static void Train5() { SessionState.SetFloat(Key, 5f); EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity"); EditorApplication.EnterPlaymode(); }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            float m = SessionState.GetFloat(Key, 0f);
            if (m <= 0f) return;
            SessionState.EraseFloat(Key);
            SessionState.SetBool(Started, true);
            BotTrainer.Begin(m, Environment.TickCount);
        }

        static void Watch()
        {
            if (!SessionState.GetBool(Started, false) || BotTrainer.Running) return;
            SessionState.EraseBool(Started);
            Debug.Log("[BotTrainingCLI] Training finished.");
            if (Application.isBatchMode) { AssetDatabase.SaveAssets(); EditorApplication.Exit(0); }
            else EditorApplication.ExitPlaymode();
        }
    }
}
