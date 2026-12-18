using System;
using System.Collections.Generic;

namespace NestPop.OtherGames
{
    internal static class RandomSource
    {
        internal static int Next(ref uint state,int max){if(state==0)state=1;state^=state<<13;state^=state>>17;state^=state<<5;return (int)(state%(uint)max);}
    }

    [Serializable]
    public sealed class OrbitState
    {
        public int[] board=new int[24],tray=new int[3];
        public int score,charges=3;
        public uint rng;
        public int moves, totalCleared, bestChain;
        [NonSerialized] public int lastWaves, lastCleared;
        public static OrbitState New(uint seed)
        {
            var s=new OrbitState{rng=seed};for(int i=0;i<24;i++)s.board[i]=-1;s.Refill();s.charges=3;return s;
        }
        public bool Valid()
        {
            return board!=null&&board.Length==24&&tray!=null&&tray.Length==3&&Array.TrueForAll(board,v=>v>=-1&&v<4)&&Array.TrueForAll(tray,v=>v>=-1&&v<4)&&Array.Exists(tray,v=>v>=0)&&charges>=0&&charges<=5&&score>=0&&rng!=0;
        }
        public bool Over=>charges==0&&Array.IndexOf(board,-1)<0;
        private void Refill()
        {
            charges=Math.Min(5,charges+1);
            int occupied=Array.FindAll(board,v=>v>=0).Length;
            int[] best=new int[3]; int bestValue=int.MinValue;
            int candidates=occupied<=8?1:16;
            for(int k=0;k<candidates;k++)
            {
                int[] candidate=new int[3];
                for(int i=0;i<3;i++)candidate[i]=RandomSource.Next(ref rng,4);
                int value=0;
                foreach(int color in candidate)
                {
                    int potential=0;
                    for(int a=0;a<8;a++)
                    {
                        int same=0,empty=0;
                        for(int r=0;r<3;r++){int v=board[r*8+a];if(v==color)same++;else if(v<0)empty++;}
                        if(same+empty==3&&empty>0)potential=Math.Max(potential,same*same*3);
                    }
                    value+=potential;
                }
                if(candidate[0]!=candidate[1])value++;
                if(candidate[2]!=candidate[0]&&candidate[2]!=candidate[1])value++;
                if(value>bestValue){bestValue=value;best=candidate;}
            }
            Array.Copy(best,tray,3);
        }
        public bool CanPlace(int slot,int cell)=>!Over&&slot>=0&&slot<3&&cell>=0&&cell<24&&tray[slot]>=0&&board[cell]<0;
        public int PreviewPlace(int slot,int cell)
        {
            if(!CanPlace(slot,cell))return 0;
            int[] copy=(int[])board.Clone();copy[cell]=tray[slot];return MatchMask(copy);
        }
        public int PreviewRotate(int ring,int direction)
        {
            if(ring<0||ring>=3||(direction!=1&&direction!=-1)||charges==0)return 0;
            int[] copy=(int[])board.Clone();
            for(int a=0;a<8;a++)copy[ring*8+(a+direction+8)%8]=board[ring*8+a];
            return MatchMask(copy);
        }
        private static int MatchMask(int[] cells)
        {
            int mask=0;
            for(int a=0;a<8;a++)if(cells[a]>=0&&cells[a]==cells[8+a]&&cells[a]==cells[16+a])mask|=1<<a;
            return mask;
        }
        public bool Place(int slot,int cell)
        {
            if(!CanPlace(slot,cell))return false;
            moves++;
            board[cell]=tray[slot];tray[slot]=-1;Resolve();
            if(Array.TrueForAll(tray,v=>v<0))Refill();return true;
        }
        private void Shift(int ring,int direction)
        {
            int[] tmp=new int[8];for(int a=0;a<8;a++)tmp[(a+direction+8)%8]=board[ring*8+a];Array.Copy(tmp,0,board,ring*8,8);
        }
        public bool Rotate(int ring,int direction)
        {
            if(ring<0||ring>=3||(direction!=1&&direction!=-1)||charges==0)return false;
            moves++;charges--;Shift(ring,direction);Resolve();return true;
        }
        private void Resolve()
        {
            int wave=1;lastWaves=lastCleared=0;
            while(true)
            {
                int count=0;
                for(int a=0;a<8;a++)if(board[a]>=0&&board[a]==board[8+a]&&board[a]==board[16+a])
                {board[a]=board[8+a]=board[16+a]=-1;count++;}
                if(count==0)return;
                lastWaves++;lastCleared+=count;totalCleared+=count;bestChain=Math.Max(bestChain,lastWaves);
                score+=100*count*wave++;charges=Math.Min(5,charges+1);Shift(2,1);Shift(1,-1);
            }
        }
    }

    [Serializable]
    public sealed class LayerState
    {
        public int[] board=new int[16],targets=new int[16],trayColors=new int[3],trayShapes=new int[3];
        public int score,sets;
        public uint rng;
        public struct Cell{public int x,y;public Cell(int x,int y){this.x=x;this.y=y;}}
        public static Cell[] Shape(int shape,int rotation)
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
        private int Target(){return new[]{3,6,5}[RandomSource.Next(ref rng,3)];}
        public static LayerState New(uint seed)
        {
            var s=new LayerState{rng=seed};for(int i=0;i<16;i++)s.targets[i]=s.Target();s.Refill();return s;
        }
        public bool Valid()
        {
            return board!=null&&board.Length==16&&targets!=null&&targets.Length==16&&trayColors!=null&&trayColors.Length==3&&trayShapes!=null&&trayShapes.Length==3&&Array.TrueForAll(board,v=>v==-1||v==0||v==1||v==2||v==4)&&Array.TrueForAll(targets,v=>v==3||v==5||v==6)&&Array.TrueForAll(trayColors,v=>v>=-1&&v<3)&&Array.Exists(trayColors,v=>v>=0)&&Array.TrueForAll(trayShapes,v=>v>=0&&v<4)&&score>=0&&sets>=0&&rng!=0;
        }
        public int BlockedCount=>Array.FindAll(board,v=>v<0).Length;
        private void Refill()
        {
            for(int i=0;i<3;i++){trayColors[i]=RandomSource.Next(ref rng,3);trayShapes[i]=RandomSource.Next(ref rng,sets<2?2:4);}sets++;
        }
        public bool CanPlace(int slot,int x,int y,int rotation)
        {
            if(slot<0||slot>=3||trayColors[slot]<0||rotation<0||rotation>3)return false;
            int color=1<<trayColors[slot];
            foreach(var p in Shape(trayShapes[slot],rotation))
            {
                int xx=x+p.x,yy=y+p.y;if(xx<0||xx>=4||yy<0||yy>=4)return false;
                int v=board[yy*4+xx];if(v<0||(v&color)!=0)return false;
            }
            return true;
        }
        public bool Place(int slot,int x,int y,int rotation)
        {
            if(!CanPlace(slot,x,y,rotation))return false;
            int color=1<<trayColors[slot],cleared=0;
            foreach(var p in Shape(trayShapes[slot],rotation))
            {
                int i=(y+p.y)*4+x+p.x;
                if(board[i]==0)board[i]=color;
                else if((board[i]|color)==targets[i]){board[i]=0;targets[i]=Target();cleared++;}
                else board[i]=-1;
            }
            score+=100*cleared+50*Math.Max(0,cleared-1);trayColors[slot]=-1;
            if(Array.TrueForAll(trayColors,v=>v<0))Refill();return true;
        }
        public bool Over
        {
            get{for(int slot=0;slot<3;slot++)for(int r=0;r<4;r++)for(int y=0;y<4;y++)for(int x=0;x<4;x++)if(CanPlace(slot,x,y,r))return false;return true;}
        }
    }
}
