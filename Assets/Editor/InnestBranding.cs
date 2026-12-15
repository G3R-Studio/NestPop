using System.IO;
using UnityEditor;
using UnityEditor.Build;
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
            // Remove only the obsolete generated menu copy from the previous revision.
            const string runtimePath="Assets/Resources/INNEST-Menu-Icon.png";
            if(File.Exists(runtimePath))AssetDatabase.DeleteAsset(runtimePath);
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST custom icon applied. Verify Android adaptive and iOS platform-specific icons separately.");
        }
    }
}
