using UnityEngine;

/// <summary>
/// 全屏 OnGUI 面板基类：统一遮罩、圆角面板、标题/行/提示条栅格与分页。
/// 所有尺寸按 UiTheme.Scale 缩放，子类只用设计像素布局即可适配 16:9 / 21:9 / 4:3。
/// 子类只需声明面板开关、面板尺寸，并实现每页内容；
/// 多页时（重写 PageNames）用 Tab 或数字键 1~9 切页。
/// </summary>
public abstract class ScreenPanel : MonoBehaviour
{
    GUIStyle titleStyle;
    GUIStyle centerStyle;
    GUIStyle bodyStyle;
    GUIStyle smallStyle;
    GUIStyle statStyle;
    GUIStyle bigStyle;

    /// <summary>子类返回面板是否应该显示。</summary>
    protected abstract bool IsPanelOpen { get; }

    protected virtual float DimAlpha => 0.94f;
    protected virtual float PanelInset => 50f;
    protected virtual float MaxPanelWidth => 1280f;
    protected virtual float MaxPanelHeight => 760f;
    protected virtual Color PanelColor => UiTheme.PanelFill;

    /// <summary>分页标题；返回 null 表示单页面板。</summary>
    protected virtual string[] PageNames => null;

    protected int CurrentPage { get; private set; }
    protected int PageCount => PageNames == null ? 1 : PageNames.Length;
    protected Rect PanelRect { get; private set; }

    bool wasOpen;
    float openedAt;

    protected GUIStyle TitleStyle
    {
        get
        {
            EnsureResources();
            return titleStyle;
        }
    }

    protected GUIStyle CenterStyle
    {
        get
        {
            EnsureResources();
            return centerStyle;
        }
    }

    protected GUIStyle BodyStyle
    {
        get
        {
            EnsureResources();
            return bodyStyle;
        }
    }

    protected GUIStyle SmallStyle
    {
        get
        {
            EnsureResources();
            return smallStyle;
        }
    }

    protected GUIStyle StatStyle
    {
        get
        {
            EnsureResources();
            return statStyle;
        }
    }

    protected GUIStyle BigStyle
    {
        get
        {
            EnsureResources();
            return bigStyle;
        }
    }

    /// <summary>绘制当前页内容，由基类在背景与边框之后调用。</summary>
    protected abstract void DrawPage(int page);

    protected virtual void OnGUI()
    {
        if (!IsPanelOpen || PauseMenu.IsOpen)
        {
            wasOpen = false;
            return;
        }

        EnsureResources();
        HandlePageInput();

        if (!wasOpen)
        {
            wasOpen = true;
            openedAt = Time.unscaledTime;
        }
        float fade = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.12f);

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        float w = Mathf.Min(vw - PanelInset * 2f, MaxPanelWidth);
        float h = Mathf.Min(vh - PanelInset * 2f, MaxPanelHeight);
        PanelRect = new Rect((vw - w) * 0.5f, (vh - h) * 0.5f, w, h);

        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), UiTheme.Alpha(UiTheme.PanelBackdrop, DimAlpha * fade));
        UiAtlas.Panel(PanelRect, UiTheme.Alpha(PanelColor, fade), UiTheme.Alpha(UiTheme.BorderSoft, fade));
        UiAtlas.Fill(new Rect(PanelRect.x + 14f, PanelRect.y, PanelRect.width - 28f, 2.5f),
            UiTheme.Alpha(UiTheme.Cyan, 0.90f * fade));
        UiAtlas.Fill(new Rect(PanelRect.x + 14f, PanelRect.yMax - 2f, PanelRect.width - 28f, 1.5f),
            UiTheme.Alpha(UiTheme.BorderStrong, 0.80f * fade));

        if (PageCount > 1) DrawPageTabs();

        DrawPage(PageCount > 1 ? Mathf.Clamp(CurrentPage, 0, PageCount - 1) : 0);

        GUI.matrix = oldMatrix;
    }

    void HandlePageInput()
    {
        if (PageCount <= 1) return;

        if (Input.GetKeyDown(KeyCode.Tab))
        {
            CurrentPage = (CurrentPage + 1) % PageCount;
            UiFeedback.Blip();
            return;
        }

        for (int i = 0; i < PageCount && i < 9; i++)
        {
            if (!Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) continue;
            CurrentPage = i;
            UiFeedback.Blip();
            return;
        }
    }

    void DrawPageTabs()
    {
        float tabWidth = Mathf.Min(180f, (PanelRect.width - 80f) / PageCount);
        float y = PanelRect.yMax - 44f;

        for (int i = 0; i < PageCount; i++)
        {
            bool active = i == CurrentPage;
            var rect = new Rect(PanelRect.x + 40f + i * tabWidth, y, tabWidth - 6f, 28f);
            Fill(rect, active ? UiTheme.RowSelected : UiTheme.RowNormal);
            Hollow(rect, active ? UiTheme.BorderActive : UiTheme.BorderSoft, 1f);
            GUI.Label(rect,
                $"<color={(active ? UiTheme.HexAmber : UiTheme.HexSecondary)}>{i + 1} {PageNames[i]}</color>",
                CenterStyle);
        }
    }

    // ---------- 统一栅格组件 ----------

    /// <summary>面板底部操作提示条：深色底 + 顶部细线。</summary>
    protected void DrawPanelFooter(string richHint)
    {
        var bar = new Rect(PanelRect.x, PanelRect.yMax - 40f, PanelRect.width, 40f);
        Fill(bar, new Color(0.018f, 0.036f, 0.062f, 0.94f));
        Fill(new Rect(bar.x + 20f, bar.y, bar.width - 40f, 1f), UiTheme.Alpha(UiTheme.BorderSoft, 0.85f));
        GUI.Label(new Rect(bar.x + 24f, bar.y + 8f, bar.width - 48f, 24f), richHint, CenterStyle);
    }

    /// <summary>分区框：底色 + 边框 + 标题栏，active 表示当前键盘焦点所在列。</summary>
    protected void DrawSection(Rect rect, string title, bool active)
    {
        Fill(rect, UiTheme.PanelFillSoft);
        Hollow(rect, active ? UiTheme.Alpha(UiTheme.BorderActive, 0.75f) : UiTheme.BorderSoft, active ? 2f : 1f);
        Fill(new Rect(rect.x, rect.y, rect.width, 26f),
            active ? new Color(0.10f, 0.17f, 0.25f, 0.98f) : new Color(0.05f, 0.09f, 0.14f, 0.95f));
        GUI.Label(new Rect(rect.x + 12f, rect.y, rect.width - 24f, 26f),
            $"<color={(active ? UiTheme.HexAmber : UiTheme.HexSecondary)}>{title}</color>", SmallStyle);
    }

    /// <summary>列表行：默认/选中两态，选中时左侧 3px 竖条 + 2px 描边。</summary>
    protected void DrawRow(Rect rect, bool selected, Color accent)
    {
        Fill(rect, selected ? UiTheme.RowSelected : UiTheme.RowNormal);
        Hollow(rect, selected ? accent : UiTheme.BorderSoft, selected ? 2f : 1f);
        if (selected) Fill(new Rect(rect.x, rect.y, 3f, rect.height), accent);
    }

    protected void DrawRow(Rect rect, bool selected)
    {
        DrawRow(rect, selected, UiTheme.BorderActive);
    }

    /// <summary>顶部统计卡：主信息 + 辅助说明。</summary>
    protected void DrawStatCard(Rect rect, string main, string sub)
    {
        Fill(rect, new Color(0.05f, 0.10f, 0.16f, 0.95f));
        Hollow(rect, UiTheme.BorderStrong, 1f);
        Fill(new Rect(rect.x, rect.y, 3f, rect.height), UiTheme.Alpha(UiTheme.Cyan, 0.8f));
        GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 24f), main, StatStyle);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 29f, rect.width - 24f, 20f),
            $"<color={UiTheme.HexMuted}>{sub}</color>", SmallStyle);
    }

    /// <summary>资源条：碎片 / 合金 / 站体状态等一行汇总。</summary>
    protected void DrawResourceStrip(Rect rect, string richText)
    {
        Fill(rect, new Color(0.05f, 0.10f, 0.16f, 0.95f));
        Hollow(rect, UiTheme.BorderStrong, 1f);
        Fill(new Rect(rect.x, rect.y, 3f, rect.height), UiTheme.Alpha(UiTheme.Cyan, 0.8f));
        GUI.Label(new Rect(rect.x + 16f, rect.y, rect.width - 32f, rect.height), richText, BodyStyle);
    }

    // ---------- 基础绘制 ----------

    protected void Fill(Rect rect, Color color)
    {
        UiAtlas.Fill(rect, color);
    }

    protected void Hollow(Rect rect, Color color, float thickness)
    {
        UiAtlas.Frame(rect, color, thickness);
    }

    protected static string Hex(Color color)
    {
        return UiTheme.Hex(color);
    }

    protected void EnsureResources()
    {
        if (titleStyle != null) return;

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = UiTheme.FontSmall,
            richText = true,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.TextSecondary }
        };
        bodyStyle = new GUIStyle(smallStyle)
        {
            fontSize = UiTheme.FontBody,
            normal = { textColor = UiTheme.TextPrimary }
        };
        statStyle = new GUIStyle(smallStyle)
        {
            fontSize = UiTheme.FontStat,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = UiTheme.TextPrimary }
        };
        centerStyle = new GUIStyle(statStyle)
        {
            fontSize = 16
        };
        bigStyle = new GUIStyle(centerStyle)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        titleStyle = new GUIStyle(statStyle)
        {
            fontSize = UiTheme.FontTitle,
            fontStyle = FontStyle.Bold
        };
    }
}
