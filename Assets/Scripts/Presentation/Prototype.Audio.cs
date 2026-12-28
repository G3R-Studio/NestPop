using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private AudioClip geroClip, placeAltClip;
        private AudioSource clearAudioSource;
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
            mergeThirdClip=mergeClip;yield return null;
            placeAltClip=LoadSound("place_alt");yield return null;
        }
        private void Play(AudioClip clip)
        {
            if(!sound||appPaused||audioSource==null||clip==null)return;
            float now=Time.unscaledTime;
            if(clip==clearClip){if(now-lastClearTime<.10f)return;lastClearTime=now;}
            if(clip==buttonClip){if(now-lastButtonTime<.075f)return;lastButtonTime=now;}
            if(clip==placeClip&&placeAltClip!=null&&Random.value<.5f)clip=placeAltClip;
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
