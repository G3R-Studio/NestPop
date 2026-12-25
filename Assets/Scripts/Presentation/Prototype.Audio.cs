using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        // Original procedural audio: no downloaded samples or external dependencies.
        private const int AudioRate=24000;
        private static double Hz(int midi)=>440.0*System.Math.Pow(2,(midi-69)/12.0);
        private static void Voice(float[] buffer,int offset,float duration,int midi,float volume)
        {
            int length=Mathf.Min(Mathf.RoundToInt(duration*AudioRate),buffer.Length-offset);
            double f=Hz(midi);
            for(int i=0;i<length;i++)
            {
                double t=i/(double)AudioRate,u=i/(double)length;
                double env=System.Math.Min(1,t/.008)*System.Math.Exp(-5*u)*System.Math.Min(1,(1-u)*12);
                double phase=2*System.Math.PI*f*t;
                double wave=System.Math.Sin(phase)+.16*System.Math.Sin(phase*2)+.055*System.Math.Sin(phase*3.01);
                buffer[offset+i]+=(float)(wave*env*volume);
            }
        }
        private static AudioClip Sequence(string name,float duration,int[] notes,float spacing,float volume)
        {
            var samples=new float[Mathf.CeilToInt(AudioRate*duration)];
            for(int i=0;i<notes.Length;i++)
                Voice(samples,Mathf.RoundToInt(i*spacing*AudioRate),Mathf.Min(.38f,duration-i*spacing),notes[i],volume);
            return Clip(name,samples);
        }
        private static AudioClip Clip(string name,float[] samples)
        {
            var clip=AudioClip.Create(name,samples.Length,1,AudioRate,false);clip.SetData(samples,0);return clip;
        }
        private void BuildAudio()
        {
            if(audioSource!=null)return;
            var work=PrepareAudio();while(work.MoveNext()){}
        }
        private System.Collections.IEnumerator PrepareAudio()
        {
            if(audioSource!=null)yield break;
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
            pickClip=Sequence("Lift",.12f,new[]{72},0,.13f);yield return null;
            placeClip=Sequence("Set",.17f,new[]{55,67},.035f,.11f);yield return null;
            returnClip=Sequence("Return",.20f,new[]{65,60},.055f,.07f);yield return null;
            buttonClip=Sequence("UI tap",.11f,new[]{79},0,.065f);yield return null;
            clearClip=Sequence("Complete",.72f,new[]{60,64,67,72,76},.085f,.12f);yield return null;
            mergeClip=Sequence("Nest",.34f,new[]{60,67},.055f,.12f);yield return null;
            mergeThirdClip=Sequence("Nest third layer",.34f,new[]{62,69},.055f,.12f);yield return null;
        }
        private void Play(AudioClip clip)
        {if(sound&&!appPaused&&audioSource!=null&&clip!=null)audioSource.PlayOneShot(clip);}
    }
}
