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
        for(int i=0;i<3;i++)
        {
            Assert.AreEqual(a.Tray(i).ToString(),b.Tray(i).ToString());
            Assert.IsTrue(a.Move(true,i,i));
            Assert.IsTrue(b.Move(true,i,i));
        }
        for(int i=0;i<3;i++) Assert.AreEqual(a.Tray(i).ToString(),b.Tray(i).ToString());
        Assert.IsFalse(a.IsOver);
    }
}
