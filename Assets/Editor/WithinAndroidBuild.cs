using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Within.Editor
{
    public static class WithinAndroidBuild
    {
        public const string Version = "0.7.0";
        public const string PackageId = "com.g3rstudio.innest";
        public const string Output = "Builds/Android/INNEST-0.7.0-alpha.apk";

        [MenuItem("INNEST/Android/Apply Alpha Settings")]
        public static void Configure()
        {
            PlayerSettings.companyName = "G3R-Studio";
            PlayerSettings.productName = "INNEST";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = 7;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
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
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("INNEST APK build failed: " + report.summary.result);
            Debug.Log("INNEST APK: " + Path.GetFullPath(Output) + " (" + report.summary.totalSize + " bytes)");
        }
    }
}
