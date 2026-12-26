using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        // Independent, session-only endless tic-tac-toe Easter egg.
        private readonly int[] xoBoard=new int[9];
        private static readonly int[,] XoLines={{0,1,2},{3,4,5},{6,7,8},{0,3,6},{1,4,7},{2,5,8},{0,4,8},{2,4,6}};
        private int xoWins,xoLosses,xoWinner;
        private readonly List<int> xoPlayer=new List<int>(3),xoBot=new List<int>(3);
        private readonly int[] xoDestroyed={-1,-1};
        private readonly float[] xoDestroyedAt={-10f,-10f};
        private const float XoBurstDuration=.55f;
        private float xoBotAt=-1;
        private bool xoBotPending;
        private void ResetNestXO()
        {
            System.Array.Clear(xoBoard,0,9);xoPlayer.Clear();xoBot.Clear();
            for(int i=0;i<2;i++){xoDestroyed[i]=-1;xoDestroyedAt[i]=-10f;}
            xoWinner=0;xoBotPending=false;xoBotAt=-1;redraw=true;
        }
        private static bool XoWon(int[] board,int side)
        {
            for(int i=0;i<8;i++)
                if(board[XoLines[i,0]]==side&&board[XoLines[i,1]]==side&&board[XoLines[i,2]]==side)return true;
            return false;
        }
        private void XoMove(int cell,int side)
        {
            if(xoBoard[cell]!=0||xoWinner!=0)return;
            var order=side==1?xoPlayer:xoBot;
            if(order.Count==3)
            {
                int old=order[0];order.RemoveAt(0);xoBoard[old]=0;
                xoDestroyed[side-1]=old;xoDestroyedAt[side-1]=Time.unscaledTime;Play(clearClip);
            }
            xoBoard[cell]=side;order.Add(cell);
            if(XoWon(xoBoard,side)){xoWinner=side;if(side==1)xoWins++;else xoLosses++;}
            redraw=true;
        }
        private int XoChoose()
        {
            // Casual opponent: sometimes misses tactics instead of playing perfectly.
            var free=new List<int>();
            for(int i=0;i<9;i++)if(xoBoard[i]==0)free.Add(i);
            if(free.Count==0)return -1;
            float decision=UnityEngine.Random.value;
            if(decision<.35f)return free[UnityEngine.Random.Range(0,free.Count)];
            bool defend=decision>=.55f;
            int bestValue=int.MinValue;var choices=new List<int>();
            for(int i=0;i<9;i++)
            {
                if(xoBoard[i]!=0)continue;
                var board=(int[])xoBoard.Clone();
                if(xoBot.Count==3)board[xoBot[0]]=0;
                board[i]=2;
                int value=i==4?3:i%2==0?2:1;
                if(XoWon(board,2))value+=1000;
                else if(defend)for(int j=0;j<9;j++)
                {
                    if(board[j]!=0)continue;
                    var reply=(int[])board.Clone();
                    if(xoPlayer.Count==3)reply[xoPlayer[0]]=0;
                    reply[j]=1;
                    if(XoWon(reply,1))value-=100;
                }
                if(value>bestValue){choices.Clear();bestValue=value;}
                if(value==bestValue)choices.Add(i);
            }
            return choices.Count==0?-1:choices[UnityEngine.Random.Range(0,choices.Count)];
        }
        private void TickNestXO()
        {
            if(!xoBotPending||Time.unscaledTime<xoBotAt)return;
            xoBotPending=false;int cell=XoChoose();if(cell>=0)XoMove(cell,2);redraw=true;
        }
        private void DrawXoShapeBurst(Vector2 center,string glyph,float t)
        {
            if(reducedEffects)return;
            const int count=12;
            float travel=Ease(t),fade=(1-t)*(1-t);
            for(int j=0;j<count;j++)
            {
                float angle=j*Mathf.PI*2/count-Mathf.PI*.5f;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float reach=(29+40*travel)*(.82f+.18f*(j%3));
                Vector2 pos=center+dir*reach+Vector2.down*(-14*t*t);
                float size=(24+4*(j%3))*(1-.65f*t);
                Color tint=Colors[j%4];tint.a=fade*.9f;
                float tilt=j*31+(j%2==0?1:-1)*t*100;
                Label(Around(pos,size*1.5f),glyph,TextStyle(Mathf.Max(8,Mathf.RoundToInt(size)),tint,FontWeight.Regular),1,true);
                var tr=texts[textCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);
                tr.anchoredPosition=new Vector2(pos.x,-VisualY(pos.y));
                tr.localRotation=Quaternion.Euler(0,0,tilt);
            }
        }
        private void DrawNestXO()
        {
            Color pink=new Color32(255,112,161,255),blue=new Color32(63,206,244,255),gold=new Color32(255,209,75,255);
            DrawWordmark(new Vector2(180,78),.90f,1,xo:true);
            Label(new Rect(15,133,330,24),T("Endless tic-tac-toe","Бесконечные крестики-нолики"),heading);
            Card(new Rect(36,174,140,61),Surface);Card(new Rect(184,174,140,61),Surface);
            Label(new Rect(36,178,140,20),T("YOU","ТЫ"),TextStyle(12,Accent,true));
            Label(new Rect(36,198,140,31),Number(xoWins),TextStyle(26,Ink,true));
            Label(new Rect(184,178,140,20),T("BOT","БОТ"),TextStyle(12,pink,true));
            Label(new Rect(184,198,140,31),Number(xoLosses),TextStyle(26,Ink,true));
            string status=xoWinner==1?T("You win!","Ты победил!"):xoWinner==2?T("Bot wins!","Бот победил!"):xoBotPending?T("Bot is thinking...","Бот думает..."):T("Your turn","Твой ход");
            Label(new Rect(15,244,330,30),status,TextStyle(21,xoWinner==2?pink:Accent,true));
            Rounded(new Rect(36,285,288,288),Surface,.85f,Relief.Recessed);
            for(int i=0;i<9;i++)
            {
                var r=new Rect(45+(i%3)*92,294+(i/3)*92,86,86);
                Rounded(r,ButtonColor,.85f,Relief.Raised);
                int mark=xoBoard[i];
                if(mark!=0)
                {
                    Color tint=mark==1?blue:pink;
                    var order=mark==1?xoPlayer:xoBot;
                    bool oldest=xoWinner==0&&order.Count==3&&order[0]==i;
                    float opacity=oldest ? .55f:1f;
                    Label(new Rect(r.x,r.y-1,r.width,r.height),mark==1?"X":"O",TextStyle(57,new Color(.20f,.10f,.10f,.8f),FontWeight.Black),opacity);
                    Label(new Rect(r.x,r.y-5,r.width,r.height),mark==1?"X":"O",TextStyle(57,tint,FontWeight.Black),opacity);
                }
                if(Action(r,"",silent:true,invisible:true)&&mark==0&&!xoBotPending&&xoWinner==0)
                {
                    XoMove(i,1);Play(placeClip);
                    if(xoWinner==0){xoBotPending=true;xoBotAt=Time.unscaledTime+.32f;}
                    // Stop drawing after a state change; the following frame refreshes all cells.
                    return;
                }
            }
            for(int side=0;side<2;side++)
            {
                int cell=xoDestroyed[side];float age=Time.unscaledTime-xoDestroyedAt[side];
                if(cell<0||age>=XoBurstDuration||reducedEffects)continue;
                float t=Mathf.Clamp01(age/XoBurstDuration),p=Ease(t);
                Vector2 center=new Vector2(88+(cell%3)*92,337+(cell/3)*92);
                Color tint=side==0?blue:pink;
                Color halo=tint;halo.a=.25f*(1-t);
                Fill(Around(center,55+75*p),halo,glow);
                if(age<.18f)
                {
                    float q=age/.18f;
                    Label(Around(center,86*(1-Ease(q))),side==0?"X":"O",TextStyle(Mathf.Max(1,Mathf.RoundToInt(57*(1-Ease(q)))),tint,FontWeight.Black),1-q);
                }
                DrawFxRing(center,18+48*p,tint,.8f*(1-t),20);
                DrawXoShapeBurst(center,side==0?"X":"O",t);
            }
            Label(new Rect(18,575,324,20),T("Your oldest mark breaks before the fourth.","Четвёртый знак разрушает самый старый."),TextStyle(11,Muted));
            if(Action(new Rect(36,603,140,42),xoWinner==0?T("Restart","Заново"):T("Next round","Ещё раунд"),true,null,15)){if(xoWinner==0)NewRequest();else ResetNestXO();}
            if(Action(new Rect(184,603,140,42),T("Back","Назад"),false,null,15))Navigate(Page.OtherGames);
        }

    }
}
