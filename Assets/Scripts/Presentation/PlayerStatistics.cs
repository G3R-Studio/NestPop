using System;
using UnityEngine;

namespace NestPop.Presentation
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
        private const string Key="nestpop.stats.v1";
        public int completed, abandoned, maxCombo, totalClears;
        public double totalScore, totalSeconds;
        
        public MatchRecord current=new MatchRecord();
        public MatchRecord lastFinished;
        public bool active;
        public static PlayerStatistics Load()
        {
            try
            {
                var s=JsonUtility.FromJson<PlayerStatistics>(PlayerPrefs.GetString(Key,""));
                if(s!=null && s.current!=null){s.Normalize();return s;}
            }
            catch(ArgumentException){}
            return new PlayerStatistics();
        }
        private static int AddCount(int a,int b)=>(int)Math.Min(int.MaxValue,(long)Math.Max(0,a)+Math.Max(0,b));
        private static double NonnegativeFinite(double value)=>double.IsNaN(value)||double.IsInfinity(value)?0:Math.Max(0,value);
        private static void NormalizeRecord(MatchRecord record)
        {
            if(record==null)return;
            record.score=Math.Max(0L,record.score);
            record.combo=Math.Max(0,record.combo);
            record.clears=Math.Max(0,record.clears);
            record.moves=Math.Max(0,record.moves);
            record.seconds=(float)NonnegativeFinite(record.seconds);
        }
        private void Normalize()
        {
            completed=Math.Max(0,completed);abandoned=Math.Max(0,abandoned);
            maxCombo=Math.Max(0,maxCombo);totalClears=Math.Max(0,totalClears);
            totalScore=NonnegativeFinite(totalScore);totalSeconds=NonnegativeFinite(totalSeconds);
            NormalizeRecord(current);NormalizeRecord(lastFinished);
        }
        public void Start()
        {current=new MatchRecord();active=true;}
        public void Tick(float dt)
        {if(active && dt>0 && !float.IsInfinity(dt))current.seconds=(float)Math.Min(float.MaxValue,(double)current.seconds+dt);}
        public void Move(long score,int combo,bool clear)
        {
            if(!active)return;
            current.moves=AddCount(current.moves,1);current.score=Math.Max(0L,score);
            current.combo=Math.Max(current.combo,combo);
            if(clear)current.clears=AddCount(current.clears,1);
        }
        public void Finish(long score,bool quit)
        {
            if(!active)return;
            active=false;
            if(quit && current.moves==0 && score==0)return;
            current.score=score;current.abandoned=quit;
            current.date=DateTime.UtcNow.ToString("yyyy-MM-dd");
            if(quit)abandoned=AddCount(abandoned,1);else completed=AddCount(completed,1);
            totalScore+=score;totalSeconds+=current.seconds;
            totalClears=AddCount(totalClears,current.clears);maxCombo=Math.Max(maxCombo,current.combo);
            lastFinished=current;
            current=new MatchRecord();
        }
        public void Save()
        {PlayerPrefs.SetString(Key,JsonUtility.ToJson(this));}
    }
}
