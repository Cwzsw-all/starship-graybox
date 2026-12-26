using UnityEngine;

/// <summary>
/// 记忆索引面板：停靠后按 O 打开。左边是索引目录（已恢复 / 未恢复都列出来），右边是正文。
///
/// 只做「回看」，不提供任何操作：不改任务、不下指令、不结算。
/// 打开方式与报价单完全一致——先收机库，关掉再还回去，避免两个全屏页面互相盖。
/// </summary>
[DefaultExecutionOrder(120)]
public class IndexScreen : ScreenPanel
{
    public Progression progress;
    public MissionDirector mission;

    static IndexScreen instance;
    static bool open;

    public static bool IsOpen => open;

    int cursor;
    float nextFindAt;

    /// <summary>末页签名翻的是第几局；-1 表示「跟着最新那一局」。</summary>
    int sigPage = -1;

    /// <summary>正文要换行：记忆是段落，不是一行标签。</summary>
    GUIStyle wrapStyle;

    GUIStyle WrapStyle
    {
        get
        {
            if (wrapStyle == null)
            {
                wrapStyle = new GUIStyle(BodyStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            }
            return wrapStyle;
        }
    }

    GUIStyle titleLeft;

    /// <summary>基类的大标题是居中样式，正文区的标题要左对齐。</summary>
    GUIStyle TitleLeft
    {
        get
        {
            if (titleLeft == null)
            {
                titleLeft = new GUIStyle(BodyStyle)
                {
                    // 用面板标题字号（24）而不是大标题（34）：34 号在 28 高的行里会被裁掉下半截
                    fontSize = UiTheme.FontPanelTitle,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
            }
            return titleLeft;
        }
    }

    protected override bool IsPanelOpen => open;
    protected override float DimAlpha => 0.94f;
    protected override float PanelInset => 40f;
    protected override float MaxPanelWidth => 1180f;
    protected override float MaxPanelHeight => 700f;

    void Awake()
    {
        instance = this;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        // 开局就把表读一遍：WebGL 走 Resources 路径，读不到只会静默变成空表，
        // 等到玩家真去翻索引才发现就太晚了——这里先在 console 留一行。
        if (MemoryIndex.TotalCount == 0) Debug.LogWarning("[Index] 记忆索引为空，检查 Resources/Data/index.json");

        if (instance != null) return;

        var host = new GameObject("IndexScreen");
        DontDestroyOnLoad(host);
        host.AddComponent<IndexScreen>();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        open = false;
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        if ((progress == null || mission == null) && Time.unscaledTime >= nextFindAt)
        {
            nextFindAt = Time.unscaledTime + 1f;
            if (progress == null) progress = FindObjectOfType<Progression>();
            if (mission == null) mission = FindObjectOfType<MissionDirector>();
        }

        if (open && !CanOpen)
        {
            open = false;
            return;
        }

        if (GameInput.ActionDown(GameAction.OpenIndex))
        {
            if (CanOpen) Toggle();
            else if (mission != null && mission.Current != MissionDirector.State.Docked)
                UiFeedback.Error("索引在空间站里翻，先停靠");
            return;
        }

        if (!open) return;

        // 决策卡开着时让出键盘；报价单开着时也不抢方向键
        if (ChoiceCard.IsOpen || ContractBoard.IsOpen) return;

        if (GameInput.UiDown(KeyCode.UpArrow)) Move(-1);
        if (GameInput.UiDown(KeyCode.DownArrow)) Move(1);

        // 末页上左右键翻历次档案：只在 ARC-9 那一页、而且确实留了多局时才响应，
        // 免得在别的记忆页上抢了本该是别的用途的按键
        if (cursor >= 0 && cursor < MemoryIndex.All.Length && MemoryIndex.All[cursor].id == "frag_arc9")
        {
            int pages = EndingDirector.SignatureCount;
            if (pages > 1)
            {
                int shown = sigPage < 0 || sigPage >= pages ? pages - 1 : sigPage;
                if (GameInput.UiDown(KeyCode.LeftArrow))
                {
                    sigPage = (shown + pages - 1) % pages;
                    UiFeedback.Blip();
                }
                else if (GameInput.UiDown(KeyCode.RightArrow))
                {
                    sigPage = (shown + 1) % pages;
                    UiFeedback.Blip();
                }
            }
        }

        if (GameInput.UiDown(KeyCode.Return) || GameInput.UiDown(KeyCode.KeypadEnter))
        {
            // Enter 只是「读这一页」，没有别的含义；给一声轻响免得以为没反应
            UiFeedback.Blip();
        }
    }

    bool CanOpen => mission != null && mission.Current == MissionDirector.State.Docked;

    public static void ForceOpen()
    {
        if (instance == null)
        {
            Debug.LogWarning("[Index] 索引面板实例不存在，ForceOpen 无效");
            return;
        }

        instance.EnsureRefs();
        instance.OpenNow();
    }

    void EnsureRefs()
    {
        if (progress == null) progress = FindObjectOfType<Progression>();
        if (mission == null) mission = FindObjectOfType<MissionDirector>();
    }

    public static void CloseScreen()
    {
        if (instance != null) instance.Close();
    }

    /// <summary>调试/取证用：直接把光标放到指定页，省得靠按键模拟。</summary>
    public static void DebugSelect(int index)
    {
        if (instance == null) return;
        int count = MemoryIndex.All.Length;
        if (count == 0) return;
        instance.cursor = Mathf.Clamp(index, 0, count - 1);
        Debug.Log($"[Index] 光标 → {instance.cursor}（{MemoryIndex.All[instance.cursor].id}）");
    }

    /// <summary>调试/取证用：直接翻到指定那一局的签名。</summary>
    public static void DebugSigPage(int index)
    {
        if (instance == null) return;
        instance.sigPage = Mathf.Max(0, index);
        Debug.Log($"[Index] 签名页 → {index}（共 {EndingDirector.SignatureCount} 张）");
    }

    bool askedHangar;

    void Toggle()
    {
        if (open) Close();
        else
        {
            if (ChoiceCard.IsOpen || ContractBoard.IsOpen) return;
            OpenNow();
        }
    }

    void OpenNow()
    {
        open = true;
        cursor = 0;
        sigPage = -1;

        askedHangar = progress != null && progress.LoadoutOpen;
        if (askedHangar) progress.CloseLoadout();

        // 只出声，不弹「机库整备」那句 Toast——那句话在这层界面里是错的
        UiFeedback.PanelOpenedQuiet();
        Debug.Log($"[Index] 索引打开 docked={(mission != null && mission.Current == MissionDirector.State.Docked)} " +
                  $"收机库={askedHangar} 已恢复 {MemoryIndex.UnlockedCount}/{MemoryIndex.TotalCount}");
    }

    void Close()
    {
        if (!open) return;
        open = false;
        UiFeedback.PanelClosed();

        if (askedHangar && mission != null && mission.Current == MissionDirector.State.Docked
            && progress != null && !progress.LoadoutOpen)
        {
            progress.OpenLoadout();
        }
        askedHangar = false;
    }

    void Move(int step)
    {
        int count = MemoryIndex.All.Length;
        if (count == 0) return;
        cursor = (cursor + step + count) % count;
        sigPage = -1;   // 换页就回到「最新那一局」，别把上一页的翻页位置带过去
        UiFeedback.Blip();
    }

    protected override void OnGUI()
    {
        int oldDepth = GUI.depth;
        GUI.depth = -500;
        base.OnGUI();
        GUI.depth = oldDepth;
    }

    protected override void DrawPage(int page)
    {
        var panel = PanelRect;
        float pad = 26f;
        float x = panel.x + pad;
        float y = panel.y + 18f;
        float w = panel.width - pad * 2f;

        GUI.Label(new Rect(x, y, w, 38f),
            "<color=#6FE3FF>MEMORY INDEX</color>  记忆索引", TitleStyle);
        string watch = TowerWatches ? "　·　<color=#E8E2C8>白塔校勘在替你补缺</color>" : "";
        GUI.Label(new Rect(x, y + 38f, w, 20f),
            $"<color={UiTheme.HexMuted}>已恢复 {MemoryIndex.UnlockedCount} / {MemoryIndex.TotalCount} 段 · 文明档案 {Civilization.ArchivePercent}% · 缺页处只留编号，内容还没找回来</color>{watch}",
            SmallStyle);

        float listY = y + 68f;
        float listH = panel.height - 68f - 96f;
        float listW = 420f;

        DrawSection(new Rect(x, listY, listW, listH), "索引目录", true);

        var all = MemoryIndex.All;
        float rowH = 58f;
        int rows = Mathf.FloorToInt((listH - 34f - 8f) / (rowH + 6f));
        int first = Mathf.Clamp(cursor - rows / 2, 0, Mathf.Max(0, all.Length - rows));

        for (int i = 0; i < rows; i++)
        {
            int index = first + i;
            if (index >= all.Length) break;

            var fragment = all[index];
            if (fragment == null) continue;

            float ry = listY + 34f + i * (rowH + 6f);
            var rect = new Rect(x + 10f, ry, listW - 20f, rowH);
            bool selected = index == cursor;
            bool known = MemoryIndex.IsUnlocked(fragment.id);

            DrawRow(rect, selected, known ? UiTheme.Cyan : UiTheme.BorderStrong);

            string title = known ? DisplayTitle(fragment) : "未恢复 · " + MaskTitle(fragment.id);
            Color titleColor = known ? UiTheme.TextPrimary : UiTheme.TextMuted;
            GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 24f),
                $"<color={UiTheme.Hex(titleColor)}>{title}</color>", BodyStyle);

            string sub = known
                ? (fragment.id == "frag_arc9" && IsSigned ? "本局记录 · 结局后补全" : fragment.source)
                : (TowerWatches ? "白塔校勘 · 已登记，待移交" : "还没有找到出处");
            GUI.Label(new Rect(rect.x + 12f, rect.y + 33f, rect.width - 24f, 18f),
                $"<color={UiTheme.HexMuted}>{sub}</color>", SmallStyle);
        }

        float bodyX = x + listW + 20f;
        float bodyW = panel.xMax - pad - bodyX;
        var bodyRect = new Rect(bodyX, listY, bodyW, listH);
        DrawSection(bodyRect, "正文", false);
        DrawBody(bodyRect, all.Length == 0 ? null : all[Mathf.Clamp(cursor, 0, all.Length - 1)]);

        var strip = new Rect(x, panel.yMax - 88f, w, 34f);
        DrawResourceStrip(strip,
            $"<color={UiTheme.HexMuted}>索引只记录读到过的东西，不代替判断 ·</color> " +
            $"<color={UiTheme.HexCyan}>按 O 或 Esc 合上</color>");
        DrawPanelFooter(FooterText());
    }

    static bool TowerWatches => FactionSystem.Value("tower") >= 20;

    /// <summary>末页在结局之后换名字：它不再是「原始编号」，而是这一局自己的记录。</summary>
    static bool IsSigned => EndingDirector.Ended && EndingDirector.Chosen != StoryEnding.None;

    static string DisplayTitle(IndexFragment fragment)
    {
        if (fragment == null) return "";
        if (fragment.id == "frag_arc9" && IsSigned) return "ARC-9 · 末页";
        return fragment.title;
    }

    /// <summary>未恢复的页留一个可辨的编号：不让玩家完全不知道缺了什么，也不假造内容。</summary>
    static string MaskTitle(string id)
    {
        if (id == "frag_arc9") return "原始编号";
        if (id == "frag_k7") return "K-7 值班记录";
        if (id == "frag_purge") return "清剿协议";
        if (id == "frag_registry") return "登记条例";
        if (id == "frag_manifest") return "货运单";
        if (id == "frag_pact_ledger") return "星约的账";
        if (id == "frag_scrap") return "无籍航线";
        if (id == "frag_patrol") return "巡防指派单";
        if (id == "frag_core") return "核心日志";
        return "损坏的段";
    }

    void DrawBody(Rect rect, IndexFragment fragment)
    {
        float x = rect.x + 20f;
        float w = rect.width - 40f;
        float y = rect.y + 38f;

        if (fragment == null)
        {
            GUI.Label(new Rect(x, y, w, 24f),
                $"<color={UiTheme.HexMuted}>索引是空的。</color>", BodyStyle);
            return;
        }

        bool known = MemoryIndex.IsUnlocked(fragment.id);
        if (!known)
        {
            GUI.Label(new Rect(x, y, w, 24f),
                $"<color={UiTheme.HexMuted}>这一段还没有恢复。</color>", BodyStyle);
            GUI.Label(new Rect(x, y + 34f, w, 60f),
                $"<color={UiTheme.HexMuted}>线索可能在某段通讯、某份合同结算之后出现。继续飞，别停在这里找。</color>",
                WrapStyle);

            if (TowerWatches)
            {
                GUI.Label(new Rect(x, y + 96f, w, 48f),
                    "<color=#E8E2C8>白塔的校勘员在这一页边上做了记号——他们知道这页在哪，只是还没交出来。</color>",
                    WrapStyle);
            }
            return;
        }

        GUI.Label(new Rect(x, y, w, 32f),
            $"<color={UiTheme.HexCyan}>{DisplayTitle(fragment)}</color>", TitleLeft);
        y += 38f;
        GUI.Label(new Rect(x, y, w, 20f),
            $"<color={UiTheme.HexMuted}>出处 · {(fragment.id == "frag_arc9" && IsSigned ? "本局记录 · 结局后补全" : fragment.source)}</color>", SmallStyle);
        y += 28f;

        Fill(new Rect(x, y, w, 1f), UiTheme.Alpha(UiTheme.BorderSoft, 0.9f));
        y += 14f;

        // 正文按估算高度给足空间：记忆段落最多四五句，700 高的面板足够
        GUI.Label(new Rect(x, y, w, rect.yMax - y - 20f),
            $"<color={UiTheme.Hex(UiTheme.TextPrimary)}>{fragment.body}</color>", WrapStyle);

        // 末页签名：结局不是终点，只是这一局盖了个章——签完之后玩家照样能接着飞。
        // 下面的数字是签字那一刻的快照，不是当前值（收场之后声望还会继续变）。
        if (fragment.id == "frag_arc9" && IsSigned)
        {
            int pages = EndingDirector.SignatureCount;
            if (sigPage < 0 || sigPage >= pages) sigPage = Mathf.Max(0, pages - 1);
            string sig = EndingDirector.SignatureAt(sigPage);
            if (string.IsNullOrEmpty(sig)) sig = EndingDirector.Snapshot;

            float sy = y + 108f;
            Fill(new Rect(x, sy, w, 1f), UiTheme.Alpha(UiTheme.Amber, 0.6f));

            // 有历次档案时，抬头右上角挂一个页码，别让玩家以为翻的是同一张纸
            string pageTag = pages > 1
                ? $"　<color=#9FB0C4>第 {sigPage + 1}/{pages} 局</color>"
                : "";
            GUI.Label(new Rect(x, sy + 12f, w, 26f),
                $"<color=#E8C87A>末页签名 · {EndingDirector.RouteOf(sig)}</color>{pageTag}", BodyStyle);
            GUI.Label(new Rect(x, sy + 40f, w, 22f),
                "<color=#C8D3E0>撕掉的那一半补上了：ARC-9。签名人一栏，写的是你自己的名字。</color>", SmallStyle);

            float ly = sy + 68f;
            if (!string.IsNullOrEmpty(sig))
            {
                foreach (string row in sig.Split('\n'))
                {
                    GUI.Label(new Rect(x, ly, w, 20f),
                        $"<color=#C8D3E0>{row}</color>", SmallStyle);
                    ly += 22f;
                }
            }
            else
            {
                GUI.Label(new Rect(x, ly, w, 20f),
                    "<color=#C8D3E0>路线 · 已签署（早期记录没有快照）</color>", SmallStyle);
                ly += 22f;
            }

            GUI.Label(new Rect(x, ly + 8f, w, 70f),
                "<color=#9FB0C4>这一页之后不是终章——星区还在，活儿也还在，档案会接着往下记。</color>", WrapStyle);

            if (pages > 1)
            {
                GUI.Label(new Rect(x, ly + 52f, w, 20f),
                    "<color=#6F7E90>←/→ 翻旧局的签名 · 右到头就是最新这一局</color>", SmallStyle);
            }
        }
    }

    string FooterText()
    {
        return $"↑/↓ 翻页 · Enter 只是读一遍 · {InputBindings.KeyName(GameAction.OpenIndex)} / Esc 合上";
    }
}
