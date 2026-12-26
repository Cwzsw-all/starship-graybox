using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>开发版构建入口（batchmode 可直接调用）。</summary>
public static class P2SwarmBuild
{
    public static void BuildDev()
    {
        var scenes = new[] { "Assets/Scenes/Graybox.unity" };
        string outPath = "Build/StarshipGraybox_Dev.exe";

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        };

        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        Debug.Log(string.Format("[Build] {0} | 结果 {1} | 大小 {2:F1} MB | 耗时 {3:F0}s",
            outPath, summary.result, summary.totalSize / (1024f * 1024f), summary.totalTime.TotalSeconds));

        File.WriteAllText("Temp/p2_build.log", string.Format("{0}|{1}|{2}",
            summary.result, summary.totalSize, summary.totalErrors));
        if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
