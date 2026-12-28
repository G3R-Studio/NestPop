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
        private static uint NewSessionSeed()
        {
            uint seed=System.BitConverter.ToUInt32(System.Guid.NewGuid().ToByteArray(),0);
            return seed==0?1u:seed;
        }
        private void Restart()
        {
            if(mode!=Mode.Classic){StartChallenge(mode,true);return;}
            if(stats.active && game!=null)stats.Finish(game.Score,true);
            stats.Start();checkpoint=0;LoadThemeProgress(true);
            game = new Game(NewSessionSeed());
#if UNITY_EDITOR
            if(logGeneratorTrays)Debug.Log("[NestPop Generator] "+game.LastGeneration);
#endif
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;recordCelebrated=false;
            hasSession=true; Persist(); Navigate(Page.Play);
        }
        private static uint PuzzleSeed(int level)
        {
            uint h=unchecked((uint)level*0x9e3779b9u);h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;h=unchecked(h*0x846ca68bu);h^=h>>16;
            return h==0?1u:h;
        }
        private void StartChallenge(Mode next,bool restart=false)
        {
            if(mode==Mode.Classic){Persist();classicGame=game;classicOver=over;classicSession=hasSession;}
            mode=next;bool freshRun=false;
            if(next==Mode.Daily)
            {
                puzzleLevel=dailyWins+1;
                if(restart||!puzzleSession||!Game.TryLoad(PlayerPrefs.GetString("nestpop.puzzle.save",""),out game)||!game.IsDailyPuzzle||game.IsOver)
                    {game=Game.CreateDaily(PuzzleSeed(puzzleLevel),puzzleLevel);freshRun=true;}
                over=game.IsOver;
            }
            else
            {
                sprintLevel=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.sprint.level",1),1,1000000);
                sprintWon=false;sprintSaveClock=0;
                sprintMoves=PlayerPrefs.GetInt("nestpop.sprint.moves",0);
                sprintSeconds=PlayerPrefs.GetFloat("nestpop.sprint.seconds",0);
                if(restart||!sprintSession||sprintMoves<0||sprintMoves>=SprintLimit||
                    float.IsNaN(sprintSeconds)||sprintSeconds<=0||sprintSeconds>SprintDuration||
                    !Game.TryLoad(PlayerPrefs.GetString("nestpop.sprint.save",""),out game)||game.IsDailyPuzzle||game.AdaptiveDifficulty||game.IsOver||game.Score>=SprintGoal)
                {game=new Game(NewSessionSeed(),false);sprintMoves=0;sprintSeconds=SprintDuration;freshRun=true;}
                over=false;
            }
            challengeSummary=new MatchRecord();
            if(!freshRun)
                try{challengeSummary=JsonUtility.FromJson<MatchRecord>(PlayerPrefs.GetString(next==Mode.Daily?"nestpop.puzzle.summary":"nestpop.sprint.summary",""))??new MatchRecord();}catch(System.ArgumentException){}
            LoadThemeProgress(freshRun);
            hasSession=!over;source=hover=flash=moveTarget=-1;moveTime=-10;
            moving=completed=destinationBefore=null;trayTime=Time.unscaledTime;
            SaveChallenge();Navigate(over?Page.End:Page.Play);
        }
        private void ExitToHome()
        {
            // Never leave a temporary lesson board attached to the real session.
            if(InLesson){EndTutorial(false);return;}
            Persist();
            if(mode!=Mode.Classic)
            {
                game=classicGame;over=classicOver;hasSession=classicSession;classicGame=null;mode=Mode.Classic;
                moveTarget=flash=-1;moveTime=-10;LoadThemeProgress(!hasSession);
            }
            Navigate(Page.Home);
        }
    }
}
