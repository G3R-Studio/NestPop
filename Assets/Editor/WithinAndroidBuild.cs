using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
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
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.None;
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
            if(Path.GetExtension(path)==".apk")
            {
                // Remove only known Unity-generated APK companions, never keys or AABs.
                string folder=Path.GetDirectoryName(path);
                foreach(string file in Directory.GetFiles(folder,"NestPop*.symbols.zip"))File.Delete(file);
                foreach(string dir in Directory.GetDirectories(folder,"NestPop*_BackUpThisFolder_ButDontShipItWithYourGame"))Directory.Delete(dir,true);
                foreach(string dir in Directory.GetDirectories(folder,"NestPop*_BurstDebugInformation_DoNotShip"))Directory.Delete(dir,true);
            }
        }

        [MenuItem("Nest Pop/Build APK")]
        public static void Build()=>BuildArtifact(false);

        public static void BuildBundle()=>BuildArtifact(true);

        private static void BuildArtifact(bool bundle)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK/NDK and OpenJDK for this Unity version in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android || BuildProfile.GetActiveBuildProfile()!=null)
            {
                SessionState.SetInt(PendingKey,bundle?2:1);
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
            BuildActive(bundle);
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
            BuildActive(pending==2);
        }
        private static void BuildActive(bool bundle)
        {
            ValidateReleaseSigning();
            Configure();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("Enable a valid game scene in Build Profiles.");
            string output=Path.GetFullPath(bundle?BundleOutput:Output);
            string format=bundle?"AAB":"APK";
            Debug.Log("Nest Pop: starting Android build to "+output);
            PrepareOutput(output);
            BuildReport report;
            bool previousBundle=EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle=bundle;
                report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=scenes,locationPathName=output,target=BuildTarget.Android,
                    options=BuildOptions.None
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
                foreach(string file in Directory.GetFiles(Path.GetDirectoryName(output),"NestPop*.symbols.zip"))File.Delete(file);
                foreach(string dir in Directory.GetDirectories(Path.GetDirectoryName(output),"NestPop*_BackUpThisFolder_ButDontShipItWithYourGame"))Directory.Delete(dir,true);
                foreach(string dir in Directory.GetDirectories(Path.GetDirectoryName(output),"NestPop*_BurstDebugInformation_DoNotShip"))Directory.Delete(dir,true);
                if(File.Exists(output+".idsig"))File.Delete(output+".idsig");
            }
            Debug.Log("Nest Pop "+format+": " + Path.GetFullPath(output) + " (" + report.summary.totalSize + " bytes)");
        }
    }
}
