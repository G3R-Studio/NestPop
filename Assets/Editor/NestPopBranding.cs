using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Android;
using UnityEngine;

namespace NestPop.Editor
{
    public static class NestPopBranding
    {
        private const string IconPath="Assets/Branding/NestPop-Custom-Icon.png";
        private static void WriteGeneratedIcon(string path,Texture2D texture)
        {
            var bytes=texture.EncodeToPNG();
            if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(bytes))
            {
                File.WriteAllBytes(path,bytes);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            }
            else if(AssetImporter.GetAtPath(path)==null)
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
        public static void ApplyIcon()
        {
            if(!File.Exists(IconPath))
                throw new UnityEditor.Build.BuildFailedException("Missing custom Nest Pop icon: "+IconPath);
            if(AssetImporter.GetAtPath(IconPath)==null)AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if(importer!=null&&(importer.textureType!=TextureImporterType.Default||importer.mipmapEnabled||!importer.isReadable||importer.maxTextureSize!=1024||importer.textureCompression!=TextureImporterCompression.Uncompressed))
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
            const string backgroundPath="Assets/Branding/NestPop-Android-Background.png";
            var background=new Texture2D(8,8,TextureFormat.RGB24,false);
            var pixels=new Color[64];
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(184,75,43,255);
            background.SetPixels(pixels);background.Apply();
            try{WriteGeneratedIcon(backgroundPath,background);}finally{Object.DestroyImmediate(background);}
            var bgImporter=AssetImporter.GetAtPath(backgroundPath) as TextureImporter;
            if(bgImporter!=null&&(bgImporter.textureType!=TextureImporterType.Default||bgImporter.mipmapEnabled||bgImporter.textureCompression!=TextureImporterCompression.Uncompressed||bgImporter.GetPlatformTextureSettings("Android").overridden))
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
            const string foregroundPath="Assets/Branding/NestPop-Android-Foreground.png";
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
            try{WriteGeneratedIcon(foregroundPath,foreground);}finally{Object.DestroyImmediate(foreground);}
            var fgImporter=AssetImporter.GetAtPath(foregroundPath) as TextureImporter;
            if(fgImporter!=null&&(fgImporter.textureType!=TextureImporterType.Default||fgImporter.mipmapEnabled||!fgImporter.alphaIsTransparency||fgImporter.textureCompression!=TextureImporterCompression.Uncompressed||fgImporter.GetPlatformTextureSettings("Android").overridden))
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
        }
    }
}
