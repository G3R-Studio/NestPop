using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace NestPop.Editor
{
#if UNITY_ANDROID
    // Add the normal Android permission to Unity's generated library manifest.
    public sealed class NestPopHapticManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest=Path.Combine(path,"src/main/AndroidManifest.xml");
            if(!File.Exists(manifest))throw new BuildFailedException("Nest Pop: Android library manifest not found: "+manifest);
            var xml=new System.Xml.XmlDocument();
            xml.Load(manifest);
            const string ns="http://schemas.android.com/apk/res/android";
            var root=xml.DocumentElement;
            foreach(System.Xml.XmlNode node in root.SelectNodes("uses-permission"))
                if(node is System.Xml.XmlElement item&&item.GetAttribute("name",ns)=="android.permission.VIBRATE")return;
            var permission=xml.CreateElement("uses-permission");
            permission.SetAttribute("name",ns,"android.permission.VIBRATE");
            var application=root.SelectSingleNode("application");
            if(application!=null)root.InsertBefore(permission,application);else root.AppendChild(permission);
            xml.Save(manifest);
        }
    }
#endif
    public static class NestPopAndroidBuild
    {
        public const string PackageId = "com.g3rstudio.innest";
        public const string Output = "Builds/Android/NestPop.apk";
        public const string ProfilerOutput = "Builds/Android/NestPop-Profiler.apk";
        public const string BundleOutput = "Builds/Android/NestPop.aab";

        public static void Configure()
        {
            PlayerSettings.companyName = "G3R-Studio";
            PlayerSettings.productName = "Nest Pop";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            // Version and versionCode are managed in Project Settings, not reset during builds.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.High);
            // Minimal Android player: one entry point and one graphics backend.
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.minifyRelease = true;
#if UNITY_ANDROID
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.None;
            UnityEditor.Android.UserBuildSettings.DebugSymbols.format = Unity.Android.Types.DebugSymbolFormat.Zip;
#endif
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            // Preserve the developer's locally configured release signing credentials.
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            NestPopBranding.ApplyIcon();
            AssetDatabase.SaveAssets();
        }

        private static void PrepareAndroidTextures()
        {
            foreach(string path in AssetDatabase.GetAllAssetPaths())
            {
                if(!path.EndsWith(".png",System.StringComparison.OrdinalIgnoreCase))continue;
                bool shape=path.StartsWith("Assets/Resources/NestPopGenerated/shape_");
                bool gero=path.StartsWith("Assets/Resources/GERO/");
                bool icons=path=="Assets/Resources/UI/IconsAtlas.png";
                bool pattern=path=="Assets/Resources/NestPopGenerated/pattern.png";
                if(!shape&&!gero&&!icons&&!pattern)continue;
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null)continue;
                var settings=importer.GetPlatformTextureSettings("Android");
                var format=pattern?TextureImporterFormat.ASTC_6x6:TextureImporterFormat.ASTC_4x4;
                if(settings.overridden&&settings.format==format&&settings.compressionQuality==100&&
                   !settings.crunchedCompression&&settings.maxTextureSize==(shape?512:2048))continue;
                settings.overridden=true;
                settings.format=format;
                settings.maxTextureSize=shape?512:2048;
                settings.textureCompression=TextureImporterCompression.CompressedHQ;
                settings.compressionQuality=100;
                settings.crunchedCompression=false;
                importer.SetPlatformTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static void PrepareSdfAssets()
        {
            var shader=Shader.Find("TextMeshPro/Distance Field");
            if(shader==null)throw new BuildFailedException("Nest Pop: TMP Distance Field shader missing. Import TMP Essential Resources.");
            const string folder="Assets/Resources/NestPopSdf";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Resources","NestPopSdf");
            const string required="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя,+.×!:-/·";
            foreach(string weight in new[]{"Regular","Medium","Bold","Black"})
            {
                string path=folder+"/"+weight+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(path);
                if(existing!=null&&existing.material!=null&&existing.material.shader==shader&&existing.HasCharacters(required)&&existing.atlasPopulationMode==TMPro.AtlasPopulationMode.Static&&existing.atlasWidth==1024&&existing.atlasHeight==1024)continue;
                var font=Resources.Load<Font>("Fonts/Rubik-"+weight);
                if(font==null)throw new BuildFailedException("Nest Pop: missing Rubik "+weight);
                var asset=TMPro.TMP_FontAsset.CreateFontAsset(font,64,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024);
                if(asset==null||!asset.TryAddCharacters(required))
                {
                    if(asset!=null){foreach(var atlas in asset.atlasTextures)if(atlas!=null)Object.DestroyImmediate(atlas);if(asset.material!=null)Object.DestroyImmediate(asset.material);Object.DestroyImmediate(asset);}
                    asset=TMPro.TMP_FontAsset.CreateFontAsset(font,96,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048);
                    if(asset==null||!asset.TryAddCharacters(required))throw new BuildFailedException("Nest Pop: required SDF glyphs missing in "+weight);
                    Debug.LogWarning("Nest Pop: retaining full-size SDF atlas for "+weight);
                }
                asset.TryAddCharacters("%?!…—–’‘“”()[]#&★✓←→↑↓∞№=<>_@;|−");
                asset.atlasPopulationMode=TMPro.AtlasPopulationMode.Static;
                asset.material.shader=shader;
                asset.atlasTexture.filterMode=FilterMode.Bilinear;
                if(AssetDatabase.LoadMainAssetAtPath(path)!=null)AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(asset,path);
                foreach(var atlas in asset.atlasTextures)if(atlas!=null)AssetDatabase.AddObjectToAsset(atlas,asset);
                AssetDatabase.AddObjectToAsset(asset.material,asset);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        private static void ValidateReleaseSigning()
        {
            if (!PlayerSettings.Android.useCustomKeystore ||
                string.IsNullOrWhiteSpace(PlayerSettings.Android.keystoreName) ||
                string.IsNullOrWhiteSpace(PlayerSettings.Android.keyaliasName))
                throw new BuildFailedException("Nest Pop: configure Custom Keystore and Key Alias in Player > Android > Publishing Settings before building.");
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new BuildFailedException("Nest Pop: enter the keystore and key passwords in Publishing Settings. Passwords are not stored by this build script.");
        }

        private static void PrepareOutput(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Keep the other build format, Web output and signing files intact.
            if(File.Exists(path))File.Delete(path);
            string report=Path.ChangeExtension(path,Path.GetExtension(path).TrimStart('.')+".size-report.txt");
            if(File.Exists(report))File.Delete(report);
            foreach(string sidecar in new[]{path+".symbols.zip",path+".idsig"})
                if(File.Exists(sidecar))File.Delete(sidecar);
            if(Path.GetExtension(path)==".apk")
            {
                CleanApkCompanions(path);
            }
        }

        private static void CleanApkCompanions(string path)
        {
            string folder=Path.GetDirectoryName(path);
            foreach(string file in Directory.GetFiles(folder,"NestPop*.symbols.zip"))File.Delete(file);
            foreach(string dir in Directory.GetDirectories(folder,"NestPop*_BackUpThisFolder_ButDontShipItWithYourGame"))Directory.Delete(dir,true);
            foreach(string dir in Directory.GetDirectories(folder,"NestPop*_BurstDebugInformation_DoNotShip"))Directory.Delete(dir,true);
            if(File.Exists(path+".idsig"))File.Delete(path+".idsig");
        }

        [MenuItem("Nest Pop/Build APK")]
        public static void Build()=>BuildArtifact(false);

        [MenuItem("Nest Pop/Build APK (Profiler)")]
        public static void BuildProfiler()=>BuildArtifact(false,true);

        public static void BuildBundle()=>BuildArtifact(true);

        private static void BuildArtifact(bool bundle,bool profiler=false)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK/NDK and OpenJDK for this Unity version in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android || BuildProfile.GetActiveBuildProfile()!=null)
            {
                SessionState.SetInt(PendingKey,profiler?3:bundle?2:1);
                try
                {
                    if(BuildProfile.GetActiveBuildProfile()!=null)BuildProfile.SetActiveBuildProfile(null);
                    if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android &&
                       !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android))
                        throw new BuildFailedException("Could not switch to Android.");
                }
                catch { SessionState.EraseInt(PendingKey);throw; }
                QueuePending();
                return;
            }
            BuildActive(bundle,profiler);
        }

        private const string PendingKey="NestPop.AndroidBuild.Pending";
        [InitializeOnLoadMethod]
        private static void QueuePending()
        {
            if(SessionState.GetInt(PendingKey,0)==0)return;
            EditorApplication.update-=ResumeBuild;
            EditorApplication.update+=ResumeBuild;
        }
        private static void ResumeBuild()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)return;
            EditorApplication.update-=ResumeBuild;
            int pending=SessionState.GetInt(PendingKey,0);
            SessionState.EraseInt(PendingKey);
            if(pending==0)return;
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new BuildFailedException("Android switch did not complete. Select Android in Build Profiles and retry.");
            BuildActive(pending==2,pending==3);
        }
        private static void BuildActive(bool bundle,bool profiler)
        {
            ValidateReleaseSigning();
            Configure();
            PrepareAndroidTextures();
            PrepareSdfAssets();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("Enable a valid game scene in Build Profiles.");
            string output=Path.GetFullPath(profiler?ProfilerOutput:bundle?BundleOutput:Output);
            string format=profiler?"Profiler APK":bundle?"AAB":"APK";
            PrepareOutput(output);
            BuildReport report;
            bool previousBundle=EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle=bundle;
                report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=scenes,locationPathName=output,target=BuildTarget.Android,
                    options=BuildOptions.CompressWithLz4HC|BuildOptions.DetailedBuildReport|(profiler?(BuildOptions.Development|BuildOptions.ConnectWithProfiler):BuildOptions.None)
                });
            }
            catch { PrepareOutput(output);throw; }
            finally { EditorUserBuildSettings.buildAppBundle=previousBundle; }
            if (report.summary.result == BuildResult.Cancelled)
            {
                PrepareOutput(output);
                Debug.LogWarning("Nest Pop "+format+" build cancelled. See Editor.log for the reason; no successful new build is reported.");
                return;
            }
            if (report.summary.result != BuildResult.Succeeded)
            {
                PrepareOutput(output);
                throw new BuildFailedException("Nest Pop "+format+" build failed: " + report.summary.result);
            }
            if(!File.Exists(output)||new FileInfo(output).Length==0)
                throw new BuildFailedException("Unity reported success but the Android artifact is missing: "+output);
            if(!bundle)
            {
                CleanApkCompanions(output);
            }
            WriteSizeReport(report,output);
        }

        private static void WriteSizeReport(BuildReport report,string output)
        {
            var lines=new System.Collections.Generic.List<string>();
            lines.Add("Nest Pop build size report");
            lines.Add("Artifact bytes: "+new FileInfo(output).Length);
            lines.Add("Packed assets (Unity reported sizes, not ZIP contribution):");
            var entries=report.packedAssets.SelectMany(p=>p.contents)
                .GroupBy(a=>a.sourceAssetPath)
                .Select(g=>new {Path=g.Key,Bytes=g.Sum(a=>(decimal)a.packedSize)})
                .OrderByDescending(a=>a.Bytes);
            foreach(var entry in entries)lines.Add(entry.Bytes+"\t"+entry.Path);
            string path=Path.ChangeExtension(output,Path.GetExtension(output).TrimStart('.')+".size-report.txt");
            File.WriteAllLines(path,lines);
            Debug.Log("Nest Pop size report: "+path);
        }
    }
}
