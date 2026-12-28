using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private void Card(Rect r,Color color)
        {
            Rounded(new Rect(r.x,r.y+2,r.width,r.height),new Color(.08f,.05f,.13f,.24f),1.1f);
            Rounded(r,color,1.1f,Relief.Raised);
        }
        private void DrawNestedMark(Vector2 center,float size,float angle=0,float spread=0)
        {
            // A single recognizable concentric Nest Pop emblem, not a polyomino.
            for(int n=3;n>=0;n--)
            {
                float rotation=angle+(3-n)*spread;
                Fill(Around(center,size),Color.white,sprites[(int)Shape.Square,n]);
                var tr=images[imageCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);
                tr.anchoredPosition=new Vector2(center.x,-VisualY(center.y));
                tr.localRotation=Quaternion.Euler(0,0,rotation);
            }
        }
        // Use the existing baked art, icon atlas and pooled UI primitives.
        // Decorative elements never receive input and reduced effects are static.
        private void DrawMenuSparkle(Vector2 center,float size,Color tint,float phase)
        {
            if(sparkleIcon==null)return;
            float wave=reducedEffects?0:Mathf.Sin(Time.unscaledTime*1.65f+phase);
            tint.a*=.83f+.17f*wave;
            Fill(Around(center+new Vector2(0,2.4f*wave),size),tint,sparkleIcon);
        }

        private void DrawMoreGamesTeaser()
        {
            Color lavender=new Color32(210,179,255,255);
            Color mint=StudioAccent;
            float time=reducedEffects?0:Time.unscaledTime;
            if(glow!=null)
            {
                Fill(new Rect(65,332,230,174),new Color(.72f,.42f,1f,.26f),glow);
                Fill(new Rect(110,351,140,130),new Color(1f,.76f,.40f,.12f),glow);
            }
            float bob=reducedEffects?0:3*Mathf.Sin(time*1.45f);
            var center=new Vector2(180,410+bob);
            float tilt=-11+(reducedEffects?0:3*Mathf.Sin(time*.95f));
            DrawNestedMark(center,88,tilt,2);
            DrawMenuSparkle(new Vector2(114,377),15,new Color(1f,.82f,.42f,.85f),.2f);
            DrawMenuSparkle(new Vector2(242,397),19,new Color(.83f,.69f,1f,.88f),1.7f);
            DrawMenuSparkle(new Vector2(128,447),10,new Color(.65f,1f,.81f,.70f),3.1f);
            DrawMenuSparkle(new Vector2(230,444),11,new Color(1f,.82f,.42f,.65f),4.3f);
            Label(new Rect(20,461,320,36),T("The best is yet to come","Дальше - интереснее"),
                TextStyle(24,lavender,FontWeight.Black));
            Label(new Rect(25,500,310,25),T("New worlds, new ideas, new games.","Новые миры, новые идеи, новые игры."),
                TextStyle(13,Muted,FontWeight.Medium));
            Label(new Rect(25,524,310,22),T("This is only the beginning.","Это только начало."),
                TextStyle(13,Muted));
            Label(new Rect(20,554,320,21),"G3R STUDIO",TextStyle(11,mint,FontWeight.Black));
        }

        private void DrawModeCard(Rect card,bool sprint)
        {
            Color accent=sprint?new Color32(255,195,126,255):new Color32(183,218,255,255);
            Color face=sprint?new Color32(100,82,117,255):new Color32(82,88,124,255);
            Color well=sprint?new Color32(61,46,76,255):new Color32(46,51,80,255);
            float y=card.y;
            Rounded(new Rect(card.x,card.y+3,card.width,card.height),new Color(.12f,.09f,.20f,.30f),.85f);
            Rounded(card,face,.85f,Relief.Raised);
            // Compact illustrated side panel, in the same raised/recessed language as the game.
            Rounded(new Rect(36,y+12,104,120),well,.85f,Relief.Recessed);
            if(glow!=null)
                Fill(new Rect(38,y+15,100,114),new Color(accent.r,accent.g,accent.b,.18f),glow);
            float time=reducedEffects?0:Time.unscaledTime;
            if(sprint)
            {
                float drift=reducedEffects?0:3*Mathf.Sin(time*3.1f);
                for(int n=0;n<3;n++)
                {
                    float shift=reducedEffects?0:Mathf.Repeat(time*18+n*9,18)-9;
                    Rounded(new Rect(46+shift,y+44+n*12+drift,23+n*3,2),
                        new Color(accent.r,accent.g,accent.b,.18f+n*.08f),2);
                }
                Fill(new Rect(59,y+28+drift,58,58),accent,boltIcon);
                Fill(Around(new Vector2(63,y+105-drift*.6f),31),Color.white,sprites[(int)Shape.Triangle,2]);
                Fill(Around(new Vector2(113,y+100+drift*.5f),28),Color.white,sprites[(int)Shape.Square,1]);
            }
            else
            {
                // Three-by-three miniature board; no gameplay state is modified.
                for(int n=0;n<9;n++)
                {
                    var cell=new Rect(43+n%3*30,y+27+n/3*30,27,27);
                    Rounded(cell,face,.85f,Relief.Raised);
                    if(n==2||n==6)continue;
                    var shape=n%3==0?Shape.Square:n%3==1?Shape.Triangle:Shape.Diamond;
                    int outer=n%3+1;
                    float bob=reducedEffects?0:1.2f*Mathf.Sin(time*1.8f+n*.7f);
                    var piece=new Rect(cell.x+1,cell.y+1+bob,25,25);
                    for(int layer=outer;layer>=0;layer--)
                        if(layer==outer||n%2==0)Fill(piece,Color.white,sprites[(int)shape,layer]);
                }
            }
            Label(new Rect(145,y+10,180,31),sprint?T("Sprint","Спринт")+" "+sprintLevel:T("Puzzles","Головоломки"),
                TextStyle(sprint?25:22,Ink,FontWeight.Black));
            Label(new Rect(145,y+43,180,21),sprint?T("Speed and focus","Скорость и азарт"):T("Logic and strategy","Логика и стратегия"),
                TextStyle(13,accent,FontWeight.Bold));
            Label(new Rect(145,y+66,180,20),sprint?Number(SprintGoal)+T(" pts"," очков"):T("Completed: ","Пройдено: ")+Number(dailyWins),
                TextStyle(13,Ink,FontWeight.Medium));
            Label(new Rect(145,y+88,180,19),sprint?SprintDuration+T(" sec"," сек")+" · "+SprintLimit+T(" pieces"," фигур"):T("Clear the board","Очисти поле"),caption);
            if(!sprint)Label(new Rect(145,y+107,180,19),T("Fixed pieces","Фиксированные фигуры"),TextStyle(12,Muted));
            // The whole card remains the existing invisible button; arrow is only a visual cue.
            Fill(new Rect(310,y+112,15,15),accent,AchievementNextArrowIcon());
        }

        private static readonly Color32 StudioAccent=new Color32(117,228,173,255);
        private void DrawStudioFooter()
        {
            Color white=new Color32(244,247,252,255);
            Color gold=StudioAccent;
            string[] name=StudioLogoGlyphs;
            for(int i=0;i<name.Length;i++)
                Label(new Rect(148+i*21,609,22,25),name[i],TextStyle(23,i==1?gold:white,FontWeight.Black));
            const string subtitle="Studio";
            for(int i=0;i<subtitle.Length;i++)
                Label(new Rect(148+i*10.5f,635,10.5f,13),subtitle[i].ToString(),TextStyle(9,white,FontWeight.Medium));
        }

        private void DrawStudioWordmark(float time)
        {
            // Independent, flat studio identity: the signature gold 3 is part of the name.
            float alpha=Ease(Mathf.Clamp01(time/.24f));
            float rise=7*(1-alpha);
            Color white=new Color32(244,247,252,255);
            Color gold=StudioAccent;
            string[] name=StudioLogoGlyphs;
            float[] centers={111,180,249};
            for(int i=0;i<name.Length;i++)
                Label(new Rect(centers[i]-44,269+rise,88,84),name[i],
                    TextStyle(88,i==1?gold:white,FontWeight.Black),alpha);
            const string subtitle="Studio";
            for(int i=0;i<subtitle.Length;i++)
                Label(new Rect(111+i*23,357+rise,23,26),subtitle[i].ToString(),
                    TextStyle(17,white,FontWeight.Medium),alpha);
        }
        private static readonly Color32[] LogoColors={
            new Color32(255,199,43,255),new Color32(57,207,250,255),
            new Color32(255,107,153,255),new Color32(255,178,52,255),
            new Color32(107,232,174,255),new Color32(179,136,255,255),new Color32(57,207,250,255)};
        private static readonly float[] LogoOffsets={-83,-28,28,83,-59,0,59}, XoLogoOffsets={-145,-89,-33,23,92,148};
        private static readonly string[] StudioLogoGlyphs={"G","3","R"};
        private static readonly string[] NestLogoGlyphs={"N","E","S","T","P","O","P"};
        private static readonly string[] XoLogoGlyphs={"N","E","S","T","X","O"};
        private static readonly float[] LogoTilt={-7,2,-3,7,-6,3,-3};
        private static readonly float[] LogoLift={3,-3,-3,3,3,-3,2};
        private void LogoGlyph(Rect rect,string glyph,Color color,float tilt,float scale=1)
        {
            if(SdfLabel(rect,glyph,TextStyle(Mathf.Max(8,Mathf.RoundToInt(76*scale)),color,FontWeight.Black),tilt:tilt,preciseSize:Mathf.Max(8f,76*scale)))return;
            Label(rect,glyph,TextStyle(Mathf.Max(8,Mathf.RoundToInt(76*scale)),color,FontWeight.Black),1,true);
            var tr=texts[textCursor-1].rectTransform;
            tr.pivot=new Vector2(.5f,.5f);
            tr.anchoredPosition=new Vector2(rect.center.x,-VisualY(rect.center.y));
            tr.localRotation=Quaternion.Euler(0,0,tilt);
        }
        private void DrawHomeWordmark() => DrawWordmark(new Vector2(180,166),1,1);
        private void DrawWordmark(Vector2 center,float scale,float alpha,float phase=-1,bool xo=false)
        {
            // NEST / POP: compact two-line wordmark with the original extruded style.
            string[] name=xo?XoLogoGlyphs:NestLogoGlyphs;
            float[] offsets=xo?XoLogoOffsets:LogoOffsets;
            for(int i=0;i<name.Length;i++)
            {
                float rowScale=xo||i<4?1f:1.04f;
                float letterScale=scale*rowScale,letterAlpha=alpha,tilt=LogoTilt[i],lift=0;
                bool compact=scale<.7f;
                if(compact)tilt*=.6f;
                if(phase>=0)
                {
                    float enter=Mathf.Clamp01((phase-i*.042f)/.23f);
                    float exit=Mathf.Clamp01((phase-.69f-i*.018f)/.22f);
                    letterAlpha=alpha*Ease(enter)*(1-Ease(exit));
                    if(letterAlpha<=.001f)continue;
                    letterScale=scale*rowScale*(.55f+.45f*Bounce(enter))*(1-.18f*exit);
                    lift=42*(1-Ease(enter))-38*Ease(exit);
                    tilt+=(i%2==0?1:-1)*24*(1-Ease(enter))+12*exit;
                }
                // Gentle independent bobbing; the extrusion and decorations follow the glyph.
                if(!reducedEffects)lift+=2.2f*scale*Mathf.Sin(Time.unscaledTime*2.2f+i*.85f);
                var face=new Rect(center.x+offsets[i]*scale-32*letterScale,
                    center.y+(LogoLift[i]+(xo?0:i<4?-31:35))*scale-56*letterScale+lift,64*letterScale,112*letterScale);
                Color color=LogoColors[i];color.a=letterAlpha;
                int layers=compact?5:9;
                for(int step=layers*2;step>=1;step--)
                {
                    float depth=step*.5f;
                    var layer=face;layer.y+=depth*letterScale;layer.x+=depth*(compact?.18f:.23f)*letterScale;
                    Color side=Color.Lerp(color*.48f,color*.77f,1-depth/(float)layers);side.a=letterAlpha;
                    LogoGlyph(layer,name[i],side,tilt,letterScale);
                }
                LogoGlyph(face,name[i],color,tilt,letterScale);
                if(i==1&&crownIcon!=null)
                {
                    float angle=tilt*Mathf.Deg2Rad;
                    float x=5*letterScale,y=-49*letterScale;
                    var crown=face.center+new Vector2(x*Mathf.Cos(angle)+y*Mathf.Sin(angle),-x*Mathf.Sin(angle)+y*Mathf.Cos(angle));
                    int crownLayers=compact?3:7;
                    for(int depth=crownLayers;depth>=1;depth--)
                    {
                        Color goldSide=Color.Lerp(new Color(.43f,.25f,.045f,letterAlpha),new Color(.83f,.56f,.12f,letterAlpha),1-depth/(float)crownLayers);
                        Fill(Around(crown+new Vector2(depth*.23f,depth)*letterScale,(compact?26:31)*letterScale),goldSide,crownIcon);
                        images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
                    }
                    Fill(Around(crown,(compact?26:31)*letterScale),new Color(1f,.82f,.29f,letterAlpha),crownIcon);
                    images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
                }
                // The star balances the crown at the lower right of T.
                // Keep its position and extrusion attached to the animated glyph.
                if(i==name.Length-1&&sparkleIcon!=null)
                {
                    float angle=tilt*Mathf.Deg2Rad;
                    float x=24*letterScale,y=29*letterScale;
                    var tip=face.center+new Vector2(x*Mathf.Cos(angle)+y*Mathf.Sin(angle),-x*Mathf.Sin(angle)+y*Mathf.Cos(angle));
                    for(int depth=compact?2:4;depth>=1;depth--)
                    {
                        Fill(Around(tip+new Vector2(depth*.23f,depth)*letterScale,(compact?21:25)*letterScale),new Color(.58f,.39f,.08f,letterAlpha),sparkleIcon);
                        images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt-15);
                    }
                    Fill(Around(tip,(compact?21:25)*letterScale),new Color(1f,.82f,.29f,letterAlpha),sparkleIcon);
                    images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt-15);
                }
            }
        }
        private void CancelNewPopup()
        {
            bool restore=confirmFromSettings;confirmNewOpen=confirmFromSettings=false;
            if(restore){settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;foreach(var b in uiButtons)b.interactable=false;}
            else CloseSettings();
        }
        private void DrawPopupBackdrop()
        {
            float width=Screen.width/canvasScale,height=Screen.height/canvasScale;
            var rect=new Rect(-root.anchoredPosition.x/canvasScale,root.anchoredPosition.y/canvasScale-extraHeight*(page==Page.Play?.20f:.5f),width,height);
            float opacity=reducedEffects||!settingsOpen&&!PopupClosing?1f:PopupClosing?1f-Ease(Mathf.Clamp01((Time.unscaledTime-popupClosedAt)/.18f)):Ease(Mathf.Clamp01((Time.unscaledTime-popupOpenedAt)/.26f));
            Fill(rect,new Color(0,0,0,.93f*opacity),Texture2D.whiteTexture);
        }
        private void DrawNewPopup()
        {
            drawingSettings=true;settingsFirstButton=buttonCursor;
            DrawPopupBackdrop();
            bool paused=page==Page.Play;
            const float height=218;float top=(660-height)*.5f+(paused?extraHeight*.30f:0);
            Color face=Surface;
            Color shadow=new Color32(30,23,43,255);
            Color button=ButtonColor;
            Rounded(new Rect(24,top+5,312,height),shadow,1f);Card(new Rect(24,top,312,height),face);
            Label(new Rect(42,top+12,248,42),T("Start over?","Начать заново?"),TextStyle(25,Ink,true));
            if(Action(new Rect(289,top+12,34,34),"",false,button,icon:closeIcon)){CancelNewPopup();drawingSettings=false;return;}
            Label(new Rect(40,top+61,280,42),T("Current game will be replaced.","Текущая партия будет потеряна."),caption);
            if(Action(new Rect(55,top+116,250,42),T("Restart","Начать заново"),true))
            {
                if(page==Page.NestXO){confirmNewOpen=confirmFromSettings=false;CloseSettings();ResetNestXO();}else Restart();
                drawingSettings=false;return;
            }
            if(Action(new Rect(55,top+166,250,36),T("Cancel","Отмена"),false,button)){CancelNewPopup();drawingSettings=false;return;}
            drawingSettings=false;
        }
        private void DrawSettingsPopup()
        {
            if(confirmNewOpen){DrawNewPopup();return;}
            drawingSettings=true;settingsFirstButton=buttonCursor;
            // Cover the complete display, including safe-area margins.
            DrawPopupBackdrop();
            bool paused=page==Page.Play;
            bool canRestart=paused&&mode!=Mode.Classic&&!InLesson;
            float height=paused?(canRestart?386:333):227,top=(660-height)*.5f;
            if(paused)top+=extraHeight*.30f;
            float t=Mathf.Clamp01((Time.unscaledTime-popupOpenedAt)/.26f);
            popupOpacity=reducedEffects?1f:PopupClosing?1f-Ease(Mathf.Clamp01((Time.unscaledTime-popupClosedAt)/.18f)):Ease(t);
            popupTransform=true;
            Color popupFace=Surface;
            Color popupShadow=new Color32(30,23,43,255);
            Color popupButton=ButtonColor;
            Rounded(new Rect(24,top+5,312,height),popupShadow,1f);
            Card(new Rect(24,top,312,height),popupFace);
            Label(new Rect(62,top+15,236,42),T("Settings","Настройки"),menuTitle);
            if(Action(new Rect(289,top+12,34,34),"",false,popupButton,icon:closeIcon)){CloseSettings();drawingSettings=false;return;}
            if(Action(new Rect(44,top+72,56,56),"",sound,null,icon:sound?soundOnIcon:soundOffIcon,silent:true))
            {ToggleSound();}
            if(Action(new Rect(116,top+72,56,56),"",vibration,null,icon:vibration?vibrationOnIcon:vibrationOffIcon))
            {vibration=!vibration;PlayerPrefs.SetInt("nestpop.vibration",vibration?1:0);FlushSave();if(vibration)ShortHaptic(true);}
            if(Action(new Rect(188,top+72,56,56),"",music,null,icon:music?musicOnIcon:musicOffIcon,silent:true))
            {ToggleMusic();}
            if(Action(new Rect(260,top+72,56,56),russian?"Ru":"En",false,popupButton,22))
            {russian=!russian;PlayerPrefs.SetInt("nestpop.ru",russian?1:0);FlushSave();}
            Label(new Rect(36,top+132,72,23),T("Sound","Звук"),caption);
            Label(new Rect(108,top+132,72,23),T("Vibration","Вибрация"),caption);
            Label(new Rect(180,top+132,72,23),T("Music","Музыка"),caption);
            Label(new Rect(252,top+132,72,23),T("Language","Язык"),caption);
            if(Action(new Rect(55,top+166,250,42),T("Effects: ","Эффекты: ")+(reducedEffects?T("Reduced","Меньше"):T("Full","Полные")),flatIcon:sparkleIcon))
            {reducedEffects=!reducedEffects;SaveComfort();}
            if(paused&&Action(new Rect(55,top+219,250,42),T("Reset theme","Сбросить тему"),silent:true,flatIcon:refreshIcon)) {ResetCurrentTheme();drawingSettings=false;return;}
            if(canRestart&&Action(new Rect(55,top+272,250,42),T("Restart","Начать заново"))) {NewRequest();drawingSettings=false;return;}
            if(paused&&Action(new Rect(55,top+(canRestart?325:272),250,42),T("Main menu","Главное меню"),flatIcon:homeIcon)) {ExitToHome();drawingSettings=false;return;}
            drawingSettings=false;
        }
        private void DrawMenu()
        {
            if(page==Page.Studio)
            {
                float t=Time.unscaledTime-pageEntered;
                DrawStudioWordmark(t);
                DrawStudioGero(t);
                return;
            }
            if(page==Page.Splash)
            {
                float t=Time.unscaledTime-pageEntered;
                DrawWordmark(new Vector2(180,116),.90f,1);
                float turns=t/.85f;
                float phase=turns-Mathf.Floor(turns);
                float turn=Mathf.Floor(turns)*90+90*Ease(Mathf.Clamp01(phase/.68f));
                float spread=8*Mathf.Sin(Mathf.PI*Mathf.Clamp01(phase/.68f));
                var center=new Vector2(180,350-7*Mathf.Sin(phase*Mathf.PI));
                if(sprites[(int)Shape.Square,0]!=null&&sprites[(int)Shape.Square,1]!=null&&sprites[(int)Shape.Square,2]!=null&&sprites[(int)Shape.Square,3]!=null)
                    DrawNestedMark(center,122,turn,spread);
                else Label(new Rect(30,320,300,60),T("Loading…","Загрузка…"),TextStyle(22,Ink,true));
                return;
            }
            if(page==Page.Home)
            {
                Fill(Around(new Vector2(327,28),26),new Color32(222,222,222,255),gear);
                if(Action(new Rect(308,9,38,38),"",invisible:true))Settings();
                DrawHomeWordmark();
                
                IconLabel(new Rect(24,272,312,30),T("Personal best","Личный рекорд"),smallCaps,trophyIcon,24);
                Label(new Rect(0,302,360,36),Number(best),TextStyle(29,Ink,FontWeight.Medium));
                if(Action(new Rect(42,350,276,60),hasSession?T("Continue","Продолжить"):T("Play","Играть"),true,null,25,flatIcon:playIcon))
                {if(!tutorialDone)BeginTutorial();else if(hasSession)Navigate(Page.Play);else Restart();return;}
                DrawGero();
                if(Action(new Rect(42,424,276,54),T("Game modes","Режимы игры"),false,ButtonColor,21,flatIcon:boltIcon)){Navigate(Page.Modes);return;}
                if(Action(new Rect(42,491,276,44),T("Other games","Другие игры"),false,ButtonColor,18,flatIcon:giftIcon)){Navigate(Page.OtherGames);return;}
                const float secondaryMenuY=548;
                if(Action(new Rect(42,secondaryMenuY,134,42),T("Statistics","Статистика"),false,ButtonColor,15,flatIcon:statisticsIcon)){statsReturn=Page.Home;Navigate(Page.Statistics);return;}
                if(Action(new Rect(184,secondaryMenuY,134,42),T("Achievements","Достижения"),false,ButtonColor,14,flatIcon:medalIcon)){achievementPage=0;Navigate(Page.Achievements);return;}
                DrawStudioFooter();
                return;
            }
            if(page==Page.OtherGames)
            {
                DrawWordmark(new Vector2(180,70),.72f,1);
                Label(new Rect(20,145,320,45),T("Other games","Другие игры"),TextStyle(28,Ink,FontWeight.Black));
                var card=new Rect(24,210,312,118);
                Rounded(card,ButtonColor,.85f,Relief.Raised);
                Rounded(new Rect(36,222,94,94),Surface,.85f,Relief.Recessed);
                const string marks="XO OX X O";
                for(int i=0;i<9;i++)
                {
                    var cell=new Rect(40+i%3*29,226+i/3*29,27,27);
                    Rounded(cell,ButtonColor,.85f,Relief.Raised);
                    char mark=marks[i];if(mark==' ')continue;
                    Label(cell,mark.ToString(),TextStyle(23,mark=='X'?new Color32(63,206,244,255):new Color32(255,112,161,255),FontWeight.Black));
                }
                Label(new Rect(138,224,190,42),"Nest XO",TextStyle(28,Color.white,FontWeight.Black));
                Label(new Rect(138,269,190,22),T("Endless tic-tac-toe","Крестики-нолики"),TextStyle(14,Color.white,true));
                Label(new Rect(138,291,190,20),T("Play against the bot","Игра против бота"),TextStyle(12,Color.white));
                if(Action(card,"",invisible:true)){Navigate(Page.NestXO);return;}
                DrawMoreGamesTeaser();
                if(BackButton())Navigate(Page.Home);
                return;
            }
            if(page==Page.NestXO){DrawNestXO();return;}
            if(page==Page.Modes)DrawWordmark(new Vector2(180,70),.86f,1);
            else if(page!=Page.End)DrawWordmark(new Vector2(180,49),.64f,1);
            if(page==Page.Modes)
            {
                Label(new Rect(0,153,360,44),T("Game modes","Режимы игры"),menuTitle);
                Label(new Rect(24,193,312,22),T("Choose your challenge","Выбери своё испытание"),caption);
                var puzzleCard=new Rect(24,228,312,144);
                DrawModeCard(puzzleCard,false);
                if(Action(puzzleCard,"",invisible:true)){StartChallenge(Mode.Daily);return;}
                var sprintCard=new Rect(24,391,312,144);
                DrawModeCard(sprintCard,true);
                if(Action(sprintCard,"",invisible:true)){StartChallenge(Mode.Sprint);return;}
                Label(new Rect(24,549,312,28),T("Two modes. Two styles.","Два режима. Два характера."),
                    TextStyle(16,Muted,FontWeight.Medium));
                if(BackButton())Navigate(Page.Home);
            }
            else if(page==Page.Achievements)
            {
                string[] names=AchievementNames(),goals=AchievementGoals();
                long[] progress=AchievementProgress(),targets=AchievementTargets;
                int unlocked=0;for(int i=0;i<targets.Length;i++)if((achievementMask&(1<<i))!=0||progress[i]>=targets[i])unlocked++;
                IconLabel(new Rect(16,105,328,39),T("Achievements","Достижения"),menuTitle,medalIcon,29);
                Label(new Rect(0,144,360,23),T("Unlocked","Открыто")+" "+unlocked+" / "+targets.Length,TextStyle(15,Accent,true));
                const int perPage=4;
                int pages=(targets.Length+perPage-1)/perPage;
                for(int slot=0;slot<perPage;slot++)
                {
                    int i=achievementPage*perPage+slot;if(i>=targets.Length)break;
                    cardOffset=reducedEffects?0:12*(1-Ease(Mathf.Clamp01((Time.unscaledTime-pageEntered-slot*.035f)/.22f)));
                    int y=174+slot*84;bool achieved=(achievementMask&(1<<i))!=0||progress[i]>=targets[i];
                    Card(new Rect(24,y,312,77),Surface);
                    if(achieved)Fill(new Rect(39,y+21,26,26),Accent,AchievementCheckIcon());

                    Label(new Rect(76,y+4,248,27),names[i],TextStyle(18,Ink,true));
                    Label(new Rect(76,y+29,248,22),goals[i]+" · "+Number(achieved?targets[i]:System.Math.Min(progress[i],targets[i]))+"/"+Number(targets[i]),TextStyle(12,Muted));
                    Rounded(new Rect(82,y+59,236,6),new Color(.19f,.11f,.12f,.65f),2f);
                    float ratio=achieved?1f:Mathf.Clamp01((float)progress[i]/targets[i]);
                    if(ratio>0)Rounded(new Rect(82,y+59,236*ratio,6),Accent,2f);
                }
                cardOffset=0;
                if(achievementPage>0&&Action(new Rect(24,527,72,42),"",icon:BackArrowIcon())){achievementPage--;redraw=true;}
                Label(new Rect(100,527,160,42),(achievementPage+1)+" / "+pages,caption);
                if(achievementPage+1<pages&&Action(new Rect(264,527,72,42),"",icon:AchievementNextArrowIcon())){achievementPage++;redraw=true;}
                if(BackButton())Navigate(Page.Home);
            }
            else if(page==Page.Statistics)
            {
                IconLabel(new Rect(16,105,328,40),T("Statistics","Статистика"),menuTitle,statisticsIcon,29);
                long matches=(long)stats.completed+stats.abandoned;
                string[] labels={T("Finished / quit","Завершено / выход"),T("Average points","В среднем очков"),T("Max combo","Макс. комбо"),T("Cleared stacks","Собрано конструкций"),T("Play time (min)","Время игры (мин)")};
                string[] values={stats.completed+" / "+stats.abandoned,matches==0?"-":Number(stats.totalScore/matches,0),System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0).ToString(),Clears.ToString(),Number((stats.totalSeconds+(stats.active?stats.current.seconds:0))/60,1)};
                cardOffset=reducedEffects?0:12*(1-Ease(Mathf.Clamp01((Time.unscaledTime-pageEntered)/.22f)));
                Card(new Rect(24,151,312,100),Surface);
                
                Label(new Rect(24,157,312,23),T("Personal best","Личный рекорд"),smallCaps);
                IconLabel(new Rect(36,181,288,60),Number(best),scoreStyle,trophyIcon,39,9);
                for(int i=0;i<labels.Length;i++)
                {
                    cardOffset=reducedEffects?0:12*(1-Ease(Mathf.Clamp01((Time.unscaledTime-pageEntered-(1+i/2)*.04f)/.22f)));
                    int x=24+i%2*160,y=260+i/2*105;
                    int width=i==4?312:152;
                    Card(new Rect(x,y,width,94),Surface);
                    Label(new Rect(x+3,y+10,width-6,25),labels[i],smallCaps);
                    Label(new Rect(x+3,y+38,width-6,44),values[i],metric);
                }
                cardOffset=0;
                if(BackButton())Navigate(statsReturn);
            }
            else if(page==Page.End)
            {
                DrawEndScreen();
            }
        }
        private IconRegion achievementCheckIcon;
        private IconRegion AchievementCheckIcon()
        {
            if(achievementCheckIcon!=null)return achievementCheckIcon;
            // Original HardArtcore SimpleIcons filled check, embedded to retain the asset in all builds.
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.LoadImage(System.Convert.FromBase64String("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"),true);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            achievementCheckIcon=new IconRegion{texture=texture,uv=new Rect(0,0,1,1)};
            return achievementCheckIcon;
        }
        private IconRegion achievementNextArrowIcon;
        private IconRegion AchievementNextArrowIcon()
        {
            if(achievementNextArrowIcon!=null)return achievementNextArrowIcon;
            var back=BackArrowIcon();
            achievementNextArrowIcon=new IconRegion{texture=back.texture,uv=new Rect(back.uv.x+back.uv.width,back.uv.y,-back.uv.width,back.uv.height)};
            return achievementNextArrowIcon;
        }
    }
}
