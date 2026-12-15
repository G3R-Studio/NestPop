namespace Within.Core
{
    // Cosmetic only: no RNG consumption and no changes to game snapshots.
    public static class GameplayThemeCycle
    {
        public const int PointsPerTheme = 500;
        public const int Count = 10;
        public static int Index(long score, bool automatic)
        {
            if (!automatic || score <= 0) return 0;
            return (int)((score / PointsPerTheme) % Count);
        }
    }
}
