#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sleigh.Editor
{
    public static class SleighWindowsBuild
    {
        [MenuItem("Sleigh/Windows/构建 Windows x64")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play Mode and wait for compilation before building.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Windows Standalone support is missing.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != SleighProjectSetup.ScenePath || !File.Exists(scenes[0]))
                throw new InvalidOperationException("The first enabled scene must be " + SleighProjectSetup.ScenePath);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/Windows/SlayTheNian.exe",
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            Debug.Log($"Windows x64 build complete: {report.summary.outputPath} ({report.summary.totalSize} bytes)");
        }
    }
}
#endif
