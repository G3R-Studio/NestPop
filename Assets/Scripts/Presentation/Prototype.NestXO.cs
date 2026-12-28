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
        private readonly NestXOController xo=new NestXOController();
        private int[] xoBoard=>xo.xoBoard;
        private int xoWins=>xo.xoWins;
        private int xoLosses=>xo.xoLosses;
        private int xoWinner=>xo.xoWinner;
        private List<int> xoPlayer=>xo.xoPlayer;
        private List<int> xoBot=>xo.xoBot;
        private int[] xoDestroyed=>xo.xoDestroyed;
        private float[] xoDestroyedAt=>xo.xoDestroyedAt;
        private const float XoBurstDuration=NestXOController.XoBurstDuration;
        private bool xoBotPending {get=>xo.xoBotPending;set=>xo.xoBotPending=value;}
        private float xoBotDelay {get=>xo.xoBotDelay;set=>xo.xoBotDelay=value;}
        private void ResetNestXO(){xo.ResetNestXO();redraw=true;}
        private void XoMove(int cell,int side){xo.XoMove(cell,side,Time.unscaledTime,()=>Play(clearClip));redraw=true;}
        private void TickNestXO(){if(xo.TickNestXO(Time.unscaledDeltaTime,Time.unscaledTime,()=>Play(clearClip)))redraw=true;}
        private void DrawXoShapeBurst(Vector2 center,string glyph,float t)
        {
            if(reducedEffects)return;
            const int count=12;
            float travel=Ease(t),fade=(1-t)*(1-t);
            for(int j=0;j<count;j++)
            {
                float angle=j*Mathf.PI*2/count-Mathf.PI*.5f+.28f*Mathf.Sin(j*7.31f);
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float reach=(29+40*travel)*(.48f+.52f*(.5f+.5f*Mathf.Sin(j*13.7f)));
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
            Label(new Rect(15,133,330,24),T("Endless tic-tac-toe","Бесконечные крестики-нолики"),TextStyle(17,Ink,true));
            Card(new Rect(36,174,140,61),Surface);Card(new Rect(184,174,140,61),Surface);
            Label(new Rect(36,178,140,20),T("YOU","ТЫ"),TextStyle(12,Accent,true));
            Label(new Rect(36,198,140,31),Number(xoWins),TextStyle(26,Ink,true));
            Label(new Rect(184,178,140,20),T("BOT","БОТ"),TextStyle(12,pink,true));
            Label(new Rect(184,198,140,31),Number(xoLosses),TextStyle(26,Ink,true));
            string status=xoWinner==1?T("You win!","Ты победил!"):xoWinner==2?T("Bot wins!","Бот победил!"):xoBotPending?T("Bot is thinking...","Бот думает..."):T("Your turn","Твой ход");
            Label(new Rect(15,244,330,30),status,TextStyle(21,xoWinner==2?pink:Accent,true));
            Rounded(new Rect(35,288,290,288),new Color(.06f,.04f,.12f,.25f),1f);
            Rounded(new Rect(36,285,288,288),Color.Lerp(Surface,Color.white,.28f),1f);
            Rounded(new Rect(39,288,282,282),Color.Lerp(Surface,Color.black,.12f),1f,Relief.Recessed);
            for(int i=0;i<9;i++)
            {
                var r=new Rect(45+(i%3)*92,294+(i/3)*92,86,86);
                Fill(r,Color.Lerp(ButtonColor,Surface,.24f),recessedTexture);
                int mark=xoBoard[i];
                if(mark!=0)
                {
                    Color tint=mark==1?blue:pink;
                    var order=mark==1?xoPlayer:xoBot;
                    bool oldest=xoWinner==0&&order.Count==3&&order[0]==i;
                    float opacity=oldest ? .55f:1f;
                    Label(new Rect(r.x,r.y-1,r.width,r.height),mark==1?"X":"O",TextStyle(57,Color.Lerp(tint,Color.black,.62f),FontWeight.Black),opacity);
                    Label(new Rect(r.x,r.y-5,r.width,r.height),mark==1?"X":"O",TextStyle(57,tint,FontWeight.Black),opacity);
                }
                if(Action(r,"",silent:true,invisible:true)&&mark==0&&!xoBotPending&&xoWinner==0)
                {
                    XoMove(i,1);Play(placeClip);
                    if(xoWinner==0){xoBotPending=true;xoBotDelay=.32f;}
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
            if(Action(new Rect(36,603,140,42),xoWinner==0?T("Restart","Заново"):T("Next round","Ещё раунд"),true,null,15)){if(xoWinner==0)NewRequest();else ResetNestXO();}
            if(Action(new Rect(184,603,140,42),T("Back","Назад"),false,null,15))Navigate(Page.OtherGames);
        }

    }
}
