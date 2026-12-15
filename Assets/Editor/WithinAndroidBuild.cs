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
        public const string Version = "0.8.0";
        public const string PackageId = "com.g3rstudio.innest";
        public const string Output = "Builds/Android/INNEST-0.8.0-alpha.apk";

        [MenuItem("INNEST/Android/Apply Alpha Settings")]
        public static void Configure()
        {
            PlayerSettings.companyName = "G3R-Studio";
            PlayerSettings.productName = "INNEST";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = 8;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.minifyRelease = true;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            InnestBranding.ApplyIcon();
            AssetDatabase.SaveAssets();
            Debug.Log("INNEST Android Alpha settings applied. Debug signing only; not a store release.");
        }

        [MenuItem("INNEST/Android/Build Alpha APK")]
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
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes, locationPathName = Output, target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC | BuildOptions.CleanBuildCache | BuildOptions.DetailedBuildReport
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("INNEST APK build failed: " + report.summary.result);
            WriteSizeReport(Output);
            Debug.Log("INNEST APK: " + Path.GetFullPath(Output) + " (" + report.summary.totalSize + " bytes)");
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
            report.AppendLine("APK: "+Path.GetFileName(path));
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
            Debug.Log("INNEST APK size report: "+Path.GetFullPath(destination));
        }
    }
}
