using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private System.Collections.IEnumerator PrewarmAchievements()
        {
            // Use the real renderer and physical font sizes; never show or activate a menu.
            // No frame is yielded while the temporary page is selected.
            for(int i=0;i<4;i++)
            {
                if(page!=Page.Splash)yield break;
                int savedPage=achievementPage;
                Page saved=page;
                imageCursor=panelCursor=textCursor=buttonCursor=drawOrder=0;
                try
                {
                    page=Page.Achievements;achievementPage=i;
                    DrawMenu();
                    FinishFrame();
                    Canvas.ForceUpdateCanvases();
                }
                finally
                {
                    page=saved;achievementPage=savedPage;
                    imageCursor=panelCursor=textCursor=buttonCursor=drawOrder=0;
                    DrawMenu();
                    FinishFrame();
                    redraw=true;
                }
                yield return null;
            }
        }
        private string[] achievementNamesCache;
        private string[] achievementGoalsCache;
        private bool achievementCacheRussian;
        private void RefreshAchievementLanguage()
        {
            if(achievementCacheRussian==russian)return;
            achievementCacheRussian=russian;achievementNamesCache=null;achievementGoalsCache=null;
        }
        private string[] AchievementNames(){RefreshAchievementLanguage();return achievementNamesCache??(achievementNamesCache=new string[]{T("First nest","Первое гнездо"),T("Collector","Коллекционер"),T("Nest expert","Мастер вложений"),T("Architect","Архитектор"),
                    T("Deep thinker","Стратег"),T("Master","Мастер"),T("Champion","Чемпион"),T("Legend","Легенда"),
                    T("Double clear","Двойной успех"),T("Five in a row","Пять подряд"),T("Unstoppable","Неудержимый"),T("Veteran","Ветеран"),
                    T("Puzzle solver","Решатель"),T("Puzzle expert","Знаток головоломок"),T("Sprinter","Спринтер"),T("Marathoner","Марафонец")});}
        private string[] AchievementGoals(){RefreshAchievementLanguage();return achievementGoalsCache??(achievementGoalsCache=new string[]{T("Clear stacks","Собрать фигуры"),T("Clear stacks","Собрать фигуры"),T("Clear stacks","Собрать фигуры"),T("Clear stacks","Собрать фигуры"),
                    T("High score","Рекорд"),T("High score","Рекорд"),T("High score","Рекорд"),T("High score","Рекорд"),
                    T("Best combo","Лучшее комбо"),T("Best combo","Лучшее комбо"),T("Best combo","Лучшее комбо"),T("Finish games","Завершить партии"),
                    T("Puzzles solved","Решено головоломок"),T("Puzzles solved","Решено головоломок"),T("Sprint wins","Победы спринта"),T("Sprint wins","Победы спринта")});}
        private long[] AchievementProgress(){long combo=System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0);
                return new long[]{Clears,Clears,Clears,Clears,best,best,best,best,combo,combo,combo,stats.completed,dailyWins,dailyWins,sprintWins,sprintWins};}
        private static readonly long[] AchievementTargets={1,50,250,1500,10000,50000,250000,1000000,2,5,12,100,5,50,5,50};
        private int UnlockedMask()
        {
            if(stats==null)return 0;
            var progress=AchievementProgress();int mask=0;
            for(int i=0;i<AchievementTargets.Length;i++)if(progress[i]>=AchievementTargets[i])mask|=1<<i;
            return mask;
        }
        private void CheckAchievements()
        {
            int mask=UnlockedMask(),fresh=mask&~achievementMask;
            achievementMask|=mask;
            for(int i=0;i<AchievementTargets.Length;i++)if((fresh&(1<<i))!=0)achievementQueue.Enqueue(i);
            if(fresh!=0)PlayerPrefs.SetInt("nestpop.achievement.mask",achievementMask);
        }
        private void DrawAchievementToast(float now)
        {
            if(activeAchievement>=0&&now-achievementAt>=2.8f)activeAchievement=-1;
            if(activeAchievement<0&&achievementQueue.Count>0){activeAchievement=achievementQueue.Dequeue();achievementAt=now;}
            if(activeAchievement<0)return;
            float age=now-achievementAt,opacity=Ease(age/.18f)*(1-Ease((age-2.5f)/.3f));
            float y=page==Page.Play?72:12;
            y-=reducedEffects?0:12*(1-opacity);
            Color bg=new Color32(82,51,43,255);bg.a=opacity;
            Rounded(new Rect(24,y,312,58),bg,1f,Relief.Raised);
            if(medalIcon!=null)AccentIcon(new Rect(36,y+12,32,32),medalIcon,opacity);
            Label(new Rect(76,y+4,244,20),T("Achievement unlocked","Достижение открыто"),TextStyle(11,new Color32(255,215,95,255),FontWeight.Bold),opacity);
            Label(new Rect(76,y+24,244,28),AchievementNames()[activeAchievement],TextStyle(19,Ink,true),opacity);
        }
        private string DurationText(float seconds)
        {
            int value=Mathf.Max(0,Mathf.FloorToInt(seconds));
            return (value/60).ToString("00")+":"+(value%60).ToString("00");
        }
        private void EndMetric(Rect r,string label,string value)
        {
            Label(new Rect(r.x,r.y,r.width,20),label,TextStyle(11,Muted,FontWeight.Medium));
            Label(new Rect(r.x,r.y+21,r.width,32),value,TextStyle(22,Ink,FontWeight.Bold));
        }
        private void DrawEndScreen()
        {
            bool classic=mode==Mode.Classic;
            bool success=mode==Mode.Sprint?sprintWon:mode==Mode.Daily&&game.DailySolved;
            float t=reducedEffects?1:Ease((Time.unscaledTime-pageEntered)/.85f);
            var summary=classic?(stats.lastFinished??new MatchRecord()):challengeSummary;
            DrawWordmark(new Vector2(180,49),.64f,1);
            Label(new Rect(12,104,336,43),classic?T("Game over","Игра окончена"):
                success?T("Victory!","Победа!"):T("Challenge ended","Испытание окончено"),TextStyle(28,Ink,true));
            Card(new Rect(24,156,312,280),Surface);
            IconLabel(new Rect(42,172,276,24),classic&&game.Score>0&&game.Score>=best?T("Personal best","Личный рекорд"):T("Final score","Итоговый счёт"),smallCaps,trophyIcon,20);
            Label(new Rect(40,197,280,72),Number(t>=1?game.Score:(long)(game.Score*(double)t)),TextStyle(54,Ink,FontWeight.Black));
            Label(new Rect(40,270,280,26),classic?T("Best  ","Рекорд  ")+Number(best):!success?T("Try again","Попробуй ещё"):mode==Mode.Sprint?T("Goal  ","Цель  ")+Number(SprintGoal):T("Solved","Решено"),TextStyle(15,!classic&&!success?new Color32(255,111,111,255):new Color32(255,215,146,255),FontWeight.Medium));
            Rounded(new Rect(44,304,272,1),new Color(1,1,1,.16f));
            EndMetric(new Rect(42,316,92,55),T("Best combo","Комбо"),"×"+summary.combo);
            EndMetric(new Rect(134,316,92,55),T("Cleared","Собрано"),Number(summary.clears));
            EndMetric(new Rect(226,316,92,55),T("Time","Время"),DurationText(summary.seconds));
            Label(new Rect(40,386,280,32),T("Moves: ","Ходов: ")+Number(summary.moves),caption);
            if(Action(new Rect(42,451,276,52),mode==Mode.Daily&&game.DailySolved?T("Next puzzle","Следующая задача"):mode==Mode.Sprint&&sprintWon?T("Next sprint","Следующий спринт"):T("Play again","Играть снова"),true,null,22,flatIcon:refreshIcon)){Restart();return;}
            if(Action(new Rect(42,515,276,44),T("Share score","Поделиться результатом"),flatIcon:shareIcon)&&!sharing)StartCoroutine(ShareResult());
            if(Action(new Rect(42,571,276,44),T("Main menu","Главное меню"),flatIcon:homeIcon)){ExitToHome();return;}
            if(Time.unscaledTime-shareNoticeAt<2f)Label(new Rect(12,622,336,25),T("Result copied","Результат скопирован"),caption);
        }
        private System.Collections.IEnumerator ShareResult()
        {
            sharing=true;
            string message="Nest Pop - "+T("My score: ","Мой результат: ")+Number(game.Score)+" · G3R Studio";
            while(page==Page.End&&!reducedEffects&&Time.unscaledTime-pageEntered<.85f)yield return null;
            if(page!=Page.End){sharing=false;yield break;}
            yield return new WaitForEndOfFrame();
            if(page!=Page.End){sharing=false;yield break;}
            byte[] png=null;
            Texture2D card=null;
            try
            {
                var safe=Screen.safeArea;float scale=canvasScale;
                int x=Mathf.RoundToInt(safe.x+(safe.width-360*scale)/2+18*scale);
                int y=Mathf.RoundToInt(safe.yMax-VisualY(442)*scale);
                int w=Mathf.Min(Screen.width-x,Mathf.RoundToInt(324*scale));
                int h=Mathf.Min(Screen.height-y,Mathf.RoundToInt(426*scale));
                if(x>=0&&y>=0&&w>0&&h>0){card=new Texture2D(w,h,TextureFormat.RGB24,false);card.ReadPixels(new Rect(x,y,w,h),0,0);card.Apply();png=card.EncodeToPNG();}
            }
            catch(System.Exception ex){Debug.LogWarning("Nest Pop card capture: "+ex.Message);}
            finally{if(card!=null)Destroy(card);}
            ShareNative(message,png);
            sharing=false;redraw=true;
        }
        private void ShareNative(string message,byte[] png)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var intent=new AndroidJavaObject("android.content.Intent","android.intent.action.SEND"))
                using(var version=new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    intent.Call<AndroidJavaObject>("setType","text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra","android.intent.extra.TEXT",message).Dispose();
                    if(png!=null&&version.GetStatic<int>("SDK_INT")>=29)
                    {
                        try
                        {
                            using(var media=new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                            using(var collection=media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                            using(var resolver=activity.Call<AndroidJavaObject>("getContentResolver"))
                            using(var values=new AndroidJavaObject("android.content.ContentValues"))
                            {
                                values.Call("put","_display_name","NestPop_"+System.DateTime.UtcNow.Ticks+".png");
                                values.Call("put","mime_type","image/png");
                                values.Call("put","relative_path","Pictures/Nest Pop");
                                using(var uri=resolver.Call<AndroidJavaObject>("insert",collection,values))
                                {
                                    if(uri!=null)
                                    {
                                        try
                                        {
                                            using(var output=resolver.Call<AndroidJavaObject>("openOutputStream",uri)){output.Call("write",png);output.Call("close");}
                                            intent.Call<AndroidJavaObject>("putExtra","android.intent.extra.STREAM",uri).Dispose();
                                            intent.Call<AndroidJavaObject>("addFlags",1).Dispose();
                                            intent.Call<AndroidJavaObject>("setType","image/png").Dispose();
                                        }
                                        catch{resolver.Call<int>("delete",uri,null,null);throw;}
                                    }
                                }
                            }
                        }
                        catch(System.Exception ex){Debug.LogWarning("Nest Pop image sharing: "+ex.Message);}
                    }
                    using(var cls=new AndroidJavaClass("android.content.Intent"))
                    using(var chooser=cls.CallStatic<AndroidJavaObject>("createChooser",intent,T("Share score","Поделиться результатом")))
                        activity.Call("startActivity",chooser);
                }
                return;
            }
            catch(System.Exception ex){Debug.LogWarning("Nest Pop sharing: "+ex.Message);}
#endif
            if(png!=null)
                try{System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath,"NestPop-score.png"),png);}catch(System.Exception){}
            GUIUtility.systemCopyBuffer=message;
            shareNoticeAt=Time.unscaledTime;
        }
    }
}
