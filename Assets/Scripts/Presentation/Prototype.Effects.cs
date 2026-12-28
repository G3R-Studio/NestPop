using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private void DrawPiece(Piece p,Rect r,float alpha=1,bool trayShadow=false)
        {
            if(p==null)return;
            float side=Mathf.Min(r.width,r.height)*0.98f;
            // Center the visible outer silhouette, not the transparent texture.
            // Offset the entire stack together so all nested layers retain their common origin.
            float outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:
                p.Shape==Shape.Star?outer*(1f-Mathf.Cos(Mathf.PI/5f))*.5f:0f;
            var rect=new Rect(r.center.x-side/2,r.center.y-side/2+offset*side/2f,side,side);
            if(trayShadow&&!reducedEffects&&glow!=null)
            {
                float width=side*outer*.88f;
                Fill(new Rect(r.center.x-width*.5f,r.center.y+side*outer*.39f,width,width*.25f),new Color(.06f,.04f,.12f,.46f*alpha),glow);
            }
            for(int n=p.Outer;n>=p.Inner;n--)
            {
                var shadow=rect;shadow.x+=trayShadow?2f:0f;shadow.y+=trayShadow?4f:2.5f;
                Fill(shadow,new Color(.10f,.15f,.25f,.25f*alpha),sprites[(int)p.Shape,n]);
                if(!reducedEffects){shadow.y+=1.5f;Fill(shadow,new Color(.10f,.15f,.25f,.12f*alpha),sprites[(int)p.Shape,n]);}
            }
            for(int n=p.Outer;n>=p.Inner;n--)
                Fill(rect,new Color(1,1,1,alpha),sprites[(int)p.Shape,n]);
        }
        private static float Ease(float t){t=Mathf.Clamp01(t);return 1-Mathf.Pow(1-t,3);}
        private static float Bounce(float t)
        {
            t=Mathf.Clamp01(t);float v=t-1;return 1+2.25f*v*v*v+1.25f*v*v;
        }
        private bool ReturningNow()=>returning!=null && Time.unscaledTime-returnTime<ReturnDuration;
        private void BeginReturn()
        {
            returning=Held();returnSlot=source;returnStart=pointer;returnTime=Time.unscaledTime;
            if(returning!=null)Play(returnClip);
        }
        private bool ReturningAt(int slot)=>ReturningNow()&&returnSlot==slot;
        private void DrawReturn()
        {
            if(!ReturningNow()){returning=null;return;}
            float t=Mathf.Clamp01((Time.unscaledTime-returnTime)/ReturnDuration);
            var target=TrayRect(returnSlot).center;
            DrawPiece(returning,Around(Vector2.Lerp(returnStart,target,Ease(t)),Mathf.Lerp(BoardCell*1.40f,77,Ease(t))));
        }
        private void ResetFeel()
        {
            returning=null;returnSlot=-1;grabTime=returnTime=scoreTime=comboCelebrateAt=-10;scoreAward=0;scoreClear=false;recordCelebrateAt=-10;
            scoreFrom=scoreTo=game==null?0:game.Score;
        }
        private long DisplayedScore()
        {
            if(game==null)return 0;
            if(scoreTo!=game.Score||Time.unscaledTime-scoreTime>=.65f)return game.Score;
            double t=Ease((Time.unscaledTime-scoreTime)/.65f);
            return scoreFrom+(long)((scoreTo-scoreFrom)*t);
        }
        private void DrawScoreFeedback(float now)
        {
            float age=now-scoreTime;
            float t=Mathf.Clamp01(age/.65f);
            float strength=reducedEffects?0:scoreClear?.22f:.10f;
            float pulse=1+strength*Mathf.Sin(Mathf.PI*t)*(1-.35f*t);
            bool rainbow=!reducedEffects&&mode==Mode.Classic&&!InLesson&&recordCelebrated&&game.Score>0;
            Color tint=rainbow?Color.white:Color.Lerp(Ink,themeCurrent.accent,.65f*Mathf.Sin(Mathf.PI*t));
            if(!reducedEffects&&age<.65f&&scoreAward>0)
            {
                Color halo=themeCurrent.accent;halo.a=.16f*Mathf.Sin(Mathf.PI*t);
                Fill(new Rect(72,70,216,83),halo,glow);
            }
            // Match the wordmark extrusion while keeping the score aligned and readable.
            string digits=Number(DisplayedScore());
            int size=Mathf.RoundToInt(52*pulse);
            var face=new Rect(14,77,332,73);
            for(int step=8;step>=1;step--)
            {
                float depth=step*.5f;
                var side=face;side.y+=depth*.65f;
                float light=1f-depth*.095f;
                Color shade=Color.Lerp(tint,themeCurrent.accent,depth*.055f)*light;shade.a=1;
                if(!SdfLabel(side,digits,TextStyle(size,shade,FontWeight.Black),rainbow:rainbow,brightness:light,preciseSize:52*pulse))Label(side,digits,TextStyle(size,shade,FontWeight.Black),rainbow:rainbow,rainbowDepth:light);
            }
            if(!SdfLabel(face,digits,TextStyle(size,tint,FontWeight.Black),rainbow:rainbow,preciseSize:52*pulse))Label(face,digits,TextStyle(size,tint,FontWeight.Black),rainbow:rainbow);
            if(age>=0&&age<1.05f&&scoreAward>0)
            {
                float p=Mathf.Clamp01(age/1.05f);
                float opacity=1-Ease(Mathf.Clamp01((p-.45f)/.55f));
                AnimatedLabel(new Rect(225,65-18*Ease(p),120,30),"+"+Number(scoreAward),TextStyle(scoreClear?23:18,themeCurrent.accent,true),opacity);
            }
        }
        private static Rect Around(Vector2 center,float size)
        {return new Rect(center.x-size/2,center.y-size/2,size,size);}
        private void DrawMotion(Rect r)
        {
            float age=Time.unscaledTime-moveTime;
            if(age<MoveDuration)
            {
                float t=Mathf.Clamp01(age/MoveDuration),travel=Ease(t);
                DrawPiece(destinationBefore,r);
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,travel),BoardCell*Mathf.Lerp(1.40f,1f,travel)));
                return;
            }
            float elapsed=age-MoveDuration;
            if(completed==null)
            {
                if(elapsed<PlacementSettleDuration && moving!=null)
                {
                    float t=Mathf.Clamp01(elapsed/PlacementSettleDuration);
                    float envelope=(1-t)*(1-t);
                    float spring=reducedEffects?0f:(gain>0?.23f:.13f)*Mathf.Sin(t*Mathf.PI*3f)*envelope;
                    DrawPiece(game.Board(moveTarget),Around(r.center,BoardCell*(1+spring)));
                }
                if(!reducedEffects&&elapsed<.32f&&moving!=null)
                {
                    float q=Mathf.Clamp01(elapsed/.32f);
                    DrawFxFragments(r.center,Colors[moving.Outer],q,8,24,3,false);
                }
                if(gain>0&&elapsed<.55f)
                {
                    float progress=Mathf.Clamp01(elapsed/.55f);
                    Color ring=themeCurrent.accent;ring.a=.20f*(1-progress);
                    if(!reducedEffects)Fill(Around(r.center,BoardCell*(.8f+.65f*Ease(progress))),ring,glow);
                    AnimatedLabel(new Rect(r.x-12,r.y+10-30*Ease(progress),r.width+24,36),"+"+gain,TextStyle(20,themeCurrent.accent,true),1-progress);
                }
                return;
            }
            if(age>=ClearDuration)return;
            float burst=Mathf.Clamp01(elapsed/.55f);
            if(elapsed<.18f)
            {
                float t=elapsed/.18f;
                DrawPiece(completed,Around(r.center,BoardCell*(1+.10f*Mathf.Sin(t*Mathf.PI))*(1-Ease(t))),1-t*.35f);
            }
            float p=Ease(burst);
            if(!reducedEffects&&elapsed<.16f)
            {
                Color flash=Color.white;flash.a=.48f*(1-Mathf.Clamp01(elapsed/.16f));
                Fill(Around(r.center,BoardCell*1.35f),flash,glow);
            }
            float power=1+Mathf.Min(5,Mathf.Max(0,clearCombo-1))*.13f;
            Color halo=new Color(1f,.86f,.49f);halo.a=.12f*(1-burst);
            if(!reducedEffects)Fill(Around(r.center,(65+65*p)*power),halo,glow);
            DrawFxRing(r.center,(18+48*p)*power,new Color(1f,.86f,.49f),.95f*(1-burst),32);
            DrawShapeBurst(completed.Shape,r.center,burst,power);
            DrawFxFragments(r.center,Colors[completed.Outer],burst,clearCombo>=5?16+Mathf.Min(clearCombo,15):14,78*power,5,clearCombo>=5);
            AnimatedLabel(new Rect(r.x-12,r.y+20-34*p,r.width+24,40),"+"+gain,TextStyle(Mathf.RoundToInt(23+4*Mathf.Sin(Mathf.PI*Mathf.Clamp01(burst/.35f))),new Color(1f,.88f,.55f),true),1-burst);
        }
        private void DrawShapeBurst(Shape shape,Vector2 center,float t,float power)
        {
            if(reducedEffects||t>=1f)return;
            int count=shape==Shape.Circle?12:shape==Shape.Triangle?9:shape==Shape.Star?10:shape==Shape.Cross?12:8;
            float travel=Ease(t),fade=(1-t)*(1-t);
            for(int j=0;j<count;j++)
            {
                float angle=j*Mathf.PI*2/count-Mathf.PI*.5f;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float reach=(29+40*travel)*power*(.82f+.18f*(j%3));
                Vector2 pos=center+dir*reach+Vector2.down*(-14*t*t);
                Color tint=Color.white;tint.a=fade*.9f;
                float size=(14+3*(j%3))*(1-.65f*t);
                FillParticle(pos,size,tint,sprites[(int)shape,j%4],j*31+(j%2==0?1:-1)*t*100);
            }
        }
        // All effects use the existing pooled UI graphics; no per-frame particle objects.
        private void DrawFxRing(Vector2 center,float radius,Color color,float alpha,int count)
        {
            if(reducedEffects||alpha<=0f)return;
            color.a=Mathf.Clamp01(alpha);
            for(int j=0;j<count;j++)
            {
                if(j%3==0)continue;
                float a=j*Mathf.PI*2/count+.18f*Mathf.Sin(j*7.31f);
                float distance=radius*(.68f+.32f*Mathf.Sin(j*13.7f+2f));
                Vector2 pos=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*distance;
                Color spark=color;spark.a*=.45f+.55f*(j%5)/4f;
                Rounded(Around(pos,2f+(j%4)*.65f),spark);
            }
        }
        private void DrawFxFragments(Vector2 center,Color color,float t,int count,float reach,float size,bool rainbow)
        {
            if(reducedEffects||t>=1f)return;
            float p=Ease(t),fade=(1-t)*(1-t)*.95f;
            float fragmentSize=Mathf.Max(1,size*(1-.48f*t));
            for(int j=0;j<count;j++)
            {
                float angle=j*2.399963f+.65f*Mathf.Sin(j*12.9898f),dist=reach*(.18f+.82f*(.5f+.5f*Mathf.Sin(j*78.233f+1.7f)))*p;
                Vector2 pos=center+new Vector2(Mathf.Cos(angle)*dist,Mathf.Sin(angle)*dist+12*t*t);
                Color tint=Color.Lerp(rainbow?Colors[j%4]:color,Color.white,j%3==0?.78f:.35f);tint.a=fade;
                float spark=fragmentSize*(.85f+.25f*(j%4));
                FillParticle(pos,spark,tint,Texture2D.whiteTexture,j*37+t*150);
                if(size>=5&&j%3==0)
                {
                    Color trail=tint;trail.a*=.30f;
                    Vector2 back=pos-new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*spark*1.6f;
                    FillParticle(back,spark*.65f,trail,glow,0);
                    Color shine=Color.Lerp(tint,Color.white,.65f);shine.a=fade;
                    FillParticle(pos,spark*.48f,shine,Texture2D.whiteTexture,45);
                    if(t<.48f)
                    {
                        shine.a*=1-t/.48f;
                        float ray=spark*1.35f;
                        Fill(new Rect(pos.x-ray*.5f,pos.y-.65f,ray,1.3f),shine,Texture2D.whiteTexture);
                        Fill(new Rect(pos.x-.65f,pos.y-ray*.5f,1.3f,ray),shine,Texture2D.whiteTexture);
                    }
                }
            }
        }
        private void DrawRecordFeedback(float now)
        {
            float age=now-recordCelebrateAt;if(age<0||age>=1.15f)return;
            float t=age/1.15f,fade=1-Ease(Mathf.Clamp01((t-.58f)/.42f));
            Color gold=new Color32(255,215,95,255);
            Color halo=gold;halo.a=.32f*fade;
            Fill(Around(new Vector2(72,20),76),halo,glow);
            if(trophyIcon!=null)AccentIcon(Around(new Vector2(72,24),23+9*Mathf.Sin(Mathf.PI*t)),trophyIcon,fade);
            DrawFxFragments(new Vector2(180,61),gold,t,24,110,5,true);
            AnimatedLabel(new Rect(95,48,170,26),T("New best!","Новый рекорд!"),TextStyle(15,gold,FontWeight.Black),fade);
        }
    }
}
