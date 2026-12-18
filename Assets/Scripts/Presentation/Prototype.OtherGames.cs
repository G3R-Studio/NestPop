using System;
using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private OtherGames.OrbitState orbit;
        private OtherGames.LayerState layer;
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
            orbitPick=-1;orbitRing=0;Navigate(Page.OrbitPop);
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
        private void DrawOrbit()
        {
            OtherHeader("OrbitPop",orbit.score,OrbitKey);
            Label(new Rect(12,88,336,28),T("Charges: ","Заряды: ")+orbit.charges+"/5",caption);
            for(int r=2;r>=0;r--)
            {
                float radius=50+r*46;
                for(int a=0;a<8;a++)
                {
                    float angle=a*Mathf.PI/4-Mathf.PI/2;
                    Vector2 center=new Vector2(180+radius*Mathf.Cos(angle),270+radius*Mathf.Sin(angle));
                    int cell=r*8+a,c=orbit.board[cell];
                    if(Action(Around(center,36),c<0?"·":OrbitSymbols[c],false,c<0?(r==orbitRing?Accent:ButtonColor):OrbitColors[c],18))
                    {
                        if(orbitPick>=0&&orbit.Place(orbitPick,cell)){orbitPick=-1;SaveOrbit();return;}
                        orbitRing=r;redraw=true;
                    }
                }
            }
            Label(new Rect(10,422,340,24),T("Select ring, then rotate","Выбери кольцо и поверни"),caption);
            if(Action(new Rect(20,450,72,38),"↶")&&orbit.Rotate(orbitRing,-1)){SaveOrbit();return;}
            for(int r=0;r<3;r++)if(Action(new Rect(100+r*54,450,50,38),(r+1).ToString(),orbitRing==r)){orbitRing=r;redraw=true;}
            if(Action(new Rect(268,450,72,38),"↷")&&orbit.Rotate(orbitRing,1)){SaveOrbit();return;}
            for(int i=0;i<3;i++)
            {
                int c=orbit.tray[i];
                if(c>=0&&Action(new Rect(65+i*80,502,70,48),OrbitSymbols[c],orbitPick==i,OrbitColors[c],24)){orbitPick=i;redraw=true;}
            }
            Label(new Rect(12,556,336,25),orbit.Over?T("Game over","Игра окончена"):T("Select token, then empty cell","Выбери жетон и свободную клетку"),caption);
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
