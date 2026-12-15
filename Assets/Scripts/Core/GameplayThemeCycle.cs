namespace Within.Core
{
    // Independent cosmetic shuffle: never consumes the piece generator's random stream.
    public static class GameplayThemeCycle
    {
        public const int PointsPerTheme=500, Count=10;
        public static int Index(long score,bool automatic,uint seed=1)
        {
            if(!automatic||score<PointsPerTheme)return 0;
            long stage=score/PointsPerTheme;
            // Each run visits all nine non-default palettes in a seeded permutation.
            uint h=seed==0?1u:seed;
            h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;
            int[] steps={1,2,4,5,7,8};
            int step=steps[(int)(h%6)];
            return 1+(int)(((stage-1)%9*step+(h>>8)%9)%9);
        }
    }
}
