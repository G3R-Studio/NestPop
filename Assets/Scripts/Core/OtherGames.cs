#if UNITY_EDITOR
using System;

namespace NestPop.OtherGames
{
    internal static class Counters
    {
        internal static int Add(int value,int amount)=>(int)Math.Min(int.MaxValue,(long)value+amount);
    }

    internal static class RandomSource
    {
        internal static int Next(ref uint state,int max){if(state==0)state=1;state^=state<<13;state^=state>>17;state^=state<<5;return (int)(state%(uint)max);}
    }

    [Serializable]
    public sealed class LayerState
    {
        public int[] board=new int[16],targets=new int[16],trayColors=new int[3],trayShapes=new int[3];
        public int score,sets;
        public uint rng;
        public struct Cell{public int x,y;public Cell(int x,int y){this.x=x;this.y=y;}}
        private static class ShapeCache
        {
            internal static readonly Cell[][] Cells=Build();
            private static Cell[][] Build(){var result=new Cell[16][];for(int s=0;s<4;s++)for(int r=0;r<4;r++)result[s*4+r]=BuildShape(s,r);return result;}
        }
        public static Cell[] Shape(int shape,int rotation)=>(Cell[])CachedShape(shape,rotation).Clone();
        private static Cell[] CachedShape(int shape,int rotation)=>ShapeCache.Cells[(shape>=0&&shape<3?shape:3)*4+Math.Max(0,rotation%4)];
        private static Cell[] BuildShape(int shape,int rotation)
        {
            Cell[] cells=shape==0?new[]{new Cell(0,0)}:shape==1?new[]{new Cell(0,0),new Cell(1,0)}:shape==2?new[]{new Cell(0,0),new Cell(1,0),new Cell(0,1)}:new[]{new Cell(0,0),new Cell(1,0),new Cell(2,0)};
            for(int k=0;k<rotation%4;k++)
            {
                int minX=int.MaxValue,minY=int.MaxValue;
                for(int i=0;i<cells.Length;i++){cells[i]=new Cell(-cells[i].y,cells[i].x);minX=Math.Min(minX,cells[i].x);minY=Math.Min(minY,cells[i].y);}
                for(int i=0;i<cells.Length;i++)cells[i]=new Cell(cells[i].x-minX,cells[i].y-minY);
            }
            return cells;
        }
        private int Target(){int n=RandomSource.Next(ref rng,3);return n==0?3:n==1?6:5;}
        public static LayerState New(uint seed)
        {
            var s=new LayerState{rng=seed};for(int i=0;i<16;i++)s.targets[i]=s.Target();s.Refill();return s;
        }
        public bool Valid()
        {
            return board!=null&&board.Length==16&&targets!=null&&targets.Length==16&&trayColors!=null&&trayColors.Length==3&&trayShapes!=null&&trayShapes.Length==3&&Array.TrueForAll(board,v=>v==-1||v==0||v==1||v==2||v==4)&&Array.TrueForAll(targets,v=>v==3||v==5||v==6)&&Array.TrueForAll(trayColors,v=>v>=-1&&v<3)&&Array.Exists(trayColors,v=>v>=0)&&Array.TrueForAll(trayShapes,v=>v>=0&&v<4)&&score>=0&&sets>=0&&rng!=0;
        }
        public int BlockedCount{get{int count=0;foreach(int v in board)if(v<0)count++;return count;}}
        // Preview is pure: no RNG consumption, score changes or partial placements.
        public struct PlacementPreview
        {
            public bool Legal;
            public int Footprint,FirstLayers,Clears,Blocks,Unhelpful;
            public int Points { get {int n=0;for(int bits=Clears;bits!=0;bits&=bits-1)n++;return 100*n+50*Math.Max(0,n-1);} }
        }
        public PlacementPreview Preview(int slot,int x,int y,int rotation)
        {
            if(slot<0||slot>=3||trayColors[slot]<0||rotation<0||rotation>3)return default;
            return Evaluate(board,targets,trayColors[slot],trayShapes[slot],x,y,rotation);
        }
        private static PlacementPreview Evaluate(int[] b,int[] goals,int colorIndex,int shape,int x,int y,int rotation)
        {
            var result=new PlacementPreview{Legal=true};
            int color=1<<colorIndex;
            foreach(var p in CachedShape(shape,rotation))
            {
                int xx=x+p.x,yy=y+p.y;
                if(xx<0||xx>=4||yy<0||yy>=4){result.Legal=false;continue;}
                int i=yy*4+xx,bit=1<<i,v=b[i];
                result.Footprint|=bit;
                if(v<0||(v&color)!=0){result.Legal=false;continue;}
                if(v==0)
                {
                    result.FirstLayers|=bit;
                    if((goals[i]&color)==0){result.Unhelpful|=bit;result.Legal=false;}
                }
                else if((v|color)==goals[i])result.Clears|=bit;
                else {result.Blocks|=bit;result.Legal=false;}
            }
            return result;
        }
        private static int Bits(int mask){int count=0;while(mask!=0){mask&=mask-1;count++;}return count;}
        // Construct a tray by replaying legal placements on a private board.
        // Cleared cells are excluded from later planned moves because their
        // next target is random in the live game.
        private void Refill()
        {
            var simulation=(int[])board.Clone();
            int reserved=0;
            for(int slot=0;slot<3;slot++)
            {
                int best=int.MinValue,bc=-1,bs=0,bx=0,by=0,br=0;
                int shapeCount=sets<3?1:sets<8?2:4;
                for(int shape=0;shape<shapeCount;shape++)
                for(int color=0;color<3;color++)
                for(int r=0;r<(shape==0?1:shape==2?4:2);r++)
                for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                {
                    var p=Evaluate(simulation,targets,color,shape,x,y,r);
                    if(!p.Legal||(p.Footprint&reserved)!=0)continue;
                    int rank=Bits(p.Clears)*20+Bits(p.FirstLayers)*4+RandomSource.Next(ref rng,12);
                    if(rank>best){best=rank;bc=color;bs=shape;bx=x;by=y;br=r;}
                }
                trayColors[slot]=bc;trayShapes[slot]=bs;
                if(bc<0)continue;
                var chosen=Evaluate(simulation,targets,bc,bs,bx,by,br);
                reserved|=chosen.Clears;
                foreach(var cell in CachedShape(bs,br))
                {
                    int i=(by+cell.y)*4+bx+cell.x;
                    simulation[i]=(chosen.Clears&(1<<i))!=0?0:1<<bc;
                }
            }
            sets=Counters.Add(sets,1);
        }
        public bool CanPlace(int slot,int x,int y,int rotation)=>Preview(slot,x,y,rotation).Legal;
        public bool Place(int slot,int x,int y,int rotation)
        {
            if(!CanPlace(slot,x,y,rotation))return false;
            int color=1<<trayColors[slot],cleared=0;
            foreach(var p in CachedShape(trayShapes[slot],rotation))
            {
                int i=(y+p.y)*4+x+p.x;
                if(board[i]==0)board[i]=color;
                else if((board[i]|color)==targets[i]){board[i]=0;targets[i]=Target();cleared++;}
                else throw new InvalidOperationException("Illegal layer placement");
            }
            score=Counters.Add(score,100*cleared+50*Math.Max(0,cleared-1));trayColors[slot]=-1;
            if(Array.TrueForAll(trayColors,v=>v<0))Refill();return true;
        }
        public bool Over
        {
            get{for(int slot=0;slot<3;slot++)for(int r=0;r<4;r++)for(int y=0;y<4;y++)for(int x=0;x<4;x++)if(CanPlace(slot,x,y,r))return false;return true;}
        }
    }
}

#endif
