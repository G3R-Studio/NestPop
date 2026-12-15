using System;
using System.Collections.Generic;

namespace Within.Core
{
    // Bounded lookahead with a fixed, transparent progression based on current score.
    public static class SmartGenerator
    {
        public enum TrayDifficulty { Free, Normal, Hard, Critical }
        public static TrayDifficulty ChooseDifficulty(int occupied,uint roll)
        {
            int n=(int)(roll%100);
            if(occupied<=4)return n<80?TrayDifficulty.Free:TrayDifficulty.Normal;
            if(occupied<=8)return n<40?TrayDifficulty.Free:n<90?TrayDifficulty.Normal:TrayDifficulty.Hard;
            if(occupied<=12)return n<20?TrayDifficulty.Free:n<60?TrayDifficulty.Normal:n<90?TrayDifficulty.Hard:TrayDifficulty.Critical;
            if(occupied<16)return n<10?TrayDifficulty.Free:n<40?TrayDifficulty.Normal:n<80?TrayDifficulty.Hard:TrayDifficulty.Critical;
            return n<5?TrayDifficulty.Free:n<20?TrayDifficulty.Normal:n<50?TrayDifficulty.Hard:TrayDifficulty.Critical;
        }

        public static Piece[] Generate(Piece[] board, Func<uint> next, long score=0, bool adaptive=true)
        {
            int occupied=0;foreach(var p in board)if(p!=null)occupied++;
            int shapes=AvailableShapes(score);
            var target=adaptive?ChooseDifficulty(occupied,next()):TrayDifficulty.Normal;
            return GenerateForDifficulty(board,next,shapes,target);
        }

        public static Piece[] GenerateForDifficulty(Piece[] board,Func<uint> next,int shapes,TrayDifficulty target)
        {
            // A constructive solution is always available on a valid board.
            // Keep a known playable fallback even when all searches time out.
            var fallback=BuildRecovery(board,next,shapes)??BuildRecovery(board,next,6);
            if(fallback==null)throw new InvalidOperationException("Invalid board: no recovery sequence");
            if(board.Length-CountOccupied(board)>=3&&target==TrayDifficulty.Free)
                return RandomTray(next,shapes);
            int budget=6000;
            Piece[] best=null;
            int bestDistance=int.MaxValue,bestSpace=-1;
            var seen=new HashSet<int>();
            for(int attempt=0;attempt<12&&budget>0;attempt++)
            {
                var candidate=attempt==0?fallback:RandomTray(next,shapes);
                int[] ids=new int[candidate.Length];
                for(int i=0;i<ids.Length;i++)ids[i]=(int)candidate[i].Shape*4+candidate[i].Inner;
                Array.Sort(ids);
                int key=ids[0]*576+ids[1]*24+ids[2];
                if(!seen.Add(key))continue;
                var analysis=AnalyzeTray(board,candidate,ref budget);
                if(!analysis.Complete||analysis.WinningFirstMoves==0)continue;
                var level=Classify(analysis);
                // Only fall back towards easier draws, never unexpectedly harder.
                if(level>target)continue;
                int distance=(int)target-(int)level;
                if(distance<bestDistance||(distance==bestDistance&&analysis.BestFreeCells>bestSpace))
                {
                    best=candidate;bestDistance=distance;bestSpace=analysis.BestFreeCells;
                }
                if(distance==0)return candidate;
            }
            return best??fallback;
        }

        private static int CountOccupied(Piece[] board)
        {
            int count=0;foreach(var p in board)if(p!=null)count++;return count;
        }

        public struct TrayAnalysis
        {
            public bool Complete;
            public int FirstMoves,WinningFirstMoves,WinningStates,DeadStates,DeadAfterTwo,BestFreeCells;
        }
        public static TrayDifficulty Classify(TrayAnalysis a)
        {
            if(a.WinningFirstMoves==0)throw new ArgumentException("No proven winning move");
            if(a.DeadStates==0)return TrayDifficulty.Free;
            if(a.WinningFirstMoves==1&&a.DeadAfterTwo>0)return TrayDifficulty.Critical;
            if(a.WinningFirstMoves*2<=a.FirstMoves||a.WinningStates==1)return TrayDifficulty.Hard;
            return TrayDifficulty.Normal;
        }

        // Logical moves are identified by their resulting canonical board and
        // remaining tray mask, not by interchangeable physical cell coordinates.
        // Every edge consumes a tray part or reduces the number of roots.
        public static TrayAnalysis AnalyzeTray(Piece[] board,Piece[] tray,ref int budget)
        {
            var roots=new List<Piece>(board.Length);
            foreach(var p in board)if(p!=null)roots.Add(p);
            var memo=new Dictionary<(ulong,ulong,ulong),bool>();
            var winning=new HashSet<(ulong,ulong,ulong)>();
            var result=new TrayAnalysis{Complete=true};
            Analyze(roots,tray,0,board.Length,memo,winning,ref result,ref budget,true);
            result.WinningStates=winning.Count;
            return result;
        }

        private static bool Analyze(List<Piece> roots,Piece[] tray,int mask,int capacity,
            Dictionary<(ulong,ulong,ulong),bool> memo,HashSet<(ulong,ulong,ulong)> winning,
            ref TrayAnalysis result,ref int budget,bool first=false)
        {
            var key=StateKey(roots,mask);
            if(memo.TryGetValue(key,out bool cached))return cached;
            if(budget<=0){result.Complete=false;return false;}
            budget--;
            if(mask==(1<<tray.Length)-1)
            {
                winning.Add(key);result.BestFreeCells=Math.Max(result.BestFreeCells,capacity-roots.Count);
                memo[key]=true;return true;
            }
            bool any=false,win=false;
            var children=new HashSet<(ulong,ulong,ulong)>();
            for(int i=0;i<roots.Count;i++)
            for(int j=i+1;j<roots.Count;j++)
            {
                var a=roots[i];var b=roots[j];var merged=Piece.Join(a,b);
                if(merged==null)continue;
                roots.RemoveAt(j);roots.RemoveAt(i);if(!merged.Complete)roots.Add(merged);
                var child=StateKey(roots,mask);
                if(children.Add(child))
                {
                    any=true;
                    bool ok=Analyze(roots,tray,mask,capacity,memo,winning,ref result,ref budget);
                    win|=ok;
                }
                if(!merged.Complete)roots.RemoveAt(roots.Count-1);roots.Insert(i,a);roots.Insert(j,b);
                if(!result.Complete)return false;
            }
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0)continue;
                int nextMask=mask|(1<<i);
                if(roots.Count<capacity)
                {
                    roots.Add(tray[i]);var child=StateKey(roots,nextMask);
                    if(children.Add(child)){any=true;win|=Analyze(roots,tray,nextMask,capacity,memo,winning,ref result,ref budget);}
                    roots.RemoveAt(roots.Count-1);if(!result.Complete)return false;
                }
                for(int j=0;j<roots.Count;j++)
                {
                    var previous=roots[j];var merged=Piece.Join(previous,tray[i]);
                    if(merged==null)continue;
                    roots.RemoveAt(j);if(!merged.Complete)roots.Add(merged);
                    var child=StateKey(roots,nextMask);
                    if(children.Add(child)){any=true;win|=Analyze(roots,tray,nextMask,capacity,memo,winning,ref result,ref budget);}
                    if(!merged.Complete)roots.RemoveAt(roots.Count-1);roots.Insert(j,previous);
                    if(!result.Complete)return false;
                }
            }
            if(!any)
            {
                result.DeadStates++;
                int used=0;for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)used++;
                if(used==2)result.DeadAfterTwo++;
            }
            memo[key]=win;
            if(first)
            {
                result.FirstMoves=children.Count;
                foreach(var child in children)if(memo.TryGetValue(child,out bool ok)&&ok)result.WinningFirstMoves++;
            }
            return win;
        }

        // Exact reachability on canonical board states: moving a root to another
        // empty slot has no effect on future legal moves. Every other legal move
        // either consumes one tray piece or decreases the number of roots.
        // Return -1 if the safety budget prevents a complete proof.
        public static int ProveMaxPlaced(Piece[] board,Piece[] tray,ref int budget)
        {
            var roots=new List<Piece>(board.Length);
            foreach(var p in board)if(p!=null)roots.Add(p);
            var memo=new Dictionary<(ulong,ulong,ulong),int>();
            return Prove(roots,tray,0,board.Length,memo,ref budget);
        }
        private static int Prove(List<Piece> roots,Piece[] tray,int mask,int capacity,
            Dictionary<(ulong,ulong,ulong),int> memo,ref int budget)
        {
            int used=0;for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)used++;
            if(used==tray.Length)return used;
            var key=StateKey(roots,mask);
            if(memo.TryGetValue(key,out int cached))return cached;
            if(budget<=0)return -1;
            budget--;
            int best=used;
            // All pairwise board merges, including clears.
            for(int i=0;i<roots.Count;i++)
            for(int j=i+1;j<roots.Count;j++)
            {
                var a=roots[i];var b=roots[j];var merged=Piece.Join(a,b);
                if(merged==null)continue;
                roots.RemoveAt(j);roots.RemoveAt(i);
                if(!merged.Complete)roots.Add(merged);
                int result=Prove(roots,tray,mask,capacity,memo,ref budget);
                if(!merged.Complete)roots.RemoveAt(roots.Count-1);
                roots.Insert(i,a);roots.Insert(j,b);
                if(result<0)return -1;
                best=Math.Max(best,result);
                if(best==tray.Length)return best;
            }
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0||tray[i]==null)continue;
                int nextMask=mask|(1<<i);
                if(roots.Count<capacity)
                {
                    roots.Add(tray[i]);
                    int result=Prove(roots,tray,nextMask,capacity,memo,ref budget);
                    roots.RemoveAt(roots.Count-1);
                    if(result<0)return -1;
                    best=Math.Max(best,result);
                    if(best==tray.Length)return best;
                }
                for(int j=0;j<roots.Count;j++)
                {
                    var previous=roots[j];var merged=Piece.Join(previous,tray[i]);
                    if(merged==null)continue;
                    roots.RemoveAt(j);if(!merged.Complete)roots.Add(merged);
                    int result=Prove(roots,tray,nextMask,capacity,memo,ref budget);
                    if(!merged.Complete)roots.RemoveAt(roots.Count-1);
                    roots.Insert(j,previous);
                    if(result<0)return -1;
                    best=Math.Max(best,result);
                    if(best==tray.Length)return best;
                }
            }
            memo[key]=best;return best;
        }

        private static Piece[] RandomTray(Func<uint> next,int shapes)
        {
            var tray=new Piece[Game.TraySize];
            for(int i=0;i<tray.Length;i++)
            {
                int n=(int)(next()%(uint)(shapes*4));
                tray[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
            }
            return tray;
        }

        // Build a concrete sequence on a scratch board. Favor finishing stacks,
        // then growing stacks; when empty, offer three compatible layers of one shape.
        private static Piece[] BuildRecovery(Piece[] board,Func<uint> next,int shapes)
        {
            var roots=new List<Piece>();
            foreach(var p in board)if(p!=null)roots.Add(p);
            var result=new Piece[Game.TraySize];
            for(int i=0;i<result.Length;i++)
            {
                // Existing board merges can also create the path to a clear.
                bool merged=true;
                while(merged)
                {
                    merged=false;
                    for(int x=0;x<roots.Count&&!merged;x++)
                    for(int y=x+1;y<roots.Count&&!merged;y++)
                    {
                        var join=Piece.Join(roots[x],roots[y]);
                        if(join==null)continue;
                        roots.RemoveAt(y);roots.RemoveAt(x);
                        if(!join.Complete)roots.Add(join);
                        merged=true;
                    }
                }
                int best=-1,bestLayers=-1;
                int start=(int)(next()%(uint)Math.Max(1,roots.Count));
                for(int j=0;j<roots.Count;j++)
                {
                    int k=(start+j)%roots.Count;
                    var root=roots[k];
                    int layers=root.Outer-root.Inner+1;
                    if((int)root.Shape<shapes&&layers>bestLayers)
                    {best=k;bestLayers=layers;}
                }
                if(best>=0)
                {
                    var root=roots[best];
                    int size=root.Inner>0?root.Inner-1:root.Outer+1;
                    var part=Piece.Cached(root.Shape,size,size);
                    var join=Piece.Join(root,part);
                    result[i]=part;roots.RemoveAt(best);
                    if(!join.Complete)roots.Add(join);
                }
                else
                {
                    if(roots.Count>=board.Length)return null;
                    int n=(int)(next()%(uint)(shapes*4));
                    result[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                    roots.Add(result[i]);
                }
            }
            // Shuffle display order so the solution isn't given away.
            for(int i=result.Length-1;i>0;i--)
            {
                int j=(int)(next()%(uint)(i+1));
                var tmp=result[i];result[i]=result[j];result[j]=tmp;
            }
            return result;
        }

        public static int AvailableShapes(long score) => score < 500 ? 3 : score < 1200 ? 4 : score < 2200 ? 5 : 6;

        public static int Difficulty(long score) => score < 500 ? 0 : score < 1500 ? 1 : score < 3500 ? 2 : 3;

        // Slots are interchangeable under current rules.
        public static int Evaluate(Piece[] board, Piece[] tray)
        {
            var roots = new List<Piece>(board.Length);
            foreach(var p in board) if(p!=null)roots.Add(p);
            var memo = new Dictionary<(ulong,ulong,ulong),int>(800);
            int budget = 800;
            return Search(roots,tray,0,board.Length,memo,ref budget);
        }
        // 60 piece codes, up to 16 slots: packed canonical state, no collisions.
        private static (ulong,ulong,ulong) StateKey(List<Piece> roots,int mask)
        {
            Span<int> codes=stackalloc int[Game.BoardSize];
            int count=0;
            foreach(var p in roots)
            {
                int code=1+(int)p.Shape*10+p.Outer*(p.Outer+1)/2+p.Inner;
                int j=count++;
                while(j>0&&codes[j-1]>code){codes[j]=codes[j-1];j--;}
                codes[j]=code;
            }
            ulong lo=(ulong)mask,mid=0,hi=0;
            for(int i=0;i<count;i++)
                if(i<8)lo|=(ulong)codes[i]<<(4+7*i);
                else if(i<17)mid|=(ulong)codes[i]<<(7*(i-8));
                else hi|=(ulong)codes[i]<<(7*(i-17));
            return (lo,mid,hi);
        }
        private static int Search(List<Piece> roots,Piece[] tray,int mask,int capacity,
            Dictionary<(ulong,ulong,ulong),int> memo,ref int budget)
        {
            int used=0; for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)used++;
            int best=used*100 + (capacity-roots.Count)*4;
            if(mask==(1<<tray.Length)-1) best+=30;
            if(budget<=0)return best;
            var key=StateKey(roots,mask);
            if(memo.TryGetValue(key,out int cached))return cached;
            budget--;
            for(int i=0;i<roots.Count&&budget>0;i++)
                for(int j=i+1;j<roots.Count&&budget>0;j++)
                {
                    var merged=Piece.Join(roots[i],roots[j]);if(merged==null)continue;
                    var first=roots[i];var second=roots[j];roots.RemoveAt(j);roots.RemoveAt(i);
                    if(!merged.Complete)roots.Add(merged);
                    best=Math.Max(best,Search(roots,tray,mask,capacity,memo,ref budget));
                    if(!merged.Complete)roots.RemoveAt(roots.Count-1);
                    roots.Insert(i,first);roots.Insert(j,second);
                }
            for(int i=0;i<tray.Length&&budget>0;i++)
            {
                if((mask&(1<<i))!=0||tray[i]==null)continue;
                int nextMask=mask|(1<<i);
                if(roots.Count<capacity)
                {
                    roots.Add(tray[i]);
                    best=Math.Max(best,Search(roots,tray,nextMask,capacity,memo,ref budget));
                    roots.RemoveAt(roots.Count-1);
                }
                for(int j=0;j<roots.Count&&budget>0;j++)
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
