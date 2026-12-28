using System.Collections.Generic;
namespace NestPop.Presentation
{
    internal sealed class NestXOController
    {
        internal readonly int[] xoBoard=new int[9];
        internal static readonly int[,] XoLines={{0,1,2},{3,4,5},{6,7,8},{0,3,6},{1,4,7},{2,5,8},{0,4,8},{2,4,6}};
        internal int xoWins,xoLosses,xoWinner;
        internal readonly List<int> xoPlayer=new List<int>(3),xoBot=new List<int>(3);
        internal readonly int[] xoDestroyed={-1,-1};
        internal readonly float[] xoDestroyedAt={-10f,-10f};
        internal const float XoBurstDuration=.55f;
        internal float xoBotDelay;
        internal readonly System.Random xoRandom=new System.Random();
        internal bool xoBotPending;
        internal void ResetNestXO()
        {
            System.Array.Clear(xoBoard,0,9);xoPlayer.Clear();xoBot.Clear();
            for(int i=0;i<2;i++){xoDestroyed[i]=-1;xoDestroyedAt[i]=-10f;}
            xoWinner=0;xoBotPending=false;xoBotDelay=0;
        }
        internal static bool XoWon(int[] board,int side)
        {
            for(int i=0;i<8;i++)
                if(board[XoLines[i,0]]==side&&board[XoLines[i,1]]==side&&board[XoLines[i,2]]==side)return true;
            return false;
        }
        internal void XoMove(int cell,int side,float now,System.Action cleared)
        {
            if(xoBoard[cell]!=0||xoWinner!=0)return;
            var order=side==1?xoPlayer:xoBot;
            if(order.Count==3)
            {
                int old=order[0];order.RemoveAt(0);xoBoard[old]=0;
                xoDestroyed[side-1]=old;xoDestroyedAt[side-1]=now;cleared();
            }
            xoBoard[cell]=side;order.Add(cell);
            if(XoWon(xoBoard,side)){xoWinner=side;if(side==1)xoWins++;else xoLosses++;}
        }
        internal int XoChoose()
        {
            // Casual opponent: sometimes misses tactics instead of playing perfectly.
            var free=freeCells;free.Clear();
            for(int i=0;i<9;i++)if(xoBoard[i]==0)free.Add(i);
            if(free.Count==0)return -1;
            double decision=xoRandom.NextDouble();
            if(decision<.35f)return free[xoRandom.Next(free.Count)];
            bool defend=decision>=.55f;
            int bestValue=int.MinValue;var choices=bestCells;choices.Clear();
            for(int i=0;i<9;i++)
            {
                if(xoBoard[i]!=0)continue;
                var board=trialBoard;System.Array.Copy(xoBoard,board,9);
                if(xoBot.Count==3)board[xoBot[0]]=0;
                board[i]=2;
                int value=i==4?3:i%2==0?2:1;
                if(XoWon(board,2))value+=1000;
                else if(defend)for(int j=0;j<9;j++)
                {
                    if(board[j]!=0)continue;
                    var reply=replyBoard;System.Array.Copy(board,reply,9);
                    if(xoPlayer.Count==3)reply[xoPlayer[0]]=0;
                    reply[j]=1;
                    if(XoWon(reply,1))value-=100;
                }
                if(value>bestValue){choices.Clear();bestValue=value;}
                if(value==bestValue)choices.Add(i);
            }
            return choices.Count==0?-1:choices[xoRandom.Next(choices.Count)];
        }
        internal bool TickNestXO(float delta,float now,System.Action cleared)
        {
            if(!xoBotPending)return false;
            xoBotDelay-=delta;
            if(xoBotDelay>0)return false;
            xoBotPending=false;int cell=XoChoose();if(cell>=0)XoMove(cell,2,now,cleared);return true;
        }
        private readonly List<int> freeCells=new List<int>(9),bestCells=new List<int>(9);
        private readonly int[] trialBoard=new int[9],replyBoard=new int[9];
    }
}
