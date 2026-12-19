using System.Collections.Generic;
using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InklineSiege.Tools
{
    /// The title screen: Play (choose a bot level), Character Workshop, Multiplayer (coming soon), How to Play, Quit.
    /// Stick figures march across the notebook page behind the buttons.
    public class MainMenu : MonoBehaviour
    {
        [Tooltip("The big title on the menu.")]
        public string gameTitle = "Inkline Siege";
        public string subtitle = "a stick-figure war on notebook paper";
        [Tooltip("Characters that march across the bottom of the menu.")]
        public List<UnitDefinition> marchers = new List<UnitDefinition>();
        public BattleSettings settings;
        [Tooltip("Bot levels, easiest first (same files as the Battle).")]
        public List<BotProfile> botLevels = new List<BotProfile>();

        enum Screen { Main, Levels, HowTo }
        Screen screen = Screen.Main;

        class Walker { public Transform root; public UnitRig rig; public float speed; }
        readonly List<Walker> walkers = new List<Walker>();
        const float GroundY = -4.55f, Left = -11f, Right = 11f;

        void Start()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            BattleManager.PendingStart = false;
            // Notebook paper lines + a ground line.
            for (int i = 0; i < 12; i++)
                Shapes.Add(transform, "PaperLine", Shapes.Square, new Color(0.55f, 0.7f, 0.9f, 0.35f),
                           new Vector2(0, GroundY + 0.9f * i), new Vector2(40f, 0.03f), -10);
            Shapes.Add(transform, "Margin", Shapes.Square, new Color(0.95f, 0.45f, 0.45f, 0.45f), new Vector2(-8.2f, 0), new Vector2(0.04f, 20f), -9);
            Shapes.Add(transform, "Ground", Shapes.Square, CartoonUI.Ink, new Vector2(0, GroundY - 0.03f), new Vector2(40f, 0.06f), -5);

            Color body = settings != null ? settings.inkBodyColor : Color.black;
            for (int i = 0; i < marchers.Count; i++)
            {
                if (marchers[i] == null) continue;
                var root = new GameObject("Marcher " + marchers[i].displayName).transform;
                root.SetParent(transform, false);
                root.position = new Vector3(Left + i * ((Right - Left) / Mathf.Max(1, marchers.Count)), GroundY, 0);
                walkers.Add(new Walker { root = root, rig = UnitRig.Build(root, marchers[i], body, 1), speed = marchers[i].moveSpeed * 0.01f });
            }
        }

        void Update()
        {
            foreach (var w in walkers)
            {
                w.root.position += Vector3.right * (w.speed * Time.deltaTime);
                if (w.root.position.x > Right) w.root.position = new Vector3(Left, GroundY, 0);
                w.rig.PoseWalk(Time.deltaTime, w.speed * 100f);
            }
        }

        void OnGUI()
        {
            float s = UnityEngine.Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = UnityEngine.Screen.width / s;

            switch (screen)
            {
                case Screen.Main: DrawMain(W); break;
                case Screen.Levels:
                    int pick = LevelSelect.Draw(W, botLevels, -2, true, out bool back);
                    if (back) screen = Screen.Main;
                    else if (pick == LevelSelect.Classic) Play(null);
                    else if (pick >= 0) Play(botLevels[pick]);
                    break;
                case Screen.HowTo: DrawHowTo(W); break;
            }
        }

        void DrawMain(float W)
        {
            CartoonUI.Title(new Rect(0, 50, W, 170), gameTitle, 140, CartoonUI.Yellow);
            GUI.Label(new Rect(0, 210, W, 50), subtitle, CartoonUI.Text(32, CartoonUI.Ink));

            float x = W / 2 - 260, y = 290, w = 520, h = 92, gap = 106;
            if (CartoonUI.Button(new Rect(x, y, w, h), "Play", CartoonUI.Green, 52))
            {
                // World 1 map (falls back to the old level list if the map scene isn't in the build).
                if (Application.CanStreamedLevelBeLoaded("WorldMap")) SceneManager.LoadScene("WorldMap");
                else screen = Screen.Levels;
            }
            if (CartoonUI.Button(new Rect(x, y + gap, w, h), "Character Workshop", CartoonUI.Blue, 36)) SceneManager.LoadScene("CharacterViewer");
            CartoonUI.Button(new Rect(x, y + gap * 2, w, h), "Multiplayer\n<size=20>coming soon</size>", CartoonUI.Purple, 36, false);
            if (CartoonUI.Button(new Rect(x, y + gap * 3, w, h), "How to Play", CartoonUI.Yellow, 36)) screen = Screen.HowTo;
            if (CartoonUI.Button(new Rect(x, y + gap * 4, w, h), "Quit", CartoonUI.Red, 36)) Quit();
            GUI.Label(new Rect(0, 1010, W - 30, 40), $"World 1: Hell  ·  levels unlocked {BattleManager.UnlockedLevel} / 5",
                      CartoonUI.Text(24, CartoonUI.Ink, TextAnchor.MiddleRight));
        }

        void DrawHowTo(float W)
        {
            var panel = new Rect(W / 2 - 520, 80, 1040, 900);
            CartoonUI.Panel(panel);
            CartoonUI.Title(new Rect(panel.x, panel.y + 20, panel.width, 90), "How to Play", 64, CartoonUI.Yellow);
            var t = new GUIStyle(GUI.skin.label) { fontSize = 27, wordWrap = true, richText = true };
            t.normal.textColor = CartoonUI.Ink;
            GUI.Label(new Rect(panel.x + 60, panel.y + 130, panel.width - 120, 640),
                "<b>Goal:</b> knock down the enemy castle on the right before they knock down yours.\n\n" +
                "<b>Use your ink!</b> Ink fills up over time. Spend it - ink sitting at the max is wasted.\n\n" +
                "<b>1 - 6</b>  send units: Club Guy, Rusty Swordsman, Slingshot Kid, Pitchfork Farmer, Door Guy, Stick Runner.\n\n" +
                "<b>U</b>  upgrade your Ink Well (more ink, faster).\n\n" +
                "<b>Up / Down</b>  aim your tower farther or closer.  <b>Hold Space</b> (or the big FIRE button) to throw spears. Ammo refills while you're not firing.\n\n" +
                "<b>Arrows / A-D</b>  look along the lane.   <b>F1</b>  debug info and hitboxes.\n\n" +
                "Units earn XP for the damage they deal and level up. Door Guys block pebbles. World 1 is Hell: beat each level on the map to open the next.", t);
            if (CartoonUI.Button(new Rect(W / 2 - 150, panel.yMax - 130, 300, 90), "< Back", CartoonUI.Yellow, 36)) screen = Screen.Main;
        }

        void Play(BotProfile opponent)
        {
            BattleManager.PendingStart = true;
            BattleManager.PendingOpponent = opponent;
            SceneManager.LoadScene("Battle");
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
