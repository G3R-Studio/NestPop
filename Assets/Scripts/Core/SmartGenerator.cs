using System;
using System.Collections.Generic;

namespace Within.Core
{
    // Bounded lookahead with a fixed, transparent progression based on current score.
    public static class SmartGenerator
    {
        public static Piece[] Generate(Piece[] board, Func<uint> next, long score = 0, bool risky = false)
        {
            int level=Difficulty(score),shapes=AvailableShapes(score),occupied=0;
            foreach(var p in board)if(p!=null)occupied++;
            // Seeded, unassisted draws become more common as the run progresses.
            // A bad draw is possible, but no forced loss or score cap is imposed.
            uint rawChance=(uint)(15+level*20+(occupied>=12?15:0));
            int attempts=risky&&next()%100<rawChance?1:4;
            Piece[] chosen=null;
            int chosenValue=int.MaxValue;
            for(int attempt=0;attempt<attempts;attempt++)
            {
                var candidate=new Piece[Game.TraySize];
                for(int i=0;i<candidate.Length;i++)
                {
                    int n=(int)(next()%(uint)(shapes*4));
                    candidate[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                }
                if(attempts==1)return candidate;
                int value=Evaluate(board,candidate);
                // Prefer constrained but playable sets; if none exist, keep the first random draw.
                if(chosen==null){chosen=candidate;chosenValue=value;}
                if(value>=430&&(chosenValue<430||value<chosenValue))
                {chosen=candidate;chosenValue=value;}
            }
            // Normal sessions keep a proven route whenever possible. A fallback
            // builds a legal sequence on a copy, rather than forcing a random dead end.
            if(!risky&&chosenValue<430)
            {
                var roots=new List<Piece>();
                foreach(var p in board)if(p!=null)roots.Add(p);
                var safe=new Piece[Game.TraySize];
                for(int i=0;i<safe.Length;i++)
                {
                    bool placed=false;
                    // Free space by merging existing roots if necessary.
                    while(roots.Count>=board.Length)
                    {
                        bool merged=false;
                        for(int x=0;x<roots.Count&&!merged;x++)
                        for(int y=x+1;y<roots.Count&&!merged;y++)
                        {
                            var join=Piece.Join(roots[x],roots[y]);
                            if(join==null)continue;
                            roots.RemoveAt(y);roots.RemoveAt(x);
                            if(!join.Complete)roots.Add(join);
                            merged=true;
                        }
                        if(!merged)break;
                    }
                    int start=(int)(next()%(uint)Math.Max(1,roots.Count));
                    for(int j=0;j<roots.Count&&!placed;j++)
                    {
                        int k=(start+j)%roots.Count;
                        var root=roots[k];
                        if((int)root.Shape>=shapes)continue;
                        int size=root.Inner>0?root.Inner-1:root.Outer+1;
                        if(size>3)continue;
                        var part=Piece.Cached(root.Shape,size,size);
                        var join=Piece.Join(root,part);
                        if(join==null)continue;
                        safe[i]=part;roots.RemoveAt(k);
                        if(!join.Complete)roots.Add(join);
                        placed=true;
                    }
                    if(!placed)
                    {
                        if(roots.Count>=board.Length)return chosen; // already irrecoverable board
                        int n=(int)(next()%(uint)(shapes*4));
                        safe[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                        roots.Add(safe[i]);
                    }
                }
                return safe;
            }
            return chosen;
        }

        public static int AvailableShapes(long score) => score < 500 ? 3 : score < 1200 ? 4 : score < 2200 ? 5 : 6;

        public static int Difficulty(long score) => score < 500 ? 0 : score < 1500 ? 1 : score < 3500 ? 2 : 3;

        // Slots are interchangeable under current rules.
        public static int Evaluate(Piece[] board, Piece[] tray)
        {
            var roots = new List<Piece>();
            foreach(var p in board) if(p!=null)roots.Add(p);
            var memo = new Dictionary<(ulong,ulong),int>();
            int budget = 800;
            return Search(roots,tray,0,board.Length,memo,ref budget);
        }
        // 60 piece codes, 16 slots: two 64-bit words, no collisions.
        private static (ulong,ulong) StateKey(List<Piece> roots,int mask)
        {
            Span<int> codes=stackalloc int[16];
            int count=0;
            foreach(var p in roots)
            {
                int code=1+(int)p.Shape*10+p.Outer*(p.Outer+1)/2+p.Inner;
                int j=count++;
                while(j>0 && codes[j-1]>code){codes[j]=codes[j-1];j--;}
                codes[j]=code;
            }
            ulong lo=(ulong)mask,hi=0;
            for(int i=0;i<count;i++)
                if(i<8)lo|=(ulong)codes[i]<<(4+7*i);
                else hi|=(ulong)codes[i]<<(7*(i-8));
            return (lo,hi);
        }
        private static int Search(List<Piece> roots,Piece[] tray,int mask,int capacity,
            Dictionary<(ulong,ulong),int> memo,ref int budget)
        {
            int used=0; for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)used++;
            int best=used*100 + (capacity-roots.Count)*4;
            if(mask==(1<<tray.Length)-1) best+=30;
            if(budget<=0)return best;
            var key=StateKey(roots,mask);
            if(memo.TryGetValue(key,out int cached))return cached;
            budget--;
            for(int i=0;i<roots.Count;i++)
                for(int j=i+1;j<roots.Count;j++)
                {
                    var merged=Piece.Join(roots[i],roots[j]);if(merged==null)continue;
                    var first=roots[i];var second=roots[j];roots.RemoveAt(j);roots.RemoveAt(i);
                    if(!merged.Complete)roots.Add(merged);
                    best=Math.Max(best,Search(roots,tray,mask,capacity,memo,ref budget));
                    if(!merged.Complete)roots.RemoveAt(roots.Count-1);
                    roots.Insert(i,first);roots.Insert(j,second);
                }
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0||tray[i]==null)continue;
                int nextMask=mask|(1<<i);
                if(roots.Count<capacity)
                {
                    roots.Add(tray[i]);
                    best=Math.Max(best,Search(roots,tray,nextMask,capacity,memo,ref budget));
                    roots.RemoveAt(roots.Count-1);
                }
                for(int j=0;j<roots.Count;j++)
                {
                    var merged=Piece.Join(roots[j],tray[i]);if(merged==null)continue;
                    var previous=roots[j];roots.RemoveAt(j);
                    if(!merged.Complete)roots.Add(merged);
                    best=Math.Max(best,Search(roots,tray,nextMask,capacity,memo,ref budget));
                    if(!merged.Complete)roots.RemoveAt(roots.Count-1);
                    roots.Insert(j,previous);
                }
            }
            memo[key]=best;return best;
        }
    }
}
