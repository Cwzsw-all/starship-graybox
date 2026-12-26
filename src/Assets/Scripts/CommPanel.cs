using UnityEngine;

/// <summary>
/// 通讯窗：左侧一条非模态字幕带，剧情台词以「打字机 + 自动翻页」的方式播在这里。
///
/// 三条硬规则（见 Reports/星盒_剧情与世界观_实行方案.md 6.4）：
/// 1. 不夺权——不暂停、不抢键、不弹模态；玩家照常开火、转向、加速，字幕自己走完自动消失。
/// 2. 一句 ≤ 42 字、最多两行——手机横屏下再长就读不完。
/// 3. 位置固定在左侧舰况卡下方，避开顶部功能键、右上任务目标卡、Boss 血条与底部编队条。
/// </summary>
[DefaultExecutionOrder(150)]
public class CommPanel : MonoBehaviour
{
    public static CommPanel Instance { get; private set; }

    /// <summary>打字机速度（字/秒）。战斗中信息要快，慢吞吞念稿会被玩家直接无视。</summary>
    const float CharsPerSecond = 34f;

    /// <summary>
    /// 通讯窗位置（虚拟像素，1920×1080 设计坐标）：左侧舰况卡正下方，
    /// y=272 让开顶部功能键与左侧三条读数（关系 / 合同 / 护航 / 敌情），横向收在 Boss 血条（居中 640 宽）左侧。
    /// </summary>
    const float PanelX = 24f;
    const float PanelY = 272f;
    const float PanelMaxWidth = 860f;
    const float PanelMinWidth = 440f;
    const float LineHeight = 28f;

    string who = "";
    string text = "";
    Color color = Color.white;
    float born;
    float typeDuration;
    float holdDuration;
    float until;

    GUIStyle nameStyle;
    GUIStyle bodyStyle;
    GUIStyle tagStyle;

    static float TypeTime(string line) => Mathf.Clamp(line.Length / CharsPerSecond, 0.25f, 2.2f);

    /// <summary>一条字幕从出现到消失的总时长，剧情推进按这个间隔排下一句。</summary>
    public static float Duration(string line, float hold)
    {
        if (string.IsNullOrEmpty(line)) return 0.6f;
        return TypeTime(line) + Mathf.Max(0.8f, hold) + 0.35f;
    }

    public static void Show(string speaker, string line, Color speakerColor, float hold)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (Instance == null) return;

        var panel = Instance;
        panel.who = string.IsNullOrEmpty(speaker) ? "通讯" : speaker;
        panel.text = line;
        panel.color = speakerColor;
        panel.born = Time.unscaledTime;
        panel.typeDuration = TypeTime(line);
        panel.holdDuration = Mathf.Max(0.8f, hold);
        panel.until = panel.born + panel.typeDuration + panel.holdDuration;
    }

    public static void Clear()
    {
        if (Instance != null) Instance.until = 0f;
    }

    public static CommPanel Ensure()
    {
        if (Instance != null) return Instance;

        var host = new GameObject("CommPanel");
        DontDestroyOnLoad(host);
        return host.AddComponent<CommPanel>();
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    bool Visible => until > 0f && Time.unscaledTime < until;

    void EnsureStyle()
    {
        if (bodyStyle != null) return;

        nameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            richText = true,
            normal = { textColor = Color.white }
        };

        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 19,
            alignment = TextAnchor.UpperLeft,
            richText = false,
            wordWrap = true,
            normal = { textColor = Color.white }
        };

        tagStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = UiTheme.TextMuted }
        };
    }

    void OnGUI()
    {
        // 标题界面、暂停菜单、全屏整备界面打开时一律不出声——那些界面自己有权说话。
        if (BootScreen.IsOpen || PauseMenu.IsOpen) return;
        if (!Visible) return;

        UiFont.ApplySkin();
        EnsureStyle();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        float x = PanelX;
        float y = PanelY;

        // 宽度跟着台词走：一句话短就收窄，长句才撑到最大——避免大片空框压在战场上。
        float textWidth = bodyStyle.CalcSize(new GUIContent(text)).x;
        float w = Mathf.Clamp(textWidth + 48f, PanelMinWidth, Mathf.Min(PanelMaxWidth, vw - 48f));

        float now = Time.unscaledTime;
        float fadeIn = Mathf.Clamp01((now - born) / 0.12f);
        float fadeOut = Mathf.Clamp01((until - now) / 0.30f);
        float alpha = Mathf.Min(fadeIn, fadeOut);

        // 一句一行时收一条，两行时才撑到满高——空着大半个框比没有框更难受。
        bool twoLines = bodyStyle.CalcHeight(new GUIContent(text), w - 32f) > LineHeight + 2f;
        float h = twoLines ? 24f + LineHeight * 2f + 12f : 24f + LineHeight + 12f;

        var rect = new Rect(x, y, w, h);
        UiAtlas.Panel(rect,
            new Color(0.02f, 0.05f, 0.09f, 0.90f * alpha),
            new Color(0.20f, 0.45f, 0.62f, 0.80f * alpha));

        // 左缘的说话人色条 + 顶部细线：一眼能分出是自检独白还是外部通讯。
        UiAtlas.Fill(new Rect(x, y + 8f, 4f, h - 16f),
            new Color(color.r, color.g, color.b, 0.95f * alpha));
        UiAtlas.Fill(new Rect(x + 12f, y, w - 24f, 1f),
            new Color(color.r, color.g, color.b, 0.55f * alpha));

        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.Label(new Rect(x + 16f, y + 4f, w - 120f, 22f), who, nameStyle);

        GUI.color = new Color(1f, 1f, 1f, 0.66f * alpha);
        GUI.Label(new Rect(x + w - 92f, y + 4f, 78f, 22f), "COMMS", tagStyle);

        int revealed = Mathf.CeilToInt(Mathf.Clamp01((now - born) / Mathf.Max(0.01f, typeDuration)) * text.Length);
        string shown = revealed >= text.Length ? text : text.Substring(0, Mathf.Max(0, revealed));

        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.Label(new Rect(x + 16f, y + 27f, w - 32f, h - 36f), shown, bodyStyle);

        // 底部进度：这一句还剩多少没念完，连续台词时玩家能判断该不该等。
        float progress = Mathf.Clamp01((now - born) / Mathf.Max(0.01f, typeDuration + holdDuration));
        UiAtlas.Fill(new Rect(x + 16f, y + h - 6f, (w - 32f) * progress, 2f),
            new Color(color.r, color.g, color.b, 0.45f * alpha));

        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }
}
