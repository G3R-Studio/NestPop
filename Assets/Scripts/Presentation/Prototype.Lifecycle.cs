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
        private void OnApplicationQuit(){Persist();if(saveDue>=0)FlushSave();}
        private void SyncLifecycle(bool inactive)
        {
            if(!lifecycle.Transition(inactive))return;
            redraw=true;
            if(inactive)
            {
                SuspendMusic();StopEffects();
                source=hover=activeFinger=-1;returning=null;clickedButton=-1;
                Persist();if(saveDue>=0)FlushSave();
            }
            else {ConfigureFramePacing();nextAtmosphereFrame=0;}
        }
        private void OnApplicationFocus(bool focus)
        {
            SyncLifecycle(appPaused||!focus);
        }
        private void OnApplicationPause(bool paused)
        {
            appPaused=paused;SyncLifecycle(AppInactive);
            if(paused&&page==Page.Play&&!over&&!InLesson&&!settingsOpen)Settings();
        }
        private void Settings()
        {
            if(settingsOpen)return;
            if(page==Page.Play){source=hover=activeFinger=-1;returning=null;Persist();}
            popupOpenedAt=Time.unscaledTime;popupClosedAt=-100f;
            settingsOpen=true;settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            foreach(var button in uiButtons)button.interactable=false;
        }
        private void CloseSettings()
        {
            popupClosedAt=settingsOpen&&!confirmNewOpen?Time.unscaledTime:-100f;
            settingsOpen=false;settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            
            foreach(var button in uiButtons)button.interactable=false;
        }
    }
}
