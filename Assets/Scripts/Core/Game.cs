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
        private uint Next()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return rng;
        }
        private void Refill()
        {
            for (int i = 0; i < TraySize; i++)
            {
                var shape = (Shape)(Next() % 3);
                int size = (int)(Next() % 4);
                tray[i] = new Piece(shape, size, size);
            }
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
