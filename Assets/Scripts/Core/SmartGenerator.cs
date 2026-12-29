using System;
using System.Collections.Generic;

namespace NestPop.Core
{
    // Classic uses bounded opportunity sampling. Sprint retains the legacy draw.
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
            if(adaptive)return GenerateStrategic(board,next,score,0,0,null,out _);
            return GenerateForDifficulty(board,next,AvailableShapes(score),TrayDifficulty.Normal);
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


        // Intent is independent of solvability: even a combo tray may contain
        // traps, and a challenge is not allowed to start with an impossible draw.
        public enum TrayMode { Random, Constructor, Combo, Tactical, Preparation, Challenge, Rescue }
        private static readonly int[,] ModeWeights={
            {60,15,5,5,5,10,0},
            {40,15,15,15,5,10,0},
            {25,15,20,15,10,10,5},
            {15,15,20,15,10,10,15}
        };
        public const int HistorySize=16;
        public const int StrategicBudget=1600;
        private const int CandidateBudget=240, CandidateCount=14;
        private const int OrdinaryCandidates=5, PressureCandidates=9;

        public static TrayMode ChooseMode(int occupied,uint roll)
        {
            int row=occupied<=4?0:occupied<=8?1:occupied<=12?2:3;
            int value=(int)(roll%100u);
            for(int i=0;i<7;i++)
            {
                value-=ModeWeights[row,i];
                if(value<0)return (TrayMode)i;
            }
            return TrayMode.Random;
        }

        public struct TrayPotential
        {
            public bool Complete;
            public int Nodes,FirstMoves,WinningFirstMoves,WinningPaths,DeadPaths;
            public int MaxClears,MinClears,MaxCombo,MaxChain,MaxJoins,UsefulPieces,MinUsefulPieces;
            public int PreparedStacks,ComboPaths,ContinuationPaths,BestFreeCells,FutureReady,ContinuedClears;
            public long ScorePotential;
            public uint OutcomeKinds;
            public int ForcedPlacements=>Game.TraySize-MaxJoins;
            public bool Playable=>WinningPaths>0;
            public TrayDifficulty Difficulty=>DeadPaths==0?TrayDifficulty.Free:
                WinningFirstMoves==1&&FirstMoves>1?TrayDifficulty.Critical:
                WinningFirstMoves*2<=FirstMoves?TrayDifficulty.Hard:TrayDifficulty.Normal;
        }

        public struct GenerationReport
        {
            public TrayMode Mode;
            public TrayDifficulty Target;
            public TrayPotential Potential;
            public int Occupied,Attempts,Nodes,Pressure,ForecastNodes;
            public bool Fallback,IndependentDraw;
            public override string ToString()
            {
                var p=Potential;
                return $"mode={Mode} target={Target} actual={(p.Complete&&p.Playable?p.Difficulty.ToString():"unknown")} occupied={Occupied} pressure={Pressure} clears={p.MaxClears} combo={p.MaxCombo} joins={p.MaxJoins} useful={p.UsefulPieces} prepared={p.PreparedStacks} comboPaths={p.ComboPaths} continuationPaths={p.ContinuationPaths} forcedPlacements={p.ForcedPlacements} scorePotential={p.ScorePotential} winningFirst={p.WinningFirstMoves}/{p.FirstMoves} attempts={Attempts} nodes={Nodes} complete={p.Complete} fallback={Fallback}";
            }
        }

        // Sorted single-layer codes: invariant to the displayed tray order.
        public static int TraySignature(Piece[] tray)
        {
            int a=(int)tray[0].Shape*4+tray[0].Inner;
            int b=(int)tray[1].Shape*4+tray[1].Inner;
            int c=(int)tray[2].Shape*4+tray[2].Inner;
            if(a>b){int t=a;a=b;b=t;}
            if(b>c){int t=b;b=c;c=t;}
            if(a>b){int t=a;a=b;b=t;}
            return a*576+b*24+c;
        }

        public static Piece[] GenerateStrategic(Piece[] board,Func<uint> next,long score,int combo,
            int refillCount,int[] history,out GenerationReport report,int crowdedTrays=0,int previousOccupied=0,int previousMode=-1)
        {
            // V3.1: fixed proposal probabilities, no pressure or occupancy target.
            int shapes=AvailableShapes(score);
            int occupied=CountOccupied(board),free=board.Length-occupied;
            var work=new Piece[board.Length];
            var parts=new Piece[board.Length*2+shapes*4];
            var destinations=new int[parts.Length];
            var weights=new int[parts.Length];
            var shapeCounts=new int[6];
            var candidate=new Piece[Game.TraySize];
            var best=new Piece[Game.TraySize];
            var seen=new int[CandidateCount];
            int seenCount=0,budget=StrategicBudget,totalWeight=0;
            bool independent=next()%100u<35u,found=false;
            int forecastBudget=2100;
            var futureBoard=new Piece[board.Length];
            var futureTray=new Piece[Game.TraySize];
            report=new GenerationReport{Mode=TrayMode.Random,Target=TrayDifficulty.Normal,Occupied=occupied};
            int limit=free>=3?5:10;
            for(int attempt=0;attempt<limit&&budget>0;attempt++)
            {
                report.Attempts++;
                bool raw=independent&&attempt<3;
                // Raw deals are truly independent if playable. Otherwise
                // sample mixed deals; a constructed witness is a last resort.
                if(free<3&&attempt>=5)
                {
                    if(!BuildIntent(board,work,candidate,next,shapes,TrayMode.Tactical,attempt,
                        parts,destinations,weights,shapeCounts,true))continue;
                }
                else BuildMixedTray(board,work,candidate,next,shapes,!raw);
                int signature=TraySignature(candidate);
                bool duplicate=false;
                for(int i=0;i<seenCount;i++)if(seen[i]==signature){duplicate=true;break;}
                if(duplicate)continue;
                seen[seenCount++]=signature;
                int allowance=Math.Min(CandidateBudget,budget),remaining=allowance;
                Array.Copy(board,work,board.Length);
                var p=EvaluatePotential(work,candidate,combo,ref remaining);
                budget-=allowance-remaining;
                if(!p.Playable)continue;
                int forecastAllowance=Math.Min(150,forecastBudget),forecastRemaining=forecastAllowance;
                int forecast=Forecast(board,candidate,shapes,combo,work,futureBoard,futureTray,ref forecastRemaining);
                forecastBudget-=forecastAllowance-forecastRemaining;
                if(raw)
                {
                    // Do not optimize a lucky or unlucky independent draw.
                    Array.Copy(candidate,best,best.Length);report.Potential=p;
                    report.IndependentDraw=true;found=true;break;
                }
                // Weighted reservoir lottery: every playable candidate retains
                // a chance. No reward for maximum clears, joins, or combo.
                int weight=OpportunityWeight(p,signature,history,forecast);
                totalWeight+=weight;
                if(next()%(uint)totalWeight<(uint)weight)
                {
                    Array.Copy(candidate,best,best.Length);
                    report.Potential=p;report.Mode=TrayMode.Tactical;found=true;
                }
            }
            report.Nodes=StrategicBudget-budget;
            report.ForecastNodes=2100-forecastBudget;
            if(!found)
            {
                best=BuildRecovery(board,next,shapes)??BuildRecovery(board,next,6)
                    ??throw new InvalidOperationException("Invalid board: no recovery sequence");
                int remaining=CandidateBudget;
                report.Potential=AnalyzePotential(board,best,combo,ref remaining);
                report.Nodes+=CandidateBudget-remaining;report.Fallback=true;
            }
            for(int i=best.Length-1;i>0;i--)
            {
                int j=(int)(next()%(uint)(i+1));var t=best[i];best[i]=best[j];best[j]=t;
            }
            return best;
        }

        // Adaptive deals offer two or three compatible pieces (80% three).
        // Each offer is chosen uniformly among distinct compatible layer codes,
        // never by whether it clears a root. Random slots remain unconditional.
        private static void BuildMixedTray(Piece[] board,Piece[] work,Piece[] tray,
            Func<uint> next,int shapes,bool adaptive)
        {
            Array.Copy(board,work,board.Length);
            int mask=0;
            if(adaptive)
            {
                mask=7;
                if(next()%100u>=80u)mask^=1<<(int)(next()%3u);
            }
            for(int i=0;i<tray.Length;i++)
            {
                int code=(int)(next()%(uint)(shapes*4));
                if((mask&(1<<i))!=0)
                {
                    uint options=0;
                    foreach(var root in work)
                    {
                        if(root==null||(int)root.Shape>=shapes)continue;
                        int offset=(int)root.Shape*4;
                        if(root.Inner>0)options|=1u<<(offset+root.Inner-1);
                        if(root.Outer<3)options|=1u<<(offset+root.Outer+1);
                    }
                    int count=0;
                    for(uint bits=options;bits!=0;bits&=bits-1u)count++;
                    if(count>0)
                    {
                        int pick=(int)(next()%(uint)count);
                        for(int n=0;n<shapes*4;n++)
                            if((options&(1u<<n))!=0&&pick--==0){code=n;break;}
                    }
                }
                var piece=Piece.Cached((Shape)(code/4),code%4,code%4);
                tray[i]=piece;
                int empty=-1;bool placed=false;
                for(int j=0;j<work.Length;j++)
                {
                    if(work[j]==null){if(empty<0)empty=j;continue;}
                    var joined=Piece.Join(work[j],piece);
                    if(joined==null)continue;
                    work[j]=joined.Complete?null:joined;placed=true;break;
                }
                if(!placed&&empty>=0)work[empty]=piece;
            }
        }

        // Sample three legal play styles, then two subsequent hypothetical deals.
        // Forecast never advances the live RNG or commits a future deal.
        private static int Forecast(Piece[] board,Piece[] tray,int shapes,int combo,
            Piece[] work,Piece[] scratch,Piece[] future,ref int budget)
        {
            int viable=0,styles=0;
            uint seed=unchecked((uint)TraySignature(tray)+0x9E3779B9u);
            for(int style=0;style<3&&budget>=30;style++)
            {
                Array.Copy(board,work,board.Length);
                int streak=combo;
                if(!ForecastPlay(work,tray,style,ref streak))continue;
                styles++;
                bool survives=true;
                for(int horizon=0;horizon<2;horizon++)
                {
                    if(budget<15){survives=false;break;}
                    // Independent random draw plus one compatible proposal.
                    for(int i=0;i<future.Length;i++)
                    {
                        seed=ForecastNext(seed);
                        int n=(int)(seed%(uint)(shapes*4));
                        future[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                    }
                    int compatible=0;
                    Piece offer=null;
                    for(int i=0;i<work.Length;i++)
                    {
                        var root=work[i];
                        if(root==null||(int)root.Shape>=shapes)continue;
                        for(int side=0;side<2;side++)
                        {
                            int layer=side==0?root.Inner-1:root.Outer+1;
                            if(layer<0||layer>3)continue;
                            seed=ForecastNext(seed);
                            if(seed%(uint)++compatible==0)offer=Piece.Cached(root.Shape,layer,layer);
                        }
                    }
                    if(offer!=null&&horizon==0)future[0]=offer;
                    Array.Copy(work,scratch,work.Length);
                    int allowance=Math.Min(25,budget),remaining=allowance;
                    var p=EvaluatePotential(scratch,future,streak,ref remaining);
                    budget-=allowance-remaining;
                    if(!p.Playable||!ForecastPlay(work,future,style,ref streak)){survives=false;break;}
                }
                if(survives)viable++;
            }
            // Small capped bonus for robust alternatives, never a survival guarantee.
            return styles*2+viable*4;
        }

        private static uint ForecastNext(uint x)
        {
            x^=x<<13;x^=x>>17;x^=x<<5;return x;
        }

        private static bool ForecastPlay(Piece[] board,Piece[] tray,int style,ref int combo)
        {
            int mask=0;
            for(int step=0;step<tray.Length;step++)
            {
                int best=int.MinValue,slot=-1,cell=-1;
                Piece selected=null;
                for(int i=0;i<tray.Length;i++)
                {
                    if((mask&(1<<i))!=0)continue;
                    for(int j=0;j<board.Length;j++)
                    {
                        var root=board[j];
                        var joined=root==null?tray[i]:Piece.Join(root,tray[i]);
                        if(joined==null)continue;
                        int rank=style==0?(root==null?0:joined.Complete?40:20):
                            style==1?(root==null?0:joined.Complete?30+Math.Min(combo,10)*3:joined.Outer-joined.Inner==2?25:10):
                            (root==null?8:joined.Complete?15:joined.Outer-joined.Inner==2?30:20);
                        if(rank>best){best=rank;slot=i;cell=j;selected=joined;}
                    }
                }
                if(slot<0)return false;
                mask|=1<<slot;
                board[cell]=selected.Complete?null:selected;
                combo=selected.Complete?(combo==int.MaxValue?combo:combo+1):0;
            }
            return true;
        }

        private static int OpportunityWeight(TrayPotential p,int signature,int[] history,int forecast)
        {
            int types=0;
            for(uint bits=p.OutcomeKinds;bits!=0;bits&=bits-1u)types++;
            int weight=100+Math.Min(3,types)*8+Math.Min(3,p.WinningFirstMoves)*4;
            // Forecast contributes at most six lottery tickets, not a survival target.
            return Math.Max(20,weight+forecast/3-Math.Min(80,HistoryPenalty(signature,history)));
        }

        public static int SessionPressure(int refillCount)=>refillCount<12?0:refillCount<28?1:refillCount<50?2:3;

        public static Piece[] GenerateForMode(Piece[] board,Func<uint> next,int shapes,TrayMode mode,
            TrayDifficulty target,int combo,int[] history,out GenerationReport report)
        {
            shapes=Math.Max(1,Math.Min(6,shapes));
            int occupied=CountOccupied(board),free=board.Length-occupied;
            var work=new Piece[board.Length];
            // Reuse scratch arrays throughout the refill. No per-search-node
            // dictionaries, lists, delegates or board allocations.
            var parts=new Piece[board.Length*2+shapes*4];
            var destinations=new int[parts.Length];
            var weights=new int[parts.Length];
            var shapeCounts=new int[6];
            var candidate=new Piece[Game.TraySize];
            var best=new Piece[Game.TraySize];
            var seen=new int[CandidateCount];
            int seenCount=0,budget=StrategicBudget,bestRank=int.MinValue;
            bool found=false;
            TrayPotential bestPotential=default;
            report=new GenerationReport{Mode=mode,Target=target,Occupied=occupied};
            // Ordinary trays sample fewer alternatives; do not silently optimize
            // every deal. Packed boards get additional attempts for solvability.
            int limit=mode==TrayMode.Combo||mode==TrayMode.Rescue?CandidateCount:
                free<=7?PressureCandidates:OrdinaryCandidates;
            for(int attempt=0;attempt<limit&&budget>0;attempt++)
            {
                report.Attempts++;
                bool raw=mode==TrayMode.Random&&(free>=8||attempt%2==0)||mode==TrayMode.Challenge&&attempt%3!=2
                    ||mode==TrayMode.Tactical&&attempt%2==0
                    ||(mode==TrayMode.Constructor||mode==TrayMode.Preparation)&&attempt%3==2;
                if(raw)
                {
                    for(int i=0;i<candidate.Length;i++)
                    {
                        int n=(int)(next()%(uint)(shapes*4));
                        candidate[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                    }
                    if(free<3&&attempt%3==1)AddCompatibleLayer(board,candidate,next,shapes);
                }
                else if(!BuildIntent(board,work,candidate,next,shapes,mode,attempt,parts,destinations,weights,shapeCounts))
                    continue;

                int signature=TraySignature(candidate);
                bool duplicate=false;
                for(int i=0;i<seenCount;i++)if(seen[i]==signature){duplicate=true;break;}
                if(duplicate)continue;
                seen[seenCount++]=signature;
                int allowance=Math.Min(CandidateBudget,budget),remaining=allowance;
                Array.Copy(board,work,board.Length);
                var p=EvaluatePotential(work,candidate,combo,ref remaining);
                budget-=allowance-remaining;
                if(!p.Playable)continue;
                int penalty=HistoryPenalty(signature,history);
                int rank=Rank(mode,target,p,free,combo)-penalty;
                if(!found||rank>bestRank)
                {
                    found=true;bestRank=rank;bestPotential=p;
                    Array.Copy(candidate,best,candidate.Length);
                }
                // Stop at a good-enough witness instead of seeking maximum help.
                // Random draws stay genuinely random, even if a lucky combo exists.
                if(mode==TrayMode.Random&&penalty<20&&(free>=3||p.Complete&&p.Difficulty==target))break;
                if(mode==TrayMode.Combo&&p.Complete&&p.MaxChain==3&&penalty<20)break;
                if(p.Complete&&penalty<20&&mode!=TrayMode.Combo&&mode!=TrayMode.Random&&
                    mode!=TrayMode.Rescue&&MeetsIntent(mode,p,free,combo)&&
                    (mode==TrayMode.Challenge?p.Difficulty==target:free>=3||p.Difficulty==target))break;
            }
            if(!found)
            {
                var fallback=BuildRecovery(board,next,shapes,true)??BuildRecovery(board,next,6,true)
                    ??throw new InvalidOperationException("Invalid board: no recovery sequence");
                Array.Copy(fallback,best,best.Length);
                // The recovery sequence itself is a witness; this extra capped
                // evaluation is diagnostics, not a condition for returning it.
                int remaining=CandidateBudget;
                bestPotential=AnalyzePotential(board,best,combo,ref remaining);
                report.Nodes=StrategicBudget-budget+CandidateBudget-remaining;
                report.Fallback=true;
            }
            else report.Nodes=StrategicBudget-budget;
            report.Potential=bestPotential;
            report.Fallback|=!MeetsIntent(mode,bestPotential,free,combo);
            // Randomize the display order independently of the construction.
            for(int i=best.Length-1;i>0;i--)
            {
                int j=(int)(next()%(uint)(i+1));var t=best[i];best[i]=best[j];best[j]=t;
            }
            return best;
        }

        private static int CountReady(Piece[] board,int shapes)
        {
            int n=0;
            foreach(var p in board)if(p!=null&&(int)p.Shape<shapes&&p.Outer-p.Inner==2)n++;
            return n;
        }

        private static bool MeetsIntent(TrayMode mode,TrayPotential p,int free,int combo)
        {
            switch(mode)
            {
                case TrayMode.Constructor:return p.UsefulPieces>=2&&p.MaxJoins>=1;
                case TrayMode.Combo:return p.MaxChain>=2||combo>0&&p.ContinuationPaths>0;
                case TrayMode.Tactical:return p.UsefulPieces>=2&&(p.MinUsefulPieces<p.UsefulPieces||p.DeadPaths>0||p.MinClears<p.MaxClears);
                case TrayMode.Preparation:return p.PreparedStacks>0;
                case TrayMode.Challenge:return p.DeadPaths>0||p.MinUsefulPieces<p.UsefulPieces||p.MinClears<p.MaxClears;
                case TrayMode.Rescue:return p.BestFreeCells>free;
                default:return p.Playable;
            }
        }

        private static int Rank(TrayMode mode,TrayDifficulty target,TrayPotential p,int free,int combo)
        {
            int difficulty=p.Complete?(int)p.Difficulty:0;
            int distance=Math.Abs(difficulty-(int)target);
            int rank=(p.Complete?30:0)-distance*(free<3?22:5);
            int spread=(p.UsefulPieces-p.MinUsefulPieces)*8+(p.MaxClears-p.MinClears)*6;
            // Reward useful moves on crowded boards without guaranteeing clears.
            if(free<=7&&mode!=TrayMode.Challenge)rank+=p.MaxClears*8+p.MaxJoins*4;
            if(mode==TrayMode.Preparation||mode==TrayMode.Constructor)rank+=Math.Min(3,p.FutureReady)*8;
            if(mode==TrayMode.Combo&&combo>0&&p.ContinuationPaths>0)rank+=50+p.ContinuedClears*15;
            switch(mode)
            {
                case TrayMode.Random:return rank;
                case TrayMode.Constructor:return rank+Math.Min(2,p.UsefulPieces)*20+
                    Math.Min(1,p.PreparedStacks)*10;
                case TrayMode.Combo:return rank+p.MaxChain*110+p.MaxClears*42+
                    (combo>0&&p.ContinuationPaths>0?65:0)+Math.Min(8,p.ComboPaths)*3+p.UsefulPieces*8;
                case TrayMode.Tactical:return rank+Math.Min(2,p.UsefulPieces)*12+spread+
                    (p.DeadPaths>0?18:0);
                case TrayMode.Preparation:return rank+Math.Min(1,p.PreparedStacks)*55+
                    Math.Min(2,p.UsefulPieces)*10;
                case TrayMode.Challenge:return rank+difficulty*25+spread+
                    (p.DeadPaths>0?28:0)-p.MaxClears*22-p.MaxChain*12-
                    p.MaxJoins*8;
                case TrayMode.Rescue:return rank+Math.Max(0,p.BestFreeCells-free)*65+p.MaxClears*20;
                default:return rank;
            }
        }

        private static int HistoryPenalty(int signature,int[] history)
        {
            if(history==null)return 0;
            int penalty=0;
            int a=signature/576/4,b=signature/24%24/4,c=signature%24/4;
            int count=Math.Min(history.Length,HistorySize);
            for(int i=0;i<count;i++)
            {
                int old=history[i];
                if(old<0)continue;
                if(old==signature)penalty+=i<2?95:45;
                else if(old/576/4==a&&old/24%24/4==b&&old%24/4==c)penalty+=i<2?12:4;
            }
            return penalty;
        }

        private static bool BuildIntent(Piece[] board,Piece[] work,Piece[] tray,Func<uint> next,
            int shapes,TrayMode mode,int attempt,Piece[] parts,int[] destinations,int[] weights,int[] shapeCounts,bool opportunities=false)
        {
            Array.Copy(board,work,board.Length);
            for(int slot=0;slot<tray.Length;slot++)
            {
                Array.Clear(shapeCounts,0,shapeCounts.Length);
                int empty=-1;
                for(int j=0;j<work.Length;j++)
                {
                    if(work[j]==null){if(empty<0)empty=j;}
                    else shapeCounts[(int)work[j].Shape]++;
                }
                int count=0,total=0;
                ulong seenInner=0,seenOuter=0;
                bool preferClear=false;
                if(!opportunities&&(mode==TrayMode.Combo||mode==TrayMode.Rescue&&slot==0))
                    preferClear=attempt%3!=2&&CountReady(work,shapes)>0;
                // Empty placements are weighted by shape availability but have
                // a nonzero chance for every unlocked shape and every layer.
                if(empty>=0&&!preferClear)
                {
                    for(int s=0;s<shapes;s++)
                    for(int layer=0;layer<4;layer++)
                    {
                        int w=mode==TrayMode.Challenge?14:mode==TrayMode.Rescue?2:mode==TrayMode.Tactical?10:8;
                        if(opportunities)w=8;
                        w+=Math.Min(1,shapeCounts[s]);
                        parts[count]=Piece.Cached((Shape)s,layer,layer);destinations[count]=empty;
                        weights[count++]=w;total+=w;
                    }
                }
                for(int j=0;j<work.Length;j++)
                {
                    var root=work[j];
                    if(root==null||(int)root.Shape>=shapes)continue;
                    for(int side=0;side<2;side++)
                    {
                        int layer=side==0?root.Inner-1:root.Outer+1;
                        if(layer<0||layer>3)continue;
                        var part=Piece.Cached(root.Shape,layer,layer);
                        var joined=Piece.Join(root,part);
                        bool clear=joined.Complete,prepare=joined.Outer-joined.Inner==2;
                        if(preferClear&&!clear)continue;
                        int w;
                        switch(mode)
                        {
                            case TrayMode.Constructor:w=clear?10:prepare?25:18;break;
                            case TrayMode.Combo:w=clear?80:prepare?44:12;break;
                            case TrayMode.Tactical:w=clear?6:prepare?15:10;break;
                            case TrayMode.Preparation:w=clear?2:prepare?38:14;break;
                            case TrayMode.Challenge:w=clear?2:6;break;
                            case TrayMode.Rescue:w=clear?65:prepare?35:20;break;
                            default:w=10;break;
                        }
                        if(opportunities)w=12;
                        // Avoid giving identical crowded roots extra lottery
                        // tickets; their physical cells are interchangeable.
                        int code=(int)root.Shape*10+root.Outer*(root.Outer+1)/2+root.Inner;
                        ulong flag=1UL<<code;
                        if(side==0){if((seenInner&flag)!=0)continue;seenInner|=flag;}
                        else{if((seenOuter&flag)!=0)continue;seenOuter|=flag;}
                        parts[count]=part;destinations[count]=j;weights[count++]=w;total+=w;
                    }
                }
                if(count==0)return false;
                int roll=(int)(next()%(uint)total),pick=0;
                while(roll>=weights[pick])roll-=weights[pick++];
                int cell=destinations[pick];
                var selected=parts[pick];
                tray[slot]=selected;
                var result=work[cell]==null?selected:Piece.Join(work[cell],selected);
                work[cell]=result.Complete?null:result;
            }
            return true;
        }

        public static TrayPotential AnalyzePotential(Piece[] board,Piece[] tray,int combo,ref int budget)
        {
            return EvaluatePotential((Piece[])board.Clone(),tray,combo,ref budget);
        }

        private static TrayPotential EvaluatePotential(Piece[] work,Piece[] tray,int combo,ref int budget)
        {
            var p=new TrayPotential{Complete=true,MinClears=Game.TraySize+1,MinUsefulPieces=Game.TraySize+1};
            int before=budget;
            ExplorePotential(work,tray,0,0,CountOccupied(work),Math.Max(0,combo),0,0,0,0,0,0,0u,0u,false,0L,ref p,ref budget);
            p.Nodes=before-budget;
            if(!p.Playable){p.MinClears=0;p.MinUsefulPieces=0;}
            return p;
        }

        // Unlike a board-only memo, this path-aware DFS does not conflate
        // sequences with different clear streaks or preparations. Equivalent
        // physical cells and equal unused pieces are skipped at each depth.
        private static bool ExplorePotential(Piece[] work,Piece[] tray,int mask,int depth,int occupied,
            int combo,int chain,int bestCombo,int bestChain,int clears,int joins,int useful,uint preparedRoots,
            uint freshRoots,bool extendsCombo,long score,ref TrayPotential p,ref int budget)
        {
            if(budget<=0){p.Complete=false;return false;}
            budget--;
            if(depth==tray.Length)
            {
                p.WinningPaths++;
                p.OutcomeKinds|=1u<<(clears*4+joins);
                p.MaxClears=Math.Max(p.MaxClears,clears);p.MinClears=Math.Min(p.MinClears,clears);
                p.MaxCombo=Math.Max(p.MaxCombo,bestCombo);p.MaxChain=Math.Max(p.MaxChain,bestChain);
                p.MaxJoins=Math.Max(p.MaxJoins,joins);
                p.UsefulPieces=Math.Max(p.UsefulPieces,useful);p.MinUsefulPieces=Math.Min(p.MinUsefulPieces,useful);
                int prepared=0;
                for(uint bits=preparedRoots;bits!=0;bits&=bits-1u)prepared++;
                p.PreparedStacks=Math.Max(p.PreparedStacks,prepared);
                p.BestFreeCells=Math.Max(p.BestFreeCells,work.Length-occupied);
                p.ScorePotential=Math.Max(p.ScorePotential,score);
                if(extendsCombo){p.ContinuationPaths++;p.ContinuedClears=Math.Max(p.ContinuedClears,Math.Min(clears,bestCombo));}
                int ready=0;foreach(var root in work)if(root!=null&&root.Outer-root.Inner==2)ready++;
                p.FutureReady=Math.Max(p.FutureReady,ready);
                if(bestChain>=2||extendsCombo)p.ComboPaths++;
                return true;
            }
            bool any=false,win=false;
            for(int i=0;i<tray.Length;i++)
            {
                if((mask&(1<<i))!=0)continue;
                bool duplicate=false;
                for(int k=0;k<i;k++)if((mask&(1<<k))==0&&tray[k].Shape==tray[i].Shape&&
                    tray[k].Inner==tray[i].Inner&&tray[k].Outer==tray[i].Outer){duplicate=true;break;}
                if(duplicate)continue;
                int nextMask=mask|(1<<i);
                bool emptySeen=false;
                // Identical roots with different tray-origin flags are not
                // equivalent for the useful-piece metric.
                ulong seenOld=0,seenFresh=0,seenPrepared=0;
                for(int j=0;j<work.Length;j++)
                {
                    var old=work[j];
                    uint bit=1u<<j;
                    bool fresh=(freshRoots&bit)!=0;
                    Piece joined;
                    if(old==null)
                    {
                        if(emptySeen)continue;emptySeen=true;joined=tray[i];
                    }
                    else
                    {
                        joined=Piece.Join(old,tray[i]);
                        if(joined==null)continue;
                        int code=(int)old.Shape*10+old.Outer*(old.Outer+1)/2+old.Inner;
                        ulong flag=1UL<<code;
                        if(fresh){if((seenFresh&flag)!=0)continue;seenFresh|=flag;}
                        else if((preparedRoots&bit)!=0){if((seenPrepared&flag)!=0)continue;seenPrepared|=flag;}
                        else{if((seenOld&flag)!=0)continue;seenOld|=flag;}
                    }
                    any=true;
                    bool clear=joined.Complete,joining=old!=null;
                    int nextCombo=clear?(combo==int.MaxValue?combo:combo+1):0;
                    int nextChain=clear?chain+1:0;
                    long gain=clear?1000L*nextCombo:joining?(joined.Outer-joined.Inner==2?250L:150L):25L;
                    work[j]=clear?null:joined;
                    if(depth==0)p.FirstMoves++;
                    bool child=ExplorePotential(work,tray,nextMask,depth+1,occupied+(old==null?1:clear?-1:0),
                        nextCombo,nextChain,Math.Max(bestCombo,nextCombo),Math.Max(bestChain,nextChain),
                        clears+(clear?1:0),joins+(joining?1:0),useful+(joining?(fresh?2:1):0),
                        clear?preparedRoots&~bit:joining&&joined.Outer-joined.Inner==2?preparedRoots|bit:preparedRoots,
                        old==null?freshRoots|bit:freshRoots&~bit,extendsCombo||depth==0&&clear&&combo>0,
                        score+gain,ref p,ref budget);
                    work[j]=old;
                    if(depth==0&&child)p.WinningFirstMoves++;
                    win|=child;
                    if(!p.Complete)return win;
                }
            }
            if(!any)p.DeadPaths++;
            return win;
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
        private static Piece[] BuildRecovery(Piece[] board,Func<uint> next,int shapes,bool strategic=false)
        {
            var roots=new List<Piece>();
            foreach(var p in board)if(p!=null)roots.Add(p);
            var result=new Piece[Game.TraySize];
            for(int i=0;i<result.Length;i++)
            {
                // If a free cell exists, consume it with an unconditioned draw.
                if(roots.Count<board.Length&&(!strategic||roots.Count<9))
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
                var choices=strategic&&clears.Count>0?clears:partial.Count>0?partial:clears;
                if(choices.Count==0)
                {
                    if(roots.Count>=board.Length)return null;
                    int n=(int)(next()%(uint)(shapes*4));
                    result[i]=Piece.Cached((Shape)(n/4),n%4,n%4);
                    roots.Add(result[i]);continue;
                }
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
