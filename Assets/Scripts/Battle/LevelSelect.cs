using System.Collections.Generic;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// The "Choose your opponent" screen (cartoon style). Used by the main menu and by the Battle scene
    /// when it is started directly. Beat Level N to unlock Level N+1.
    public static class LevelSelect
    {
        static readonly Color[] LevelColors = { CartoonUI.Green, CartoonUI.Blue, CartoonUI.Yellow, CartoonUI.Orange, CartoonUI.Red };

        public const int Nothing = -2, Classic = -1;

        /// Draws the screen centered at W/2. Returns Nothing, Classic, or the index of the chosen bot level.
        /// back = true when "Back" was pressed (only shown if showBack).
        public static int Draw(float W, IReadOnlyList<BotProfile> levels, int highlight, bool showBack, out bool back)
        {
            back = false;
            int pick = Nothing;
            var panel = new Rect(W / 2 - 420, 70, 840, 930);
            CartoonUI.Panel(panel);
            CartoonUI.Title(new Rect(panel.x, panel.y + 20, panel.width, 90), "Choose your opponent", 58, CartoonUI.Yellow);

            float y = panel.y + 135;
            for (int i = 0; i < levels.Count; i++)
            {
                var b = levels[i];
                if (b == null) continue;
                bool locked = b.level > BattleManager.UnlockedLevel;
                string text = locked ? $"Level {b.level}  -  locked\n<size=18>beat Level {b.level - 1} first</size>"
                                     : $"Level {b.level}  -  {b.displayName}";
                if (highlight == i && !locked) text = "> " + text + " <";
                var col = LevelColors[Mathf.Clamp(b.level - 1, 0, LevelColors.Length - 1)];
                if (CartoonUI.Button(new Rect(W / 2 - 320, y, 640, 92), text, col, 32, !locked)) pick = i;
                y += 112;
            }
            if (CartoonUI.Button(new Rect(W / 2 - 320, y + 8, 640, 76), (highlight == Classic ? "> " : "") + "Classic waves" + (highlight == Classic ? " <" : ""),
                                 CartoonUI.Purple, 28)) pick = Classic;

            float by = y + 110;
            if (showBack && CartoonUI.Button(new Rect(W / 2 - 320, by, 200, 60), "< Back", CartoonUI.Yellow, 24)) back = true;
            if (CartoonUI.Button(new Rect(W / 2 - 100, by, 200, 60), "Unlock all", CartoonUI.Grey, 20)) BattleManager.UnlockedLevel = 5;
            if (CartoonUI.Button(new Rect(W / 2 + 120, by, 200, 60), "Reset", CartoonUI.Grey, 20)) BattleManager.UnlockedLevel = 1;
            return pick;
        }
    }
}
