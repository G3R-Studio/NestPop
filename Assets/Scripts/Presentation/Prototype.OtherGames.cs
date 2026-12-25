#if UNITY_EDITOR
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
        private float orbitFeedbackUntil, orbitAnimationAt=-10;
        private int orbitAnimationRing=-1, orbitAnimationDirection, orbitScoreGain;
        private int[] orbitBefore;
        private Texture2D orbitDisc;
        private bool orbitHelp;
        private static readonly Color OrbitBg=new Color32(18,27,45,255), OrbitPanel=new Color32(32,45,66,255), OrbitMuted=new Color32(164,181,207,255), OrbitMint=new Color32(121,229,196,255), OrbitWhite=new Color32(242,247,255,255);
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
            orbitPick=-1;orbitRing=0;ResetOrbitGesture();orbitFeedbackUntil=0;orbitAnimationAt=-10;orbitHelp=PlayerPrefs.GetInt("nestpop.orbit.help",0)==0;SaveOrbit();Navigate(Page.OrbitPop);
        }
        private void OpenLayer()
        {
            if(layer==null){try{layer=JsonUtility.FromJson<OtherGames.LayerState>(PlayerPrefs.GetString(LayerKey,""));}catch(ArgumentException){}}
            if(layer==null||!layer.Valid())layer=OtherGames.LayerState.New(NewSessionSeed());
            layerPick=-1;layerRotation=0;SaveLayer();Navigate(Page.LayerPop);
        }
        private void SaveOrbit()
        {
            if(orbit==null)return;
            PlayerPrefs.SetString(OrbitKey,JsonUtility.ToJson(orbit));PlayerPrefs.SetInt(OrbitKey+".best",Mathf.Max(orbit.score,PlayerPrefs.GetInt(OrbitKey+".best",0)));PlayerPrefs.Save();redraw=true;
        }
        private void SaveLayer()
        {
            if(layer==null)return;
            PlayerPrefs.SetString(LayerKey,JsonUtility.ToJson(layer));PlayerPrefs.SetInt(LayerKey+".best",Mathf.Max(layer.score,PlayerPrefs.GetInt(LayerKey+".best",0)));PlayerPrefs.Save();redraw=true;
        }
        private void ReleaseOtherGame(Page leaving)
        {
            if(leaving==Page.OrbitPop)
            {
                SaveOrbit();orbit=null;orbitBefore=null;orbitPick=-1;orbitRing=0;
                orbitAnimationAt=-10;orbitFeedbackUntil=0;orbitHelp=false;ResetOrbitGesture();
                if(orbitDisc!=null)
                {
                    foreach(var image in images)if(image!=null&&image.texture==orbitDisc)image.texture=null;
                    Destroy(orbitDisc);orbitDisc=null;
                }
            }
            else if(leaving==Page.LayerPop)
            {
                SaveLayer();layer=null;layerPick=-1;layerRotation=0;
            }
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
            float radius=44+(cell/8)*43, angle=(cell%8)*Mathf.PI/4-Mathf.PI/2;
            return new Vector2(180+radius*Mathf.Cos(angle),294+radius*Mathf.Sin(angle));
        }
        private static Rect OrbitTrayRect(int slot)=>new Rect(65+slot*80,516,70,48);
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
            if(orbit.Over||orbitHelp||OrbitAnimating())return;
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(orbitDrag>=0||orbitSwipe>=0){ResetOrbitGesture();redraw=true;}return;}
            Vector2 pos=Logical(screen)-new Vector2(0,extraHeight*.30f);
            if(down)
            {
                ResetOrbitGesture();orbitStart=pos;
                for(int i=0;i<3;i++)if(orbit.tray[i]>=0&&OrbitTrayRect(i).Contains(pos)){orbitDrag=i;break;}
                if(orbitDrag<0){float radius=Vector2.Distance(pos,new Vector2(180,294));int ring=Mathf.RoundToInt((radius-44)/43);if(ring>=0&&ring<3&&Mathf.Abs(radius-(44+ring*43))<=19)orbitSwipe=ring;}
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
                    if(orbitDrag>=0&&OrbitPlace(orbitDrag,orbitHover)){orbitPick=-1;}
                    else if(orbitSwipe>=0)
                    {
                        Vector2 a=orbitStart-new Vector2(180,294),b=pos-new Vector2(180,294);
                        float delta=Mathf.DeltaAngle(Mathf.Atan2(a.y,a.x)*Mathf.Rad2Deg,Mathf.Atan2(b.y,b.x)*Mathf.Rad2Deg);
                        if(b.magnitude>25&&Mathf.Abs(delta)>=22.5f&&OrbitRotate(orbitSwipe,delta>0?1:-1)){orbitRing=orbitSwipe;}
                    }
                }
                ResetOrbitGesture();redraw=true;
            }
            else if(!held){ResetOrbitGesture();redraw=true;}
        }
        private bool OrbitAnimating()=>!reducedEffects&&Time.unscaledTime-orbitAnimationAt<.28f;
        private bool OrbitPlace(int slot,int cell)
        {
            if(!orbit.CanPlace(slot,cell))return false;
            int old=orbit.score;if(orbitBefore==null)orbitBefore=new int[24];Array.Copy(orbit.board,orbitBefore,24);orbitBefore[cell]=orbit.tray[slot];
            if(!orbit.Place(slot,cell))return false;
            orbitAnimationRing=-1;orbitAnimationAt=Time.unscaledTime;orbitScoreGain=orbit.score-old;OrbitMoveFeedback();return true;
        }
        private bool OrbitRotate(int ring,int direction)
        {
            if(orbit.charges<=0)return false;
            int old=orbit.score;orbitBefore=(int[])orbit.board.Clone();
            if(!orbit.Rotate(ring,direction))return false;
            orbitAnimationRing=ring;orbitAnimationDirection=direction;orbitAnimationAt=Time.unscaledTime;orbitScoreGain=orbit.score-old;OrbitMoveFeedback();return true;
        }
        private static Texture2D OrbitCircleTexture()
        {
            const int n=256;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(n/2f,n/2f))/(n/2f);
                float alpha=Mathf.Clamp01((.99f-d)*n/2f);
                pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255));
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        private void OrbitDisk(Vector2 p,float size,Color color)
        {
            if(orbitDisc==null)orbitDisc=OrbitCircleTexture();
            Fill(Around(p,size),color,orbitDisc);
        }
        private void OrbitToken(Vector2 p,float size,int color,float alpha=1)
        {
            Color c=OrbitColors[color];c.a=alpha;
            OrbitDisk(p+new Vector2(0,2),size,new Color(.03f,.08f,.13f,.8f*alpha));
            OrbitDisk(p,size,c);
            OrbitDisk(p,size*.77f,Color.Lerp(c,new Color(1,1,1,alpha),.14f));
            Label(Around(p,size),OrbitSymbols[color],TextStyle(Mathf.RoundToInt(size*.47f),new Color(.10f,.19f,.25f,alpha),true));
        }
        private bool OrbitButton(Rect r,string text,bool selected=false,bool enabled=true)
        {
            Rounded(r,selected?OrbitMint:OrbitPanel,.75f);
            Label(r,text,TextStyle(15,enabled?(selected?OrbitBg:OrbitWhite):OrbitMuted,true));
            return Action(r,"",false,null,17,null,true,true)&&enabled;
        }
        private void OrbitRay(int sector,Color color)
        {
            float a=sector*Mathf.PI/4-Mathf.PI/2;
            Vector2 dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            Vector2 center=new Vector2(180,294)+dir*87;
            Fill(new Rect(center.x-45,center.y-1,90,2),color,Texture2D.whiteTexture);
            var tr=images[imageCursor-1].rectTransform;
            tr.pivot=new Vector2(.5f,.5f);tr.anchoredPosition=new Vector2(center.x,-VisualY(center.y));
            tr.localRotation=Quaternion.Euler(0,0,-a*Mathf.Rad2Deg);
        }
        private void DrawOrbit()
        {
            Label(new Rect(68,10,224,40),"OrbitPop",TextStyle(29,OrbitWhite,true));
            if(OrbitButton(new Rect(16,12,42,36),"‹")){Navigate(Page.OtherGames);return;}
            if(OrbitButton(new Rect(302,12,42,36),"?")){orbitHelp=true;ResetOrbitGesture();redraw=true;return;}
            Label(new Rect(18,57,150,22),T("SCORE","СЧЁТ"),TextStyle(12,OrbitMuted,true));
            Label(new Rect(192,57,150,22),T("BEST","РЕКОРД"),TextStyle(12,OrbitMuted,true));
            Label(new Rect(18,78,150,30),orbit.score.ToString(),TextStyle(25,OrbitWhite,true));
            Label(new Rect(192,78,150,30),Mathf.Max(orbit.score,PlayerPrefs.GetInt(OrbitKey+".best",0)).ToString(),TextStyle(25,OrbitWhite,true));
            for(int i=0;i<5;i++)OrbitDisk(new Vector2(140+i*20,119),12,i<orbit.charges?OrbitMint:OrbitPanel);
            Label(new Rect(12,129,336,20),T("Rotation charges: ","Заряды поворота: ")+orbit.charges+"/5",TextStyle(12,OrbitMuted,true));
            
            int selected=orbitSwipe>=0?orbitSwipe:orbitRing;
            for(int r=2;r>=0;r--)
            {
                float radius=44+r*43;
                OrbitDisk(new Vector2(180,294),(radius+18)*2,r==selected?new Color32(65,115,126,255):new Color32(49,65,88,255));
                OrbitDisk(new Vector2(180,294),(radius+15)*2,r==selected?new Color32(38,67,81,255):OrbitPanel);
                OrbitDisk(new Vector2(180,294),(radius-15)*2,OrbitBg);
                // Inner and outer edges make each track readable at every screen size.
                for(int a=0;a<8;a++)OrbitDisk(OrbitCenter(r*8+a),36,r==selected?new Color32(73,121,133,255):new Color32(49,65,88,255));
            }
            for(int a=0;a<8;a++)OrbitRay(a,new Color(.45f,.59f,.72f,.13f));
            int pick=orbitDrag>=0&&orbitMoved?orbitDrag:orbitPick;
            int preview=pick>=0?orbit.PreviewPlace(pick,orbitHover):0;
            bool over=orbit.Over;
            if(orbitSwipe>=0&&orbitMoved)
            {
                Vector2 a=orbitStart-new Vector2(180,294),b=orbitPointer-new Vector2(180,294);
                float delta=Mathf.DeltaAngle(Mathf.Atan2(a.y,a.x)*Mathf.Rad2Deg,Mathf.Atan2(b.y,b.x)*Mathf.Rad2Deg);
                if(Mathf.Abs(delta)>=12)preview=orbit.PreviewRotate(orbitSwipe,delta>0?1:-1);
            }
            for(int a=0;a<8;a++)if((preview&(1<<a))!=0)OrbitRay(a,new Color(.48f,.90f,.77f,.35f));
            bool anim=OrbitAnimating()&&orbitBefore!=null;
            float phase=Mathf.Clamp01((Time.unscaledTime-orbitAnimationAt)/.28f);
            for(int i=0;i<24;i++)
            {
                Vector2 p=OrbitCenter(i);
                OrbitDisk(p,30,new Color32(15,24,39,255));
                if(!over&&pick>=0&&orbit.CanPlace(pick,i))
                {
                    Color hint=OrbitColors[orbit.tray[pick]];hint.a=.65f;
                    OrbitDisk(p,29,hint);OrbitDisk(p,24,OrbitBg);
                    if(orbit.PreviewPlace(pick,i)!=0){OrbitDisk(p,21,hint);Label(Around(p,21),"+",TextStyle(15,OrbitBg,true));}
                }
                if(pick>=0&&i==orbitHover&&orbit.CanPlace(pick,i))OrbitToken(p,29,orbit.tray[pick],.65f);
                if(!anim&&orbit.board[i]>=0)OrbitToken(p,32,orbit.board[i]);
                if(anim&&orbitBefore[i]>=0)
                {
                    if(i/8==orbitAnimationRing)
                    {
                        float angle=(i%8+orbitAnimationDirection*Mathf.SmoothStep(0,1,Mathf.Min(1,phase*1.6f)))*Mathf.PI/4-Mathf.PI/2;
                        float radius=44+(i/8)*43;
                        p=new Vector2(180+radius*Mathf.Cos(angle),294+radius*Mathf.Sin(angle));
                    }
                    int target=i/8==orbitAnimationRing?(i/8)*8+(i%8+orbitAnimationDirection+8)%8:i;
                    float fade=orbit.lastWaves>0&&orbit.board[target]!=orbitBefore[i]?1-Mathf.InverseLerp(.45f,1,phase):1;
                    OrbitToken(p,32*(.7f+.3f*fade),orbitBefore[i],fade);
                }
                if(!orbitHelp&&!anim&&Action(Around(OrbitCenter(i),40),"",false,null,17,null,true,true))
                {
                    if(orbitPick>=0&&OrbitPlace(orbitPick,i)){orbitPick=-1;return;}
                    orbitRing=i/8;redraw=true;
                }
            }
            OrbitDisk(new Vector2(180,294),48,OrbitPanel);
            Label(new Rect(156,270,48,48),orbit.charges.ToString(),TextStyle(24,OrbitMint,true));
            if(orbitFeedbackUntil>0&&orbit.lastWaves>0)
                Label(new Rect(12,442,336,25),"+"+orbitScoreGain+T(" points · Waves: "," очков · Волны: ")+orbit.lastWaves,TextStyle(16,OrbitMint,true));
            else Label(new Rect(12,442,336,25),T("Match 3 identical tokens on one ray","Собери 3 одинаковых жетона на луче"),TextStyle(13,OrbitMuted,true));
            string ring=orbitRing==0?T("Inner","Внутреннее"):orbitRing==1?T("Middle","Среднее"):T("Outer","Внешнее");
            if(OrbitButton(new Rect(18,470,70,34),"↶",false,!anim&&!orbitHelp&&orbit.charges>0)){OrbitRotate(orbitRing,-1);return;}
            if(OrbitButton(new Rect(96,470,168,34),ring,true,!anim&&!orbitHelp)){orbitRing=(orbitRing+1)%3;redraw=true;}
            if(OrbitButton(new Rect(272,470,70,34),"↷",false,!anim&&!orbitHelp&&orbit.charges>0)){OrbitRotate(orbitRing,1);return;}
            Rounded(new Rect(48,510,264,60),OrbitPanel,.85f);
            for(int i=0;i<3;i++)
            {
                Vector2 p=OrbitTrayRect(i).center;int c=orbit.tray[i];
                OrbitDisk(p,49,orbitPick==i?OrbitMint:OrbitBg);
                if(c>=0&&!(orbitDrag==i&&orbitMoved))OrbitToken(p,40,c);
                if(c>=0&&!orbitHelp&&!anim&&Action(OrbitTrayRect(i),"",false,null,17,null,true,true)){orbitPick=orbitPick==i?-1:i;redraw=true;}
            }
            Label(new Rect(12,575,336,26),orbit.Over?T("No moves left","Ходы закончились"):pick>=0?T("Highlighted sockets are available","Подсвеченные ячейки доступны"):T("Choose or drag a token","Выбери или перетащи жетон"),TextStyle(13,OrbitMuted,true));
            if(orbitDrag>=0&&orbitMoved&&orbit.tray[orbitDrag]>=0)OrbitToken(orbitPointer,38,orbit.tray[orbitDrag],.9f);
            if(orbit.Over&&OrbitButton(new Rect(42,607,276,40),T("Play again","Играть снова"),true,!orbitHelp&&!anim)){orbit=OtherGames.OrbitState.New(NewSessionSeed());orbitPick=-1;orbitAnimationAt=-10;SaveOrbit();return;}
            if(!orbit.Over)Label(new Rect(12,610,336,24),T("Swipe a ring to rotate · 1 charge","Свайп по кольцу — поворот за 1 заряд"),TextStyle(12,OrbitMuted,true));
            if(orbitHelp)DrawOrbitHelp();
        }
        private void DrawOrbitHelp()
        {
            Fill(new Rect(0,-extraHeight*.5f,360,660+extraHeight),new Color(.04f,.07f,.12f,.93f),Texture2D.whiteTexture);
            Rounded(new Rect(20,115,320,430),OrbitPanel,.85f);
            Label(new Rect(30,132,300,42),T("How to play","Как играть"),TextStyle(25,OrbitWhite,true));
            for(int i=0;i<3;i++)
            {
                Vector2 p=new Vector2(130+i*50,215);
                OrbitDisk(p,44,OrbitBg);OrbitToken(p,34,0);
            }
            Label(new Rect(30,246,300,38),T("3 matching tokens on one ray","3 одинаковых жетона на одном луче"),TextStyle(14,OrbitMint,true));
            Label(new Rect(30,295,300,36),T("1. Drag tokens into empty sockets","1. Перетаскивай жетоны в ячейки"),TextStyle(14,OrbitWhite,true));
            Label(new Rect(30,342,300,36),T("2. Rotate a ring to align colors","2. Вращай кольца, совмещая цвета"),TextStyle(14,OrbitWhite,true));
            Label(new Rect(30,389,300,36),T("3. Matches clear and restore charges","3. Комбинации возвращают заряды"),TextStyle(13,OrbitWhite,true));
            if(OrbitButton(new Rect(45,470,270,48),T("Let's play","Играть"),true)){orbitHelp=false;PlayerPrefs.SetInt("nestpop.orbit.help",1);PlayerPrefs.Save();redraw=true;}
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
            bool over=layer.Over;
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
            Label(new Rect(12,578,336,23),over?T("Game over","Игра окончена"):T("Select piece, then anchor cell","Выбери фигуру и клетку"),caption);
            if(over&&Action(new Rect(42,600,276,25),T("Play again","Играть снова"),true)){layer=OtherGames.LayerState.New(NewSessionSeed());layerPick=-1;layerRotation=0;SaveLayer();return;}
            if(Action(new Rect(42,over?630:609,276,27),T("Other games","Другие игры")))Navigate(Page.OtherGames);
        }
    }
}

#endif
