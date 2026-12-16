using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Within.Editor
{
#if UNITY_ANDROID
    // Add the normal Android permission to Unity's generated library manifest.
    public sealed class InnestHapticManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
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
    public static class WithinAndroidBuild
    {
        public const string Version = "1.0.0";
        public const string PackageId = "com.g3rstudio.innest";
        public const string Output = "Builds/Android/NestPop.apk";
        public const string BundleOutput = "Builds/Android/NestPop.aab";

        public static void Configure()
        {
            PlayerSettings.companyName = "G3R-Studio";
            PlayerSettings.productName = "Nest Pop";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = 17;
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
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.SymbolTable;
            UnityEditor.Android.UserBuildSettings.DebugSymbols.format = Unity.Android.Types.DebugSymbolFormat.Zip;
#endif
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            // Preserve the developer's locally configured release signing credentials.
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            InnestBranding.ApplyIcon();
            AssetDatabase.SaveAssets();
            Debug.Log("Nest Pop Android settings applied. Existing signing configuration preserved.");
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
            // Unity can produce symbols with a versioned name shared by APK and AAB.
            // Those archives are not part of the installable artifact; preserve them rather
            // than deleting a different format's diagnostics or user files.
        }

        [MenuItem("Nest Pop/Android/Build APK")]
        public static void Build()=>BuildArtifact(false);

        [MenuItem("Nest Pop/Android/Build AAB (Google Play)")]
        public static void BuildBundle()=>BuildArtifact(true);

        private static void BuildArtifact(bool bundle)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK/NDK and OpenJDK for this Unity version in Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Could not switch to Android.");
            ValidateReleaseSigning();
            Configure();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("Enable a valid game scene in Build Profiles.");
            string output=bundle?BundleOutput:Output;
            string format=bundle?"AAB":"APK";
            PrepareOutput(output);
            BuildReport report;
            bool previousBundle=EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle=bundle;
                report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=scenes,locationPathName=output,target=BuildTarget.Android,
                    options=BuildOptions.DetailedBuildReport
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
            WriteSizeReport(output);
            Debug.Log("Nest Pop "+format+": " + Path.GetFullPath(output) + " (" + report.summary.totalSize + " bytes)");
        }
        [MenuItem("Nest Pop/Android/Analyze APK Size")]
        public static void Analyze()
        {
            string path=EditorUtility.OpenFilePanel("Select APK","Builds/Android","apk");
            if(!string.IsNullOrEmpty(path))WriteSizeReport(path);
        }
        private static void WriteSizeReport(string path)
        {
            var report=new StringBuilder();
            report.AppendLine("Artifact: "+Path.GetFileName(path));
            report.AppendLine("File size (bytes): "+new FileInfo(path).Length);
            using(var file=File.OpenRead(path))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                var files=zip.Entries.Where(e=>!string.IsNullOrEmpty(e.Name)).ToArray();
                report.AppendLine("\nGroups (compressed bytes):");
                foreach(var group in files.GroupBy(e=>e.FullName.Split('/')[0]).OrderByDescending(g=>g.Sum(e=>e.CompressedLength)))
                    report.AppendLine(group.Sum(e=>e.CompressedLength)+"\t"+group.Key);
                report.AppendLine("\nLargest entries (compressed / uncompressed bytes):");
                foreach(var entry in files.OrderByDescending(e=>e.CompressedLength).Take(100))
                    report.AppendLine(entry.CompressedLength+"\t"+entry.Length+"\t"+entry.FullName);
            }
            string destination=Path.ChangeExtension(path,Path.GetExtension(path).TrimStart('.')+".size-report.txt");
            File.WriteAllText(destination,report.ToString());
            Debug.Log("Nest Pop artifact size report: "+Path.GetFullPath(destination));
        }
    }
}
