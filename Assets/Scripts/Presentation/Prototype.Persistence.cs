using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private void FlushSave(){PlayerPrefs.Save();saveDue=-1;}
        private void QueueSave(){if(saveDue<0)saveDue=Time.unscaledTime+1f;}
        private void Persist(bool immediate=true)
        {
            if(!bootReady||game==null||InLesson)return;
            if(mode!=Mode.Classic){SaveChallenge(immediate);return;}
            PlayerPrefs.SetString(SaveKey,game.Save());
            PlayerPrefs.SetInt("nestpop.session.record",recordCelebrated?1:0);
            PlayerPrefs.SetString("nestpop.best",best.ToString());
            stats.Save();
            if(immediate)FlushSave();else QueueSave();
        }
        private void SaveChallenge(bool immediate=true)
        {
            if(mode==Mode.Daily)
            {
                puzzleSession=!over;
                PlayerPrefs.SetString("nestpop.puzzle.save",game.Save());
                PlayerPrefs.SetInt("nestpop.puzzle.active",puzzleSession?1:0);
                PlayerPrefs.SetInt("nestpop.puzzle.completed",dailyWins);
            }
            else if(mode==Mode.Sprint)
            {
                PlayerPrefs.SetInt("nestpop.sprint.wins",sprintWins);
                sprintSession=!over;
                PlayerPrefs.SetInt("nestpop.sprint.active",sprintSession?1:0);
                PlayerPrefs.SetInt("nestpop.sprint.moves",sprintMoves);
                PlayerPrefs.SetInt("nestpop.sprint.level",sprintWon?Mathf.Min(sprintLevel+1,1000000):sprintLevel);
                PlayerPrefs.SetFloat("nestpop.sprint.seconds",sprintSeconds);
                PlayerPrefs.SetString("nestpop.sprint.save",game.Save());
            }
            PlayerPrefs.SetString(mode==Mode.Daily?"nestpop.puzzle.summary":"nestpop.sprint.summary",JsonUtility.ToJson(challengeSummary));
            if(immediate)FlushSave();else QueueSave();
        }
    }
}
