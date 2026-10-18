using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Headless build entry points (<c>-executeMethod</c>) used to smoke-test the Android and iOS
    /// pipelines. Both use the scenes from Build Settings and exit non-zero on failure so CI and
    /// scripts can rely on the process exit code.
    /// </summary>
    public static class BuildTools
    {
        const string AndroidApkPath = "Builds/Android/BlockLeague-dev.apk";
        const string IosProjectPath = "Builds/iOS";

        /// <summary>Builds a development IL2CPP ARM64 APK to Builds/Android/BlockLeague-dev.apk.</summary>
        public static void AndroidDevApk()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, AndroidApkPath, BuildOptions.Development);
        }

        /// <summary>Exports the iOS Xcode project to Builds/iOS (no signing, no Mac needed).</summary>
        public static void IosXcodeProject()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            Build(BuildTarget.iOS, IosProjectPath, BuildOptions.None);
        }

        static void Build(BuildTarget target, string location, BuildOptions options)
        {
            try
            {
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) throw new InvalidOperationException("No enabled scenes in Build Settings.");
                var dir = target == BuildTarget.Android ? Path.GetDirectoryName(location) : location;
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = location,
                    target = target,
                    options = options,
                });
                var summary = report.summary;
                Debug.Log($"[BuildTools] {target} result={summary.result} errors={summary.totalErrors} size={summary.totalSize}");
                EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError($"[BuildTools] {target} build failed: {e}");
                EditorApplication.Exit(1);
            }
        }
    }
}
