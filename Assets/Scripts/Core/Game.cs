using System;
using System.Collections.Generic;
using System.Linq;

namespace Within.Core
{
    public enum Shape { Circle, Square, Triangle }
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
        public bool Complete => Outer == 3 && Inner == 0;
        public static Piece Join(Piece a, Piece b)
        {
            if (a == null || b == null || a.Shape != b.Shape) return null;
            if (a.Inner == b.Outer + 1) return new Piece(a.Shape, a.Outer, b.Inner);
            if (b.Inner == a.Outer + 1) return new Piece(a.Shape, b.Outer, a.Inner);
            return null;
        }
        public override string ToString() => ((int)Shape) + ":" + Outer + ":" + Inner;
    }

    public sealed class Game
    {
        public const int BoardSize = 9, TraySize = 3;
        private readonly Piece[] board = new Piece[BoardSize];
        private readonly Piece[] tray = new Piece[TraySize];
        private uint rng;
        public long Score { get; private set; }
        public int Combo { get; private set; }
        public Piece Board(int i) => board[i];
        public Piece Tray(int i) => tray[i];
        public Game(uint seed) { rng = seed == 0 ? 1u : seed; Refill(); }
        // Versioned, deterministic snapshot; no Unity dependencies.
        public string Save()
        {
            return string.Join(";", new[]{"1",rng.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Score.ToString(System.Globalization.CultureInfo.InvariantCulture),Combo.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(",",board.Select(Encode)),string.Join(",",tray.Select(Encode))});
        }
        private static string Encode(Piece p) => p == null ? "-" : p.ToString();
        private static Piece Decode(string s)
        {
            if(s=="-")return null;
            var fields=s.Split(':');
            if(fields.Length!=3)throw new FormatException();
            var p=new Piece((Shape)int.Parse(fields[0]),int.Parse(fields[1]),int.Parse(fields[2]));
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
                if(f.Length!=6||f[0]!="1")return false;
                var restored=new Game{rng=uint.Parse(f[1]),Score=long.Parse(f[2]),Combo=int.Parse(f[3])};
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
            var next = SmartGenerator.Generate(board, Next, Score);
            Array.Copy(next, tray, TraySize);
        }
        public bool Move(bool fromTray, int source, int target)
        {
            var origin = fromTray ? tray : board;
            if (source < 0 || source >= origin.Length || target < 0 || target >= BoardSize ||
                (!fromTray && source == target) || origin[source] == null) return false;
            var result = board[target] == null ? origin[source] : Piece.Join(origin[source], board[target]);
            if (result == null) return false;
            origin[source] = null;
            board[target] = result.Complete ? null : result;
            if (result.Complete)
            {
                if (Combo < int.MaxValue) Combo++;
                long gain = 100L * Combo;
                Score = Score > long.MaxValue - gain ? long.MaxValue : Score + gain;
            }
            else Combo = 0;
            if (fromTray && tray.All(p => p == null)) Refill();
            return true;
        }
        public bool IsOver => !Reachable(board, tray, new HashSet<string>());
        private static bool Reachable(Piece[] b, Piece[] t, HashSet<string> visited)
        {
            if (b.Any(p => p == null) && t.Any(p => p != null)) return true;
            foreach (var p in t)
                foreach (var q in b)
                    if (Piece.Join(p,q) != null) return true;
            string key = string.Join("|", b.Select(p => p == null ? "-" : p.ToString()).OrderBy(s => s, StringComparer.Ordinal));
            if (!visited.Add(key)) return false;
            for (int i = 0; i < b.Length; i++)
                for (int j = i + 1; j < b.Length; j++)
                {
                    var joined = Piece.Join(b[i], b[j]);
                    if (joined == null) continue;
                    var copy = (Piece[])b.Clone();
                    copy[i] = null; copy[j] = joined.Complete ? null : joined;
                    if (Reachable(copy,t,visited)) return true;
                }
            return false;
        }
    }
}
