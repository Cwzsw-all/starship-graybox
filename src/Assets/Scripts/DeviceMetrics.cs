using UnityEngine;

/// <summary>
/// 浏览器上报的设备像素比与 CSS 视口尺寸。
///
/// WebGL 里 <see cref="Screen.width"/> / <see cref="Screen.height"/> 是**后备缓冲像素**（CSS 尺寸 × DPR）。
/// 直接拿它算 UI 与触摸层缩放会出两个问题：
///   1. 手机 DPR 通常是 3，OnGUI 用的是绝对像素，字号被压到 4~5 CSS px，菜单看起来像一片空白；
///   2. 触摸层按后备缓冲算，按键物理尺寸反而变小（约 38 CSS px，低于 44pt 建议值）。
/// 本类保存浏览器报来的 CSS 尺寸，供 <see cref="UiTheme"/> 与 <see cref="TouchControls"/> 使用。
///
/// 桌面 Windows 构建永远收不到上报，<see cref="PixelRatio"/> 保持 1、CSS 尺寸退回 Screen 尺寸，
/// 因此行为与改造前逐像素一致。
/// </summary>
public static class DeviceMetrics
{
    static float pixelRatio = 1f;
    static float cssWidth = -1f;
    static float cssHeight = -1f;

    public static float PixelRatio => pixelRatio;

    /// <summary>是否收到过浏览器上报（WebGL 专用）。</summary>
    public static bool HasBrowserReport => cssWidth > 0f && cssHeight > 0f;

    public static float CssWidth => HasBrowserReport ? cssWidth : Screen.width / Mathf.Max(1f, pixelRatio);
    public static float CssHeight => HasBrowserReport ? cssHeight : Screen.height / Mathf.Max(1f, pixelRatio);
    public static float CssShortSide => Mathf.Min(CssWidth, CssHeight);
    public static float CssLongSide => Mathf.Max(CssWidth, CssHeight);

    /// <summary>浏览器上报格式："dpr|cssW|cssH"，例如 "3|844|390"。</summary>
    public static void ApplyBrowserReport(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;

        string[] parts = payload.Split('|');
        if (parts.Length < 3) return;

        float dpr = 1f, w = -1f, h = -1f;
        if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out dpr)) return;
        if (!float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out w)) return;
        if (!float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out h)) return;

        // 挡住明显离谱的值，避免一次坏上报把整套 UI 缩放带跑
        if (dpr < 0.5f || dpr > 6f || w < 120f || h < 120f || w > 20000f || h > 20000f) return;

        pixelRatio = dpr;
        cssWidth = w;
        cssHeight = h;
    }

    /// <summary>退出播放 / 重载场景时把静态值复位（编辑器下避免沿用上一次的尺寸）。</summary>
    public static void ResetStatic()
    {
        pixelRatio = 1f;
        cssWidth = -1f;
        cssHeight = -1f;
    }
}
