using System;
using System.Collections.Generic;
using UnityEngine;

namespace Within.Presentation
{
    [Serializable]
    public sealed class MatchRecord
    {
        public long score;
        public int combo, clears, moves;
        public float seconds;
        public bool abandoned;
        public string date;
    }

    [Serializable]
    public sealed class PlayerStatistics
    {
        private const string Key="within.stats.v1";
        public int completed, abandoned, maxCombo, totalClears;
        public double totalScore, totalSeconds;
        public List<MatchRecord> history=new List<MatchRecord>();
        public MatchRecord current=new MatchRecord();
        public bool active;
        public static PlayerStatistics Load()
        {
            try
            {
                var s=JsonUtility.FromJson<PlayerStatistics>(PlayerPrefs.GetString(Key,""));
                if(s!=null && s.history!=null && s.current!=null)return s;
            }
            catch(ArgumentException){}
            return new PlayerStatistics();
        }
        public void Start()
        {current=new MatchRecord();active=true;}
        public void Tick(float dt)
        {if(active && dt>0)current.seconds+=dt;}
        public void Move(long score,int combo,bool clear)
        {
            if(!active)return;
            current.moves++;current.score=score;
            current.combo=Math.Max(current.combo,combo);
            if(clear)current.clears++;
        }
        public void Finish(long score,bool quit)
        {
            if(!active)return;
            active=false;
            if(quit && current.moves==0 && score==0)return;
            current.score=score;current.abandoned=quit;
            current.date=DateTime.UtcNow.ToString("yyyy-MM-dd");
            if(quit)abandoned++;else completed++;
            totalScore+=score;totalSeconds+=current.seconds;
            totalClears+=current.clears;maxCombo=Math.Max(maxCombo,current.combo);
            history.Insert(0,current);
            if(history.Count>20)history.RemoveRange(20,history.Count-20);
            current=new MatchRecord();
        }
        public void Save()
        {PlayerPrefs.SetString(Key,JsonUtility.ToJson(this));}
    }
}
