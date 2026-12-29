using NUnit.Framework;
using NestPop.Core;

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


    [Test] public void FullBoardWithOnlyBoardMergeIsOver()
    {
        var b=new string[16];for(int i=0;i<16;i++)b[i]="1:3:3";
        b[0]="0:3:2";b[1]="0:1:0";
        Assert.IsTrue(Game.TryLoad("10;42;0;0;"+string.Join(",",b)+";2:0:0,2:0:0,2:0:0;0;0;-;0",out var g));
        Assert.IsTrue(g.IsOver);string before=g.Save();Assert.IsFalse(g.Move(false,0,1));Assert.AreEqual(before,g.Save());
    }
    [Test] public void FullBoardWithoutMergeIsOver()
    {
        var b=new string[16];for(int i=0;i<16;i++)b[i]="1:3:3";
        Assert.IsTrue(Game.TryLoad("10;42;0;0;"+string.Join(",",b)+";2:0:0,2:0:0,2:0:0;0;0;-;0",out var g));
        Assert.IsTrue(g.IsOver);string before=g.Save();Assert.IsFalse(g.Move(true,0,0));Assert.AreEqual(before,g.Save());
    }
    [Test] public void ScoreSaturatesInsteadOfOverflowing()
    {
        Assert.IsTrue(Game.TryLoad("10;42;9223372036854775800;2147483647;0:3:1,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:0:0,1:1:1,2:2:2;0;0;-;0",out var g));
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
                        if(g.CanMove(tray,s,t))moves.Add((tray,s,t));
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
        int bagSize=GameplayThemeCycle.Count-1;
        Assert.AreEqual(24,GameplayThemeCycle.Count);
        long[] thresholds=new long[bagSize*3+1];
        for(int i=0;i<thresholds.Length;i++)
            thresholds[i]=(i+1)*10000L;
        for(uint seed=1;seed<=20;seed++)
        {
            var seen=new System.Collections.Generic.HashSet<int>();
            Assert.AreEqual(0,GameplayThemeCycle.Index(9999,true,seed));
            int previous=0;
            for(int i=0;i<bagSize*3;i++)
            {
                if(i%bagSize==0)seen.Clear();
                long sets=thresholds[i];
                int index=GameplayThemeCycle.Index(sets,true,seed);
                Assert.That(index,Is.InRange(1,bagSize));
                Assert.IsTrue(seen.Add(index));
                Assert.AreNotEqual(previous,index);
                Assert.AreEqual(index,GameplayThemeCycle.Index(thresholds[i+1]-1,true,seed));
                Assert.AreEqual(0,GameplayThemeCycle.Index(sets,false,seed));
                Assert.AreEqual(i+1,GameplayThemeCycle.Stage(sets));
                previous=index;
            }
        }
    }
    [Test] public void InitialTrayDoesNotCountAsCompletedSet()
    {
        var g=new Game(5);
        Assert.AreEqual(0,g.CompletedTraySets);
        for(int i=0;i<Game.TraySize;i++)Assert.IsTrue(g.Move(true,i,i));
        Assert.AreEqual(1,g.CompletedTraySets);
        Assert.IsTrue(Game.TryLoad(g.Save(),out var restored));
        Assert.AreEqual(1,restored.CompletedTraySets);
        Assert.AreEqual(0,Game.CreateDaily(5).CompletedTraySets);
    }
    [Test] public void GameplayThemeSelectionHandlesSetLimits()
    {
        Assert.AreEqual(0,GameplayThemeCycle.Index(-1,true));
        Assert.AreEqual(0,GameplayThemeCycle.Index(long.MaxValue,false));
        Assert.That(GameplayThemeCycle.Index(long.MaxValue,true),Is.InRange(1,GameplayThemeCycle.Count-1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AdaptiveDifficultySurvivesSave(bool adaptiveDifficulty)
    {
        var g=new Game(5,adaptiveDifficulty);
        Assert.AreEqual(adaptiveDifficulty,g.AdaptiveDifficulty);
        Assert.IsTrue(Game.TryLoad(g.Save(),out var restored));
        Assert.AreEqual(adaptiveDifficulty,restored.AdaptiveDifficulty);
        Assert.AreEqual(g.Save(),restored.Save());
    }




    [Test] public void PartialMergesRewardProgressAndRearrangementIsForbidden()
    {
        Assert.IsTrue(Game.TryLoad("10;42;0;0;0:3:3,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:2:2,0:1:1,0:0:0;0;0;-;0",out var g));
        Assert.IsTrue(g.Move(true,0,0));Assert.AreEqual(10,g.Score);
        Assert.IsFalse(g.Move(false,0,1));Assert.AreEqual(10,g.Score);
        Assert.IsTrue(g.Move(true,1,0));Assert.AreEqual(30,g.Score);
        Assert.IsTrue(g.Move(true,2,0));Assert.AreEqual(130,g.Score);
        Assert.IsNull(g.Board(0));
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
        Assert.IsTrue(Game.TryLoad("10;42;0;0;"+string.Join(",",board)+";0:0:0,1:0:0,2:0:0;0;0;-;0",out var g));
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
                    if(!game.CanMove(tray,s,t))continue;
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
        Assert.AreEqual(2,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
        budget=12000;
        var analysis=SmartGenerator.AnalyzeTray(board,tray,ref budget);
        Assert.IsTrue(analysis.Complete);Assert.AreEqual(0,analysis.WinningFirstMoves);
    }
    [Test] public void ProofRejectsSequencesRequiringBoardMerges()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<16;i++)board[i]=new Piece(Shape.Cross,3,3);
        board[0]=new Piece(Shape.Cross,2,0);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        int budget=12000;
        var analysis=SmartGenerator.AnalyzeTray(board,tray,ref budget);
        Assert.AreEqual(0,analysis.MaxPlaced);Assert.AreEqual(0,analysis.WinningFirstMoves);Assert.IsTrue(analysis.Complete);
    }

    [Test] public void DailyPuzzleHasDeterministicConstructiveSolution()
    {
        for(uint seed=1;seed<=100;seed++)
        {
            var g=Game.CreateDaily(seed);
            Assert.AreEqual(g.Save(),Game.CreateDaily(seed).Save());
            Assert.That(g.Occupied,Is.InRange(4,6));
            Assert.IsTrue(g.IsDailyPuzzle);
            // Follow construction witness: each next piece belongs to a root
            // of its shape with a compatible adjacent layer. Use DFS over roots
            // to verify the whole finite sequence rather than assume greedy joins.
            Assert.IsTrue(SolveDaily(g,new System.Collections.Generic.HashSet<string>()), "Seed "+seed);
        }
    }
    [TestCase(1,4,6,3)]
    [TestCase(10,4,6,3)]
    [TestCase(11,6,8,4)]
    [TestCase(26,8,10,5)]
    [TestCase(51,10,12,6)]
    [TestCase(101,12,14,6)]
    [TestCase(201,14,16,6)]
    [TestCase(int.MaxValue,14,16,6)]
    public void PuzzleDifficultyScalesWithLevel(int level,int minimum,int maximum,int shapes)
    {
        for(uint seed=1;seed<=12;seed++)
        {
            var g=Game.CreateDaily(seed,level);
            Assert.That(g.Occupied,Is.InRange(minimum,maximum));
            Assert.AreEqual(g.Save(),Game.CreateDaily(seed,level).Save());
            for(int j=0;j<Game.BoardSize;j++)
                if(g.Board(j)!=null)Assert.Less((int)g.Board(j).Shape,shapes);
            Assert.That(g.DailyRemaining,Is.InRange(g.Occupied*2,g.Occupied*3));
            Assert.IsTrue(Game.TryLoad(g.Save(),out var copy));
            Assert.AreEqual(g.Save(),copy.Save());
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
    [TestCase("9")]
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
        Assert.IsFalse(g.CanMove(false,empty,other));
        Assert.IsFalse(g.IsOver);
        Assert.IsFalse(g.Move(false,empty,other));
        Assert.IsTrue(Game.TryLoad(g.Save(),out var copy));
        Assert.AreEqual(g.Save(),copy.Save());
        Assert.IsFalse(copy.IsOver);
        Assert.IsFalse(copy.CanMove(false,empty,other));
    }
    [Test] public void ClassicAndSprintRejectBoardRelocation()
    {
        foreach(bool risk in new[]{true,false})
        {
            var g=new Game(42,risk);
            Assert.IsTrue(g.Move(true,0,0));
            string before=g.Save();Assert.IsFalse(g.CanMove(false,0,1));
            Assert.IsFalse(g.Move(false,0,1));Assert.AreEqual(before,g.Save());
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
        Assert.AreEqual(3,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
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
                for(int s=0;s<Game.TraySize&&!moved;s++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(game.Board(j)==null)moved=game.Move(true,s,j);
                Assert.IsTrue(moved);
                if(game.RefillCount!=before)Assert.IsFalse(game.IsOver,"Seed "+seed);
            }
        }
    }

    [Test] public void SustainableRefillHasFullSolutionOnPackedBoard()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,3,1);
        var tray=SmartGenerator.Generate(board,()=>60u,3500,false);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
    }
    [Test] public void SustainableRefillHasFullSolutionEvenOnSingleLayerBoard()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Circle,3,3);
        var tray=SmartGenerator.Generate(board,()=>60u,3500,false);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
    }


    [TestCase(0,80,20,0,0)]
    [TestCase(5,40,50,10,0)]
    [TestCase(9,20,40,30,10)]
    [TestCase(13,10,30,40,20)]
    [TestCase(16,5,15,30,50)]
    public void AdaptiveWeights(int occupied,int free,int normal,int hard,int critical)
    {
        int[] counts=new int[4];
        for(uint roll=0;roll<100;roll++)counts[(int)SmartGenerator.ChooseDifficulty(occupied,roll)]++;
        CollectionAssert.AreEqual(new[]{free,normal,hard,critical},counts);
    }
    [Test] public void CanonicalAnalysisFindsRealDeadEndAndWinningMoves()
    {
        var board=new Piece[Game.BoardSize];
        for(int j=0;j<13;j++)board[j]=new Piece(Shape.Cross,3,3);
        board[13]=new Piece(Shape.Circle,0,0);
        board[14]=new Piece(Shape.Circle,2,0);
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,2,2),new Piece(Shape.Circle,3,3)};
        int budget=12000;
        var a=SmartGenerator.AnalyzeTray(board,tray,ref budget);
        Assert.IsTrue(a.Complete);Assert.Greater(a.WinningFirstMoves,0);
        Assert.Greater(a.DeadAfterTwo,0);Assert.Greater(a.WinningStates,0);
        Assert.Greater(a.FirstMoves,a.WinningFirstMoves);
    }
    [Test] public void AllRequestedDifficultiesHaveAPlayableFallback()
    {
        var board=new Piece[Game.BoardSize];
        for(int j=0;j<board.Length;j++)board[j]=new Piece(Shape.Cross,3,1);
        for(int level=0;level<4;level++)
        {
            uint seed=42;
            var tray=SmartGenerator.GenerateForDifficulty(board,()=>seed=unchecked(seed*1664525u+1013904223u),6,(SmartGenerator.TrayDifficulty)level);
            int budget=12000;
            Assert.AreEqual(3,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
        }
    }

    // Independent physical-cell search, without canonical keys or shared child sets.
    private static int ReferenceMaxPlaced(Piece[] board,Piece[] tray,int mask)
    {
        int best=0;
        for(int i=0;i<tray.Length;i++)
        {
            if((mask&(1<<i))!=0)continue;
            for(int j=0;j<board.Length;j++)
            {
                var old=board[j];
                var joined=old==null?tray[i]:Piece.Join(old,tray[i]);
                if(joined==null)continue;
                board[j]=joined.Complete?null:joined;
                int placed=1+ReferenceMaxPlaced(board,tray,mask|(1<<i));
                board[j]=old;
                best=System.Math.Max(best,placed);
            }
        }
        return best;
    }
    [Test] public void CanonicalSearchMatchesPhysicalSearchUnderPressure()
    {
        var random=new System.Random(812);
        for(int sample=0;sample<60;sample++)
        {
            var board=new Piece[Game.BoardSize];
            int occupied=14+sample%3;
            for(int j=0;j<occupied;j++)
            {
                int outer=random.Next(4),inner=random.Next(outer+1);
                if(outer==3&&inner==0)inner=1;
                board[j]=new Piece((Shape)random.Next(6),outer,inner);
            }
            var tray=new Piece[Game.TraySize];
            for(int j=0;j<tray.Length;j++)
            {
                int layer=random.Next(4);
                tray[j]=new Piece((Shape)random.Next(6),layer,layer);
            }
            var original=(Piece[])board.Clone();
            int expected=ReferenceMaxPlaced(board,tray,0),budget=12000;
            var actual=SmartGenerator.AnalyzeTray(board,tray,ref budget);
            Assert.IsTrue(actual.Complete,"Sample "+sample);
            Assert.AreEqual(expected,actual.MaxPlaced,"Sample "+sample);
            Assert.AreEqual(expected==tray.Length,actual.WinningFirstMoves>0,"Sample "+sample);
            CollectionAssert.AreEqual(original,board);
            if(expected==tray.Length)
            {
                Assert.IsNotNull(actual.Solution);
                var replay=(Piece[])board.Clone();int used=0;
                foreach(int move in actual.Solution)
                {
                    int slot=move/Game.BoardSize,cell=move%Game.BoardSize;
                    Assert.AreEqual(0,used&(1<<slot));used|=1<<slot;
                    var joined=replay[cell]==null?tray[slot]:Piece.Join(replay[cell],tray[slot]);
                    Assert.IsNotNull(joined);replay[cell]=joined.Complete?null:joined;
                }
                Assert.AreEqual((1<<tray.Length)-1,used);
            }
            else Assert.IsNull(actual.Solution);
        }
    }

    [Test] public void IdenticalTrayPiecesAreOneLogicalFirstChoice()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,3,3);
        board[9]=new Piece(Shape.Triangle,2,2);
        var tray=new[]{new Piece(Shape.Triangle,3,3),new Piece(Shape.Triangle,3,3),new Piece(Shape.Square,2,2)};
        int budget=12000;var a=SmartGenerator.AnalyzeTray(board,tray,ref budget);
        Assert.IsTrue(a.Complete);Assert.AreEqual(1,a.FirstMoves);Assert.AreEqual(1,a.MaxPlaced);Assert.IsNull(a.Solution);
    }

    // Reconstructed packed-board incident: the two blue triangles have
    // the same sole destination, and the red square cannot join any stack.
    [Test] public void PackedBoardIncidentRejectsImpossibleTrayAndRefillsLegally()
    {
        var board=new[]{
            new Piece(Shape.Diamond,2,2),new Piece(Shape.Diamond,0,0),new Piece(Shape.Circle,2,2),new Piece(Shape.Square,2,2),
            new Piece(Shape.Triangle,1,0),new Piece(Shape.Square,3,2),new Piece(Shape.Circle,0,0),new Piece(Shape.Triangle,0,0),
            new Piece(Shape.Square,2,1),new Piece(Shape.Triangle,2,2),new Piece(Shape.Circle,2,0),new Piece(Shape.Square,3,1),
            new Piece(Shape.Circle,2,1),new Piece(Shape.Triangle,0,0),new Piece(Shape.Diamond,2,2),new Piece(Shape.Square,2,2)
        };
        var invalid=new[]{new Piece(Shape.Triangle,3,3),new Piece(Shape.Triangle,3,3),new Piece(Shape.Square,2,2)};
        int budget=12000;var analysis=SmartGenerator.AnalyzeTray(board,invalid,ref budget);
        Assert.IsTrue(analysis.Complete);Assert.AreEqual(1,analysis.MaxPlaced);Assert.IsNull(analysis.Solution);
        for(uint seed=1;seed<=64;seed++)
        {
            uint state=seed;
            var tray=SmartGenerator.Generate(board,()=>{state^=state<<13;state^=state>>17;state^=state<<5;return state;},1133);
            Assert.AreEqual(Game.TraySize,ReferenceMaxPlaced((Piece[])board.Clone(),tray,0),"Seed "+seed);
        }
    }

    [Test] public void ExhaustedAnalysisIsNotAProof()
    {
        int budget=0;
        var board=new Piece[Game.BoardSize];
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        Assert.IsFalse(SmartGenerator.AnalyzeTray(board,tray,ref budget).Complete);
    }
    [Test] public void PreviewAndActualMoveAgree()
    {
        var g=new Game(42);
        for(int i=0;i<Game.TraySize;i++)
        {
            Assert.IsTrue(g.CanMove(true,i,i));
            Assert.IsTrue(g.Move(true,i,i));
        }
        Assert.IsFalse(g.CanMove(false,0,0));
        Assert.IsFalse(g.Move(false,0,0));
    }

    [TestCase(false)]
    public void FullBoardTripleClearBonusUsesThreeDistinctStacks(bool adaptive)
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,1,1);
        board[0]=new Piece(Shape.Circle,3,1);
        board[1]=new Piece(Shape.Square,2,0);
        board[2]=new Piece(Shape.Circle,3,1);
        var tray=SmartGenerator.Generate(board,()=>0u,3500,adaptive);
        for(int i=0;i<tray.Length;i++)
        {
            int target=-1;
            for(int j=0;j<board.Length;j++)
            {
                var joined=Piece.Join(board[j],tray[i]);
                if(joined!=null&&joined.Complete){target=j;break;}
            }
            Assert.GreaterOrEqual(target,0);
            board[target]=null;
        }
    }

    [Test] public void FullBoardTripleClearBonusDoesNotTriggerForOnlyTwoReadyStacks()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,1,1);
        board[0]=new Piece(Shape.Circle,3,1);
        board[1]=new Piece(Shape.Square,2,0);
        uint seed=42;
        var tray=SmartGenerator.Generate(board,()=>seed=unchecked(seed*1664525u+1013904223u),3500);
        int budget=12000;
        Assert.AreEqual(3,SmartGenerator.AnalyzeTray(board,tray,ref budget).MaxPlaced);
    }

    [Test] public void SpaciousBoardDoesNotBiasRandomDrawTowardExistingStacks()
    {
        var board=new Piece[Game.BoardSize];
        for(int j=0;j<8;j++)board[j]=new Piece(Shape.Cross,3,1);
        foreach(SmartGenerator.TrayDifficulty level in System.Enum.GetValues(typeof(SmartGenerator.TrayDifficulty)))
        {
            var tray=SmartGenerator.GenerateForDifficulty(board,()=>0u,6,level);
            foreach(var p in tray)
            {
                Assert.AreEqual(Shape.Circle,p.Shape);
                Assert.AreEqual(0,p.Inner);
                Assert.IsFalse(Piece.CanJoin(p,board[0]));
            }
        }
    }
    [Test] public void ClassicCanReachFullBoardWithoutForcedAssistance()
    {
        int reached=0;
        for(uint seed=1;seed<=20;seed++)
        {
            var g=new Game(seed);
            for(int step=0;step<90&&!g.IsOver;step++)
            {
                bool moved=false;
                // Deliberately consume space first to exercise pressure.
                for(int i=0;i<Game.TraySize&&!moved;i++)
                    for(int j=0;j<Game.BoardSize&&!moved;j++)
                        if(g.Board(j)==null&&g.CanMove(true,i,j))moved=g.Move(true,i,j);
                if(g.Occupied==Game.BoardSize){reached++;break;}
                if(!moved)break;
            }
        }
        Assert.AreEqual(20,reached);
    }
}


public class StrategicGeneratorTests
{
    private static System.Func<uint> Rng(uint seed)
    {
        return ()=>{seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return seed;};
    }

    [TestCase(0,60,15,5,5,5,10,0)]
    [TestCase(5,40,15,15,15,5,10,0)]
    [TestCase(9,25,15,20,15,10,10,5)]
    [TestCase(13,15,15,20,15,10,10,15)]
    public void IntentWeights(int occupied,int random,int constructor,int combo,int tactical,int prep,int challenge,int rescue)
    {
        var actual=new int[7];
        for(uint i=0;i<100;i++)actual[(int)SmartGenerator.ChooseMode(occupied,i)]++;
        CollectionAssert.AreEqual(new[]{random,constructor,combo,tactical,prep,challenge,rescue},actual);
    }

    [TestCase(0,0)]
    [TestCase(11,0)]
    [TestCase(12,1)]
    [TestCase(28,2)]
    [TestCase(50,3)]
    [TestCase(int.MaxValue,3)]
    public void SessionPressureGrowsWithCompletedTrays(int count,int expected)
    {
        Assert.AreEqual(expected,SmartGenerator.SessionPressure(count));
    }

    [Test] public void PackedClassicDoesNotAutomaticallyAwardTripleClear()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,1,1);
        board[0]=new Piece(Shape.Circle,3,1);
        board[1]=new Piece(Shape.Square,2,0);
        board[2]=new Piece(Shape.Triangle,3,1);
        int triples=0;
        for(uint seed=1;seed<=64;seed++)
        {
            var tray=SmartGenerator.GenerateStrategic(board,Rng(seed),3500,0,20,null,out var report);
            int budget=12000;
            var p=SmartGenerator.AnalyzePotential(board,tray,0,ref budget);
            Assert.IsTrue(p.Playable,"Seed "+seed);
            if(p.MaxClears==3)triples++;
        }
        Assert.Less(triples,24,"Triple clears should be occasional, not automatic");
    }

    [Test] public void IndependentClassicDrawDoesNotOptimizeForBoard()
    {
        var empty=new Piece[Game.BoardSize];
        var occupied=new Piece[Game.BoardSize];
        occupied[0]=new Piece(Shape.Circle,2,0);
        occupied[1]=new Piece(Shape.Square,2,1);
        int independent=0;
        for(uint seed=1;seed<=64;seed++)
        {
            var a=SmartGenerator.GenerateStrategic(empty,Rng(seed),0,0,0,null,out var first);
            var b=SmartGenerator.GenerateStrategic(occupied,Rng(seed),0,0,0,null,out var second);
            Assert.AreEqual(first.IndependentDraw,second.IndependentDraw);
            if(!first.IndependentDraw)continue;
            independent++;
            Assert.AreEqual(SmartGenerator.TraySignature(a),SmartGenerator.TraySignature(b));
        }
        Assert.Greater(independent,0);
        Assert.Less(independent,64);
    }

    [Test] public void ClassicForecastIsBoundedAndDeterministic()
    {
        var board=new Piece[Game.BoardSize];
        board[0]=new Piece(Shape.Circle,2,0);
        board[1]=new Piece(Shape.Square,2,1);
        var original=(Piece[])board.Clone();
        var a=SmartGenerator.GenerateStrategic(board,Rng(123),0,2,0,null,out var first);
        var b=SmartGenerator.GenerateStrategic(board,Rng(123),0,2,0,null,out var second);
        Assert.AreEqual(SmartGenerator.TraySignature(a),SmartGenerator.TraySignature(b));
        Assert.Greater(first.ForecastNodes,0);
        Assert.LessOrEqual(first.ForecastNodes,2100);
        Assert.AreEqual(first.ForecastNodes,second.ForecastNodes);
        CollectionAssert.AreEqual(original,board);
    }

    [Test] public void ClassicSimulationAcrossPlayerStyles()
    {
        for(int style=0;style<4;style++)
        {
            long score=0,occupancy=0;int moves=0,losses=0,peakCombo=0,packed=0,relaxed=0;
            for(uint seed=1;seed<=24;seed++)
            {
                var game=new Game(seed);var random=new System.Random((int)seed);
                for(int turn=0;turn<450&&!game.IsOver;turn++)
                {
                    int best=int.MinValue,slot=-1,cell=-1;
                    for(int i=0;i<Game.TraySize;i++)
                    for(int j=0;j<Game.BoardSize;j++)
                    {
                        if(!game.CanMove(true,i,j))continue;
                        var root=game.Board(j);
                        var joined=root==null?game.Tray(i):Piece.Join(root,game.Tray(i));
                        int rank=style==0?0:style==1?(root==null?0:joined.Complete?40:20):
                            style==2?(root==null?0:joined.Complete?50+System.Math.Min(game.Combo,10):10):
                            (root==null?5:joined.Complete?15:joined.Outer-joined.Inner==2?35:20);
                        rank=rank*100+random.Next(100);
                        if(rank>best){best=rank;slot=i;cell=j;}
                    }
                    Assert.GreaterOrEqual(slot,0);
                    Assert.IsTrue(game.Move(true,slot,cell));
                    moves++;occupancy+=game.Occupied;
                    if(game.Occupied>=14)packed++;
                    if(game.Occupied<=6)relaxed++;
                    peakCombo=System.Math.Max(peakCombo,game.Combo);
                }
                score+=game.Score;if(game.IsOver)losses++;
            }
            TestContext.WriteLine("style="+style+" avgScore="+score/24+" avgOccupied="+(double)occupancy/moves+
                " packedFraction="+(double)packed/moves+" relaxedFraction="+(double)relaxed/moves+" losses="+losses+" maxCombo="+peakCombo+" moves="+moves);
        }
    }

    [Test] public void ClassicV3DoesNotSchedulePressure()
    {
        var board=new Piece[Game.BoardSize];
        board[0]=new Piece(Shape.Circle,1,1);
        var a=SmartGenerator.GenerateStrategic(board,Rng(123),0,0,0,null,out var first);
        var b=SmartGenerator.GenerateStrategic(board,Rng(123),0,0,100,null,out var later,8,15,5);
        Assert.AreEqual(SmartGenerator.TraySignature(a),SmartGenerator.TraySignature(b));
        Assert.AreEqual(0,first.Pressure);
        Assert.AreEqual(0,later.Pressure);
        Assert.IsTrue(first.Potential.Playable);
    }


    [Test] public void ComboIsAvailableOnSpaciousBoardAndCanContinueStreak()
    {
        var board=new Piece[Game.BoardSize];
        board[0]=new Piece(Shape.Circle,2,0);
        board[1]=new Piece(Shape.Square,3,1);
        board[2]=new Piece(Shape.Triangle,2,0);
        var original=(Piece[])board.Clone();
        var tray=SmartGenerator.GenerateForMode(board,Rng(123),3,SmartGenerator.TrayMode.Combo,
            SmartGenerator.TrayDifficulty.Free,2,null,out var report);
        int budget=12000;
        var p=SmartGenerator.AnalyzePotential(board,tray,2,ref budget);
        Assert.IsTrue(p.Complete);Assert.AreEqual(3,p.MaxClears);Assert.AreEqual(3,p.MaxChain);
        Assert.AreEqual(5,p.MaxCombo);Assert.AreEqual(12000L,p.ScorePotential);
        Assert.AreEqual(3,p.UsefulPieces);Assert.AreEqual(0,p.ForcedPlacements);
        Assert.LessOrEqual(report.Nodes,SmartGenerator.StrategicBudget+240);
        CollectionAssert.AreEqual(original,board);
    }

    [Test] public void PreparationBuildsNearReadyStackAndCountsUsefulPlacement()
    {
        var board=new Piece[Game.BoardSize];
        var tray=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        int budget=12000;
        var p=SmartGenerator.AnalyzePotential(board,tray,0,ref budget);
        Assert.IsTrue(p.Complete);Assert.AreEqual(1,p.PreparedStacks);
        Assert.AreEqual(3,p.UsefulPieces);Assert.AreEqual(2,p.MaxJoins);
        Assert.AreEqual(0,p.MaxClears);Assert.AreEqual(0,p.MinUsefulPieces);
    }

    [Test] public void RecentExactTrayIsNotRepeatedWhenAnotherRandomDrawWorks()
    {
        var board=new Piece[Game.BoardSize];
        var prior=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Circle,1,1),new Piece(Shape.Circle,2,2)};
        int signature=SmartGenerator.TraySignature(prior);
        uint[] draws={0,1,2,4,5,6,0,0};
        int index=0;
        var tray=SmartGenerator.GenerateForMode(board,()=>draws[(index++)%draws.Length],3,
            SmartGenerator.TrayMode.Random,SmartGenerator.TrayDifficulty.Free,0,new[]{signature},out var report);
        Assert.AreNotEqual(signature,SmartGenerator.TraySignature(tray));
        Assert.IsTrue(report.Potential.Playable);
    }

    [Test] public void PreparationDoesNotCountAStackThatMustBeClearedBeforeTheTrayEnds()
    {
        var board=new Piece[Game.BoardSize];
        for(int i=0;i<board.Length;i++)board[i]=new Piece(Shape.Cross,3,3);
        board[0]=new Piece(Shape.Circle,1,0);
        var tray=new[]{new Piece(Shape.Circle,2,2),new Piece(Shape.Circle,3,3),new Piece(Shape.Triangle,0,0)};
        int budget=12000;
        var p=SmartGenerator.AnalyzePotential(board,tray,0,ref budget);
        Assert.IsTrue(p.Complete);Assert.IsTrue(p.Playable);
        Assert.AreEqual(0,p.PreparedStacks);Assert.AreEqual(1,p.MaxClears);
    }

    [Test] public void AllIntentsRemainPlayableWithinSearchBudget()
    {
        foreach(SmartGenerator.TrayMode mode in System.Enum.GetValues(typeof(SmartGenerator.TrayMode)))
        for(int occupied=0;occupied<=16;occupied+=4)
        for(uint seed=1;seed<=8;seed++)
        {
            var random=new System.Random((int)seed);
            var board=new Piece[Game.BoardSize];
            for(int j=0;j<occupied;j++)
            {
                int outer=random.Next(4),inner=random.Next(outer+1);
                if(outer==3&&inner==0)inner=1;
                board[j]=new Piece((Shape)random.Next(6),outer,inner);
            }
            var original=(Piece[])board.Clone();
            var tray=SmartGenerator.GenerateForMode(board,Rng(seed),6,mode,SmartGenerator.TrayDifficulty.Hard,
                0,null,out var report);
            int budget=12000;
            Assert.IsNotNull(SmartGenerator.AnalyzeTray(board,tray,ref budget).Solution,mode+" "+occupied+" "+seed);
            Assert.LessOrEqual(report.Nodes,SmartGenerator.StrategicBudget+240);
            CollectionAssert.AreEqual(original,board);
        }
    }

    [Test] public void HistoryIsOrderIndependentAndSurvivesLegacySaveUpgrade()
    {
        var a=new[]{new Piece(Shape.Circle,0,0),new Piece(Shape.Square,1,1),new Piece(Shape.Circle,2,2)};
        var b=new[]{a[2],a[0],a[1]};
        Assert.AreEqual(SmartGenerator.TraySignature(a),SmartGenerator.TraySignature(b));
        const string legacy="10;42;0;0;-,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:0:0,1:1:1,2:2:2;1;0;-;0";
        Assert.IsTrue(Game.TryLoad(legacy,out var g));Assert.AreEqual(legacy,g.Save());
        for(int i=0;i<3;i++)Assert.IsTrue(g.Move(true,i,i));
        StringAssert.Contains(";h:",g.Save());
        Assert.IsTrue(Game.TryLoad(g.Save(),out var copy));
        Assert.AreEqual(g.Save(),copy.Save());
        for(int i=0;i<3;i++){Assert.IsTrue(g.Move(true,i,3+i));Assert.IsTrue(copy.Move(true,i,3+i));}
        Assert.AreEqual(g.Save(),copy.Save());
        Assert.IsFalse(Game.TryLoad(g.Save().Substring(0,g.Save().IndexOf(";h:"))+";h:99999",out _));
        StringAssert.DoesNotContain(";h:",new Game(42,false).Save());
        StringAssert.DoesNotContain(";h:",Game.CreateDaily(42).Save());
    }
}

public class ClassicScoreBalanceTests
{
    [Test] public void ClassicRewardsPlacementAndMerges()
    {
        Assert.IsTrue(Game.TryLoad("10;42;0;0;0:3:3,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-;0:2:2,0:1:1,0:0:0;1;0;-;0",out var g));
        Assert.IsTrue(g.Move(true,0,0));Assert.AreEqual(150,g.Score);
        Assert.IsTrue(g.Move(true,1,0));Assert.AreEqual(400,g.Score);
        Assert.IsTrue(g.Move(true,2,0));Assert.AreEqual(1400,g.Score);
        var fresh=new Game(42);Assert.IsTrue(fresh.Move(true,0,0));Assert.AreEqual(25,fresh.Score);
    }
}
