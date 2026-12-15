using System.IO;
using UnityEditor;
using UnityEngine;

namespace Within.Editor
{
    public static class InnestBranding
    {
        private const string IconPath="Assets/Branding/INNEST-Icon.png";
        [MenuItem("INNEST/Branding/Generate and Apply Icon")]
        public static void ApplyIcon()
        {
            const int n=1024;
            var t=new Texture2D(n,n,TextureFormat.RGB24,false);
            var pixels=new Color[n*n];
            Color[] colors={new Color32(137,169,231,255),new Color32(229,135,150,255),new Color32(243,182,100,255),new Color32(119,208,174,255)};
            float[] radii={.82f,.57f,.32f};
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;
                Color bg=Color.Lerp(new Color32(49,62,81,255),new Color32(56,83,91,255),(v+1)*.5f);
                float d=(Mathf.Max(Mathf.Abs(u),Mathf.Abs(v))+.16f*Mathf.Min(Mathf.Abs(u),Mathf.Abs(v)))/.78f;
                for(int j=0;j<3;j++)
                {
                    float edge=Mathf.Min(radii[j]-d,d-(radii[j]-.15f));
                    bg=Color.Lerp(bg,colors[j],Mathf.Clamp01(edge*n*.39f));
                }
                bg=Color.Lerp(bg,colors[3],Mathf.Clamp01((.12f-d)*n*.39f));
                pixels[y*n+x]=bg;
            }
            t.SetPixels(pixels);t.Apply();
            Directory.CreateDirectory("Assets/Branding");
            File.WriteAllBytes(IconPath,t.EncodeToPNG());Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if(importer!=null){importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.maxTextureSize=1024;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();}
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            int[] sizes=PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Unknown);
            var icons=new Texture2D[Mathf.Max(1,sizes.Length)];
            for(int i=0;i<icons.Length;i++)icons[i]=icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,icons);
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST icon generated and assigned to default application icons. Platform-specific adaptive icons require store verification.");
        }
    }
}
