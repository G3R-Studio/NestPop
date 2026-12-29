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
        private static Rect BoardRect(int i)=>new Rect(20+i%Game.BoardWidth*BoardPitch,174+i/Game.BoardWidth*BoardPitch,BoardCell,BoardCell);
        private Rect TrayRect(int i)
        {
            var safe=Screen.safeArea;
            float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Rect(60.5f+i*81,520+Mathf.Max(0,safe.height/scale-660)*.30f,77,85);
        }
        private int Hit(Vector2 p,bool tray)
        {
            if(tray&&Time.unscaledTime<trayTime)return -1;
            for(int i=0;i<(tray?Game.TraySize:Game.BoardSize);i++)
                if((tray?TrayRect(i):BoardRect(i)).Contains(p)) return i;
            return -1;
        }
        private Piece Held()=>source<0?null:game.Tray(source);
        private bool Legal(int i)
        {
            return (!InLesson||i==LessonTarget(lesson))&&game.CanMove(true,source,i);
        }
        private void Drop(int i)
        {
            if(!Legal(i))return;
            long old=game.Score;
            long visibleScore=DisplayedScore();
            var held=Held();
            var before=game.Board(i);
            var result=before==null?held:Piece.Join(held,before);
            bool refill=true;
            for(int j=0;j<Game.TraySize;j++)if(j!=source&&game.Tray(j)!=null)refill=false;
            if(game.Move(true,source,i))
            {
                over=game.IsOver;if(!InLesson)hasSession=!over;
                moveTarget=i;moveTime=Time.unscaledTime;moveStart=pointer;
                moving=held;destinationBefore=before;completed=result.Complete?result:null;
                gain=game.Score-old;
                clearCombo=game.Combo;
                if(gain>0){scoreFrom=visibleScore;scoreTo=game.Score;scoreTime=moveTime;scoreAward=gain;scoreClear=completed!=null;}
                if(completed!=null&&game.Combo>1)comboCelebrateAt=moveTime;
                if(refill)
                 {
                     float now=Time.unscaledTime;
                     bool changingTheme=!over&&!InLesson&&DesiredGameplayTheme()!=themeTarget;
                     if(changingTheme)TickTheme(now);
                     trayTime=changingTheme&&!reducedEffects?themeChangedAt+ThemeTransitionDuration:now;
                 }
#if UNITY_EDITOR
                if(refill&&logGeneratorTrays&&!InLesson&&mode==Mode.Classic)
                    Debug.Log("[NestPop Generator] "+game.LastGeneration);
#endif
                if(ShowPlayGero)
                {
                    if(completed!=null)SetGeroMood(game.Combo>1?GeroMood.Celebrate:GeroMood.Happy,game.Combo>1?1.2f:.9f);
                    else if(before!=null)SetGeroMood(GeroMood.Happy,.65f);
                }
                Play(completed!=null?clearClip:before!=null?mergeClip:placeClip);
                if(completed==null&&vibration)ShortHaptic(false);
                if(completed!=null)
                {
                    flash=i;flashTime=moveTime;
                    #if UNITY_ANDROID || UNITY_IOS
                    if(vibration)ShortHaptic(true);
                    #endif
                }
                if(!InLesson)
                {
                    if(mode==Mode.Classic){stats.Move(game.Score,game.Combo,completed!=null);if(over)stats.Finish(game.Score,false);if(game.Score>best&&!recordCelebrated){recordCelebrateAt=moveTime;recordCelebrated=true;if(ShowPlayGero)SetGeroMood(GeroMood.Celebrate,1.5f);}best=System.Math.Max(best,game.Score);}
                    else if(mode==Mode.Daily)
                    {
                        if(game.DailySolved&&dailyWins==puzzleLevel-1&&dailyWins<int.MaxValue-1)dailyWins++;
                    }
                    else
                    {
                        sprintMoves++;
                        sprintWon=game.Score>=SprintGoal;
                        over=over||sprintWon||sprintMoves>=SprintLimit;hasSession=!over;
                        if(sprintWon&&sprintWins<int.MaxValue)sprintWins++;
                    }
                    if(mode!=Mode.Classic){challengeSummary.moves++;challengeSummary.score=game.Score;challengeSummary.combo=Mathf.Max(challengeSummary.combo,game.Combo);if(completed!=null)challengeSummary.clears++;}
                    CheckAchievements();
                    Persist(over);
                }
            }
        }
        private bool ReadPointer(out Vector2 screen,out bool down,out bool held,out bool up,out bool touch)
        {
            screen=Vector2.zero;down=held=up=touch=false;
            if(Input.touchCount>0)
            {
                Touch p=Input.GetTouch(0);
                if(activeFinger>=0)
                {
                    bool found=false;
                    for(int i=0;i<Input.touchCount;i++)if(Input.GetTouch(i).fingerId==activeFinger){p=Input.GetTouch(i);found=true;break;}
                    if(!found)return false;
                }
                screen=p.position;down=p.phase==TouchPhase.Began;up=p.phase==TouchPhase.Ended;
                held=!up&&p.phase!=TouchPhase.Canceled;touch=true;return true;
            }
            if(activeFinger>=0)return false;
            screen=Input.mousePosition;down=Input.GetMouseButtonDown(0);held=Input.GetMouseButton(0);up=Input.GetMouseButtonUp(0);return true;

        }
        private Vector2 Logical(Vector2 screen)
        {
            var safe=Screen.safeArea;float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Vector2((screen.x-safe.x-(safe.width-360*scale)/2)/scale,
                (safe.yMax-screen.y)/scale-Mathf.Max(0,safe.height/scale-660)*.20f);
        }
        private void HandleCanvasInput()
        {
            if(settingsOpen||page!=Page.Play||game==null||over||(InLesson&&moveTarget>=0))return;
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(source>=0){BeginReturn();source=hover=activeFinger=-1;redraw=true;}return;}
            var pos=Logical(screen);
            if(down && source<0)
            {
                int t=Hit(pos,true);
                if(t>=0&&LessonSource(t)&&game.Tray(t)!=null){source=t;}
                else return;
                if(ReturningAt(source))returning=null;
                activeFinger=touch?Input.GetTouch(0).fingerId:-1;dragGrabPosition=pos;grabTime=Time.unscaledTime;Play(pickClip);
            }
            if(source<0)return;
            int previousHover=hover;
            pointer=pos+DragLiftOffset(pos);
            hover=(pos-dragGrabPosition).sqrMagnitude>=DragMoveThreshold*DragMoveThreshold?Hit(pointer,false):-1;
            if(previousHover!=hover||dragVisual!=Held()||up||!held)redraw=true;
            if(up){if(Legal(hover))Drop(hover);else BeginReturn();source=hover=activeFinger=-1;}
            else if(!held){BeginReturn();source=hover=activeFinger=-1;}
        }
        private void UpdateDragOverlay()
        {
            var p=page==Page.Play&&!settingsOpen&&!appPaused&&game!=null?Held():null;
            if(p==null)
            {
                if(dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(false);
                dragVisual=null;return;
            }
            if(!dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(true);
            // Sample the latest pointer for rendering only; release/validation stays in Update.
            Vector2 visual=pointer;
            if(ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch)&&held)
            {
                var pos=Logical(screen);
                visual=pos+DragLiftOffset(pos);
            }
            Vector2 position=root.anchoredPosition+new Vector2(visual.x,-VisualY(visual.y))*canvasScale;
            if(dragRoot.anchoredPosition!=position)dragRoot.anchoredPosition=position;
            float lift=reducedEffects?1.40f:Mathf.LerpUnclamped(77f/BoardCell,1.40f,Bounce((Time.unscaledTime-grabTime)/.18f));
            Vector3 visualScale=Vector3.one*(canvasScale*lift);
            if(dragRoot.localScale!=visualScale)dragRoot.localScale=visualScale;
            if(dragVisual==p)return;
            dragVisual=p;
            float side=BoardCell*.98f,outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:p.Shape==Shape.Star?outer*(1-Mathf.Cos(Mathf.PI/5))*.5f:0;
            Vector2 center=new Vector2(0,-offset*side/2);
            int k=0;
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center+new Vector2(2f,-4f),side,new Color(.10f,.15f,.25f,.40f));
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center,side,Color.white);
            for(;k<dragImages.Length;k++)dragImages[k].gameObject.SetActive(false);
        }
        private void SetDragLayer(int i,Texture texture,Vector2 center,float size,Color color)
        {
            var g=dragImages[i];var r=g.rectTransform;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.anchoredPosition=center;r.sizeDelta=new Vector2(size,size);
            g.texture=texture;g.color=color;g.gameObject.SetActive(true);
        }
    }
}
