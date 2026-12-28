using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private AudioClip placeAltClip;
        private readonly System.Random audioRandom=new System.Random();
        private AudioSource clearAudioSource, musicSource;
        private bool music=true, musicStarted, musicSuspended;
        private const float MusicVolume=.035f;
        private void TickMusic()
        {
            if(!bootReady||AppInactive)return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if(musicSource==null && !(Input.GetMouseButtonDown(0)||Input.touchCount>0||Input.anyKeyDown))return;
#endif
            if(!music)return;
            if(musicSource==null)
            {
                var clip=Resources.Load<AudioClip>("Audio/JoyfulCountryside");
                if(clip==null){Debug.LogWarning("Nest Pop: missing background music");music=false;return;}
                var host=new GameObject("Background Music");host.transform.SetParent(transform,false);
                musicSource=host.AddComponent<AudioSource>();
                musicSource.playOnAwake=false;musicSource.spatialBlend=0;musicSource.loop=true;
                musicSource.clip=clip;musicSource.volume=0;
            }
            if(!musicStarted){musicSource.Play();musicStarted=true;}
            else if(musicSuspended){musicSource.UnPause();musicSuspended=false;}
            musicSource.volume=Mathf.MoveTowards(musicSource.volume,MusicVolume,MusicVolume*Time.unscaledDeltaTime/2f);
        }
        private void SuspendMusic()
        {
            if(musicSource==null||!musicStarted||musicSuspended)return;
            musicSource.Pause();musicSuspended=true;musicSource.volume=0;
        }
        private void ToggleMusic()
        {
            music=!music;
            if(!music)SuspendMusic();else TickMusic();
            PlayerPrefs.SetInt("nestpop.music",music?1:0);FlushSave();
        }
        private float lastButtonTime = -10f;
        private float lastClearTime = -10f;
        private const string SoundRoot="Audio/NestPopUI/";
        private static AudioClip LoadSound(string path)
        {
            var clip=Resources.Load<AudioClip>(SoundRoot+path);
            if(clip==null)Debug.LogWarning("Nest Pop: missing sound "+path);
            return clip;
        }
        private void BuildAudio()
        {
            if(audioSource!=null)return;
            var work=PrepareAudio();while(work.MoveNext()){}
        }
        private System.Collections.IEnumerator PrepareAudio()
        {
            if(audioSource!=null)yield break;
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;
            audioSource.spatialBlend=0;
            audioSource.pitch=1f;
            clearAudioSource=gameObject.AddComponent<AudioSource>();
            clearAudioSource.playOnAwake=false;
            clearAudioSource.spatialBlend=0;
            var lowPass=gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency=5800f;
            lowPass.lowpassResonanceQ=1f;
            pickClip=LoadSound("pick");yield return null;
            placeClip=LoadSound("place");yield return null;
            returnClip=LoadSound("return");yield return null;
            buttonClip=LoadSound("button");yield return null;
            clearClip=LoadSound("clear");yield return null;
            mergeClip=LoadSound("merge");
            yield return null;
            placeAltClip=LoadSound("place_alt");yield return null;
        }
        private void StopEffects()
        {
            if(audioSource!=null)audioSource.Stop();
            if(clearAudioSource!=null)clearAudioSource.Stop();
        }
        private void ToggleSound()
        {
            sound=!sound;
            if(!sound)StopEffects();
            else {if(audioSource==null)BuildAudio();Play(buttonClip);}
            PlayerPrefs.SetInt("nestpop.sound",sound?1:0);FlushSave();
        }
        private void Play(AudioClip clip)
        {
            if(!sound||AppInactive||audioSource==null||clip==null)return;
            float now=Time.unscaledTime;
            if(clip==clearClip){if(now-lastClearTime<.10f)return;lastClearTime=now;}
            if(clip==buttonClip){if(now-lastButtonTime<.075f)return;lastButtonTime=now;}
            if(clip==placeClip&&placeAltClip!=null&&audioRandom.NextDouble()<.5)clip=placeAltClip;
            float volume=clip==buttonClip?.14f:clip==pickClip?.13f:clip==returnClip?.14f:clip==clearClip?.34f:clip==mergeClip?.26f:.22f;
            if(clip==clearClip && clearAudioSource!=null)
            {
                int tier=page==Page.Play?Mathf.Clamp(clearCombo-1,0,8):0;
                clearAudioSource.Stop();
                clearAudioSource.pitch=1f+tier*.012f;
                clearAudioSource.PlayOneShot(clip,volume+tier*.008f);
                return;
            }
            audioSource.PlayOneShot(clip,volume);
        }
    }
}
