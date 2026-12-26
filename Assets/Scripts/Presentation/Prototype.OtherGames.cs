#if UNITY_EDITOR
using System;
using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private OtherGames.LayerState layer;
        private int layerPick=-1,layerRotation,layerDrag=-1,layerHover=-1;
        private bool layerMoved,layerHelp;
        private Vector2 layerStart,layerPointer;
        private float layerFxAt=-10;
        private int layerFxClear,layerFxBlock,layerFxPoints;
        private const string LayerKey="nestpop.layer.v1";
        private static readonly Color LayerBackground=new Color32(239,234,248,255);
        private static readonly Color LayerInk=new Color32(55,46,76,255);
        private static readonly Color LayerMuted=new Color32(109,99,134,255);
        private static readonly Color LayerPanel=new Color32(253,251,255,255);
        private static readonly Color LayerGood=new Color32(42,132,95,255);
        private static readonly Color LayerBad=new Color32(173,57,79,255);
        private static readonly Color[] LayerColors={new Color32(239,108,119,255),new Color32(249,202,79,255),new Color32(100,155,237,255)};
        private static readonly string[] LayerSymbols={"●","▲","■"};

        private void OpenLayer()
        {
            if(layer==null)try{layer=JsonUtility.FromJson<OtherGames.LayerState>(PlayerPrefs.GetString(LayerKey,""));}catch(ArgumentException){}
            if(layer==null||!layer.Valid())layer=OtherGames.LayerState.New(NewSessionSeed());
            layerPick=-1;layerRotation=0;layerFxAt=-10;layerRestartConfirm=false;
            layerHelp=PlayerPrefs.GetInt("nestpop.layer.help.2",0)==0;
            Navigate(Page.LayerPop);SaveLayer();
        }
        private void SaveLayer()
        {
            if(layer==null)return;
            PlayerPrefs.SetString(LayerKey,JsonUtility.ToJson(layer));
            PlayerPrefs.SetInt(LayerKey+".best",Mathf.Max(layer.score,PlayerPrefs.GetInt(LayerKey+".best",0)));
            PlayerPrefs.Save();redraw=true;
        }
        private void ReleaseOtherGame(Page leaving)
        {
            if(leaving==Page.LayerPop){SaveLayer();layer=null;layerPick=-1;layerRotation=0;ResetLayerGesture();}
        }
        private void ResetLayerGesture(){layerDrag=layerHover=-1;layerMoved=false;activeFinger=-1;}
        private bool LayerAnimating()=>layerDrag>=0||(!reducedEffects&&Time.unscaledTime-layerFxAt<.55f);
        private static Rect LayerCell(int i)=>new Rect(24+i%4*79,178+i/4*79,75,75);
        private static Rect LayerTray(int i)=>new Rect(24+i*106,514,100,78);
        private Vector2 LayerLogical(Vector2 screen)=>Logical(screen)-new Vector2(0,extraHeight*.30f);
        private int LayerHit(Vector2 p)
        {
            for(int i=0;i<16;i++)if(LayerCell(i).Contains(p))return i;
            return -1;
        }
        private void RotateLayer()
        {
            if(layerPick<0)return;
            layerRotation=(layerRotation+1)%4;redraw=true;
        }
        private bool CommitLayer(int slot,int cell)
        {
            if(cell<0||slot<0)return false;
            var preview=layer.Preview(slot,cell%4,cell/4,layerRotation);
            if(!preview.Legal){Play(returnClip);return false;}
            if(!layer.Place(slot,cell%4,cell/4,layerRotation))return false;
            layerFxClear=preview.Clears;layerFxBlock=preview.Blocks;layerFxPoints=preview.Points;layerFxAt=Time.unscaledTime;
            Play(preview.Clears!=0?clearClip:preview.Blocks!=0?returnClip:placeClip);
            if(vibration)ShortHaptic(preview.Clears!=0);
            layerPick=-1;layerRotation=0;SaveLayer();return true;
        }
        private void TickLayer()
        {
            if(layer==null||layerHelp||layerRestartConfirm||layer.Over){ResetLayerGesture();return;}
            if(Input.GetKeyDown(KeyCode.R))RotateLayer();
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(layerDrag>=0){ResetLayerGesture();redraw=true;}return;}
            var pos=LayerLogical(screen);
            if(down)
            {
                for(int i=0;i<3;i++)if(layer.trayColors[i]>=0&&LayerTray(i).Contains(pos))
                {
                    if(layerPick!=i){layerPick=i;layerRotation=0;}
                    layerDrag=i;layerStart=layerPointer=pos;layerMoved=false;
                    activeFinger=touch?Input.GetTouch(0).fingerId:-1;redraw=true;break;
                }
                if(layerDrag<0&&layerPick>=0&&LayerHit(pos)>=0)
                {layerDrag=layerPick;layerStart=layerPointer=pos;layerMoved=true;activeFinger=touch?Input.GetTouch(0).fingerId:-1;}
            }
            if(layerDrag>=0)
            {
                layerPointer=pos;
                if(Vector2.Distance(pos,layerStart)>8)layerMoved=true;
                layerHover=LayerHit(pos);redraw=true;
                if(up){if(layerMoved&&layerHover>=0)CommitLayer(layerDrag,layerHover);ResetLayerGesture();redraw=true;}
                else if(!held){ResetLayerGesture();redraw=true;}
            }
            else if(!touch)
            {
                int hit=layerPick>=0?LayerHit(pos):-1;
                if(hit!=layerHover){layerHover=hit;redraw=true;}
            }
        }
        private void DrawOtherGames()
        {
            if(page==Page.LayerPop){DrawLayer();return;}
            DrawWordmark(new Vector2(180,64),.72f,1);
            Label(new Rect(0,122,360,45),T("Other games","Другие игры"),menuTitle);
            Card(new Rect(24,190,312,260),Surface);
            Label(new Rect(30,210,300,48),"LayerPop",TextStyle(32,Ink,FontWeight.Black));
            DrawMixLegend(new Rect(37,278,286,56),true);
            Label(new Rect(36,346,288,30),T("Overlap. Mix. Pop.","Наложи. Смешай. Очисти."),caption);
            if(Action(new Rect(42,390,276,42),T("Play","Играть"),true)){OpenLayer();return;}
            if(BackButton())Navigate(Page.Home);
        }
        private static Color MixColor(int mask)
        {
            if(mask==3)return new Color32(244,161,96,255);
            if(mask==6)return new Color32(121,205,156,255);
            return new Color32(180,147,225,255);
        }
        private void LayerToken(Rect r,int color,float alpha=1)
        {
            Color c=LayerColors[color];c.a=alpha;
            Rounded(r,c,.78f);
            var inner=new Rect(r.x+2,r.y+2,r.width-4,r.height*.37f);
            Rounded(inner,new Color(1,1,1,.19f*alpha),.6f);
            Label(r,LayerSymbols[color],TextStyle(Mathf.Max(10,Mathf.RoundToInt(r.width*.45f)),LayerInk,true),alpha);
        }
        private void DrawMixLegend(Rect rect,bool dark=false)
        {
            int[] masks={3,6,5};
            for(int k=0;k<3;k++)
            {
                float x=rect.x+k*rect.width/3f;
                int a=k==1?1:0,b=k==0?1:2;
                float size=18;
                LayerToken(new Rect(x,rect.y+4,size,size),a);
                Label(new Rect(x+19,rect.y+3,10,20),"+",TextStyle(11,dark?Ink:LayerMuted,true));
                LayerToken(new Rect(x+30,rect.y+4,size,size),b);
                Label(new Rect(x+49,rect.y+3,10,20),"=",TextStyle(11,dark?Ink:LayerMuted,true));
                Rounded(new Rect(x+61,rect.y+4,20,18),MixColor(masks[k]),.65f);
                Label(new Rect(x,rect.y+25,88,18),k==0?T("Orange","Оранжевый"):k==1?T("Green","Зелёный"):T("Purple","Фиолетовый"),TextStyle(10,dark?Ink:LayerMuted,true));
            }
        }
        private void DrawLayerPiece(Rect rect,int slot,int rotation,float step,float alpha=1)
        {
            var cells=OtherGames.LayerState.Shape(layer.trayShapes[slot],rotation);
            int w=0,h=0;foreach(var c in cells){w=Mathf.Max(w,c.x+1);h=Mathf.Max(h,c.y+1);}
            var origin=rect.center-new Vector2(w*step,h*step)*.5f;
            foreach(var c in cells)LayerToken(new Rect(origin.x+c.x*step,origin.y+c.y*step,step-2,step-2),layer.trayColors[slot],alpha);
        }
        private bool LayerButton(Rect rect,string label,Color face,int size=16)
        {
            Rounded(new Rect(rect.x,rect.y+3,rect.width,rect.height),new Color32(202,192,218,255),.8f);
            Rounded(rect,face,.8f);
            Label(rect,label,TextStyle(size,LayerInk,true));
            return Action(rect,"",silent:false,invisible:true);
        }
        private void DrawLayer()
        {
            if(layer==null)return;
            if(layerHelp){DrawLayerHelp();return;}
            if(layerRestartConfirm){DrawLayerRestart();return;}
            bool over=layer.Over;
            if(LayerButton(new Rect(15,15,44,36),"‹",LayerPanel,23)){Navigate(Page.OtherGames);return;}
            Label(new Rect(66,10,228,42),"LayerPop",TextStyle(31,LayerInk,FontWeight.Black));
            if(LayerButton(new Rect(301,15,44,36),"?",LayerPanel,20)){layerHelp=true;ResetLayerGesture();redraw=true;return;}
            Label(new Rect(24,58,150,20),T("SCORE","СЧЁТ"),TextStyle(12,LayerMuted,true));
            Label(new Rect(186,58,150,20),T("BEST","РЕКОРД"),TextStyle(12,LayerMuted,true));
            Label(new Rect(24,78,150,43),Number(layer.score),TextStyle(31,LayerInk,FontWeight.Black));
            Label(new Rect(186,78,150,43),Number(Mathf.Max(layer.score,PlayerPrefs.GetInt(LayerKey+".best",0))),TextStyle(31,LayerInk,FontWeight.Black));
            DrawMixLegend(new Rect(40,126,280,45));
            Rounded(new Rect(17,171,326,326),new Color32(212,202,229,255),.8f);
            var preview=layerPick>=0&&layerHover>=0?layer.Preview(layerPick,layerHover%4,layerHover/4,layerRotation):default;
            for(int i=0;i<16;i++)
            {
                var r=LayerCell(i);int mask=layer.board[i],goal=layer.targets[i],bit=1<<i;
                Rounded(r,MixColor(goal),.8f);
                Rounded(new Rect(r.x+3,r.y+3,69,69),mask<0?new Color32(115,106,135,255):LayerPanel,.8f);
                if(mask<0)Label(new Rect(r.x,r.y+5,r.width,42),"×",TextStyle(30,Color.white,true));
                else if(mask!=0)LayerToken(new Rect(r.x+13,r.y+8,49,43),mask==1?0:mask==2?1:2);
                else Rounded(new Rect(r.x+13,r.y+8,49,43),new Color32(237,232,245,255),.8f);
                // Target always stays visible as two colored, distinct symbols.
                int targetSlot=0;for(int c=0;c<3;c++)if((goal&(1<<c))!=0)
                    LayerToken(new Rect(r.x+20+targetSlot++*18,r.y+53,16,16),c);
                if((preview.Footprint&bit)!=0&&layerPick>=0)
                {
                    Color tint=!preview.Legal?new Color32(136,127,151,115):(preview.Clears&bit)!=0?new Color32(60,186,127,125):((preview.Blocks|preview.Unhelpful)&bit)!=0?new Color32(232,87,107,110):new Color32(118,164,241,100);
                    Rounded(new Rect(r.x+4,r.y+4,67,47),tint,.8f);
                    string symbol=!preview.Legal?"×":(preview.Clears&bit)!=0?"✓":((preview.Blocks|preview.Unhelpful)&bit)!=0?"!":"+";
                    Label(new Rect(r.x,r.y+5,r.width,42),symbol,TextStyle(26,LayerInk,true));
                }
                float age=Time.unscaledTime-layerFxAt;
                if(age<.25f&&!reducedEffects&&((layerFxClear|layerFxBlock)&bit)!=0)
                {
                    float f=1-Mathf.Clamp01(age/.25f);
                    Color fx=(layerFxClear&bit)!=0?LayerGood:LayerBad;fx.a=.5f*f;
                    Rounded(r,fx,.8f);
                }
            }
            for(int i=0;i<3;i++)
            {
                var rect=LayerTray(i);
                Rounded(rect,layerPick==i?new Color32(179,166,224,255):new Color32(222,214,238,255),.9f);
                Rounded(new Rect(rect.x+3,rect.y+3,rect.width-6,rect.height-6),LayerPanel,.9f);
                if(layer.trayColors[i]>=0&&!(layerDrag==i&&layerMoved))DrawLayerPiece(rect,i,layerPick==i?layerRotation:0,23);
            }
            if(layerDrag>=0&&layerMoved&&layer.trayColors[layerDrag]>=0&&layerHover<0)
                DrawLayerPiece(new Rect(layerPointer.x-36,layerPointer.y-36,72,72),layerDrag,layerRotation,23,.85f);
            string hint=over?T("No moves left","Ходы закончились"):layerPick<0?T("Choose or drag a layer","Выбери или перетащи слой"):preview.Legal&&preview.Blocks!=0?T("Warning: wrong mix blocks cells","Внимание: неверная смесь блокирует клетки"):preview.Legal&&preview.Unhelpful!=0?T("Wrong first color for target","Цвет не подходит цели"):preview.Legal&&preview.Points>0?"+"+preview.Points:T("Place matching colors together","Совмести цвета нужной пары");
            Label(new Rect(10,497,340,17),T("Blocked: ","Блокировки: ")+layer.BlockedCount,TextStyle(11,LayerMuted,true));
            if(over)
            {
                if(LayerButton(new Rect(24,599,312,36),T("Play again","Играть снова"),new Color32(181,224,201,255))){RestartLayer();return;}
            }
            else
            {
                if(LayerButton(new Rect(24,599,210,36),T("Rotate 90°","Повернуть на 90°"),LayerPanel,15))RotateLayer();
                if(LayerButton(new Rect(242,599,94,36),T("Restart","Заново"),LayerPanel,14)){layerRestartConfirm=true;ResetLayerGesture();redraw=true;}
            }
            if(!reducedEffects&&layerFxPoints>0&&Time.unscaledTime-layerFxAt<.55f)
            {
                float t=Mathf.Clamp01((Time.unscaledTime-layerFxAt)/.55f);
                Label(new Rect(24,106-8*t,150,22),"+"+layerFxPoints,TextStyle(16,LayerGood,true),1-t);
            }
            Label(new Rect(12,639,336,19),hint,TextStyle(11,preview.Blocks!=0||preview.Unhelpful!=0?LayerBad:LayerInk,true));

        }
        private bool layerRestartConfirm;
        private bool CloseLayerDialog()
        {
            if(layerRestartConfirm){layerRestartConfirm=false;redraw=true;return true;}
            if(layerHelp){layerHelp=false;redraw=true;return true;}
            return false;
        }
        private void RestartLayer()
        {
            layer=OtherGames.LayerState.New(NewSessionSeed());layerPick=-1;layerRotation=0;layerFxAt=-10;layerRestartConfirm=false;ResetLayerGesture();SaveLayer();
        }
        private void DrawLayerRestart()
        {
            Fill(new Rect(0,-extraHeight*.5f,360,660+extraHeight),new Color(.16f,.12f,.23f,.8f),Texture2D.whiteTexture);
            Rounded(new Rect(22,245,316,160),LayerPanel,.9f);
            Label(new Rect(30,258,300,42),T("Start a new game?","Начать новую игру?"),TextStyle(20,LayerInk,true));
            if(LayerButton(new Rect(42,310,276,36),T("Restart","Заново"),new Color32(181,224,201,255))){RestartLayer();return;}
            if(LayerButton(new Rect(42,353,276,36),T("Cancel","Отмена"),LayerPanel)){layerRestartConfirm=false;redraw=true;}
        }
        private void DrawLayerHelp()
        {
            Fill(new Rect(0,-extraHeight*.5f,360,660+extraHeight),new Color(.16f,.12f,.23f,.82f),Texture2D.whiteTexture);
            Rounded(new Rect(20,130,320,400),LayerPanel,.9f);
            Label(new Rect(30,145,300,42),T("Overlap. Mix. Pop.","Наложи. Смешай. Очисти."),TextStyle(23,LayerInk,true));
            DrawMixLegend(new Rect(42,205,276,46));
            Label(new Rect(35,270,290,38),T("1. Match the two symbols in a cell","1. Собери пару символов клетки"),TextStyle(13,LayerInk,true));
            Label(new Rect(35,315,290,38),T("2. Drag a layer or tap to place","2. Перетащи слой или выбери клетку"),TextStyle(13,LayerInk,true));
            Label(new Rect(35,360,290,38),T("3. Rotate pieces to clear several cells","3. Поворачивай фигуры для комбинаций"),TextStyle(13,LayerInk,true));
            Label(new Rect(35,404,290,38),T("Wrong mixes permanently block cells","Неверная смесь блокирует клетку"),TextStyle(13,LayerBad,true));
            if(LayerButton(new Rect(43,467,274,42),T("Let's play","Играть"),new Color32(181,224,201,255),17))
            {layerHelp=false;PlayerPrefs.SetInt("nestpop.layer.help.2",1);PlayerPrefs.Save();redraw=true;}
        }
    }
}
#endif
