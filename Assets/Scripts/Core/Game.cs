using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace NestPop.Core
{
    public enum Shape { Circle, Square, Triangle, Diamond, Star, Cross }
    public sealed class Piece
    {
        public Shape Shape { get; }
        public int Outer { get; }
        public int Inner { get; }
        public Piece(Shape shape, int outer, int inner)
        {
            if (!Enum.IsDefined(typeof(Shape), shape) || inner < 0 || outer > 3 || inner > outer)
                throw new ArgumentException("Invalid piece");
            Shape = shape; Outer = outer; Inner = inner;
        }
        // Pieces are immutable; reuse canonical results in the lookahead search.
        private static readonly Piece[,,] Cache=BuildCache();
        private static Piece[,,] BuildCache()
        {
            var cache=new Piece[6,4,4];
            for(int s=0;s<6;s++)for(int o=0;o<4;o++)for(int i=0;i<=o;i++)cache[s,o,i]=new Piece((Shape)s,o,i);
            return cache;
        }
        internal static Piece Cached(Shape shape,int outer,int inner)=>Cache[(int)shape,outer,inner];
        public bool Complete => Outer == 3 && Inner == 0;
        public static bool CanJoin(Piece a,Piece b)=>a!=null&&b!=null&&a.Shape==b.Shape&&(a.Inner==b.Outer+1||b.Inner==a.Outer+1);
        public static Piece Join(Piece a, Piece b)
        {
            if (a == null || b == null || a.Shape != b.Shape) return null;
            if (a.Inner == b.Outer + 1) return Cached(a.Shape, a.Outer, b.Inner);
            if (b.Inner == a.Outer + 1) return Cached(a.Shape, b.Outer, a.Inner);
            return null;
        }
        public override string ToString() => string.Format(CultureInfo.InvariantCulture,"{0}:{1}:{2}",(int)Shape,Outer,Inner);
    }

    public sealed class Game
    {
        public const int BoardWidth = 4, BoardSize = BoardWidth*BoardWidth, TraySize = 3;
        private readonly Piece[] board = new Piece[BoardSize];
        private readonly Piece[] tray = new Piece[TraySize];
        private uint rng;
        private Piece[] dailySupply;
        private int dailyCursor;
        // Legacy v10 snapshot metadata. All placed pieces are immovable;
        // retain the original mask for byte-compatible saved puzzles.
        private uint fixedRoots;
        public bool IsFixed(int i)=>IsDailyPuzzle&&i>=0&&i<BoardSize&&board[i]!=null;
        public bool IsDailyPuzzle=>dailySupply!=null;
        public int DailyRemaining=>dailySupply==null?0:dailySupply.Length-dailyCursor+CountPieces(tray);
        public int Occupied=>CountPieces(board);
        private static int CountPieces(Piece[] pieces)
        {
            int count=0;
            for(int i=0;i<pieces.Length;i++)if(pieces[i]!=null)count++;
            return count;
        }
        public bool DailySolved=>IsDailyPuzzle&&DailyRemaining==0&&Occupied==0;
        private int refillCount;
        private int[] trayHistory;
        private int crowdedTrays, previousOccupied, previousMode=-1;
        public SmartGenerator.GenerationReport LastGeneration { get; private set; }
        public int RefillCount=>refillCount;
        // Initial deal is not a completed set; daily supply has its own persisted cursor.
        public int CompletedTraySets=>IsDailyPuzzle?System.Math.Max(0,(dailyCursor-1)/TraySize):System.Math.Max(0,refillCount-1);
        public bool AdaptiveDifficulty { get; private set; }
        public long Score { get; private set; }
        public int Combo { get; private set; }
        public Piece Board(int i) => board[i];
        public Piece Tray(int i) => tray[i];
        public Game(uint seed,bool adaptiveDifficulty=true) { rng=seed==0?1u:seed; AdaptiveDifficulty=adaptiveDifficulty; Refill(); }
        public static Game CreateDaily(uint seed,int level=1)
        {
            var g=new Game{rng=seed==0?1u:seed};
            // Construct a witness solution first. Every root receives exactly its
            // missing layers; randomly interleave valid extensions of different roots.
            int tier=level<=10?0:level<=25?1:level<=50?2:level<=100?3:level<=200?4:5;
            int count=4+tier*2+(int)(g.Next()%3u);
            int shapes=Math.Min(6,3+tier);
            // More single-layer roots at higher tiers mean longer completion chains.
            int singleChance=15+tier*14;
            var slots=Enumerable.Range(0,BoardSize).ToArray();
            for(int i=slots.Length-1;i>0;i--){int j=(int)(g.Next()%(uint)(i+1));int v=slots[i];slots[i]=slots[j];slots[j]=v;}
            var supply=new List<Piece>();
            var pending=new List<List<Piece>>();
            for(int i=0;i<count;i++)
            {
                var shape=(Shape)(g.Next()%(uint)shapes);
                int outer=1+(int)(g.Next()%3u),inner=outer-1;
                if(g.Next()%100u<(uint)singleChance)inner=outer;
                g.board[slots[i]]=Piece.Cached(shape,outer,inner);
                g.fixedRoots|=1u<<slots[i];
                var layers=new List<Piece>();
                for(int n=inner-1;n>=0;n--)layers.Add(Piece.Cached(shape,n,n));
                for(int n=outer+1;n<=3;n++)layers.Add(Piece.Cached(shape,n,n));
                if(layers.Count>0)pending.Add(layers);
            }
            // Randomly select the next root for each individual tray slot.
            // Retain a constructive solution: extensions of any given root
            // must remain in their legal order across tray boundaries.
            while(pending.Count>0)
            {
                int index=(int)(g.Next()%(uint)pending.Count);
                var layers=pending[index];
                supply.Add(layers[0]);layers.RemoveAt(0);
                if(layers.Count==0)pending.RemoveAt(index);
            }
            g.dailySupply=supply.ToArray();g.Refill();return g;
        }
        // Versioned, deterministic snapshot; no Unity dependencies.
        public string Save()
        {
            string snapshot=string.Join(";", new[]{"10",rng.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Score.ToString(System.Globalization.CultureInfo.InvariantCulture),Combo.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(",",board.Select(Encode)),string.Join(",",tray.Select(Encode)),AdaptiveDifficulty?"1":"0",refillCount.ToString(CultureInfo.InvariantCulture),dailySupply==null?"-":string.Join(",",dailySupply.Select(Encode)),dailyCursor.ToString(CultureInfo.InvariantCulture)});
            if(IsDailyPuzzle)return snapshot+";"+fixedRoots.ToString(CultureInfo.InvariantCulture);
            // Optional v10 extension. Old snapshots without history still load.
            if(trayHistory!=null)snapshot+=";h:"+string.Join(",",trayHistory.Select(n=>n.ToString(CultureInfo.InvariantCulture)));
            if(AdaptiveDifficulty&&trayHistory!=null)snapshot+=";v2:"+crowdedTrays+","+previousOccupied+","+previousMode;
            return snapshot;
        }
        private static string Encode(Piece p) => p == null ? "-" : p.ToString();
        private static Piece Decode(string s)
        {
            if(s=="-")return null;
            var fields=s.Split(':');
            if(fields.Length!=3)throw new FormatException();
            int shape=int.Parse(fields[0],CultureInfo.InvariantCulture);
            int outer=int.Parse(fields[1],CultureInfo.InvariantCulture),inner=int.Parse(fields[2],CultureInfo.InvariantCulture);
            if(shape<0||shape>=6||inner<0||outer>3||inner>outer||(outer==3&&inner==0))throw new FormatException();
            return Piece.Cached((Shape)shape,outer,inner);
        }
        private Game() {}
        public static bool TryLoad(string snapshot,out Game game)
        {
            game=null;
            if(string.IsNullOrEmpty(snapshot)||snapshot.Length>4096)return false;
            try
            {
                var f=snapshot.Split(';');
                if((f.Length!=10&&f.Length!=11&&f.Length!=12)||f[0]!="10"||(f[6]!="0"&&f[6]!="1"))return false;
                var restored=new Game{rng=uint.Parse(f[1],CultureInfo.InvariantCulture),Score=long.Parse(f[2],CultureInfo.InvariantCulture),Combo=int.Parse(f[3],CultureInfo.InvariantCulture)};
                restored.AdaptiveDifficulty=f[6]=="1";
                restored.refillCount=int.Parse(f[7],CultureInfo.InvariantCulture);
                if(restored.refillCount<0)return false;
                if(restored.rng==0||restored.Score<0||restored.Combo<0)return false;
                var b=f[4].Split(',');var t=f[5].Split(',');
                if(b.Length!=BoardSize||t.Length!=TraySize)return false;
                for(int i=0;i<BoardSize;i++)restored.board[i]=Decode(b[i]);
                for(int i=0;i<TraySize;i++)
                {
                    var p=Decode(t[i]);
                    if(p!=null&&p.Outer!=p.Inner)return false;
                    restored.tray[i]=p;
                }
                if(f[8]!="-")
                {
                    if(f.Length!=11)return false;
                    restored.fixedRoots=uint.Parse(f[10],CultureInfo.InvariantCulture);
                    if(restored.fixedRoots>=(1u<<BoardSize))return false;
                    for(int i=0;i<BoardSize;i++)if((restored.fixedRoots&(1u<<i))!=0&&restored.board[i]==null)return false;
                    restored.dailySupply=f[8].Split(',').Select(Decode).ToArray();
                    restored.dailyCursor=int.Parse(f[9],CultureInfo.InvariantCulture);
                    if(restored.dailySupply.Length>BoardSize*3||restored.dailySupply.Any(p=>p==null||p.Inner!=p.Outer)||restored.dailyCursor<0||restored.dailyCursor>restored.dailySupply.Length)return false;
                    if(restored.tray.All(p=>p==null)&&restored.dailyCursor!=restored.dailySupply.Length)return false;
                }
                else
                {
                    if(f[9]!="0"||restored.tray.All(p=>p==null))return false;
                    if(f.Length>=11)
                    {
                        if(!restored.AdaptiveDifficulty||!f[10].StartsWith("h:",StringComparison.Ordinal))return false;
                        var h=f[10].Substring(2).Split(',');
                        if(h.Length!=6&&h.Length!=SmartGenerator.HistorySize)return false;
                        restored.trayHistory=new int[SmartGenerator.HistorySize];
                        for(int i=0;i<restored.trayHistory.Length;i++)restored.trayHistory[i]=-1;
                        for(int i=0;i<h.Length;i++)
                        {
                            int n=int.Parse(h[i],CultureInfo.InvariantCulture);
                            if(n< -1||n>=24*24*24)return false;
                            restored.trayHistory[i]=n;
                        }
                    }
                }
                if(f.Length==12)
                {
                    if(restored.IsDailyPuzzle||!restored.AdaptiveDifficulty||!f[11].StartsWith("v2:",StringComparison.Ordinal))return false;
                    var m=f[11].Substring(3).Split(',');if(m.Length!=3)return false;
                    restored.crowdedTrays=int.Parse(m[0],CultureInfo.InvariantCulture);
                    restored.previousOccupied=int.Parse(m[1],CultureInfo.InvariantCulture);
                    restored.previousMode=int.Parse(m[2],CultureInfo.InvariantCulture);
                    if(restored.crowdedTrays<0||restored.crowdedTrays>100||restored.previousOccupied<0||restored.previousOccupied>BoardSize||restored.previousMode< -1||restored.previousMode>6)return false;
                }
                game=restored;return true;
            }
            catch(FormatException){return false;}
            catch(OverflowException){return false;}
            catch(ArgumentException){return false;}
        }
        private uint Next()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return rng;
        }
        private void Refill()
        {
            if(IsDailyPuzzle)
            {
                for(int i=0;i<TraySize;i++)tray[i]=dailyCursor<dailySupply.Length?dailySupply[dailyCursor++]:null;
                return;
            }
            Piece[] next;
            if(AdaptiveDifficulty)
            {
                crowdedTrays=Occupied>=12?System.Math.Min(100,crowdedTrays+1):0;
                next=SmartGenerator.GenerateStrategic(board,Next,Score/10,Combo,refillCount,trayHistory,out var report,crowdedTrays,previousOccupied,previousMode);
                previousOccupied=Occupied;previousMode=(int)report.Mode;
                LastGeneration=report;
                if(trayHistory==null)
                {
                    trayHistory=new int[SmartGenerator.HistorySize];
                    for(int i=0;i<trayHistory.Length;i++)trayHistory[i]=-1;
                }
                for(int i=trayHistory.Length-1;i>0;i--)trayHistory[i]=trayHistory[i-1];
                trayHistory[0]=SmartGenerator.TraySignature(next);
            }
            else next=SmartGenerator.Generate(board,Next,Score,false);
            if(refillCount<int.MaxValue)refillCount++;
            Array.Copy(next, tray, TraySize);
        }
        public bool CanMove(bool fromTray,int source,int target)
        {
            return fromTray&&!DailySolved&&source>=0&&source<TraySize&&target>=0&&target<BoardSize
                &&tray[source]!=null&&(board[target]==null||Piece.CanJoin(tray[source],board[target]));
        }
        public bool Move(bool fromTray, int source, int target)
        {
            if(!CanMove(fromTray,source,target))return false;
            bool joining=board[target]!=null;
            var result = !joining ? tray[source] : Piece.Join(tray[source], board[target]);
            tray[source] = null;
            board[target] = result.Complete ? null : result;
            if(result.Complete)fixedRoots&=~(1u<<target);
            if (result.Complete)
            {
                if (Combo < int.MaxValue) Combo++;
                long gain = (AdaptiveDifficulty&&!IsDailyPuzzle?1000L:100L) * Combo;
                Score = Score > long.MaxValue - gain ? long.MaxValue : Score + gain;
            }
            else
            {
                Combo=0;
                // Reward irreversible layer merges, not moving an existing piece.
                // The third layer brings a stack one step from clearing.
                long gain=AdaptiveDifficulty&&!IsDailyPuzzle?(joining?(result.Outer-result.Inner+1==3?250L:150L):25L):(joining?(result.Outer-result.Inner+1==3?20L:10L):0L);
                Score=Score>long.MaxValue-gain?long.MaxValue:Score+gain;
            }
            if (CountPieces(tray)==0) Refill();
            return true;
        }
        public bool IsOver => DailySolved||!Reachable(board, tray);
        private bool Reachable(Piece[] b, Piece[] t)
        {
            bool hasTray=false;foreach(var p in t)if(p!=null){hasTray=true;break;}
            if(hasTray)foreach(var p in b)if(p==null)return true;
            foreach(var p in t) foreach(var q in b) if(Piece.CanJoin(p,q))return true;
            // All placed pieces are fixed; only tray placements can extend them.
            return false;
        }
    }
}
