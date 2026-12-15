using System;
using System.Collections.Generic;

namespace Within.Core
{
    // Bounded lookahead with a fixed, transparent progression based on current score.
    public static class SmartGenerator
    {
        public static Piece[] Generate(Piece[] board, Func<uint> next, long score = 0)
        {
            var options = new List<(Piece[] tray, int value)>(12);
            var evaluations = new Dictionary<int,int>();
            // Collect distinct, currently legal single-layer joins once per refill.
            var compatible = new List<Piece>();
            var seen = new bool[24];
            int level = Difficulty(score);
            int shapes = AvailableShapes(score);
            int occupied = 0;
            foreach (var p in board)
            {
                if(p==null)continue;
                occupied++;
                if((int)p.Shape>=shapes)continue;
                for(int size=0;size<4;size++)
                {
                    if(size!=p.Inner-1&&size!=p.Outer+1)continue;
                    int code=(int)p.Shape*4+size;
                    if(seen[code])continue;
                    seen[code]=true;compatible.Add(Piece.Cached(p.Shape,size,size));
                }
            }
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var candidate = new Piece[Game.TraySize];
                for (int i = 0; i < candidate.Length; i++)
                {
                    var existing = board[(int)(next() % (uint)board.Length)];
                    if (existing != null && (int)existing.Shape<shapes && next() % 100 < (occupied >= 12 ? 40u : (uint)(30 - level * 5)))
                    {
                        int size = existing.Inner > 0 && (existing.Outer == 3 || next()%2 == 0)
                            ? existing.Inner - 1 : existing.Outer + 1;
                        if(size >= 0 && size <= 3)
                        { candidate[i] = Piece.Cached(existing.Shape,size,size); continue; }
                    }
                    int n = (int)(next()%(uint)(shapes*4));
                    candidate[i] = Piece.Cached((Shape)(n/4),n%4,n%4);
                }
                int key=TrayKey(candidate);
                if(!evaluations.TryGetValue(key,out int value))
                {value=Evaluate(board,candidate);evaluations.Add(key,value);}
                options.Add((candidate,value));
            }
            // A refill should not end a run purely because all twelve random trays
            // missed a compatible layer. Do not guarantee a full-tray solution.
            bool anyLegal=false;
            foreach(var option in options)if(option.value>=100){anyLegal=true;break;}
            if(!anyLegal && occupied==board.Length && compatible.Count>0)
            {
                var candidate=(Piece[])options[0].tray.Clone();
                candidate[(int)(next()%(uint)candidate.Length)]=compatible[(int)(next()%(uint)compatible.Count)];
                options.Add((candidate,Evaluate(board,candidate)));
            }
            return Choose(options, next, level, occupied, board.Length);
        }

        public static int AvailableShapes(long score) => score < 500 ? 3 : score < 1200 ? 4 : score < 2200 ? 5 : 6;

        public static int Difficulty(long score) => score < 500 ? 0 : score < 1500 ? 1 : score < 3500 ? 2 : 3;

        private static Piece[] Choose(List<(Piece[] tray,int value)> options, Func<uint> next, int level, int occupied, int capacity)
        {
            options.Sort((a,b)=>{int cmp=a.value.CompareTo(b.value);return cmp!=0?cmp:TrayKey(a.tray).CompareTo(TrayKey(b.tray));});
            var playable=options.FindAll(o=>o.value>=430);
            // Prefer a proven full-tray route when one is found. Choose from harder
            // candidates rather than maximizing free space on every refill.
            if(playable.Count==0)return options[options.Count-1].tray;
            int min=level==0 ? playable.Count/2 : 0;
            int max=level==0 ? playable.Count : level==1 ? Math.Max(1,(playable.Count*3+3)/4) : Math.Max(1,(playable.Count+1)/2);
            if(level==3)max=Math.Max(1,(playable.Count+3)/4);
            // Under pressure prefer the stronger half of proven routes; at lower
            // occupancy retain the original score-based challenge.
            if(occupied>=capacity-2){min=playable.Count/2;max=playable.Count;}
            return playable[min+(int)(next()%(uint)(max-min))].tray;
        }

        // Preserve tray order in the cache because the bounded DFS is order-sensitive.
        private static int TrayKey(Piece[] tray)
        {
            int key=0;foreach(var p in tray)key=key*32+(int)p.Shape*4+p.Outer;
            return key;
        }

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
