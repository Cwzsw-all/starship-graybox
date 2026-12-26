using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using TTSDK.Tool;

/// <summary>
/// 用 TTSDK 的 DouyinBuilder 直接出抖音小游戏（新包体）测试包，避免手工点 GUI。
/// 注意：不要用 -quit。TTSDK 的打包流程里有需要 Unity 主线程继续 pump 的进度条/await 续体，
/// 一旦主线程被 Thread.Sleep 死等，就会卡在 "DisplayProgressbar: 提示" 再也不动。
/// 所以这里改成：发起构建后立刻返回，靠 EditorApplication.update 轮询，完成再 Exit。
/// </summary>
public static class BuildTT
{
    public const string AppId = "your-appid";

    static EditorApplication.CallbackFunction pollAction;
    static Task<string> pending;

    static StarkBuilderSettings Prepare()
    {
        var s = StarkBuilderSettings.LoadSettings(true);
        s.appId = AppId;
        s.appHost = AppHost.DouYin;
        s.framework = Framework.Wasm;
        s.wasmSubFramework = WasmSubFramework.WebGL;
        s.publishType = PublishType.AndroidWebGLOnly;
        s.orientation = StarkBuilderSettings.Orientation.Landscape;   // 横屏太空射击，不能沿用默认竖屏
        s.isOldBuildFormat = false;   // 新包体格式（TTSDK 6.6.3+ 要求）
        s.isDevBuild = false;
        s.profiling = false;
        // 关闭调试符号：webgl.symbols.json 有 8.6MB，正式包用不到，去掉后整个包才压进 30MB
        var symField = s.GetType().GetField("symbolMode");
        if (symField != null)
        {
            foreach (var name in new[] { "None", "No", "Off", "Disabled", "Release" })
            {
                try
                {
                    symField.SetValue(s, Enum.Parse(symField.FieldType, name));
                    Debug.Log("[BuildTT] symbolMode=" + name);
                    break;
                }
                catch { }
            }
        }
        s.stripEngineCode = false;
        s.compressMethod = CompressMethod.LZ4;
        s.OutputDir = @"Build\WebGL";
        s.webglPackagePath = @"Build\tt-minigame";

        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();

        Debug.Log("[BuildTT] appId=" + s.appId + " output=" + s.OutputDir + " pkg=" + s.webglPackagePath);
        return s;
    }

    /// <summary>命令行入口（配合 -batchmode，但不带 -quit）：构建完成后自己 Exit。</summary>
    public static void BuildAndExit()
    {
        try
        {
            Prepare();
            pending = TTSDK.Tool.API.BuildManager.Build(Framework.Wasm, false);
        }
        catch (Exception e)
        {
            Debug.LogError("[BuildTT] EXCEPTION " + e);
            EditorApplication.Exit(1);
            return;
        }

        pollAction = Poll;
        EditorApplication.update += pollAction;
        Debug.Log("[BuildTT] 已发起构建，开始轮询（主线程保持 pump）");
    }

    static void Poll()
    {
        if (pending == null || !pending.IsCompleted) return;

        EditorApplication.update -= pollAction;
        pollAction = null;

        if (pending.IsFaulted)
        {
            Debug.LogError("[BuildTT] task faulted: " + pending.Exception);
            EditorApplication.Exit(1);
            return;
        }

        Debug.Log("[BuildTT] task status=" + pending.Status + " result=" + pending.Result);
        EditorApplication.Exit(0);
    }

    /// <summary>命令行入口：出 Windows 64 位单机版，供桌面快捷方式直接双击试玩。</summary>
    public static void BuildWinAndExit()
    {
        try
        {
            string dir = @"Build\Win64";
            Directory.CreateDirectory(dir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Graybox.unity" },
                locationPathName = Path.Combine(dir, "StarshipGraybox.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[BuildTT] Windows 构建 result={summary.result} size={summary.totalSize} errors={summary.totalErrors} 输出={summary.outputPath}");

            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogError("[BuildTT] Windows EXCEPTION " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>旧入口，保留给已有流程；同步死等主场，遇到进度条会卡住。</summary>
    public static void Build()
    {
        try
        {
            Prepare();
            var task = TTSDK.Tool.API.BuildManager.Build(Framework.Wasm, false);
            while (!task.IsCompleted) System.Threading.Thread.Sleep(200);
            if (task.IsFaulted)
            {
                Debug.LogError("[BuildTT] task faulted: " + task.Exception);
            }
            else
            {
                Debug.Log("[BuildTT] task status=" + task.Status + " result=" + task.Result);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[BuildTT] EXCEPTION " + e);
            throw;
        }
    }
}
