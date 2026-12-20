using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LightSouls.EditorTools
{
    public static class DeliveryBuild
    {
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/Delivery/Windows/LightSouls.exe");

        public static void BuildAndroid()
        {
            bool previousBundleSetting = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                Build(BuildTarget.Android, "Builds/Delivery/Android/LightSouls.apk");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
            }
        }

        static void Build(BuildTarget target, string outputPath)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException($"Start Unity with -buildTarget {target} before building.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 ||
                !scenes[0].Equals("Assets/Sahne Dosyaları/AnaScene.unity", StringComparison.Ordinal) ||
                !scenes.Contains("Assets/LightSouls/Scenes/Hub.unity") ||
                !scenes.Contains("Assets/LightSouls/Scenes/WolfArena.unity"))
            {
                throw new BuildFailedException("The build scene list must start in AnaScene and include Hub and WolfArena.");
            }

            string fullPath = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                target = target,
                locationPathName = fullPath
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"{target} build {report.summary.result}: {report.summary.totalErrors} errors.");

            Debug.Log($"[DeliveryBuild] {target}: {fullPath} ({report.summary.totalSize} bytes)");
        }
    }
}
