using System;
using System.Collections.Generic;

namespace Within.Core
{
    // Bounded lookahead over canonical board states: no score-dependent difficulty.
    public static class SmartGenerator
    {
        public static Piece[] Generate(Piece[] board, Func<uint> next)
        {
            Piece[] best = null;
            int bestValue = int.MinValue;
            int occupied = 0;
            foreach (var p in board) if (p != null) occupied++;
            for (int attempt = 0; attempt < 18; attempt++)
            {
                var candidate = new Piece[3];
                for (int i = 0; i < 3; i++)
                {
                    var existing = board[(int)(next() % (uint)board.Length)];
                    if (existing != null && next() % 100 < (occupied >= 6 ? 75u : 45u))
                    {
                        int size = existing.Inner > 0 && (existing.Outer == 3 || next()%2 == 0)
                            ? existing.Inner - 1 : existing.Outer + 1;
                        if(size >= 0 && size <= 3)
                        { candidate[i] = new Piece(existing.Shape,size,size); continue; }
                    }
                    int n = (int)(next()%12);
                    candidate[i] = new Piece((Shape)(n/4),n%4,n%4);
                }
                int value = Evaluate(board,candidate);
                if(value > bestValue){bestValue=value;best=candidate;}
            }
            return best;
        }

        // Slots are interchangeable under current rules.
        public static int Evaluate(Piece[] board, Piece[] tray)
        {
            var roots = new List<Piece>();
            foreach(var p in board) if(p!=null)roots.Add(p);
            var memo = new Dictionary<string,int>();
            int budget = 1200;
            return Search(roots,tray,0,board.Length,memo,ref budget);
        }
        private static int Search(List<Piece> roots,Piece[] tray,int mask,int capacity,
            Dictionary<string,int> memo,ref int budget)
        {
            int used=0; for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)used++;
            int best=used*100 + (capacity-roots.Count)*4;
            if(mask==(1<<tray.Length)-1) best+=30;
            if(budget--<=0)return best;
            var keys=new List<string>();foreach(var p in roots)keys.Add(p.ToString());
            keys.Sort(StringComparer.Ordinal);
            string key=mask+":"+string.Join("|",keys);
            if(memo.TryGetValue(key,out int cached))return cached;
            for(int i=0;i<roots.Count;i++)
                for(int j=i+1;j<roots.Count;j++)
                {
                    var merged=Piece.Join(roots[i],roots[j]);if(merged==null)continue;
                    var copy=new List<Piece>(roots);copy.RemoveAt(j);copy.RemoveAt(i);
                    if(!merged.Complete)copy.Add(merged);
                    best=Math.Max(best,Search(copy,tray,mask,capacity,memo,ref budget));
                }
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0||tray[i]==null)continue;
                int nextMask=mask|(1<<i);
                if(roots.Count<capacity)
                {
                    var copy=new List<Piece>(roots){tray[i]};
                    best=Math.Max(best,Search(copy,tray,nextMask,capacity,memo,ref budget));
                }
                for(int j=0;j<roots.Count;j++)
                {
                    var merged=Piece.Join(roots[j],tray[i]);if(merged==null)continue;
                    var copy=new List<Piece>(roots);copy.RemoveAt(j);
                    if(!merged.Complete)copy.Add(merged);
                    best=Math.Max(best,Search(copy,tray,nextMask,capacity,memo,ref budget));
                }
            }
            memo[key]=best;return best;
        }
    }
}
