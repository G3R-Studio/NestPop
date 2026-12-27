using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private AudioClip geroClip;
        private const string SoundRoot="Audio/Softpop/wav/";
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
            pickClip=LoadSound("hover/hover_01");yield return null;
            placeClip=LoadSound("drop/drop_01");yield return null;
            returnClip=LoadSound("cancel/cancel_01");yield return null;
            buttonClip=LoadSound("tap/tap_01");yield return null;
            clearClip=LoadSound("pop/pop_02");yield return null;
            mergeClip=LoadSound("pop/pop_01");
            mergeThirdClip=mergeClip;yield return null;
            geroClip=LoadSound("confirm/confirm_02");yield return null;
        }
        private void Play(AudioClip clip)
        {
            if(!sound||appPaused||audioSource==null||clip==null)return;
            float volume=clip==buttonClip?.32f:clip==pickClip?.38f:clip==returnClip?.35f:clip==clearClip?.75f:clip==mergeClip?.65f:clip==geroClip?.5f:.55f;
            audioSource.PlayOneShot(clip,volume);
        }
    }
}
