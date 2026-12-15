using System.IO;
using UnityEditor;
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
            var sizes=PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Unknown);
            var icons=new Texture2D[Mathf.Max(1,sizes.Length)];
            for(int i=0;i<icons.Length;i++)icons[i]=icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,icons);
            // Supply the custom artwork to the runtime menu without changing the loader.
            const string runtimePath="Assets/Resources/INNEST-Menu-Icon.png";
            Directory.CreateDirectory("Assets/Resources");
            File.Copy(IconPath,runtimePath,true);
            AssetDatabase.ImportAsset(runtimePath,ImportAssetOptions.ForceSynchronousImport);
            var menuImporter=AssetImporter.GetAtPath(runtimePath) as TextureImporter;
            if(menuImporter!=null)
            {
                menuImporter.mipmapEnabled=false;
                menuImporter.maxTextureSize=512;
                menuImporter.textureCompression=TextureImporterCompression.Compressed;
                menuImporter.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST custom icon applied. Verify Android adaptive and iOS platform-specific icons separately.");
        }
    }
}
