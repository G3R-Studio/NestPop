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
        [MenuItem("INNEST/Branding/Apply Icon")]
        public static void ApplyIcon()
        {
            if(!File.Exists(IconPath))
                throw new UnityEditor.Build.BuildFailedException("Missing custom INNEST icon: "+IconPath);
            AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if(importer!=null)
            {
                importer.textureType=TextureImporterType.Default;
                importer.mipmapEnabled=false;
                importer.maxTextureSize=1024;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if(icon==null)throw new UnityEditor.Build.BuildFailedException("Could not import INNEST icon.");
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
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(35,65,78,255);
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
            foreach(var slot in adaptive)slot.SetTextures(bg,icon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android,AndroidPlatformIconKind.Adaptive,adaptive);
            if(adaptive.Length==0)throw new BuildFailedException("No Android adaptive icon slots available.");
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.SplashScreen.showUnityLogo=false;
            PlayerSettings.SplashScreen.backgroundColor=new Color32(66,105,167,255);
            // Remove only the obsolete generated menu copy from the previous revision.
            const string runtimePath="Assets/Resources/INNEST-Menu-Icon.png";
            if(File.Exists(runtimePath))AssetDatabase.DeleteAsset(runtimePath);
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST custom icon applied. Verify Android adaptive and iOS platform-specific icons separately.");
        }
    }
}
