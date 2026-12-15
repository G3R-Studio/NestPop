using NUnit.Framework;
using Within.Core;

public class CoreTests
{
    [Test] public void JoinPreservesLayers()
    {
        var p = Piece.Join(new Piece(Shape.Circle,3,2),new Piece(Shape.Circle,1,0));
        Assert.IsTrue(p.Complete);
        Assert.AreEqual(3,p.Outer);
        Assert.AreEqual(0,p.Inner);
    }
    [Test] public void JoinWorksInBothDirections()
    {
        Assert.AreEqual(2,Piece.Join(new Piece(Shape.Square,1,1),new Piece(Shape.Square,2,2)).Outer);
    }
    [Test] public void RejectsGapOverlapAndDifferentShape()
    {
        var p = new Piece(Shape.Circle,2,2);
        Assert.IsNull(Piece.Join(p,new Piece(Shape.Circle,0,0)));
        Assert.IsNull(Piece.Join(p,new Piece(Shape.Circle,2,2)));
        Assert.IsNull(Piece.Join(p,new Piece(Shape.Square,1,1)));
    }
    [Test] public void InvalidMoveDoesNotConsumeTray()
    {
        var game = new Game(123);
        var p = game.Tray(0);
        Assert.IsFalse(game.Move(true,0,99));
        Assert.AreSame(p,game.Tray(0));
        Assert.AreEqual(0,game.Score);
    }
    [Test] public void SeedIsDeterministicAndTrayRefills()
    {
        var a = new Game(42); var b = new Game(42);
        for(int i=0;i<Game.TraySize;i++)
        {
            Assert.AreEqual(a.Tray(i).ToString(),b.Tray(i).ToString());
            Assert.IsTrue(a.Move(true,i,i));
            Assert.IsTrue(b.Move(true,i,i));
        }
        for(int i=0;i<Game.TraySize;i++) Assert.AreEqual(a.Tray(i).ToString(),b.Tray(i).ToString());
        Assert.IsFalse(a.IsOver);
    }

    [Test] public void GeneratorRecognizesCompletionOnFullBoard()
    {
        var board = new Piece[9];
        for(int i=0;i<9;i++) board[i]=new Piece(Shape.Square,3,1);
        var tray = new[]{new Piece(Shape.Square,0,0),new Piece(Shape.Square,0,0),new Piece(Shape.Square,0,0)};
        Assert.GreaterOrEqual(SmartGenerator.Evaluate(board,tray),330);
        Assert.Less(SmartGenerator.Evaluate(board,new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)}),100);
    }
    [Test] public void GeneratorDoesNotMutateBoard()
    {
        var board = new Piece[9];
        board[0]=new Piece(Shape.Circle,3,2);
        var original=board[0];
        uint seed=7;
        var tray=SmartGenerator.Generate(board,()=>{seed=unchecked(seed*1664525u+1013904223u);return seed;});
        Assert.AreEqual(Game.TraySize,tray.Length);
        Assert.AreSame(original,board[0]);
        for(int i=1;i<9;i++)Assert.IsNull(board[i]);
    }

    [Test] public void SnapshotRoundTripPreservesFutureTrays()
    {
        var original=new Game(1234);
        Assert.IsTrue(original.Move(true,0,0));
        Assert.IsTrue(Game.TryLoad(original.Save(),out var restored));
        Assert.AreEqual(original.Save(),restored.Save());
        Assert.IsTrue(original.Move(true,1,1));
        Assert.IsTrue(restored.Move(true,1,1));
        Assert.IsTrue(original.Move(true,2,2));
        Assert.IsTrue(restored.Move(true,2,2));
        Assert.IsTrue(original.Move(true,3,3));
        Assert.IsTrue(restored.Move(true,3,3));
        Assert.AreEqual(original.Save(),restored.Save());
    }
    [TestCase("")]
    [TestCase("invalid")]
    [TestCase("2;1;0;0;-;-")]
    [TestCase("1;0;0;0;-;-")]
    public void InvalidSnapshotIsRejected(string snapshot)
    {
        Assert.IsFalse(Game.TryLoad(snapshot,out var restored));
        Assert.IsNull(restored);
    }

    [Test] public void LegacyBoardMigrates()
    {
        Assert.IsTrue(Game.TryLoad("1;7;100;0;-,-,-,-,0:1:1,-,-,-,-;0:0:0,1:3:3,2:2:2",out var game));
        Assert.AreEqual(16,Game.BoardSize);
        Assert.AreEqual(4,Game.TraySize);
        Assert.AreEqual(100,game.Score);
        Assert.IsNotNull(game.Board(5));
        Assert.IsNull(game.Tray(3));
        Assert.IsTrue(game.Save().StartsWith("3;"));
    }
    [TestCase(0,3)]
    [TestCase(499,3)]
    [TestCase(500,4)]
    [TestCase(1200,5)]
    [TestCase(2200,6)]
    public void ShapeUnlockThresholds(long score,int count)
    {
        Assert.AreEqual(count,SmartGenerator.AvailableShapes(score));
        uint seed=7;
        var tray=SmartGenerator.Generate(new Piece[Game.BoardSize],()=>{seed=unchecked(seed*1664525u+1013904223u);return seed;},score);
        foreach(var p in tray)Assert.Less((int)p.Shape,count);
    }
    [TestCase(Shape.Star)]
    [TestCase(Shape.Cross)]
    public void NewShapesJoin(Shape shape)
    {
        Assert.IsTrue(Piece.Join(new Piece(shape,3,2),new Piece(shape,1,0)).Complete);
    }
    [TestCase(0,0)]
    [TestCase(499,0)]
    [TestCase(500,1)]
    [TestCase(1500,2)]
    [TestCase(3500,3)]
    public void DifficultyThresholds(long score,int expected)
    {
        Assert.AreEqual(expected,SmartGenerator.Difficulty(score));
    }

    [Test] public void CompatibilityMatchesJoinForAllLayerRanges()
    {
        for(int s=0;s<6;s++)for(int o=0;o<4;o++)for(int n=0;n<=o;n++)
        for(int t=0;t<6;t++)for(int p=0;p<4;p++)for(int m=0;m<=p;m++)
        {
            var a=new Piece((Shape)s,o,n);var b=new Piece((Shape)t,p,m);
            bool expected=s==t&&(n==p+1||m==o+1);
            Assert.AreEqual(expected,Piece.CanJoin(a,b));
            var joined=Piece.Join(a,b);
            Assert.AreEqual(expected,joined!=null);
            if(expected){Assert.AreEqual(System.Math.Max(o,p),joined.Outer);Assert.AreEqual(System.Math.Min(n,m),joined.Inner);}
        }
    }

    [Test] public void RepeatedLookaheadPreservesInputOrderAndResult()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<12;i++)board[i]=new Piece((Shape)(i%3),i%4,i%4);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Square,2,2),new Piece(Shape.Triangle,1,1),new Piece(Shape.Circle,3,3)};
        var snapshot=(Piece[])board.Clone();
        int expected=SmartGenerator.Evaluate(board,tray);
        for(int k=0;k<4;k++)Assert.AreEqual(expected,SmartGenerator.Evaluate(board,tray));
        for(int i=0;i<board.Length;i++)Assert.AreSame(snapshot[i],board[i]);
    }
}
