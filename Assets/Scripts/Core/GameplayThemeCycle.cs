namespace Within.Core
{
    // Independent cosmetic shuffle: never consumes the piece generator's random stream.
    public static class GameplayThemeCycle
    {
        public const int Count=10;
        private static readonly int[] Thresholds={15,35,60,90,125};
        public static long Stage(long clears)
        {
            for(int i=0;i<Thresholds.Length;i++)if(clears<Thresholds[i])return i;
            return 5+(clears-125)/40;
        }
        public static int Index(long clears,bool automatic,uint seed=1)
        {
            if(!automatic)return 0;
            long stage=Stage(clears);
            if(stage==0)return 0;
            // Each run visits all nine non-default palettes in a seeded permutation.
            uint h=seed==0?1u:seed;
            h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;
            int[] steps={1,2,4,5,7,8};
            int step=steps[(int)(h%6)];
            return 1+(int)(((stage-1)%9*step+(h>>8)%9)%9);
        }
    }
}
