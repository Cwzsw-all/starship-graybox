using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 开发用：在编辑器里直接进入 Play 并连续抓帧，方便核对舰队编成与拖尾效果。
/// 菜单：Tools/播放并抓帧（也可用 -executeMethod FleetDev.PlayFleet 从命令行触发）。
/// </summary>
public static class FleetDev
{
    const string Dir = @"Reports/dev_caps";
    const float Interval = 0.8f;

    static float nextCapture;

    [MenuItem("Tools/播放并抓帧")]
    public static void PlayFleet()
    {
        Directory.CreateDirectory(Dir);
        foreach (var f in Directory.GetFiles(Dir, "dev_*.png")) File.Delete(f);

        // 只清编队相关存档，保证首次运行的 1 主舰 + 10 僚舰配置生效
        PlayerPrefs.DeleteKey("prog.owned");
        PlayerPrefs.DeleteKey("prog.lineup");
        PlayerPrefs.Save();

        EditorSceneManager.OpenScene("Assets/Scenes/Graybox.unity", OpenSceneMode.Single);

        nextCapture = 0f;
        EditorApplication.update -= Tick;

        // 命令行带了 -shots 时由 P2AutoCapture 负责抓帧，这里不再重复
        bool external = false;
        foreach (var a in System.Environment.GetCommandLineArgs())
        {
            if (a == "-shots") external = true;
        }
        if (!external) EditorApplication.update += Tick;

        EditorApplication.isPlaying = true;

        Debug.Log("[FleetDev] 进入 Play 模式并开始抓帧");
    }

    static void Tick()
    {
        if (!Application.isPlaying) return;
        if (Time.realtimeSinceStartup < nextCapture) return;

        int idx = Mathf.RoundToInt(Time.realtimeSinceStartup / Interval);
        ScreenCapture.CaptureScreenshot(Path.Combine(Dir, $"dev_{idx:00}.png"));
        nextCapture = Time.realtimeSinceStartup + Interval;

        if (nextCapture > 16f) EditorApplication.update -= Tick;
    }
}
