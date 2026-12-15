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

    [Test] public void FullBoardWithBoardMergeIsNotOver()
    {
        var b=new string[16];for(int i=0;i<16;i++)b[i]="1:3:3";
        b[0]="0:3:2";b[1]="0:1:0";
        Assert.IsTrue(Game.TryLoad("9;42;0;0;"+string.Join(",",b)+";2:0:0,2:0:0,2:0:0;0;0;0;-;0",out var g));
        Assert.IsFalse(g.IsOver);Assert.IsTrue(g.Move(false,0,1));Assert.AreEqual(100,g.Score);Assert.IsNull(g.Board(1));Assert.IsNull(g.Board(0));
    }
    [Test] public void FullBoardWithoutMergeIsOver()
    {
        var b=new string[16];for(int i=0;i<16;i++)b[i]="1:3:3";
        Assert.IsTrue(Game.TryLoad("9;42;0;0;"+string.Join(",",b)+";2:0:0,2:0:0,2:0:0;0;0;0;-;0",out var g));
        Assert.IsTrue(g.IsOver);string before=g.Save();Assert.IsFalse(g.Move(true,0,0));Assert.AreEqual(before,g.Save());
    }
    [Test] public void ScoreSaturatesInsteadOfOverflowing()
    {
        Assert.IsTrue(Game.TryLoad("9;42;9223372036854775800;2147483647;0:3:1,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:0:0,1:1:1,2:2:2;0;0;0;-;0",out var g));
        Assert.IsTrue(g.Move(true,0,0));Assert.AreEqual(long.MaxValue,g.Score);Assert.AreEqual(int.MaxValue,g.Combo);
    }
    [Test] public void SnapshotIsIndependentOfCulture()
    {
        var old=System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            var g=new Game(123);string saved=g.Save();
            System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("ar-SA");
            Assert.AreEqual(saved,g.Save());Assert.IsTrue(Game.TryLoad(saved,out var restored));Assert.AreEqual(saved,restored.Save());
        }
        finally{System.Threading.Thread.CurrentThread.CurrentCulture=old;}
    }
    [Test] public void RandomLegalMovesPreserveSnapshotAndLayerInvariants()
    {
        var random=new System.Random(812);
        for(int seed=1;seed<=5;seed++)
        {
            var g=new Game((uint)seed);
            for(int step=0;step<80&&!g.IsOver;step++)
            {
                var moves=new System.Collections.Generic.List<(bool tray,int source,int target)>();
                for(int kind=0;kind<2;kind++)
                for(int s=0;s<(kind==0?Game.TraySize:Game.BoardSize);s++)
                {
                    bool tray=kind==0;var p=tray?g.Tray(s):g.Board(s);if(p==null)continue;
                    for(int t=0;t<Game.BoardSize;t++)
                    {
                        if(!tray&&(s==t||g.Board(t)==null))continue;
                        if(g.Board(t)==null||Piece.CanJoin(p,g.Board(t)))moves.Add((tray,s,t));
                    }
                }
                Assert.Greater(moves.Count,0);
                var m=moves[random.Next(moves.Count)];Assert.IsTrue(g.Move(m.tray,m.source,m.target));
                Assert.IsTrue(Game.TryLoad(g.Save(),out var restored));Assert.AreEqual(g.Save(),restored.Save());
                for(int j=0;j<Game.BoardSize;j++)if(g.Board(j)!=null)Assert.IsFalse(g.Board(j).Complete);
            }
        }
    }


    [Test] public void PressureRefillRemainsDeterministic()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Square,3,1);
        uint a=123,b=123;
        var first=SmartGenerator.Generate(board,()=>a=unchecked(a*1664525u+1013904223u),3500);
        var second=SmartGenerator.Generate(board,()=>b=unchecked(b*1664525u+1013904223u),3500);
        for(int i=0;i<first.Length;i++)Assert.AreEqual(first[i].ToString(),second[i].ToString());
    }

    [Test] public void GameplayThemesShuffleWithoutAdjacentRepeats()
    {
        for(uint seed=1;seed<=20;seed++)
        {
            var seen=new System.Collections.Generic.HashSet<int>();
            Assert.AreEqual(0,GameplayThemeCycle.Index(499,true,seed));
            for(int stage=1;stage<=9;stage++)
            {
                long score=stage*500L;
                int index=GameplayThemeCycle.Index(score,true,seed);
                Assert.That(index,Is.InRange(1,9));
                Assert.IsTrue(seen.Add(index));
                Assert.AreEqual(index,GameplayThemeCycle.Index(score+499,true,seed));
                Assert.AreEqual(0,GameplayThemeCycle.Index(score,false,seed));
            }
            Assert.AreEqual(GameplayThemeCycle.Index(500,true,seed),GameplayThemeCycle.Index(5000,true,seed));
        }
    }
    [Test] public void GameplayThemeSelectionHandlesScoreLimits()
    {
        Assert.AreEqual(0,GameplayThemeCycle.Index(-1,true));
        Assert.AreEqual(0,GameplayThemeCycle.Index(long.MaxValue,false));
        int index=GameplayThemeCycle.Index(long.MaxValue,true);
        Assert.That(index,Is.InRange(0,GameplayThemeCycle.Count-1));
    }

    [Test] public void OneInFiveRollsAllowsRisk()
    {
        int count=0;
        for(uint roll=0;roll<100;roll++)if(Game.IsRiskyRoll(roll))count++;
        Assert.AreEqual(20,count);
        Assert.IsFalse(new Game(5,false).RiskyTray);
    }
    [TestCase(true)]
    [TestCase(false)]
    public void RiskPermissionAndCurrentDrawSurviveSave(bool allowRisk)
    {
        var g=new Game(5,allowRisk);
        Assert.AreEqual(allowRisk,g.AllowRisk);
        Assert.IsTrue(Game.TryLoad(g.Save(),out var restored));
        Assert.AreEqual(allowRisk,restored.AllowRisk);
        Assert.AreEqual(g.RiskyTray,restored.RiskyTray);
        Assert.AreEqual(g.Save(),restored.Save());
    }

    [TestCase(0,14,30)]
    [TestCase(500,12,25)]
    [TestCase(1500,10,20)]
    [TestCase(3500,8,15)]
    public void NormalPressureDrawProbabilities(long score,int recovery,int guided)
    {
        var chances=SmartGenerator.DrawChances(score,8,16,false);
        Assert.AreEqual(recovery,chances.recovery);
        Assert.AreEqual(guided,chances.guided);
        var risk=SmartGenerator.DrawChances(score,8,16,true);
        Assert.Less(risk.recovery,chances.recovery);
        Assert.Less(risk.guided,chances.guided);
    }



    [Test] public void PartialMergesRewardProgressButRearrangementDoesNot()
    {
        Assert.IsTrue(Game.TryLoad("9;42;0;0;0:3:3,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:2:2,0:1:1,0:0:0;0;0;0;-;0",out var g));
        Assert.IsTrue(g.Move(true,0,0));Assert.AreEqual(10,g.Score);
        Assert.IsTrue(g.Move(false,0,1));Assert.AreEqual(10,g.Score);
        Assert.IsTrue(g.Move(true,1,1));Assert.AreEqual(30,g.Score);
        Assert.IsTrue(g.Move(true,2,1));Assert.AreEqual(130,g.Score);
        Assert.IsNull(g.Board(1));
    }
    [Test] public void RecoveryDrawCanCompleteThreeStacks()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<8;i++)board[i]=new Piece(Shape.Cross,3,1);
        var tray=SmartGenerator.Generate(board,()=>0u,3500,false);
        foreach(var p in tray)Assert.IsTrue(Piece.CanJoin(board[0],p));
        Assert.GreaterOrEqual(SmartGenerator.Evaluate(board,tray),330);
    }
    [Test] public void AssistedOpeningOffersThreeCompatibleLayers()
    {
        var tray=SmartGenerator.Generate(new Piece[Game.BoardSize],()=>0u,0,true);
        var layers=new System.Collections.Generic.HashSet<int>();
        foreach(var p in tray){Assert.AreEqual(tray[0].Shape,p.Shape);layers.Add(p.Outer);}
        Assert.AreEqual(3,layers.Count);
    }




    [Test] public void InvalidMovesNeverChangeSnapshot()
    {
        var g=new Game(123);
        string before=g.Save();
        Assert.IsFalse(g.Move(true,-1,0));
        Assert.IsFalse(g.Move(true,Game.TraySize,0));
        Assert.IsFalse(g.Move(true,0,Game.BoardSize));
        Assert.IsFalse(g.Move(false,0,0));
        Assert.AreEqual(before,g.Save());
    }

    [Test] public void ConsecutiveClearsIncreaseCombo()
    {
        var board=new string[16];for(int i=0;i<board.Length;i++)board[i]="-";
        board[0]="0:3:1";board[1]="1:3:1";
        Assert.IsTrue(Game.TryLoad("9;42;0;0;"+string.Join(",",board)+";0:0:0,1:0:0,2:0:0;0;0;0;-;0",out var g));
        Assert.IsTrue(g.Move(true,0,0));Assert.AreEqual(100,g.Score);
        Assert.IsTrue(g.Move(true,1,1));Assert.AreEqual(300,g.Score);Assert.AreEqual(2,g.Combo);
        Assert.IsTrue(g.Move(true,2,2));Assert.AreEqual(0,g.Combo);
    }



    [TestCase(1u)]
    [TestCase(5u)]
    [TestCase(42u)]
    [TestCase(100u)]
    [TestCase(4294967295u)]
    public void LongRunPreservesDeterminismAndLayerAccounting(uint seed)
    {
        var game=new Game(seed);
        int moves=0,clears=0;
        for(int step=0;step<600&&!game.IsOver;step++)
        {
            bool fromTray=false;int source=-1,target=-1,best=-1;
            for(int kind=0;kind<2;kind++)
            for(int s=0;s<(kind==0?Game.TraySize:Game.BoardSize);s++)
            {
                bool tray=kind==0;var p=tray?game.Tray(s):game.Board(s);
                if(p==null)continue;
                for(int t=0;t<Game.BoardSize;t++)
                {
                    if(!tray&&(s==t||game.Board(t)==null))continue;
                    var q=game.Board(t);var joined=q==null?p:Piece.Join(p,q);
                    if(joined==null)continue;
                    int rank=joined.Complete?100:q!=null?40+joined.Outer-joined.Inner:0;
                    if(rank>best){best=rank;fromTray=tray;source=s;target=t;}
                }
            }
            Assert.GreaterOrEqual(best,0);
            string before=game.Save();
            Assert.IsTrue(Game.TryLoad(before,out var copy));
            Assert.IsTrue(game.Move(fromTray,source,target));
            Assert.IsTrue(copy.Move(fromTray,source,target));
            Assert.AreEqual(game.Save(),copy.Save(),"Seed "+seed+", move "+step);
            if(best==100)clears++;
            moves++;
            for(int j=0;j<Game.BoardSize;j++)if(game.Board(j)!=null)Assert.IsFalse(game.Board(j).Complete);
        }
        TestContext.WriteLine("Seed="+seed+" moves="+moves+" clears="+clears+" score="+game.Score+" ended="+game.IsOver);
        Assert.Greater(moves,0);
    }

    [Test] public void ProofFindsExactlyTwoPlacementsInEveryOrder()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<14;i++)board[i]=new Piece(Shape.Cross,3,3);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,0,0)};
        int budget=12000;
        Assert.AreEqual(2,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
        budget=12000;
        Assert.IsFalse(SmartGenerator.IsPrecisionTray(board,tray,ref budget));
    }
    [Test] public void ProofAccountsForBoardMergesBeforeTrayPlacement()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<16;i++)board[i]=new Piece(Shape.Cross,3,3);
        board[0]=new Piece(Shape.Cross,2,0);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
    }
    [Test] public void ExhaustedProofBudgetIsNotDeadEnd()
    {
        int budget=0;
        var board=new Piece[Game.BoardSize];
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        Assert.AreEqual(-1,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
    }
    [Test] public void RiskDrawNeverReturnsKnownImpossibleTray()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<14;i++)board[i]=new Piece(Shape.Cross,3,3);
        foreach(int refill in new[]{9,10,20})
        {
            var tray=SmartGenerator.Generate(board,()=>0u,3500,true,100,refill);
            int budget=12000;
            Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
        }
    }

    [Test] public void DailyPuzzleHasDeterministicConstructiveSolution()
    {
        for(uint seed=1;seed<=100;seed++)
        {
            var g=Game.CreateDaily(seed);
            Assert.AreEqual(g.Save(),Game.CreateDaily(seed).Save());
            Assert.That(g.Occupied,Is.InRange(6,9));
            Assert.IsTrue(g.IsDailyPuzzle);
            // Follow construction witness: each next piece belongs to a root
            // of its shape with a compatible adjacent layer. Use DFS over roots
            // to verify the whole finite sequence rather than assume greedy joins.
            Assert.IsTrue(SolveDaily(g,new System.Collections.Generic.HashSet<string>()), "Seed "+seed);
        }
    }
    private static bool SolveDaily(Game game,System.Collections.Generic.HashSet<string> visited)
    {
        if(game.DailySolved)return true;
        if(!visited.Add(game.Save()))return false;
        int source=-1;
        for(int i=0;i<Game.TraySize;i++)if(game.Tray(i)!=null){source=i;break;}
        if(source<0)return false;
        for(int j=0;j<Game.BoardSize;j++)
        {
            if(!Piece.CanJoin(game.Tray(source),game.Board(j)))continue;
            Assert.IsTrue(Game.TryLoad(game.Save(),out var copy));
            Assert.IsTrue(copy.Move(true,source,j));
            if(SolveDaily(copy,visited))return true;
        }
        return false;
    }
    [Test] public void DailySupplyAndProgressSurviveSave()
    {
        var g=Game.CreateDaily(42);
        int before=g.DailyRemaining;
        int target=-1;
        for(int i=0;i<Game.BoardSize;i++)if(Piece.CanJoin(g.Tray(0),g.Board(i))){target=i;break;}
        Assert.GreaterOrEqual(target,0);
        Assert.IsTrue(g.Move(true,0,target));
        Assert.AreEqual(before-1,g.DailyRemaining);
        Assert.IsTrue(Game.TryLoad(g.Save(),out var copy));
        Assert.AreEqual(g.Save(),copy.Save());
        Assert.AreEqual(g.DailyRemaining,copy.DailyRemaining);
    }
    [TestCase("1")]
    [TestCase("3")]
    [TestCase("4")]
    [TestCase("5")]
    [TestCase("6")]
    [TestCase("7")]
    [TestCase("8")]
    public void OlderSnapshotVersionsAreRejected(string version)
    {
        string current=new Game(42).Save();
        Assert.IsFalse(Game.TryLoad(version+current.Substring(current.IndexOf(';')),out var game));
        Assert.IsNull(game);
    }

    [Test] public void PuzzleAllBoardPiecesAreFixedAndEmptyPlacementContinues()
    {
        var g=Game.CreateDaily(42);
        int root=-1,empty=-1,other=-1;
        for(int j=0;j<Game.BoardSize;j++)
        {
            if(g.Board(j)!=null){Assert.IsTrue(g.IsFixed(j));root=j;}
            else if(empty<0)empty=j;else other=j;
        }
        string before=g.Save();
        Assert.IsFalse(g.Move(false,root,empty));
        Assert.AreEqual(before,g.Save());
        Assert.IsTrue(g.Move(true,0,empty));
        Assert.IsFalse(g.CanMoveBoard(empty));
        Assert.IsFalse(g.IsOver);
        Assert.IsFalse(g.Move(false,empty,other));
        Assert.IsTrue(Game.TryLoad(g.Save(),out var copy));
        Assert.AreEqual(g.Save(),copy.Save());
        Assert.IsFalse(copy.IsOver);
        Assert.IsFalse(copy.CanMoveBoard(empty));
    }
    [Test] public void ClassicAndSprintStillAllowBoardRelocation()
    {
        foreach(bool risk in new[]{true,false})
        {
            var g=new Game(42,risk);
            Assert.IsTrue(g.Move(true,0,0));
            Assert.IsTrue(g.CanMoveBoard(0));
            Assert.IsTrue(g.Move(false,0,1));
        }
    }
    [Test] public void PuzzleRootUnlocksOnlyAfterClear()
    {
        var g=Game.CreateDaily(42);
        int target=-1;
        for(int j=0;j<Game.BoardSize;j++)
            if(Piece.CanJoin(g.Tray(0),g.Board(j))){target=j;break;}
        Assert.GreaterOrEqual(target,0);
        Assert.IsTrue(g.Move(true,0,target));
        Assert.AreEqual(g.Board(target)!=null,g.IsFixed(target));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RefillRepairsImpossibleDrawInBothProfiles(bool risky)
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,3,1);
        var tray=SmartGenerator.Generate(board,()=>60u,3500,risky);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
    }
    [Test] public void PrecisionProofRejectsRecoverableWrongPlacement()
    {
        var board=new Piece[Game.BoardSize];
        // Two empty slots. Circle 0 can join the existing circle 1;
        // the other two pieces cannot merge with anything.
        for(int i=0;i<13;i++)board[i]=new Piece(Shape.Cross,3,3);
        board[13]=new Piece(Shape.Circle,1,1);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Square,0,0),new Piece(Shape.Triangle,0,0)};
        // A circle placed in an empty slot can still merge later, so this
        // is not a genuine trap. The proof must account for that escape.
        int budget=12000;
        Assert.IsFalse(SmartGenerator.IsPrecisionTray(board,tray,ref budget));
    }
    [Test] public void LastTrayPlacementCannotImmediatelyEndClassicOrSprint()
    {
        foreach(bool risky in new[]{true,false})
        for(uint seed=1;seed<=50;seed++)
        {
            var game=new Game(seed,risky);
            for(int step=0;step<300&&!game.IsOver;step++)
            {
                bool moved=false;
                int before=game.RefillCount;
                for(int s=0;s<Game.TraySize&&!moved;s++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(game.Tray(s)!=null&&Piece.CanJoin(game.Tray(s),game.Board(j)))moved=game.Move(true,s,j);
                for(int s=0;s<Game.BoardSize&&!moved;s++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(s!=j&&Piece.CanJoin(game.Board(s),game.Board(j)))moved=game.Move(false,s,j);
                for(int s=0;s<Game.TraySize&&!moved;s++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(game.Board(j)==null)moved=game.Move(true,s,j);
                Assert.IsTrue(moved);
                if(game.RefillCount!=before)Assert.IsFalse(game.IsOver,"Seed "+seed);
            }
        }
    }

    [Test] public void RiskIsRerolledWithinTheSameGame()
    {
        // Use the actual refill path with a deterministic spacious board.
        bool changed=false;
        for(uint seed=1;seed<=20&&!changed;seed++)
        {
            var game=new Game(seed);
            bool first=game.RiskyTray;
            for(int step=0;step<60&&!game.IsOver&&!changed;step++)
            {
                bool moved=false;
                for(int i=0;i<Game.TraySize&&!moved;i++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(Piece.CanJoin(game.Tray(i),game.Board(j)))moved=game.Move(true,i,j);
                for(int i=0;i<Game.TraySize&&!moved;i++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(game.Board(j)==null)moved=game.Move(true,i,j);
                if(!moved)break;
                if(game.RiskyTray!=first)changed=true;
            }
        }
        Assert.IsTrue(changed);
    }
    [Test] public void SustainableRefillHasFullSolutionOnPackedBoard()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,3,1);
        var tray=SmartGenerator.Generate(board,()=>60u,3500,false,0,20,true);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
    }
    [Test] public void SustainableRefillHasFullSolutionEvenOnSingleLayerBoard()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Circle,3,3);
        var tray=SmartGenerator.Generate(board,()=>60u,3500,false,0,20,true);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
    }

    [Test] public void PrecisionTrayHasExactlyOneWinningBoardAndTwoPlacementFailure()
    {
        var board=new Piece[Game.BoardSize];
        for(int j=0;j<13;j++)board[j]=new Piece(Shape.Cross,3,3);
        board[13]=new Piece(Shape.Circle,0,0);
        board[14]=new Piece(Shape.Circle,2,0);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,2,2),new Piece(Shape.Circle,3,3)};
        int budget=12000;
        Assert.IsTrue(SmartGenerator.IsPrecisionTray(board,tray,ref budget));
        budget=12000;
        Assert.AreEqual(3,SmartGenerator.ProveMaxPlaced(board,tray,ref budget));
        int roll=0;
        uint[] values={0,2,3};
        var selected=SmartGenerator.FindPrecisionTray(board,()=>values[roll++%3],6);
        Assert.IsNotNull(selected);
        string snapshot="9;42;3500;0;"+string.Join(",",System.Array.ConvertAll(board,p=>p==null?"-":p.ToString()))+";0:0:0,0:2:2,0:3:3;1;20;100;-;0";
        Assert.IsTrue(Game.TryLoad(snapshot,out var wrong));
        Assert.IsTrue(wrong.Move(true,1,15));
        Assert.IsTrue(wrong.Move(true,2,15));
        Assert.IsTrue(wrong.IsOver);
        Assert.IsTrue(Game.TryLoad(snapshot,out var right));
        Assert.IsTrue(right.Move(true,2,14));
        Assert.IsTrue(right.Move(true,0,14));
        Assert.IsTrue(right.Move(true,1,15));
        Assert.AreEqual(21,right.RefillCount);
        Assert.IsFalse(right.IsOver);
    }
}
