using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private AudioClip geroClip, placeAltClip;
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
            var lowPass=gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency=6500f;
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
            if(clip==clearClip){if(Time.unscaledTime-lastClearTime<.08f)return;lastClearTime=Time.unscaledTime;}
            if(clip==placeClip&&placeAltClip!=null&&Random.value<.5f)clip=placeAltClip;
            float volume=clip==buttonClip?.18f:clip==pickClip?.16f:clip==returnClip?.16f:clip==clearClip?.30f:clip==mergeClip?.27f:.24f;
            audioSource.PlayOneShot(clip,volume);
        }
    }
}
