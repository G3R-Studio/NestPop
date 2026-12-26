using System;
using System.Collections.Generic;

namespace NestPop.Core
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
            int free=board.Length-CountOccupied(board);
            // Do not generate recovery pieces while there is room for a raw
            // random tray. On a spacious board every tray is playable.
            if(free>=3)return RandomTray(next,shapes);

            // Occasional relief on a completely packed board: three distinct
            // nearly complete stacks can be cleared with one tray.
            if(free==0)
            {
                var triple=TryTripleClear(board,next,shapes);
                if(triple!=null)return triple;
            }

            int budget=6000;
            Piece[] best=null,knownPlayable=null;
            int bestDistance=int.MaxValue, fallbackRank=int.MaxValue;
            var seen=new HashSet<int>(24);
            for(int attempt=0;attempt<24&&budget>0;attempt++)
            {
                // Raw candidates first. Under pressure, mix in a single
                // compatible layer rather than completing entire stacks.
                var candidate=RandomTray(next,shapes);
                if(attempt%3==2)AddCompatibleLayer(board,candidate,next,shapes);
                // Three fixed tray slots: sort scalar codes without allocating an array.
                int a=(int)candidate[0].Shape*4+candidate[0].Inner;
                int b=(int)candidate[1].Shape*4+candidate[1].Inner;
                int c=(int)candidate[2].Shape*4+candidate[2].Inner;
                if(a>b){int tmp=a;a=b;b=tmp;}
                if(b>c){int tmp=b;b=c;c=tmp;}
                if(a>b){int tmp=a;a=b;b=tmp;}
                int key=a*576+b*24+c;
                if(!seen.Add(key))continue;
                // Give each candidate a separate cap; one complex state
                // must not exhaust the entire refill budget.
                int allowance=Math.Min(500,budget),remaining=allowance;
                var analysis=AnalyzeTray(board,candidate,ref remaining);
                budget-=allowance-remaining;
                // Reaching a terminal state proves solvability even if the
                // full classification could not be completed.
                if(analysis.Solution==null)continue;
                if(!analysis.Complete||analysis.WinningFirstMoves==0)
                {
                    if(knownPlayable==null)knownPlayable=candidate;
                    continue;
                }
                var level=Classify(analysis);
                // Prefer a fully classified fallback closest to the requested difficulty.
                int rank=Math.Abs((int)level-(int)target);
                if(rank<fallbackRank){knownPlayable=candidate;fallbackRank=rank;}
                if((int)level>(int)target)continue;
                int distance=(int)target-(int)level;
                // Keep the first equally suitable random candidate. Never
                // rank candidates by how much space they clear.
                if(distance<bestDistance){best=candidate;bestDistance=distance;}
                if(distance==0)return candidate;
            }
            if(best!=null)return best;
            if(knownPlayable!=null)return knownPlayable;
            // Last resort only: construct a legal sequence, preferring
            // empty cells and non-clearing joins instead of automatic clears.
            return BuildRecovery(board,next,shapes)??BuildRecovery(board,next,6)
                ??throw new InvalidOperationException("Invalid board: no recovery sequence");
        }

        private static Piece[] TryTripleClear(Piece[] board,Func<uint> next,int shapes)
        {
            var options=new List<Piece>(board.Length);
            foreach(var root in board)
            {
                if(root==null||(int)root.Shape>=shapes)continue;
                // Only an outer or inner missing layer can finish a stack.
                if(root.Outer==2&&root.Inner==0)options.Add(Piece.Cached(root.Shape,3,3));
                else if(root.Outer==3&&root.Inner==1)options.Add(Piece.Cached(root.Shape,0,0));
            }
            if(options.Count<Game.TraySize||next()%100u>=25u)return null;
            var tray=new Piece[Game.TraySize];
            // Each option represents a distinct board cell, even if its
            // missing piece is identical to another cell's missing piece.
            for(int i=0;i<tray.Length;i++)
            {
                int j=(int)(next()%(uint)options.Count);
                tray[i]=options[j];options.RemoveAt(j);
            }
            return tray;
        }

        private static void AddCompatibleLayer(Piece[] board,Piece[] tray,Func<uint> next,int shapes)
        {
            var options=new List<Piece>(shapes*4);
            for(int s=0;s<shapes;s++)
            for(int n=0;n<4;n++)
            {
                var part=Piece.Cached((Shape)s,n,n);
                foreach(var root in board)
                    if(Piece.CanJoin(root,part)){options.Add(part);break;}
            }
            if(options.Count>0)tray[(int)(next()%(uint)tray.Length)]=options[(int)(next()%(uint)options.Count)];
        }

        private static int CountOccupied(Piece[] board)
        {
            int count=0;foreach(var p in board)if(p!=null)count++;return count;
        }

        public struct TrayAnalysis
        {
            public bool Complete;
            // A concrete witness: each entry is tray slot * BoardSize + cell index.
            // Set only when all tray slots have been legally consumed.
            public int[] Solution;
            public int FirstMoves,WinningFirstMoves,WinningStates,DeadStates,DeadAfterTwo,BestFreeCells,MaxPlaced;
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
        // Every edge consumes exactly one tray part; existing roots cannot move.
        public static TrayAnalysis AnalyzeTray(Piece[] board,Piece[] tray,ref int budget)
        {
            // Use physical board cells for simulation; canonical keys only deduplicate
            // equivalent positions. Never mutate the caller's board.
            var cells=(Piece[])board.Clone();
            var memo=new Dictionary<(ulong,ulong,ulong),bool>();
            var winning=new HashSet<(ulong,ulong,ulong)>();
            var result=new TrayAnalysis{Complete=true};
            var childSets=new HashSet<(ulong,ulong,ulong)>[tray.Length];
            var path=new int[tray.Length];
            Analyze(cells,tray,0,CountOccupied(cells),memo,winning,childSets,path,ref result,ref budget,true);
            result.WinningStates=winning.Count;
            return result;
        }

        private static bool Analyze(Piece[] cells,Piece[] tray,int mask,int occupied,
            Dictionary<(ulong,ulong,ulong),bool> memo,HashSet<(ulong,ulong,ulong)> winning,
            HashSet<(ulong,ulong,ulong)>[] childSets,int[] path,ref TrayAnalysis result,ref int budget,bool first=false)
        {
            var key=StateKey(cells,mask);
            if(memo.TryGetValue(key,out bool cached))return cached;
            if(budget<=0){result.Complete=false;return false;}
            budget--;
            int placed=0;for(int i=0;i<tray.Length;i++)if((mask&(1<<i))!=0)placed++;
            result.MaxPlaced=Math.Max(result.MaxPlaced,placed);
            if(mask==(1<<tray.Length)-1)
            {
                if(result.Solution==null)result.Solution=(int[])path.Clone();
                winning.Add(key);result.BestFreeCells=Math.Max(result.BestFreeCells,cells.Length-occupied);
                memo[key]=true;return true;
            }
            bool any=false,win=false;
            var children=childSets[placed];
            if(children==null)childSets[placed]=children=new HashSet<(ulong,ulong,ulong)>();
            else children.Clear();
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0)continue;
                // Equal unused pieces are interchangeable. Keep one representative
                // per depth so difficulty counts logical choices, not tray positions.
                bool duplicate=false;
                for(int k=0;k<i;k++)
                    if((mask&(1<<k))==0&&tray[k].Shape==tray[i].Shape&&tray[k].Outer==tray[i].Outer&&tray[k].Inner==tray[i].Inner){duplicate=true;break;}
                if(duplicate)continue;
                int nextMask=mask|(1<<i);
                // All empty cells are equivalent for these rules. Explore one,
                // retaining its actual coordinate in the solution witness.
                if(occupied<cells.Length)
                {
                    int j=Array.IndexOf(cells,null);
                    cells[j]=tray[i];
                    var child=StateKey(cells,nextMask);
                    if(children.Add(child))
                    {
                        any=true;path[placed]=i*Game.BoardSize+j;
                        win|=Analyze(cells,tray,nextMask,occupied+1,memo,winning,childSets,path,ref result,ref budget);
                    }
                    cells[j]=null;
                    if(!result.Complete)return false;
                }
                for(int j=0;j<cells.Length;j++)
                {
                    var previous=cells[j];
                    if(previous==null)continue;
                    var merged=Piece.Join(previous,tray[i]);
                    if(merged==null)continue;
                    cells[j]=merged.Complete?null:merged;
                    var child=StateKey(cells,nextMask);
                    if(children.Add(child))
                    {
                        any=true;path[placed]=i*Game.BoardSize+j;
                        win|=Analyze(cells,tray,nextMask,occupied-(merged.Complete?1:0),memo,winning,childSets,path,ref result,ref budget);
                    }
                    cells[j]=previous;
                    if(!result.Complete)return false;
                }
            }
            if(!any)
            {
                result.DeadStates++;
                if(placed==2)result.DeadAfterTwo++;
            }
            memo[key]=win;
            if(first)
            {
                result.FirstMoves=children.Count;
                foreach(var child in children)if(memo.TryGetValue(child,out bool ok)&&ok)result.WinningFirstMoves++;
            }
            return win;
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

        // Construct a legal sequence only when random search fails. Avoid clearing
        // stacks unless necessary to guarantee a playable tray.
        private static Piece[] BuildRecovery(Piece[] board,Func<uint> next,int shapes)
        {
            var roots=new List<Piece>();
            foreach(var p in board)if(p!=null)roots.Add(p);
            var result=new Piece[Game.TraySize];
            for(int i=0;i<result.Length;i++)
            {
                // If a free cell exists, consume it with an unconditioned draw.
                if(roots.Count<board.Length)
                {
                    int n=(int)(next()%(uint)(shapes*4));
                    result[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                    roots.Add(result[i]);continue;
                }
                // On a full board pick a legal extension, preferring a partial
                // merge. A clear is used only when no partial join is possible.
                var partial=new List<(int index,Piece part)>();
                var clears=new List<(int index,Piece part)>();
                for(int j=0;j<roots.Count;j++)
                {
                    var root=roots[j];
                    if((int)root.Shape>=shapes)continue;
                    if(root.Inner>0)
                    {
                        var part=Piece.Cached(root.Shape,root.Inner-1,root.Inner-1);
                        (Piece.Join(root,part).Complete?clears:partial).Add((j,part));
                    }
                    if(root.Outer<3)
                    {
                        var part=Piece.Cached(root.Shape,root.Outer+1,root.Outer+1);
                        (Piece.Join(root,part).Complete?clears:partial).Add((j,part));
                    }
                }
                var choices=partial.Count>0?partial:clears;
                if(choices.Count==0)return null;
                var choice=choices[(int)(next()%(uint)choices.Count)];
                var joined=Piece.Join(roots[choice.index],choice.part);
                result[i]=choice.part;
                roots.RemoveAt(choice.index);
                if(!joined.Complete)roots.Add(joined);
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

        // 60 piece codes, up to 16 slots: packed canonical state, no collisions.
        private static (ulong,ulong,ulong) StateKey(Piece[] cells,int mask)
        {
            Span<int> codes=stackalloc int[Game.BoardSize];
            int count=0;
            foreach(var p in cells)
            {
                if(p==null)continue;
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
    }
}
