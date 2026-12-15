using System;
using System.Collections.Generic;

namespace Within.Core
{
    // Bounded lookahead with a fixed, transparent progression based on current score.
    public static class SmartGenerator
    {
        public static Piece[] Generate(Piece[] board, Func<uint> next, long score = 0, bool risky = false, int trapChance = 0, int refillCount = 0, bool sustainable = false)
        {
            // The risk roll now selects a skill challenge, never a forced loss.
            int shapes=AvailableShapes(score);
            if(trapChance>0&&Array.TrueForAll(board,p=>p!=null)&&next()%100<(uint)trapChance)
            {
                var challenge=FindPrecisionTray(board,next,shapes);
                if(challenge!=null)return challenge;
            }
            return EnsureFullSolution(board,GenerateCandidate(board,next,score,risky),next,shapes);
        }

        private static Piece[] EnsureFullSolution(Piece[] board,Piece[] tray,Func<uint> next,int shapes)
        {
            int empty=0;foreach(var p in board)if(p==null)empty++;
            if(empty>=Game.TraySize)return tray;
            int budget=800;
            if(ProveMaxPlaced(board,tray,ref budget)==Game.TraySize)return tray;
            // Construct a witness when bounded search cannot establish a solution.
            return BuildRecovery(board,next,shapes)??BuildRecovery(board,next,6);
        }

        private static Piece[] GenerateCandidate(Piece[] board,Func<uint> next,long score,bool risky)
        {
            int shapes=AvailableShapes(score),occupied=0;
            foreach(var p in board)if(p!=null)occupied++;
            var chances=DrawChances(score,occupied,board.Length,risky);
            uint roll=next()%100;
            if(roll<(uint)chances.recovery)
            {
                var helpful=BuildRecovery(board,next,shapes);
                if(helpful!=null)return helpful;
                return RandomTray(next,shapes);
            }
            var first=RandomTray(next,shapes);
            if(roll>=(uint)(chances.recovery+chances.guided))return first;
            // Occasional mild assistance: compare at most two random trays.
            var second=RandomTray(next,shapes);
            int a=Evaluate(board,first),b=Evaluate(board,second);
            return b>a?second:first;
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

        // Search all reachable states for a solvable tray with exactly one
        // successful assignment of tray pieces to actual cells, and a
        // genuine dead end after two placements. No result on budget exhaustion.
        public static Piece[] FindPrecisionTray(Piece[] board,Func<uint> next,int shapes)
        {
            int empty=0;foreach(var p in board)if(p==null)empty++;
            if(empty!=0)return null;
            int budget=12000;
            for(int attempt=0;attempt<24&&budget>0;attempt++)
            {
                var candidate=RandomTray(next,shapes);
                if(IsPrecisionTray(board,candidate,ref budget))return candidate;
            }
            return null;
        }

        public static bool IsPrecisionTray(Piece[] board,Piece[] tray,ref int budget)
        {
            if(tray.Length!=Game.TraySize||board.Length!=Game.BoardSize)return false;
            foreach(var p in tray)if(p==null)return false;
            foreach(var p in board)if(p==null)return false;
            var visited=new HashSet<string>();
            int[] targets={-1,-1,-1},winning={-1,-1,-1};
            bool won=false,deadAfterTwo=false;
            bool complete=ExplorePrecision((Piece[])board.Clone(),tray,0,targets,winning,
                visited,ref won,ref deadAfterTwo,ref budget);
            return complete&&won&&deadAfterTwo;
        }

        // Include actual cell coordinates, all board moves, and each tray
        // piece's destination. Different orders with identical targets are OK.
        // Revisiting a state with identical history is redundant.
        private static bool ExplorePrecision(Piece[] board,Piece[] tray,int mask,int[] targets,
            int[] winning,HashSet<string> visited,ref bool won,ref bool deadAfterTwo,ref int budget)
        {
            if(mask==7)
            {
                if(!won){Array.Copy(targets,winning,3);won=true;return true;}
                for(int i=0;i<3;i++)if(targets[i]!=winning[i])return false;
                return true;
            }
            if(budget<=0)return false;
            var chars=new char[Game.BoardSize+4];
            for(int i=0;i<board.Length;i++)
            {
                var p=board[i];
                chars[i]=(char)(p==null?0:1+(int)p.Shape*10+p.Outer*(p.Outer+1)/2+p.Inner);
            }
            chars[Game.BoardSize]=(char)mask;
            for(int i=0;i<3;i++)chars[Game.BoardSize+1+i]=(char)(targets[i]+1);
            if(!visited.Add(new string(chars)))return true;
            budget--;
            bool legal=false;
            for(int i=0;i<board.Length;i++)
            {
                var source=board[i];if(source==null)continue;
                for(int j=0;j<board.Length;j++)
                {
                    if(i==j)continue;
                    var previous=board[j];
                    var merged=previous==null?source:Piece.Join(source,previous);
                    if(merged==null)continue;
                    legal=true;board[i]=null;board[j]=merged.Complete?null:merged;
                    bool ok=ExplorePrecision(board,tray,mask,targets,winning,visited,ref won,ref deadAfterTwo,ref budget);
                    board[i]=source;board[j]=previous;
                    if(!ok)return false;
                }
            }
            for(int i=0;i<3;i++)
            {
                if((mask&(1<<i))!=0)continue;
                for(int j=0;j<board.Length;j++)
                {
                    var previous=board[j];
                    var merged=previous==null?tray[i]:Piece.Join(tray[i],previous);
                    if(merged==null)continue;
                    legal=true;board[j]=merged.Complete?null:merged;targets[i]=j;
                    bool ok=ExplorePrecision(board,tray,mask|(1<<i),targets,winning,visited,ref won,ref deadAfterTwo,ref budget);
                    targets[i]=-1;board[j]=previous;
                    if(!ok)return false;
                }
            }
            if(!legal&&(mask==3||mask==5||mask==6))deadAfterTwo=true;
            return true;
        }

        public static (int recovery,int guided) DrawChances(long score,int occupied,int capacity,bool risky)
        {
            int level=Difficulty(score);
            if(score<200&&occupied<capacity/2)return (risky?30:40,25);
            int recovery=occupied>=capacity/2?Math.Max(3,(risky?7:14)-level*2):0;
            int guided=Math.Max(5,(risky?20:30)-level*5);
            return (recovery,guided);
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
