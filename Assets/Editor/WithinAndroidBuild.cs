using System;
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
    public static class WithinAndroidBuild
    {
        public const string Version = "1.0.0";
        public const string PackageId = "com.g3rstudio.innest";
        public const string Output = "Builds/Android/INNEST-1.0.0-beta.apk";

        [MenuItem("INNEST/Android/Apply Beta Settings")]
        public static void Configure()
        {
            PlayerSettings.companyName = "G3R-Studio";
            PlayerSettings.productName = "INNEST";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = 17;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.minifyRelease = true;
#if UNITY_ANDROID
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.SymbolTable;
            UnityEditor.Android.UserBuildSettings.DebugSymbols.format = Unity.Android.Types.DebugSymbolFormat.Zip;
#endif
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.keyaliasName = "";
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            InnestBranding.ApplyIcon();
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST Android Beta settings applied. Debug signing only; not a store release.");
        }

        [MenuItem("INNEST/Android/Release Preflight")]
        public static void ReleasePreflight()
        {
            var issues=new System.Collections.Generic.List<string>();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                issues.Add("Android Build Support unavailable.");
            if(!EditorBuildSettings.scenes.Any(s=>s.enabled&&File.Exists(s.path)))
                issues.Add("No enabled game scene.");
            if(!File.Exists("Assets/Branding/INNEST-Custom-Icon.png"))
                issues.Add("Launcher icon missing.");
            string keystore=Environment.GetEnvironmentVariable("INNEST_KEYSTORE");
            if(string.IsNullOrWhiteSpace(keystore)||!File.Exists(keystore))
                issues.Add("Upload keystore not configured.");
            foreach(string key in new[]{"INNEST_KEYSTORE_PASSWORD","INNEST_KEY_ALIAS","INNEST_KEY_PASSWORD"})
                if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)))
                    issues.Add(key+" not configured.");
            if(issues.Count>0)Debug.LogWarning("INNEST release preflight: "+string.Join("; ",issues));
            else Debug.Log("INNEST release preflight: local prerequisites found. Signature, SDK, tests and store compliance still require verification.");
        }

        private static void PrepareOutput(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Never leave an older artifact at the expected output path after a failed build.
            if(File.Exists(path))File.Delete(path);
            string sizeReport=Path.ChangeExtension(path,"size-report.txt");
            if(File.Exists(sizeReport))File.Delete(sizeReport);
        }

        [MenuItem("INNEST/Android/Build Beta APK")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK/NDK and OpenJDK for this Unity version in Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Could not switch to Android.");
            Configure();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("Enable a valid game scene in Build Profiles.");
            PrepareOutput(Output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes, locationPathName = Output, target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC | BuildOptions.DetailedBuildReport
            });
            if (report.summary.result == BuildResult.Cancelled)
            {
                Debug.LogWarning("INNEST APK build cancelled. See Editor.log for the reason; no successful new build is reported.");
                return;
            }
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("INNEST APK build failed: " + report.summary.result);
            WriteSizeReport(Output);
            Debug.Log("INNEST APK: " + Path.GetFullPath(Output) + " (" + report.summary.totalSize + " bytes)");
        }
        [MenuItem("INNEST/Android/Build Signed Release AAB")]
        public static void BuildReleaseBundle()
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Android Build Support is required.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Could not switch to Android.");
            string keystore=Environment.GetEnvironmentVariable("INNEST_KEYSTORE");
            string storePass=Environment.GetEnvironmentVariable("INNEST_KEYSTORE_PASSWORD");
            string alias=Environment.GetEnvironmentVariable("INNEST_KEY_ALIAS");
            string aliasPass=Environment.GetEnvironmentVariable("INNEST_KEY_PASSWORD");
            if(string.IsNullOrWhiteSpace(keystore)||!File.Exists(keystore)||string.IsNullOrEmpty(storePass)||
                string.IsNullOrWhiteSpace(alias)||string.IsNullOrEmpty(aliasPass))
                throw new BuildFailedException("Set INNEST_KEYSTORE, INNEST_KEYSTORE_PASSWORD, INNEST_KEY_ALIAS and INNEST_KEY_PASSWORD locally before launching Unity. Never commit signing secrets.");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled&&File.Exists(s.path)).Select(s=>s.path).ToArray();
            if(scenes.Length==0)throw new BuildFailedException("No enabled game scene.");
            Configure();
            const string output="Builds/Android/INNEST-1.0.0-release-candidate.aab";
            PrepareOutput(output);
            try
            {
                PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
                PlayerSettings.Android.useCustomKeystore=true;
                PlayerSettings.Android.keystoreName=Path.GetFullPath(keystore);
                PlayerSettings.Android.keystorePass=storePass;
                PlayerSettings.Android.keyaliasName=alias;
                PlayerSettings.Android.keyaliasPass=aliasPass;
                EditorUserBuildSettings.buildAppBundle=true;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=scenes,locationPathName=output,target=BuildTarget.Android,
                    options=BuildOptions.CompressWithLz4HC|BuildOptions.DetailedBuildReport
                });
                if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Signed AAB build failed: "+report.summary.result);
                WriteSizeReport(output);
                Debug.Log("INNEST signed AAB: "+Path.GetFullPath(output));
            }
            finally
            {
                PlayerSettings.Android.keystorePass="";
                PlayerSettings.Android.keyaliasPass="";
                PlayerSettings.Android.keystoreName="";
                PlayerSettings.Android.keyaliasName="";
                PlayerSettings.Android.useCustomKeystore=false;
                EditorUserBuildSettings.buildAppBundle=false;
                AssetDatabase.SaveAssets();
            }
        }
        [MenuItem("INNEST/Android/Analyze APK Size")]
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
            string destination=Path.ChangeExtension(path,"size-report.txt");
            File.WriteAllText(destination,report.ToString());
            Debug.Log("INNEST artifact size report: "+Path.GetFullPath(destination));
        }
    }
}
