using UnityEngine;

/// <summary>
/// 画面设置：全屏/窗口、窗口分辨率、画质、VSync 与帧率上限。
/// F11、Alt+Enter 和设置菜单共用本组件，选择写入 PlayerPrefs。
/// </summary>
[DefaultExecutionOrder(-100)]
public class GameDisplay : MonoBehaviour
{
    public int windowWidth = 1600;
    public int windowHeight = 900;

    const string KeyFullscreen = "video.fullscreen";
    const string KeyWidth = "video.width";
    const string KeyHeight = "video.height";
    const string KeyQuality = "video.quality";
    const string KeyVSync = "video.vsync";
    const string KeyFpsCap = "video.fpsCap";

    public int QualityIndex { get; private set; }
    public bool VSyncEnabled { get; private set; }
    public int FpsCap { get; private set; }
    public bool IsFullscreen { get; private set; }

    int defaultQuality;

    void Awake()
    {
        defaultQuality = QualitySettings.GetQualityLevel();
        windowWidth = Mathf.Max(640, PlayerPrefs.GetInt(KeyWidth, windowWidth));
        windowHeight = Mathf.Max(480, PlayerPrefs.GetInt(KeyHeight, windowHeight));
        ClampWindowSize();
        QualityIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, defaultQuality), 0, QualitySettings.names.Length - 1);
        VSyncEnabled = PlayerPrefs.GetInt(KeyVSync, 1) == 1;
        FpsCap = PlayerPrefs.GetInt(KeyFpsCap, 0);

        QualitySettings.SetQualityLevel(QualityIndex, false);
        ApplyPerformance();
        ApplyResolution(PlayerPrefs.GetInt(KeyFullscreen, 1) == 1);
    }

    void Update()
    {
        if (PauseMenu.CapturingKey) return;

        bool alt = GameInput.Ui(KeyCode.LeftAlt) || GameInput.Ui(KeyCode.RightAlt);
        if (GameInput.UiDown(KeyCode.F11) || (alt && GameInput.UiDown(KeyCode.Return)))
        {
            SetFullscreen(!IsFullscreen);
        }
    }

    public void SetFullscreen(bool fullscreen)
    {
        ApplyResolution(fullscreen);
        SaveSettings();
        UiFeedback.Toast(fullscreen ? "全屏模式（F11 切换窗口）" : "窗口模式（F11 切换全屏）",
            new Color(0.55f, 0.86f, 1f), 2.2f);
    }

    public void SetWindowResolution(int width, int height)
    {
        windowWidth = Mathf.Max(640, width);
        windowHeight = Mathf.Max(480, height);
        ClampWindowSize();
        if (!IsFullscreen) Screen.SetResolution(windowWidth, windowHeight, FullScreenMode.Windowed);
        SaveSettings();
    }

    public void SetQuality(int index)
    {
        QualityIndex = Mathf.Clamp(index, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(QualityIndex, false);
        // 切换画质会重置 VSync，必须重新应用性能设置
        ApplyPerformance();
        SaveSettings();
    }

    public void SetVSync(bool enabled)
    {
        VSyncEnabled = enabled;
        ApplyPerformance();
        SaveSettings();
    }

    public void SetFrameRateCap(int cap)
    {
        FpsCap = cap;
        ApplyPerformance();
        SaveSettings();
    }

    public void ResetDefaults()
    {
        windowWidth = 1600;
        windowHeight = 900;
        ClampWindowSize();
        QualityIndex = defaultQuality;
        VSyncEnabled = true;
        FpsCap = 0;

        QualitySettings.SetQualityLevel(QualityIndex, false);
        ApplyPerformance();
        ApplyResolution(true);
        SaveSettings();
    }

    /// <summary>读档时批量恢复画面设置（不弹提示），并写入 PlayerPrefs 保持一致。</summary>
    public void ApplySavedSettings(int quality, bool vsync, int fpsCap, bool fullscreen, int width, int height)
    {
        windowWidth = Mathf.Max(640, width);
        windowHeight = Mathf.Max(480, height);
        ClampWindowSize();
        QualityIndex = Mathf.Clamp(quality, 0, QualitySettings.names.Length - 1);
        VSyncEnabled = vsync;
        FpsCap = Mathf.Max(0, fpsCap);

        QualitySettings.SetQualityLevel(QualityIndex, false);
        ApplyPerformance();
        ApplyResolution(fullscreen);
        SaveSettings();
    }

    /// <summary>窗口模式留出标题栏与任务栏空间，避免窗口超出屏幕后无法拖动或关闭。</summary>
    void ClampWindowSize()
    {
        int maxWidth = Mathf.Max(640, Mathf.RoundToInt(Display.main.systemWidth * 0.95f));
        int maxHeight = Mathf.Max(480, Mathf.RoundToInt(Display.main.systemHeight * 0.90f));
        windowWidth = Mathf.Clamp(windowWidth, 640, maxWidth);
        windowHeight = Mathf.Clamp(windowHeight, 480, maxHeight);
    }

    void ApplyResolution(bool fullscreen)
    {
        IsFullscreen = fullscreen;
        if (fullscreen)
        {
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
        else
        {
            ClampWindowSize();
            Screen.SetResolution(windowWidth, windowHeight, FullScreenMode.Windowed);
        }
    }

    void ApplyPerformance()
    {
        QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
        Application.targetFrameRate = VSyncEnabled || FpsCap <= 0 ? -1 : FpsCap;
    }

    void SaveSettings()
    {
        PlayerPrefs.SetInt(KeyFullscreen, IsFullscreen ? 1 : 0);
        PlayerPrefs.SetInt(KeyWidth, windowWidth);
        PlayerPrefs.SetInt(KeyHeight, windowHeight);
        PlayerPrefs.SetInt(KeyQuality, QualityIndex);
        PlayerPrefs.SetInt(KeyVSync, VSyncEnabled ? 1 : 0);
        PlayerPrefs.SetInt(KeyFpsCap, FpsCap);
        PlayerPrefs.Save();
    }
}
