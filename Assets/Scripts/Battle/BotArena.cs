namespace InklineSiege.Battle
{
    /// Settings for a bot-vs-bot match (used by the trainer). When Active, both castles are run by bots,
    /// nothing is drawn, the game runs as fast as the computer can, and no game log is saved.
    public static class BotArena
    {
        public static bool Active;
        public static BotProfile Ink, Smudge;
        /// Game seconds before the match is stopped and judged on castle health.
        public static float TimeLimit = 300f;
        public static System.Action<ArenaResult> Finished;
    }

    public struct ArenaResult
    {
        /// +1 = Ink (left) won, -1 = Smudge (right) won, 0 = draw.
        public int winner;
        public float inkCastle, smudgeCastle, time;
        public bool timedOut;
        public float inkWasted, smudgeWasted;
        /// Ink-worth of enemy units each side destroyed.
        public float inkKilled, smudgeKilled;
    }
}
