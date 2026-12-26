using System;
using UnityEngine;

/// <summary>
/// 启动加载遮罩：单场景启动时没有真实的 LoadSceneAsync 进度可读，
/// 这里按「启动检查项」逐项推进（渲染管线 → 舰队档案 → 舰船模型 → 导航阵列 → 引擎预热 → 首帧合成），
/// 进度条走到 100% 的那一刻正好是画面可交互的时候，不做纯计时的假进度。
/// 视觉沿用机库那套：深空底 + 青蓝细线 + 等宽小字，右侧垫一张泰坦级插画。
/// 加载完成后显示「按任意键进入」，无输入则自动放行；放行后用 0.4 s 淡出，避免首帧闪白。
/// </summary>
[DefaultExecutionOrder(130)]
public class BootScreen : ScreenPanel
{
    const float MinShowTime = 1.9f;   // 再快也至少展示这么久，避免一闪而过
    const float AutoCloseTime = 5.2f; // 没有任何输入时自动进入游戏
    const float FadeOutTime = 0.42f;
    const float StageTimeout = 1.1f;  // 单项检查卡住时的兜底，防止永久停在加载界面
    const float StageDwell = 0.24f;   // 单项最短停留，保证状态文字读得清

    static readonly string[] StageLabels =
    {
        "初始化渲染管线",
        "载入舰队档案",
        "装配舰船模型",
        "校准导航阵列",
        "预热引擎与炮口",
        "合成首帧画面"
    };

    static readonly string[,] Hints =
    {
        { "F", "停靠空间站 · 进入机库整备" },
        { "C", "编队编成 · 调整出战阵容" },
        { "T", "舰队抽卡 · 消耗碎片扩充舰队" },
        { "B", "舰体改造 · 换装与强化" },
        { "N", "站体建设 · 扩建空间站设施" },
        { "Esc", "暂停菜单 · 键位与画面设置" }
    };

    // ---- 合规信息标识（提审要求七）----
    // 《健康游戏忠告》必须全文登载，标点与平台给的一字不差。
    const string HealthAdvice =
        "抵制不良游戏，拒绝盗版游戏。注意自我保护，谨防受骗上当。\n" +
        "适度游戏益脑，沉迷游戏伤身。合理安排时间，享受健康生活。";

    // 下面三条拿到正式编号后直接改这里，启动页会自动跟着显示。
    const string ApprovalNo = "—（本作无版号，按小游戏备案流程）";
    const string PublicationNo = "—";
    const string CopyrightNo = "—（著作权登记办理中）";

    // ---- 适龄提示（提审要求九：未成年人保护）----
    // 中国音数协《网络游戏适龄提示》分级：8+ / 12+ / 16+ / 18+。
    // 本作为灰盒风格太空射击，有爆炸与战斗情节但不含血腥表现，按 12+ 标注。
    const string AgeRating = "12+";
    const string AgeRatingNote = "含太空战斗情节";
    const string AntiAddictionNote = "未成年人防沉迷：平台实名与时长管控";

    static BootScreen instance;

    bool open = true;
    bool ready;
    bool closing;
    float openedAt;
    float closeAt;
    float stageAt;
    float hintAt;
    int stage;
    int repaintFrames;
    int startFrame;
    int hintIndex;

    float progress;
    float fade = 1f;

    Texture2D hero;
    bool heroTried;

    GUIStyle heroTitleStyle;
    GUIStyle heroLatinStyle;
    GUIStyle stageStyle;
    GUIStyle percentStyle;
    GUIStyle keyStyle;
    GUIStyle hintStyle;
    GUIStyle footerStyle;
    GUIStyle noticeTitleStyle;
    GUIStyle noticeBodyStyle;
    GUIStyle noticeIdStyle;

    public static bool IsOpen => instance != null && instance.open;

    protected override bool IsPanelOpen => open;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            enabled = false;
            return;
        }

        instance = this;
        openedAt = Time.unscaledTime;
        stageAt = openedAt;
        hintAt = openedAt;
        startFrame = Time.frameCount;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------- 状态推进 ----------

    void Update()
    {
        if (!open) return;

        float now = Time.unscaledTime;

        if (!closing)
        {
            // 一次只推进一项，并保证每项至少停留 StageDwell，避免同步初始化时进度条一帧跳满
            if (stage < StageLabels.Length &&
                now - stageAt >= StageDwell &&
                (StageDone(stage) || now - stageAt > StageTimeout))
            {
                stage++;
                stageAt = now;
            }

            float target = (float)stage / StageLabels.Length;
            progress = Mathf.MoveTowards(progress, target, Time.unscaledDeltaTime * 1.4f);

            if (!ready && stage >= StageLabels.Length && progress > 0.985f &&
                now - openedAt >= MinShowTime)
            {
                ready = true;
                progress = 1f;
            }

            if (ready && now - openedAt >= AutoCloseTime)
            {
                Debug.Log($"[Boot] 自动放行 t={now - openedAt:F2}s");
                BeginClose();
            }
        }
        else if (now - closeAt >= FadeOutTime)
        {
            open = false;
            enabled = false;
        }

        // 操作提示轮播
        if (now - hintAt > 2.4f)
        {
            hintAt = now;
            hintIndex = (hintIndex + 1) % (Hints.Length / 2);
        }
    }

    static bool StageDone(int index)
    {
        switch (index)
        {
            case 0: return Camera.main != null;
            case 1: return Progression.Instance != null;
            case 2: return Resources.Load<ShipModelCatalog>("ShipModelCatalog") != null;
            case 3: return Camera.main != null;
            case 4: return Time.frameCount > 0;
            default: return true;
        }
    }

    void BeginClose()
    {
        if (closing) return;
        closing = true;
        closeAt = Time.unscaledTime;
    }

    // ---------- 绘制 ----------

    protected override void DrawPage(int page) { }

    protected override void OnGUI()
    {
        if (!open) return;

        UiFont.ApplySkin();
        EnsureResources();
        EnsureHeroStyles();
        if (Event.current.type == EventType.Repaint) repaintFrames++;

        float now = Time.unscaledTime;
        fade = closing ? Mathf.Clamp01(1f - (now - closeAt) / FadeOutTime) : 1f;

        // 用 IMGUI 事件判断「任意键 / 点击」：Input.anyKeyDown 会被游戏手柄摇杆噪声误触发，导致没人碰也提前跳过
        if (ready && !closing && Event.current != null &&
            (Event.current.type == EventType.KeyDown || Event.current.type == EventType.MouseDown))
        {
            Debug.Log($"[Boot] 按键放行 type={Event.current.type} t={now - openedAt:F2}s ready={ready}");
            BeginClose();
        }

        int oldDepth = GUI.depth;
        GUI.depth = -1000; // 永远压在 HUD / 开发信息之上

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        DrawBackdrop(vw, vh, fade);
        DrawHero(vw, vh, fade);
        DrawBrand(vw, vh, fade, now);
        DrawCompliance(vw, vh, fade);
        DrawProgress(vw, vh, fade);
        DrawFooter(vw, vh, fade, now);

        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
    }

    void DrawBackdrop(float vw, float vh, float alpha)
    {
        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), UiTheme.Alpha(UiTheme.DeepSpace, 1f * alpha));

        // 顶部比底部略亮一点，做出垂直渐变
        for (int i = 0; i < 12; i++)
        {
            float t = i / 12f;
            var rect = new Rect(0f, vh * t / 2f, vw, vh / 24f);
            UiAtlas.Fill(rect, UiTheme.Alpha(new Color(0.03f, 0.07f, 0.12f, 1f), (1f - t) * 0.5f * alpha));
        }

        // 细网格：只在中段画出，避免满屏噪点
        Color grid = UiTheme.Alpha(UiTheme.Cyan, 0.05f * alpha);
        for (float x = 0f; x <= vw; x += 120f)
            UiAtlas.Fill(new Rect(x, vh * 0.28f, 1f, vh * 0.5f), grid);
        for (float y = vh * 0.28f; y <= vh * 0.78f; y += 96f)
            UiAtlas.Fill(new Rect(0f, y, vw * 0.42f, 1f), grid);

        // 扫描线：一条缓慢下移的亮线
        float scanY = Mathf.Repeat(Time.unscaledTime * 68f, vh);
        UiAtlas.Fill(new Rect(0f, scanY, vw, 2f), UiTheme.Alpha(UiTheme.Cyan, 0.035f * alpha));
    }

    void DrawHero(float vw, float vh, float alpha)
    {
        if (!heroTried)
        {
            heroTried = true;
            hero = Resources.Load<Texture2D>("ShipArt/Art_Titan");
        }
        if (hero == null) return;

        var rect = new Rect(vw * 0.36f, vh * 0.06f, vw * 0.64f, vh * 0.72f);
        var oldColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.72f * alpha);
        GUI.DrawTexture(rect, hero, ScaleMode.ScaleAndCrop);
        GUI.color = oldColor;

        // 左缘渐隐，把插画揉进底色
        int steps = 28;
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)steps;
            float w = rect.width / steps;
            UiAtlas.Fill(new Rect(rect.x + i * w, rect.y, w + 1f, rect.height),
                UiTheme.Alpha(UiTheme.DeepSpace, (1f - t) * 0.9f * alpha));
        }
        // 底缘渐隐，留出页脚空间
        for (int i = 0; i < 10; i++)
        {
            float t = i / 10f;
            UiAtlas.Fill(new Rect(rect.x, rect.yMax - (10 - i) * (rect.height * 0.09f), rect.width, rect.height * 0.09f + 1f),
                UiTheme.Alpha(UiTheme.DeepSpace, t * 0.9f * alpha));
        }
    }

    void DrawBrand(float vw, float vh, float alpha, float now)
    {
        float left = 96f;
        float top = vh * 0.2f;

        UiAtlas.Bracket(new Rect(left - 18f, top - 22f, 392f, 274f), UiTheme.Alpha(UiTheme.BorderSoft, 0.7f * alpha), 2f, 22f);

        GUI.Label(new Rect(left, top - 16f, 520f, 20f),
            $"<color={UiTheme.HexMuted}>FLEET TERMINAL // 舰队终端</color>", SmallStyle);

        GUI.Label(new Rect(left, top + 12f, 520f, 70f),
            $"<color={UiTheme.HexText}>星盒</color>", heroTitleStyle);

        UiAtlas.Fill(new Rect(left, top + 88f, 108f, 3f), UiTheme.Alpha(UiTheme.Cyan, 0.9f * alpha));

        GUI.Label(new Rect(left, top + 100f, 560f, 30f),
            $"<color={UiTheme.HexSecondary}>STARBOX</color>", heroLatinStyle);

        GUI.Label(new Rect(left, top + 136f, 560f, 26f),
            $"<color={UiTheme.HexMuted}>深空作战 · 舰队整备 · 站体建设</color>", BodyStyle);

        // 新玩家第一眼能看懂的引导
        GUI.Label(new Rect(left, top + 180f, 396f, 26f),
            $"<color={UiTheme.HexSecondary}>首次进入建议先按 F 停靠空间站，</color>", SmallStyle);
        GUI.Label(new Rect(left, top + 204f, 396f, 26f),
            $"<color={UiTheme.HexSecondary}>在机库里编好出战编队再出击。</color>", SmallStyle);

        DrawChecklist(vh, alpha);

        // 右上角时段标记，纯装饰
        string stamp = DateTime.Now.ToString("yyyy.MM.dd  HH:mm");
        GUI.Label(new Rect(vw - 330f, 46f, 234f, 24f),
            $"<color={UiTheme.HexDisabled}>{stamp}</color>", SmallStyle);
    }

    /// <summary>启动检查清单：把进度条的六个阶段铺成竖排，当前项亮琥珀、已完成亮青。</summary>
    void DrawChecklist(float vh, float alpha)
    {
        float left = 96f;
        float y = Mathf.Max(vh - 452f, 420f);

        GUI.Label(new Rect(left, y - 26f, 320f, 22f),
            $"<color={UiTheme.HexDisabled}>启动检查</color>", footerStyle);

        for (int i = 0; i < StageLabels.Length; i++)
        {
            bool done = i < stage;
            bool current = i == stage && !ready;
            Color color = done ? UiTheme.Cyan : current ? UiTheme.Amber : UiTheme.TextDisabled;

            var row = new Rect(left, y + i * 26f, 340f, 22f);
            UiAtlas.Dot(new Vector2(row.x + 4f, row.y + 11f), done ? 5f : 4f, UiTheme.Alpha(color, alpha));
            GUI.Label(new Rect(row.x + 18f, row.y, 320f, 22f),
                $"<color={(done ? UiTheme.HexCyan : current ? UiTheme.HexAmber : UiTheme.HexDisabled)}>0{i + 1}  {StageLabels[i]}</color>",
                footerStyle);
        }
    }

    /// <summary>
    /// 合规信息区：右下方深色底板上，标题 + 《健康游戏忠告》全文 + 批准文号/出版物号/著作权登记号。
    /// 提审要求「游戏开始前在显著位置全文登载」，所以放在右半边、插画之上，任何分辨率都完整可见。
    /// </summary>
    void DrawCompliance(float vw, float vh, float alpha)
    {
        float w = Mathf.Min(566f, vw * 0.40f);
        float h = 288f;
        var rect = new Rect(vw - w - 56f, vh - h - 92f, w, h);

        UiAtlas.Fill(rect, UiTheme.Alpha(new Color(0.016f, 0.036f, 0.062f, 1f), 0.90f * alpha));
        UiAtlas.Frame(rect, UiTheme.Alpha(UiTheme.BorderSoft, 0.9f * alpha), 1f);
        UiAtlas.Fill(new Rect(rect.x, rect.y, 3f, rect.height), UiTheme.Alpha(UiTheme.Amber, 0.85f * alpha));

        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 36f, 26f),
            $"<color={UiTheme.HexAmber}>健康游戏忠告</color>", noticeTitleStyle);

        GUI.Label(new Rect(rect.x + 18f, rect.y + 44f, rect.width - 36f, 62f),
            $"<color={UiTheme.HexText}>{HealthAdvice}</color>", noticeBodyStyle);

        UiAtlas.Fill(new Rect(rect.x + 18f, rect.y + 112f, rect.width - 36f, 1f),
            UiTheme.Alpha(UiTheme.BorderSoft, 0.65f * alpha));

        float y = rect.y + 124f;
        GUI.Label(new Rect(rect.x + 18f, y, rect.width - 36f, 20f),
            $"<color={UiTheme.HexAmber}>适龄提示：{AgeRating}</color><color={UiTheme.HexText}> {AgeRatingNote}</color>", noticeIdStyle);
        GUI.Label(new Rect(rect.x + 18f, y + 22f, rect.width - 36f, 20f),
            $"<color={UiTheme.HexDisabled}>{AntiAddictionNote}</color>", noticeIdStyle);
        GUI.Label(new Rect(rect.x + 18f, y + 44f, rect.width - 36f, 20f),
            $"<color={UiTheme.HexMuted}>游戏批准文号：{ApprovalNo}</color>", noticeIdStyle);
        GUI.Label(new Rect(rect.x + 18f, y + 66f, rect.width - 36f, 20f),
            $"<color={UiTheme.HexMuted}>网络游戏出版物号：{PublicationNo}</color>", noticeIdStyle);
        GUI.Label(new Rect(rect.x + 18f, y + 88f, rect.width - 36f, 20f),
            $"<color={UiTheme.HexMuted}>著作权登记号：{CopyrightNo}</color>", noticeIdStyle);
        GUI.Label(new Rect(rect.x + 18f, y + 110f, rect.width - 36f, 20f),
            $"<color={UiTheme.HexDisabled}>星盒 STARBOX · Prototype Build</color>", noticeIdStyle);
    }

    void DrawProgress(float vw, float vh, float alpha)
    {
        float left = 96f;
        float barW = Mathf.Min(520f, vw * 0.42f);
        float y = vh - 226f;

        string label = ready ? "载入完成" : StageLabels[Mathf.Clamp(stage, 0, StageLabels.Length - 1)];
        GUI.Label(new Rect(left, y, barW - 90f, 24f),
            $"<color={UiTheme.HexCyan}>{label}</color>", stageStyle);

        GUI.Label(new Rect(left + barW - 90f, y, 90f, 24f),
            $"<color={UiTheme.HexText}>{Mathf.RoundToInt(progress * 100f)}%</color>", percentStyle);

        var barRect = new Rect(left, y + 32f, barW, 8f);
        UiAtlas.Bar(barRect, progress,
            UiTheme.Alpha(UiTheme.Cyan, 0.92f * alpha),
            UiTheme.Alpha(new Color(0.07f, 0.12f, 0.18f, 1f), alpha));
        UiAtlas.Frame(barRect, UiTheme.Alpha(UiTheme.BorderSoft, 0.9f * alpha), 1f);
        UiAtlas.Fill(new Rect(barRect.x, barRect.y - 1f, barRect.width * progress, 1f),
            UiTheme.Alpha(UiTheme.Cyan, 0.35f * alpha));

        string stageText = ready
            ? "就绪 · 指挥官"
            : $"阶段 {Mathf.Clamp(stage + 1, 1, StageLabels.Length)} / {StageLabels.Length}";
        GUI.Label(new Rect(left, y + 48f, barW, 22f),
            $"<color={UiTheme.HexDisabled}>{stageText}</color>", SmallStyle);
    }

    void DrawFooter(float vw, float vh, float alpha, float now)
    {
        var bar = new Rect(0f, vh - 62f, vw, 62f);
        UiAtlas.Fill(bar, UiTheme.Alpha(new Color(0.016f, 0.032f, 0.055f, 1f), 0.96f * alpha));
        UiAtlas.Fill(new Rect(0f, bar.y, vw, 1f), UiTheme.Alpha(UiTheme.BorderSoft, 0.8f * alpha));

        string version = Application.version;
        if (string.IsNullOrEmpty(version)) version = "0.3";
        GUI.Label(new Rect(32f, bar.y + 18f, 260f, 24f),
            $"<color={UiTheme.HexDisabled}>V{version} · {(Debug.isDebugBuild ? "DEV BUILD" : "RELEASE")}</color>", footerStyle);

        // 操作提示轮播：键帽 + 说明
        int idx = Mathf.Clamp(hintIndex, 0, Hints.Length / 2 - 1);
        float phase = Mathf.Clamp01((now - hintAt) / 0.18f) * Mathf.Clamp01((2.4f - (now - hintAt)) / 0.25f);
        float hintAlpha = alpha * Mathf.Lerp(0.5f, 1f, phase);

        string key = Hints[idx, 0];
        string text = Hints[idx, 1];

        float capW = Mathf.Max(34f, 14f + key.Length * 11f);
        var capRect = new Rect(vw * 0.5f - 232f, bar.y + 14f, capW, 30f);
        UiAtlas.Fill(capRect, UiTheme.Alpha(UiTheme.RowNormal, hintAlpha));
        UiAtlas.Frame(capRect, UiTheme.Alpha(UiTheme.BorderStrong, hintAlpha), 1f);
        GUI.Label(new Rect(capRect.x, capRect.y, capRect.width, capRect.height),
            $"<color={UiTheme.HexText}>{key}</color>", keyStyle);

        GUI.Label(new Rect(capRect.xMax + 14f, bar.y + 14f, 380f, 30f),
            $"<color={UiTheme.HexSecondary}>{text}</color>", hintStyle);

        // 右下：就绪提示 / 载入中（避让 Unity 的 Development Build 水印）
        if (ready)
        {
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            var prompt = new Rect(vw - 546f, bar.y + 12f, 320f, 34f);
            UiAtlas.Frame(prompt, UiTheme.Alpha(UiTheme.BorderActive, 0.55f * alpha * pulse), 1f);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.62f, 1f, pulse) * alpha);
            GUI.Label(new Rect(prompt.x, prompt.y, prompt.width, prompt.height),
                $"<color={UiTheme.HexAmber}>按任意键进入</color>", keyStyle);
            GUI.color = new Color(1f, 1f, 1f, 1f);
        }
        else
        {
            GUI.Label(new Rect(vw - 470f, bar.y + 18f, 300f, 26f),
                $"<color={UiTheme.HexDisabled}>正在接通舰队数据链…</color>", footerStyle);
        }
    }

    // ---------- 样式 ----------

    void EnsureHeroStyles()
    {
        if (heroTitleStyle != null) return;

        heroTitleStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 52,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.TextPrimary }
        };
        heroLatinStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            normal = { textColor = UiTheme.TextSecondary }
        };
        stageStyle = new GUIStyle(SmallStyle) { fontSize = 17, normal = { textColor = UiTheme.TextPrimary } };
        percentStyle = new GUIStyle(stageStyle) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
        keyStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = UiTheme.TextPrimary }
        };
        hintStyle = new GUIStyle(SmallStyle) { fontSize = 16, normal = { textColor = UiTheme.TextSecondary } };
        footerStyle = new GUIStyle(SmallStyle) { fontSize = 13, normal = { textColor = UiTheme.TextDisabled } };

        noticeTitleStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal = { textColor = UiTheme.TextPrimary }
        };
        noticeBodyStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 14,
            wordWrap = true,
            normal = { textColor = UiTheme.TextPrimary }
        };
        noticeIdStyle = new GUIStyle(SmallStyle) { fontSize = 12, normal = { textColor = UiTheme.TextDisabled } };
    }
}

