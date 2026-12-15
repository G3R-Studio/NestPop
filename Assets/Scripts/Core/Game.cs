using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace Within.Core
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
        private int refillCount,trapChance;
        public int TrapChance=>trapChance;
        public int RefillCount=>refillCount;
        public bool RiskySession { get; private set; }
        public static bool IsRiskySeed(uint seed)=>seed!=0&&seed%5u==0;
        public long Score { get; private set; }
        public int Combo { get; private set; }
        public Piece Board(int i) => board[i];
        public Piece Tray(int i) => tray[i];
        public Game(uint seed,bool allowRisk=true) { rng = seed == 0 ? 1u : seed; RiskySession=allowRisk&&IsRiskySeed(rng); trapChance=allowRisk?SessionTrapChance(rng):0; Refill(); }
        public static int SessionTrapChance(uint seed)
        {
            uint h=seed;h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;h=unchecked(h*0x846ca68bu);h^=h>>16;
            uint roll=h%100;
            return roll<55?0:roll<85?4:8;
        }
        // Versioned, deterministic snapshot; no Unity dependencies.
        public string Save()
        {
            return string.Join(";", new[]{"7",rng.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Score.ToString(System.Globalization.CultureInfo.InvariantCulture),Combo.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(",",board.Select(Encode)),string.Join(",",tray.Select(Encode)),RiskySession?"1":"0",refillCount.ToString(CultureInfo.InvariantCulture),trapChance.ToString(CultureInfo.InvariantCulture)});
        }
        private static string Encode(Piece p) => p == null ? "-" : p.ToString();
        private static Piece Decode(string s)
        {
            if(s=="-")return null;
            var fields=s.Split(':');
            if(fields.Length!=3)throw new FormatException();
            var p=new Piece((Shape)int.Parse(fields[0],CultureInfo.InvariantCulture),int.Parse(fields[1],CultureInfo.InvariantCulture),int.Parse(fields[2],CultureInfo.InvariantCulture));
            if(p.Complete)throw new FormatException();
            return p;
        }
        private Game() {}
        public static bool TryLoad(string snapshot,out Game game)
        {
            game=null;
            if(string.IsNullOrEmpty(snapshot)||snapshot.Length>4096)return false;
            try
            {
                var f=snapshot.Split(';');
                bool latest=f[0]=="7";
                bool current=latest||f[0]=="4"||f[0]=="5"||f[0]=="6";
                if(current?f.Length!=(latest?9:7):(f.Length!=6||(f[0]!="1"&&f[0]!="3")))return false;
                if(current&&f[6]!="0"&&f[6]!="1")return false;
                var restored=new Game{rng=uint.Parse(f[1],CultureInfo.InvariantCulture),Score=long.Parse(f[2],CultureInfo.InvariantCulture),Combo=int.Parse(f[3],CultureInfo.InvariantCulture)};
                restored.RiskySession=current&&f[6]=="1";
                if(latest)
                {
                    restored.refillCount=int.Parse(f[7],CultureInfo.InvariantCulture);
                    restored.trapChance=int.Parse(f[8],CultureInfo.InvariantCulture);
                    if(restored.refillCount<0||(restored.trapChance!=0&&restored.trapChance!=4&&restored.trapChance!=8))return false;
                }
                // Old saves lack a session policy; leave deliberate traps disabled for them.
                if(restored.rng==0||restored.Score<0||restored.Combo<0)return false;
                var b=f[4].Split(',');var t=f[5].Split(',');
                bool legacy=f[0]=="1";
                int width=legacy?3:f[0]=="5"?5:4;
                int oldTray=legacy||f[0]=="6"||latest?3:4;
                if(b.Length!=width*width||t.Length!=oldTray)return false;
                var overflow=new List<Piece>();
                for(int i=0;i<b.Length;i++)
                {
                    var p=Decode(b[i]);
                    int row=i/width,col=i%width;
                    if(row<BoardWidth&&col<BoardWidth)restored.board[row*BoardWidth+col]=p;
                    else if(p!=null)overflow.Add(p);
                }
                int slot=0;
                for(int i=0;i<t.Length;i++)
                {
                    var p=Decode(t[i]);
                    if(p!=null&&p.Outer!=p.Inner)return false;
                    if(oldTray==TraySize)restored.tray[i]=p;
                    else if(p!=null)
                    {
                        if(slot<TraySize)restored.tray[slot++]=p;
                        else overflow.Add(p);
                    }
                }
                foreach(var p in overflow)
                {
                    int empty=Array.IndexOf(restored.board,null);
                    if(empty<0)return false; // cannot shrink without losing pieces
                    restored.board[empty]=p;
                }
                if(restored.tray.All(p=>p==null))return false;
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
            var next = SmartGenerator.Generate(board, Next, Score,RiskySession,trapChance,refillCount);
            if(refillCount<int.MaxValue)refillCount++;
            Array.Copy(next, tray, TraySize);
        }
        public bool Move(bool fromTray, int source, int target)
        {
            var origin = fromTray ? tray : board;
            if (source < 0 || source >= origin.Length || target < 0 || target >= BoardSize ||
                (!fromTray && source == target) || origin[source] == null) return false;
            bool joining=board[target]!=null;
            var result = !joining ? origin[source] : Piece.Join(origin[source], board[target]);
            if (result == null) return false;
            origin[source] = null;
            board[target] = result.Complete ? null : result;
            if (result.Complete)
            {
                if (Combo < int.MaxValue) Combo++;
                long gain = 100L * Combo;
                Score = Score > long.MaxValue - gain ? long.MaxValue : Score + gain;
            }
            else
            {
                Combo=0;
                // Reward irreversible layer merges, not moving an existing piece.
                // The third layer brings a stack one step from clearing.
                long gain=joining?(result.Outer-result.Inner+1==3?20L:10L):0L;
                Score=Score>long.MaxValue-gain?long.MaxValue:Score+gain;
            }
            if (fromTray && tray.All(p => p == null)) Refill();
            return true;
        }
        public bool IsOver => !Reachable(board, tray);
        private static bool Reachable(Piece[] b, Piece[] t)
        {
            bool hasTray=false;foreach(var p in t)if(p!=null){hasTray=true;break;}
            if(hasTray)foreach(var p in b)if(p==null)return true;
            foreach(var p in t) foreach(var q in b) if(Piece.CanJoin(p,q))return true;
            // Any legal board merge frees at least one slot for a tray piece.
            for(int i=0;i<b.Length;i++)for(int j=i+1;j<b.Length;j++)
                if(Piece.CanJoin(b[i],b[j]))return true;
            return false;
        }
    }
}
