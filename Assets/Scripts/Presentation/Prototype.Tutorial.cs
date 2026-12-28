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
        private static readonly string[] LessonBoards={
            "-,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,0:1:1,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,1:1:0,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,2:3:1,-,-,-,-,-,-,-,-,-,-",
            "0:3:1,1:2:2,2:3:2,3:1:1,1:0:0,2:1:1,0:2:2,4:2:2,2:0:0,1:3:3,0:1:1,5:1:1,4:2:2,5:3:3,3:0:0,4:0:0"
        };
        private static readonly string[] LessonTrays={
            "0:3:3,1:2:2,2:1:1",
            "0:0:0,1:3:3,2:2:2",
            "1:2:2,2:2:2,0:0:0",
            "2:0:0,1:1:1,0:2:2",
            "0:0:0,1:1:1,2:2:2"
        };
        private static int LessonTarget(int step)=>step==4?0:Game.BoardWidth+1;
        private void BeginTutorial()
        {
            Persist();
            regularGame=game;regularOver=over;regularSession=hasSession;lessonReturn=page;
            LoadLesson(0);
        }
        private void LoadLesson(int step)
        {
            string board=LessonBoards[step];
            string snapshot="10;7;0;0;"+board+";"+LessonTrays[step]+";0;0;-;0";
            if(!Game.TryLoad(snapshot,out var demo)){EndTutorial(false);return;}
            lesson=step;game=demo;over=false;source=hover=flash=moveTarget=-1;
            moving=completed=destinationBefore=null;moveTime=-10;
            trayTime=lessonTime=Time.unscaledTime;Navigate(Page.Play);
        }
        private void EndTutorial(bool finished)
        {
            game=regularGame;over=regularOver;hasSession=regularSession;lesson=-1;
            regularGame=null;source=hover=flash=moveTarget=-1;moveTime=-10;
            moving=completed=destinationBefore=null;
            if(finished){tutorialDone=true;PlayerPrefs.SetInt("nestpop.tutorial.v1",1);FlushSave();}
            if(finished&&lessonReturn==Page.Home&&!hasSession){Restart();return;}
            Navigate(lessonReturn);
        }
        private string LessonHint()
        {
            switch(lesson)
            {
                case 0:return T("Drag the ring into the glowing cell","Перетащи кольцо в подсвеченную клетку");
                case 1:return T("Drag the small piece inside the matching ring","Перетащи маленькую фигуру внутрь кольца");
                case 2:return T("Add another layer from below. Board pieces stay in place.","Добавь слой снизу. Фигуры на поле остаются на месте.");
                case 3:return T("Complete four layers to clear the cell","Собери четыре слоя, чтобы освободить клетку");
                default:return T("Complete the highlighted stack to make room","Собери выделенную фигуру, чтобы освободить место");
            }
        }
        private bool LessonSource(int i)=>!InLesson||i==0;
        private void LessonGuide()
        {
            if(!InLesson||moveTarget>=0)return;
            var a=TrayRect(0);
            var b=BoardRect(LessonTarget(lesson));
            float pulse=reducedEffects?.48f:.35f+.25f*Mathf.Sin(Time.unscaledTime*5);
            Fill(Around(a.center,76),new Color(.4f,.7f,1,pulse),glow);
            Fill(b,new Color(.35f,1,.75f,pulse),panel);
            if(source<0&&!reducedEffects)
            {
                float t=Mathf.PingPong((Time.unscaledTime-lessonTime)*.75f,1);
                var p=Vector2.Lerp(a.center,b.center,t);
                Fill(Around(p,24),new Color(1,1,1,.7f),glow);
                Fill(Around(p,8),Color.white,panel);
            }
        }
    }
}
