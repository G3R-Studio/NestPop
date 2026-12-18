using System;
using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private OtherGames.OrbitState orbit;
        private OtherGames.LayerState layer;
        private int orbitDrag=-1, orbitSwipe=-1, orbitHover=-1;
        private Vector2 orbitStart, orbitPointer;
        private bool orbitMoved;
        private float orbitFeedbackUntil;
        private int orbitPick=-1, orbitRing=0, layerPick=-1, layerRotation=0;
        private const string OrbitKey="nestpop.orbit.v1", LayerKey="nestpop.layer.v1";
        private static readonly Color[] OrbitColors={new Color32(99,224,190,255),new Color32(255,195,91,255),new Color32(180,151,248,255),new Color32(245,135,174,255)};
        private static readonly Color[] LayerColors={new Color32(241,100,103,255),new Color32(250,211,91,255),new Color32(100,166,245,255)};
        private static readonly string[] OrbitSymbols={"●","▲","■","◆"};
        private static readonly string[] LayerSymbols={"●","▲","■"};
        private void OpenOrbit()
        {
            if(orbit==null){try{orbit=JsonUtility.FromJson<OtherGames.OrbitState>(PlayerPrefs.GetString(OrbitKey,""));}catch(ArgumentException){}}
            if(orbit==null||!orbit.Valid())orbit=OtherGames.OrbitState.New(NewSessionSeed());
            orbitPick=-1;orbitRing=0;ResetOrbitGesture();orbitFeedbackUntil=0;SaveOrbit();Navigate(Page.OrbitPop);
        }
        private void OpenLayer()
        {
            if(layer==null){try{layer=JsonUtility.FromJson<OtherGames.LayerState>(PlayerPrefs.GetString(LayerKey,""));}catch(ArgumentException){}}
            if(layer==null||!layer.Valid())layer=OtherGames.LayerState.New(NewSessionSeed());
            layerPick=-1;layerRotation=0;Navigate(Page.LayerPop);
        }
        private void SaveOrbit()
        {
            PlayerPrefs.SetString(OrbitKey,JsonUtility.ToJson(orbit));PlayerPrefs.SetInt(OrbitKey+".best",Mathf.Max(orbit.score,PlayerPrefs.GetInt(OrbitKey+".best",0)));PlayerPrefs.Save();redraw=true;
        }
        private void SaveLayer()
        {
            PlayerPrefs.SetString(LayerKey,JsonUtility.ToJson(layer));PlayerPrefs.SetInt(LayerKey+".best",Mathf.Max(layer.score,PlayerPrefs.GetInt(LayerKey+".best",0)));PlayerPrefs.Save();redraw=true;
        }
        private void DrawOtherGames()
        {
            if(page==Page.OtherGames)
            {
                DrawWordmark(new Vector2(180,64),.72f,1);
                Label(new Rect(0,116,360,45),T("Other games","Другие игры"),menuTitle);
                Card(new Rect(24,181,312,169),Surface);
                Label(new Rect(36,192,288,40),"OrbitPop",heading);
                Label(new Rect(36,237,288,43),T("Rotate rings. Align colors.","Вращай кольца. Совмещай цвета."),caption);
                if(Action(new Rect(42,290,276,44),T("Play","Играть"),true)){OpenOrbit();return;}
                Card(new Rect(24,367,312,169),Surface);
                Label(new Rect(36,378,288,40),"LayerPop",heading);
                Label(new Rect(36,423,288,43),T("Mix layers. Match targets.","Смешивай слои. Собирай цвета."),caption);
                if(Action(new Rect(42,476,276,44),T("Play","Играть"),true)){OpenLayer();return;}
                if(BackButton())Navigate(Page.Home);
                return;
            }
            if(page==Page.OrbitPop)DrawOrbit();else DrawLayer();
        }
        private void OtherHeader(string name,int score,string key)
        {
            Label(new Rect(12,12,336,38),name,menuTitle);
            Label(new Rect(12,54,336,30),T("Score ","Счёт ")+score+"   ·   "+T("Best ","Рекорд ")+Mathf.Max(score,PlayerPrefs.GetInt(key+".best",0)),heading);
        }
        private static Vector2 OrbitCenter(int cell)
        {
            float radius=50+(cell/8)*46, angle=(cell%8)*Mathf.PI/4-Mathf.PI/2;
            return new Vector2(180+radius*Mathf.Cos(angle),270+radius*Mathf.Sin(angle));
        }
        private static Rect OrbitTrayRect(int slot)=>new Rect(65+slot*80,502,70,48);
        private int OrbitHit(Vector2 p)
        {
            for(int i=0;i<24;i++)if(Around(OrbitCenter(i),40).Contains(p))return i;
            return -1;
        }
        private void ResetOrbitGesture(){orbitDrag=orbitSwipe=orbitHover=-1;orbitMoved=false;activeFinger=-1;}
        private void OrbitMoveFeedback()
        {
            orbitFeedbackUntil=Time.unscaledTime+1.5f;
            Play(orbit.lastWaves>0?clearClip:placeClip);
            SaveOrbit();
        }
        private void TickOrbit()
        {
            if(orbit==null)return;
            if(orbitFeedbackUntil>0&&Time.unscaledTime>=orbitFeedbackUntil){orbitFeedbackUntil=0;redraw=true;}
            if(orbit.Over)return;
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(orbitDrag>=0||orbitSwipe>=0){ResetOrbitGesture();redraw=true;}return;}
            Vector2 pos=Logical(screen);
            if(down)
            {
                ResetOrbitGesture();orbitStart=pos;
                for(int i=0;i<3;i++)if(orbit.tray[i]>=0&&OrbitTrayRect(i).Contains(pos)){orbitDrag=i;break;}
                if(orbitDrag<0){int cell=OrbitHit(pos);if(cell>=0)orbitSwipe=cell/8;}
                if(orbitDrag>=0||orbitSwipe>=0)activeFinger=touch?Input.GetTouch(0).fingerId:-1;
            }
            if(orbitDrag<0&&orbitSwipe<0)return;
            if(Vector2.Distance(pos,orbitStart)>12)orbitMoved=true;
            if(orbitMoved)
            {
                orbitPointer=pos;orbitHover=OrbitHit(pos);redraw=true;
            }
            if(up)
            {
                if(orbitMoved)
                {
                    clickedButton=-1;
                    if(orbitDrag>=0&&orbit.Place(orbitDrag,orbitHover)){orbitPick=-1;OrbitMoveFeedback();}
                    else if(orbitSwipe>=0)
                    {
                        Vector2 a=orbitStart-new Vector2(180,270),b=pos-new Vector2(180,270);
                        float delta=Mathf.DeltaAngle(Mathf.Atan2(a.y,a.x)*Mathf.Rad2Deg,Mathf.Atan2(b.y,b.x)*Mathf.Rad2Deg);
                        if(b.magnitude>25&&Mathf.Abs(delta)>=22.5f&&orbit.Rotate(orbitSwipe,delta>0?1:-1)){orbitRing=orbitSwipe;OrbitMoveFeedback();}
                    }
                }
                ResetOrbitGesture();redraw=true;
            }
            else if(!held){ResetOrbitGesture();redraw=true;}
        }
        private void DrawOrbit()
        {
            OtherHeader("OrbitPop",orbit.score,OrbitKey);
            Label(new Rect(12,88,336,28),T("Charges: ","Заряды: ")+orbit.charges+"/5",caption);
            int preview=orbitDrag>=0&&orbitMoved?orbit.PreviewPlace(orbitDrag,orbitHover):0;
            for(int r=2;r>=0;r--)
            {
                float radius=50+r*46;
                for(int a=0;a<8;a++)
                {
                    float angle=a*Mathf.PI/4-Mathf.PI/2;
                    Vector2 center=new Vector2(180+radius*Mathf.Cos(angle),270+radius*Mathf.Sin(angle));
                    int cell=r*8+a,c=orbit.board[cell];
                    if((preview&(1<<a))!=0)Rounded(Around(center,44),Accent,.85f);
                    if(orbitDrag>=0&&orbitMoved&&cell==orbitHover&&orbit.CanPlace(orbitDrag,cell))Rounded(Around(center,43),OrbitColors[orbit.tray[orbitDrag]],.85f);
                    if(Action(Around(center,36),c<0?"·":OrbitSymbols[c],false,c<0?(r==orbitRing?Accent:ButtonColor):OrbitColors[c],18))
                    {
                        if(orbitPick>=0&&orbit.Place(orbitPick,cell)){orbitPick=-1;OrbitMoveFeedback();return;}
                        orbitRing=r;redraw=true;
                    }
                }
            }
            Label(new Rect(10,422,340,24),orbitFeedbackUntil>0&&orbit.lastWaves>0?T("Cleared: ","Очищено: ")+orbit.lastCleared+T(" · Waves: "," · Волны: ")+orbit.lastWaves:T("Swipe a ring or use arrows","Свайп по кольцу или стрелки"),caption);
            if(Action(new Rect(20,450,72,38),"↶")&&orbit.Rotate(orbitRing,-1)){OrbitMoveFeedback();return;}
            for(int r=0;r<3;r++)if(Action(new Rect(100+r*54,450,50,38),(r+1).ToString(),orbitRing==r)){orbitRing=r;redraw=true;}
            if(Action(new Rect(268,450,72,38),"↷")&&orbit.Rotate(orbitRing,1)){OrbitMoveFeedback();return;}
            for(int i=0;i<3;i++)
            {
                int c=orbit.tray[i];
                if(c>=0&&Action(new Rect(65+i*80,502,70,48),OrbitSymbols[c],orbitPick==i,OrbitColors[c],24)){orbitPick=i;redraw=true;}
            }
            Label(new Rect(12,556,336,25),orbit.Over?T("Game over","Игра окончена"):T("Drag or tap a token","Перетащи или выбери жетон"),caption);
            if(orbitDrag>=0&&orbitMoved&&orbit.tray[orbitDrag]>=0){Rounded(Around(orbitPointer,34),OrbitColors[orbit.tray[orbitDrag]],.85f);Label(Around(orbitPointer,34),OrbitSymbols[orbit.tray[orbitDrag]],heading);}
            if(orbit.Over&&Action(new Rect(42,583,276,34),T("Play again","Играть снова"),true)){orbit=OtherGames.OrbitState.New(NewSessionSeed());orbitPick=-1;SaveOrbit();return;}
            if(Action(new Rect(42,orbit.Over?622:600,276,35),T("Other games","Другие игры")))Navigate(Page.OtherGames);
        }
        private string TargetSymbols(int mask)
        {
            string s="";for(int i=0;i<3;i++)if((mask&(1<<i))!=0)s+=LayerSymbols[i];return s;
        }
        private Color MixColor(int mask)
        {
            if(mask==3)return new Color32(247,157,83,255);
            if(mask==6)return new Color32(112,210,145,255);
            return new Color32(183,139,230,255);
        }
        private void DrawLayer()
        {
            OtherHeader("LayerPop",layer.score,LayerKey);
            Label(new Rect(12,88,336,28),T("Blocked: ","Блокировки: ")+layer.BlockedCount,caption);
            for(int i=0;i<16;i++)
            {
                Rect rect=new Rect(32+(i%4)*75,132+(i/4)*75,71,71);
                int mask=layer.board[i],target=layer.targets[i];
                Color face=mask<0?new Color32(76,65,75,255):mask==0?ButtonColor:LayerColors[mask==1?0:mask==2?1:2];
                Rounded(rect,MixColor(target),.85f);
                Rect inner=new Rect(rect.x+4,rect.y+4,rect.width-8,rect.height-8);
                bool hit=Action(inner,mask<0?"×":mask==0?"":TargetSymbols(mask),false,face,22);
                Label(new Rect(rect.x,rect.y+44,rect.width,20),TargetSymbols(target),TextStyle(12,Ink,true));
                if(hit&&layerPick>=0&&layer.Place(layerPick,i%4,i/4,layerRotation)){layerPick=-1;layerRotation=0;SaveLayer();return;}
            }
            for(int i=0;i<3;i++)
            {
                if(layer.trayColors[i]<0)continue;
                int color=layer.trayColors[i],rotation=layerPick==i?layerRotation:0;
                Rect tile=new Rect(30+i*103,447,94,83);
                if(Action(tile,"",layerPick==i,ButtonColor)){layerPick=i;layerRotation=0;redraw=true;}
                var cells=OtherGames.LayerState.Shape(layer.trayShapes[i],rotation);
                foreach(var c in cells)
                {
                    Rect p=new Rect(tile.x+16+c.x*21,tile.y+10+c.y*21,19,19);
                    Rounded(p,LayerColors[color],.7f);
                    Label(p,LayerSymbols[color],TextStyle(11,Ink,true));
                }
            }
            if(Action(new Rect(42,537,276,36),T("Rotate selected piece","Повернуть фигуру"))&&layerPick>=0){layerRotation=(layerRotation+1)%4;redraw=true;}
            Label(new Rect(12,578,336,23),layer.Over?T("Game over","Игра окончена"):T("Select piece, then anchor cell","Выбери фигуру и клетку"),caption);
            if(layer.Over&&Action(new Rect(42,600,276,25),T("Play again","Играть снова"),true)){layer=OtherGames.LayerState.New(NewSessionSeed());layerPick=-1;layerRotation=0;SaveLayer();return;}
            if(Action(new Rect(42,layer.Over?630:609,276,27),T("Other games","Другие игры")))Navigate(Page.OtherGames);
        }
    }
}
