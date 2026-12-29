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
        private long Clears=>(long)stats.totalClears+(stats.active?stats.current.clears:0);
        private int DesiredGameplayTheme()
        {
            return page==Page.Play&&!InLesson&&!over&&game!=null
                ? GameplayThemeCycle.Index(System.Math.Max(0,MatchScore-themeResetScore),true,themeSeed):0;
        }
        private void SnapTheme()
        {
            themeTarget=DesiredGameplayTheme();
            themeCurrent=themeFrom=GameplayPalettes[themeTarget];
            themeChangedAt=-10;
            if(trayTime>Time.unscaledTime)trayTime=Time.unscaledTime;
            RefreshBackground();
            redraw=true;
        }
        private bool TickTheme(float now)
        {
            int target=page==Page.Play&&over?themeTarget:DesiredGameplayTheme();
            if(target!=themeTarget)
            {
                themeFrom=themeCurrent;themeTarget=target;themeChangedAt=now;
            }
            if(now-themeChangedAt>=ThemeTransitionDuration)
            {
                themeCurrent=GameplayPalettes[themeTarget];
                RefreshBackground();
                return false;
            }
            float t=Mathf.Clamp01(((now-themeChangedAt)/ThemeTransitionDuration-.20f)/.58f);
            t=t*t*(3-2*t);
            themeCurrent=GameplayPalette.Blend(themeFrom,GameplayPalettes[themeTarget],t);
            RefreshBackground();
            return true;
        }
        private void RefreshBackground()
        {
            if(backgroundImage==null)return;
            bool menu=page!=Page.Play;
            if(!menu&&gameplayGradient==null)gameplayGradient=MakeGameplayGradient();
            Texture texture=menu?menuGradient:gameplayGradient;
            Color color=menu?Color.white:themeCurrent.background;
            if(backgroundImage.texture!=texture)backgroundImage.texture=texture;
            if(backgroundImage.color!=color)backgroundImage.color=color;
        }
        private void ResetCurrentTheme()
        {
            if(game==null)return;
            themeResetScore=MatchScore;
            // Manual reset never hides or respawns an existing tray.
            if(trayTime>Time.unscaledTime)trayTime=Time.unscaledTime-TrayEnterDuration-.12f;
            SaveThemeProgress();
            FlushSave();
            CloseSettings();
            TickTheme(Time.unscaledTime);
        }
    }
}
