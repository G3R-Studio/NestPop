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
            Fill(rect,new Color(0,0,0,.93f),Texture2D.whiteTexture);
        }
        private void DrawNewPopup()
        {
            drawingSettings=true;settingsFirstButton=buttonCursor;
            DrawPopupBackdrop();
            bool paused=page==Page.Play;
            const float height=218;float top=(660-height)*.5f+(paused?extraHeight*.30f:0);
            Color face=Surface;
            Color shadow=new Color32(47,30,27,255);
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
            Color popupFace=Surface;
            Color popupShadow=new Color32(47,30,27,255);
            Color popupButton=ButtonColor;
            Rounded(new Rect(24,top+5,312,height),popupShadow,1f);
            Card(new Rect(24,top,312,height),popupFace);
            Label(new Rect(62,top+15,236,42),T("Settings","Настройки"),menuTitle);
            if(Action(new Rect(289,top+12,34,34),"",false,popupButton,icon:closeIcon)){CloseSettings();drawingSettings=false;return;}
            if(Action(new Rect(62,top+72,56,56),"",sound,null,icon:sound?soundOnIcon:soundOffIcon,silent:true))
            {sound=!sound;if(!sound){if(audioSource!=null)audioSource.Stop();}else {
                if(audioSource==null)BuildAudio();
                Play(buttonClip);}PlayerPrefs.SetInt("nestpop.sound",sound?1:0);PlayerPrefs.Save();}
            if(Action(new Rect(152,top+72,56,56),"",vibration,null,icon:vibration?vibrationOnIcon:vibrationOffIcon))
            {vibration=!vibration;PlayerPrefs.SetInt("nestpop.vibration",vibration?1:0);PlayerPrefs.Save();if(vibration)ShortHaptic(true);}
            if(Action(new Rect(242,top+72,56,56),russian?"Ru":"En",false,popupButton,22))
            {russian=!russian;PlayerPrefs.SetInt("nestpop.ru",russian?1:0);PlayerPrefs.Save();}
            Label(new Rect(46,top+132,88,23),T("Sound","Звук"),caption);
            Label(new Rect(136,top+132,88,23),T("Vibration","Вибрация"),caption);
            Label(new Rect(226,top+132,88,23),T("Language","Язык"),caption);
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
                DrawNestedMark(center,122,turn,spread);
                return;
            }
            if(page==Page.Home)
            {
                DrawRaisedIcon(Around(new Vector2(327,28),26),new Color32(222,222,222,255),gear);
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
                if(BackButton())Navigate(Page.Home);
                return;
            }
            if(page==Page.NestXO){DrawNestXO();return;}
            if(page==Page.Modes)DrawWordmark(new Vector2(180,70),.86f,1);
            else if(page!=Page.End)DrawWordmark(new Vector2(180,49),.64f,1);
            if(page==Page.Modes)
            {
                Label(new Rect(0,153,360,44),T("Game modes","Режимы игры"),menuTitle);
                var puzzleCard=new Rect(24,204,312,118);
                Card(puzzleCard,Surface);
                // Miniature board uses the same baked shape art as gameplay.
                Rounded(new Rect(36,216,94,94),ButtonColor,.85f,Relief.Recessed);
                for(int i=0;i<9;i++)
                {
                    var cell=new Rect(40+i%3*29,220+i/3*29,27,27);
                    Rounded(cell,Surface,.85f,Relief.Raised);
                    if(i==2||i==6)continue;
                    var shape=i%3==0?Shape.Square:i%3==1?Shape.Triangle:Shape.Diamond;
                    int outer=i%3+1;
                    var piece=new Rect(cell.x+1,cell.y+1,25,25);
                    for(int layer=outer;layer>=0;layer--)
                        if(layer==outer||i%2==0)Fill(piece,Color.white,sprites[(int)shape,layer]);
                }
                Label(new Rect(136,216,188,32),T("Puzzles","Головоломки"),TextStyle(23,Ink,FontWeight.Black));
                Label(new Rect(136,250,188,22),T("Completed: ","Пройдено: ")+Number(dailyWins),smallCaps);
                Label(new Rect(136,273,188,18),T("Clear the board","Очисти поле"),caption);
                Label(new Rect(136,291,188,18),T("Fixed pieces","Фиксированные фигуры"),caption);
                if(Action(puzzleCard,"",invisible:true)){StartChallenge(Mode.Daily);return;}
                var sprintCard=new Rect(24,340,312,106);
                Card(sprintCard,Surface);
                // Sprint artwork combines the existing timer icon and game pieces.
                Rounded(new Rect(36,352,94,77),ButtonColor,.85f,Relief.Recessed);
                Fill(new Rect(40,392,33,33),Color.white,sprites[(int)Shape.Triangle,2]);
                Fill(new Rect(94,387,32,32),Color.white,sprites[(int)Shape.Square,1]);
                Fill(new Rect(59,357,48,48),new Color32(113,235,174,255),boltIcon);
                Label(new Rect(136,350,188,32),T("Sprint","Спринт")+" "+sprintLevel,TextStyle(25,Ink,FontWeight.Black));
                Label(new Rect(136,385,188,22),Number(SprintGoal)+T(" pts"," очков"),smallCaps);
                Label(new Rect(136,407,188,22),SprintDuration+T(" sec"," сек")+" · "+SprintLimit+T(" pieces"," фигур"),caption);
                if(Action(sprintCard,"",invisible:true)){StartChallenge(Mode.Sprint);return;}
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
                    int y=174+slot*84;bool achieved=(achievementMask&(1<<i))!=0||progress[i]>=targets[i];
                    Card(new Rect(24,y,312,77),Surface);
                    if(achieved)Label(new Rect(30,y+7,44,55),"✓",TextStyle(25,Accent,true));

                    Label(new Rect(76,y+4,248,27),names[i],TextStyle(18,Ink,true));
                    Label(new Rect(76,y+29,248,22),goals[i]+" · "+Number(achieved?targets[i]:System.Math.Min(progress[i],targets[i]))+"/"+Number(targets[i]),TextStyle(12,Muted));
                    Rounded(new Rect(82,y+59,236,6),new Color(.19f,.11f,.12f,.65f),2f);
                    float ratio=achieved?1f:Mathf.Clamp01((float)progress[i]/targets[i]);
                    if(ratio>0)Rounded(new Rect(82,y+59,236*ratio,6),Accent,2f);
                }
                if(achievementPage>0&&Action(new Rect(24,527,72,42),"<")){achievementPage--;redraw=true;}
                Label(new Rect(100,527,160,42),(achievementPage+1)+" / "+pages,caption);
                if(achievementPage+1<pages&&Action(new Rect(264,527,72,42),">")){achievementPage++;redraw=true;}
                if(BackButton())Navigate(Page.Home);
            }
            else if(page==Page.Statistics)
            {
                IconLabel(new Rect(16,105,328,40),T("Statistics","Статистика"),menuTitle,statisticsIcon,29);
                long matches=(long)stats.completed+stats.abandoned;
                string[] labels={T("Finished / quit","Завершено / выход"),T("Average points","В среднем очков"),T("Max combo","Макс. комбо"),T("Cleared stacks","Собрано конструкций"),T("Play time (min)","Время игры (мин)")};
                string[] values={stats.completed+" / "+stats.abandoned,matches==0?"-":Number(stats.totalScore/matches,0),System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0).ToString(),Clears.ToString(),Number((stats.totalSeconds+(stats.active?stats.current.seconds:0))/60,1)};
                Card(new Rect(24,151,312,100),Surface);
                
                Label(new Rect(24,157,312,23),T("Personal best","Личный рекорд"),smallCaps);
                IconLabel(new Rect(36,181,288,60),Number(best),scoreStyle,trophyIcon,39,9);
                for(int i=0;i<labels.Length;i++)
                {
                    int x=24+i%2*160,y=260+i/2*105;
                    int width=i==4?312:152;
                    Card(new Rect(x,y,width,94),Surface);
                    Label(new Rect(x+3,y+10,width-6,25),labels[i],smallCaps);
                    Label(new Rect(x+3,y+38,width-6,44),values[i],metric);
                }
                if(BackButton())Navigate(statsReturn);
            }
            else if(page==Page.End)
            {
                DrawEndScreen();
            }
        }
    }
}
