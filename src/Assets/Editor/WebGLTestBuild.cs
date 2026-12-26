using UnityEditor;
using UnityEngine;

/// <summary>
/// 本地验收用的 WebGL 构建：关掉 gzip/br 压缩，产物可以直接用任意静态服务器打开
/// （普通 python -m http.server 不带 Content-Encoding，压缩包会卡在 0%）。
/// 不影响 GrayboxSceneBuilder.BuildWebGL 的正式构建参数，构建结束后还原设置。
/// </summary>
public static class WebGLTestBuild
{
    public static void BuildTest()
    {
        var prevFormat = PlayerSettings.WebGL.compressionFormat;
        var prevFallback = PlayerSettings.WebGL.decompressionFallback;
        var prevTemplate = PlayerSettings.WebGL.template;

        try
        {
            PlayerSettings.WebGL.template = "PROJECT:Graybox";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            EditorUserBuildSettings.development = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Graybox.unity" },
                locationPathName = "BuildWebGLTest",
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[WebGLTestBuild] 结果：{report.summary.result}，{report.summary.totalSize} 字节");
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = prevFormat;
            PlayerSettings.WebGL.decompressionFallback = prevFallback;
            PlayerSettings.WebGL.template = prevTemplate;
            AssetDatabase.SaveAssets();
        }
    }
}
