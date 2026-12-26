using UnityEngine;

/// <summary>
/// 界面统一设计令牌：色板、字号、间距与分辨率缩放。
/// 所有 OnGUI 面板与 HUD 只引用这里的 token，避免散落硬编码颜色。
/// 设计基准 1920×1080，实际尺寸按 Scale 缩放（0.8–1.5）。
/// </summary>
public static class UiTheme
{
    public const float DesignWidth = 1920f;
    public const float DesignHeight = 1080f;

    // ---------- 核心色板 ----------
    public static readonly Color DeepSpace = FromHex("#05080F");
    public static readonly Color Structure = FromHex("#6E7C8C");
    public static readonly Color Armor = FromHex("#2A3440");
    public static readonly Color Amber = FromHex("#FFB347");
    public static readonly Color Cyan = FromHex("#6FE3FF");
    public static readonly Color Violet = FromHex("#B06CFF");
    public static readonly Color Danger = FromHex("#FF6B5E");
    public static readonly Color Success = FromHex("#8BE38B");

    // ---------- 文本 ----------
    public static readonly Color TextPrimary = FromHex("#DCE9F2");
    public static readonly Color TextSecondary = FromHex("#8FB8C8");
    public static readonly Color TextMuted = FromHex("#7F97A6");
    public static readonly Color TextDisabled = FromHex("#5C6B78");

    // ---------- 容器与行 ----------
    public static readonly Color PanelFill = new Color(0.031f, 0.058f, 0.101f, 0.98f);
    public static readonly Color PanelFillSoft = new Color(0.035f, 0.062f, 0.105f, 0.90f);
    public static readonly Color PanelBackdrop = new Color(0.008f, 0.016f, 0.032f, 0.94f);
    public static readonly Color RowNormal = new Color(0.040f, 0.070f, 0.110f, 0.95f);
    public static readonly Color RowSelected = new Color(0.090f, 0.140f, 0.210f, 0.98f);
    public static readonly Color BorderSoft = new Color(0.160f, 0.300f, 0.420f, 0.70f);
    public static readonly Color BorderStrong = new Color(0.200f, 0.450f, 0.620f, 0.80f);
    public static readonly Color BorderActive = new Color(1f, 0.830f, 0.470f, 0.95f);

    // ---------- 富文本颜色常量（避免逐帧 ColorUtility / Hex 转换） ----------
    public const string HexAmber = "#FFB347";
    public const string HexCyan = "#6FE3FF";
    public const string HexViolet = "#B06CFF";
    public const string HexDanger = "#FF6B5E";
    public const string HexSuccess = "#8BE38B";
    public const string HexText = "#DCE9F2";
    public const string HexSecondary = "#8FB8C8";
    public const string HexMuted = "#7F97A6";
    public const string HexDisabled = "#5C6B78";

    // ---------- 字号（设计像素） ----------
    public const int FontTitle = 34;
    public const int FontPanelTitle = 24;
    public const int FontBody = 18;
    public const int FontStat = 17;
    public const int FontSmall = 15;
    public const int FontTiny = 13;

    // ---------- 间距 ----------
    public const float Pad = 24f;
    public const float PadLarge = 32f;
    public const float Gap = 12f;
    public const float RowTight = 44f;
    public const float RowNormalHeight = 56f;
    public const float RowLoose = 72f;

    static float scale = 1f;
    static int scaleWidth = -1;
    static int scaleHeight = -1;

    /// <summary>界面缩放：按屏幕短边与设计基准的比例计算，限制在 0.8–1.5。</summary>
    public static float Scale
    {
        get
        {
            int w = Screen.width;
            int h = Screen.height;
            if (w != scaleWidth || h != scaleHeight)
            {
                scaleWidth = w;
                scaleHeight = h;
                scale = Mathf.Clamp(
                    Mathf.Min(w / DesignWidth, h / DesignHeight),
                    0.8f, 1.5f);
            }
            return scale;
        }
    }

    public static Color Alpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    public static string Hex(Color color)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(color);
    }

    static Color FromHex(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
    }
}
