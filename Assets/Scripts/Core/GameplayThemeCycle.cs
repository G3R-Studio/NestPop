namespace NestPop.Core
{
    // Independent cosmetic shuffle: never consumes the piece generator's random stream.
    public static class GameplayThemeCycle
    {
        public const int Count=24;
        private const int BagSize=Count-1;
        private static readonly int[] Thresholds={5,12,20,30,40};
        public static long Stage(long sets)
        {
            for(int i=0;i<Thresholds.Length;i++)if(sets<Thresholds[i])return i;
            return 5+(sets-40)/10;
        }
        public static int Index(long sets,bool automatic,uint seed=1)
        {
            if(!automatic)return 0;
            long stage=Stage(sets);
            if(stage==0)return 0;
            long cycle=(stage-1)/BagSize;
            int slot=(int)((stage-1)%BagSize);
            // Independently shuffle each bag. Fixed last palette of the preceding raw
            // bag lets us avoid a boundary repeat without replaying prior cycles.
            var bag=Bag(seed,cycle);
            if(cycle>0&&bag[0]==Bag(seed,cycle-1)[BagSize-1])
            {int tmp=bag[0];bag[0]=bag[1];bag[1]=tmp;}
            return bag[slot];
        }
        private static int[] Bag(uint seed,long cycle)
        {
            uint state=unchecked(seed^(uint)cycle*0x9e3779b9u^(uint)(cycle>>32)*0x85ebca6bu);
            state^=state>>16;state=unchecked(state*0x7feb352du);state^=state>>15;
            if(state==0)state=0x6d2b79f5u;
            var bag=new int[BagSize];
            for(int i=0;i<BagSize;i++)bag[i]=i+1;
            for(int i=BagSize-1;i>0;i--)
            {
                state^=state<<13;state^=state>>17;state^=state<<5;
                int j=(int)(state%(uint)(i+1));
                int tmp=bag[i];bag[i]=bag[j];bag[j]=tmp;
            }
            return bag;
        }
    }
}
