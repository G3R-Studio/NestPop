using UnityEngine;
namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private readonly AudioManager audio=new AudioManager();
        private bool sound {get=>audio.sound;set=>audio.sound=value;}
        private bool music {get=>audio.music;set=>audio.music=value;}
        private AudioSource audioSource=>audio.audioSource;
        private AudioClip pickClip=>audio.pickClip;
        private AudioClip placeClip=>audio.placeClip;
        private AudioClip clearClip=>audio.clearClip;
        private AudioClip returnClip=>audio.returnClip;
        private AudioClip buttonClip=>audio.buttonClip;
        private AudioClip mergeClip=>audio.mergeClip;
        private void TickMusic()=>audio.TickMusic(transform,bootReady,AppInactive);
        private void SuspendMusic()=>audio.SuspendMusic();
        private void StopEffects()=>audio.StopEffects();
        private void BuildAudio()=>audio.BuildAudio(gameObject);
        private System.Collections.IEnumerator PrepareAudio()=>audio.PrepareAudio(gameObject);
        private void Play(AudioClip clip)=>audio.Play(clip,AppInactive,page==Page.Play?clearCombo:0);
        private void ToggleMusic()
        {
            music=!music;
            if(!music)SuspendMusic();else TickMusic();
            PlayerPrefs.SetInt("nestpop.music",music?1:0);FlushSave();
        }
        private void ToggleSound()
        {
            sound=!sound;
            if(!sound)StopEffects();
            else {if(audioSource==null)BuildAudio();Play(buttonClip);}
            PlayerPrefs.SetInt("nestpop.sound",sound?1:0);FlushSave();
        }
    }
}
