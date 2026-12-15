using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Android;
using UnityEngine;

namespace Within.Editor
{
    public static class InnestBranding
    {
        private const string IconPath="Assets/Branding/INNEST-Custom-Icon.png";
        [MenuItem("Nest Pop/Branding/Apply Icon")]
        public static void ApplyIcon()
        {
            if(!File.Exists(IconPath))
                throw new UnityEditor.Build.BuildFailedException("Missing custom Nest Pop icon: "+IconPath);
            AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if(importer!=null)
            {
                importer.textureType=TextureImporterType.Default;
                importer.mipmapEnabled=false;
                importer.isReadable=true;
                importer.maxTextureSize=1024;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if(icon==null)throw new UnityEditor.Build.BuildFailedException("Could not import Nest Pop icon.");
            var sizes=PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown,IconKind.Any);
            if(sizes.Length>0)
            {
                var icons=new Texture2D[sizes.Length];
                for(int i=0;i<icons.Length;i++)icons[i]=icon;
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown,icons,IconKind.Any);
            }
            // Unity 6.6 Android builds require explicit adaptive foreground/background.
            const string backgroundPath="Assets/Branding/INNEST-Android-Background.png";
            var background=new Texture2D(8,8,TextureFormat.RGB24,false);
            var pixels=new Color[64];
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(184,75,43,255);
            background.SetPixels(pixels);background.Apply();
            File.WriteAllBytes(backgroundPath,background.EncodeToPNG());Object.DestroyImmediate(background);
            AssetDatabase.ImportAsset(backgroundPath,ImportAssetOptions.ForceSynchronousImport);
            var bgImporter=AssetImporter.GetAtPath(backgroundPath) as TextureImporter;
            if(bgImporter!=null)
            {
                bgImporter.textureType=TextureImporterType.Default;
                bgImporter.mipmapEnabled=false;
                bgImporter.textureCompression=TextureImporterCompression.Uncompressed;
                bgImporter.ClearPlatformTextureSettings("Android");
                bgImporter.SaveAndReimport();
            }
            var bg=AssetDatabase.LoadAssetAtPath<Texture2D>(backgroundPath);
            var adaptive=PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android,AndroidPlatformIconKind.Adaptive);
            // The source is a complete illustration, not an adaptive foreground.
            // Keep the colored artwork inside Android's central circular safe area.
            const string foregroundPath="Assets/Branding/INNEST-Android-Foreground.png";
            const int side=432;
            const float artScale=.64f;
            var foreground=new Texture2D(side,side,TextureFormat.RGBA32,false);
            var fgPixels=new Color[side*side];
            for(int y=0;y<side;y++)for(int x=0;x<side;x++)
            {
                float u=((x+.5f)/side-.5f)/artScale+.5f;
                float v=((y+.5f)/side-.5f)/artScale+.5f;
                if(u<=0||u>=1||v<=0||v>=1)continue;
                Color sample=icon.GetPixelBilinear(u,v);
                // Blend the terracotta illustration into the separate background.
                // Preserve blue, pink, gold and mint, including their dark outlines.
                float redDominance=sample.r-Mathf.Max(sample.g,sample.b);
                float warmBackground=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.24f,redDominance))
                    *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.35f,sample.r-sample.b))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.78f,sample.g)));
                float edge=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
                sample.a*=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.045f))*(1-warmBackground);
                // Remove the source's black pre-rounded corners.
                if(Mathf.Max(sample.r,Mathf.Max(sample.g,sample.b))<.055f)sample.a=0;
                fgPixels[y*side+x]=sample;
            }
            foreground.SetPixels(fgPixels);foreground.Apply();
            File.WriteAllBytes(foregroundPath,foreground.EncodeToPNG());Object.DestroyImmediate(foreground);
            AssetDatabase.ImportAsset(foregroundPath,ImportAssetOptions.ForceSynchronousImport);
            var fgImporter=AssetImporter.GetAtPath(foregroundPath) as TextureImporter;
            if(fgImporter!=null)
            {
                fgImporter.textureType=TextureImporterType.Default;
                fgImporter.mipmapEnabled=false;
                fgImporter.alphaIsTransparency=true;
                fgImporter.textureCompression=TextureImporterCompression.Uncompressed;
                fgImporter.ClearPlatformTextureSettings("Android");
                fgImporter.SaveAndReimport();
            }
            var fg=AssetDatabase.LoadAssetAtPath<Texture2D>(foregroundPath);
            foreach(var slot in adaptive)slot.SetTextures(bg,fg);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android,AndroidPlatformIconKind.Adaptive,adaptive);
            if(adaptive.Length==0)throw new BuildFailedException("No Android adaptive icon slots available.");
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.SplashScreen.showUnityLogo=false;
            PlayerSettings.SplashScreen.backgroundColor=new Color32(128,96,82,255);
            AssetDatabase.SaveAssets();
            Debug.Log("Nest Pop custom icon applied. Verify Android adaptive and iOS platform-specific icons separately.");
        }
    }
}
