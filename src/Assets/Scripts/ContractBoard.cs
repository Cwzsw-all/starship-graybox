using UnityEngine;

/// <summary>
/// 空间站报价单：停靠且机库开着时按 Y 打开（只在停靠可用，飞行中打不开）。
/// 左边四份合同，右边是条款与雇主；↑/↓ 选，Enter 接单，X 放弃当前合同，Y / Esc 关闭。
///
/// 这里刻意不做「任务追踪面板」——接单之后所有进度都回到 HUD 左侧那条合同条上，
/// 玩家关掉面板就继续飞，不用记任何操作。
/// </summary>
[DefaultExecutionOrder(118)]
public class ContractBoard : ScreenPanel
{
    public Progression progress;
    public MissionDirector mission;

    static ContractBoard instance;
    static bool open;

    public static bool IsOpen => open;

    int cursor;
    string message = "";
    float messageUntil;

    /// <summary>合同简介要换行：默认 SmallStyle 不换行，长句会直接从行里溢出去压到下一份合同。</summary>
    GUIStyle wrapStyle;

    GUIStyle WrapStyle
    {
        get
        {
            if (wrapStyle == null)
            {
                wrapStyle = new GUIStyle(SmallStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            }
            return wrapStyle;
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

    /// <summary>场景里没有挂这个组件时自建一份（跟 StoryDirector 同一套做法，避免改场景 YAML）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        if (instance != null) return;

        var host = new GameObject("ContractBoard");
        DontDestroyOnLoad(host);
        host.AddComponent<ContractBoard>();
    }

    float nextFindAt;

    void OnDestroy()
    {
        if (instance == this) instance = null;
        open = false;
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        // 场景对象晚于本组件生成时也要接上，不能抓一次抓不到就永久为 null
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

        if (GameInput.ActionDown(GameAction.OpenContracts))
        {
            if (CanOpen) Toggle();
            else if (mission != null && mission.Current != MissionDirector.State.Docked)
                UiFeedback.Error("报价单在空间站里，先停靠");
            return;
        }

        if (!open) return;

        // 决策卡开着时让出键盘：Enter 是「确认选项」，不能同时被当成接单
        if (ChoiceCard.IsOpen) return;

        // 索引开着时也不接 Y：两个全屏面板不叠着开
        if (IndexScreen.IsOpen) return;

        if (GameInput.UiDown(KeyCode.UpArrow)) Move(-1);
        if (GameInput.UiDown(KeyCode.DownArrow)) Move(1);

        // 界面键走 GameInput.UiDown：手机上的 ↑/↓/OK 是合成键，只读 Input 会全部失灵
        if (GameInput.UiDown(KeyCode.Return) || GameInput.UiDown(KeyCode.KeypadEnter))
        {
            TryAccept();
            return;
        }

        if (GameInput.UiDown(KeyCode.X)) TryAbandon();
    }

    /// <summary>只能在停靠状态打开（舰船已挂接、战斗已冻结）。</summary>
    bool CanOpen => mission != null && mission.Current == MissionDirector.State.Docked;

    /// <summary>调试/取证用：把光标放到指定合同上，省得靠按键模拟。</summary>
    public static void DebugSelect(int index)
    {
        if (instance == null) return;
        int count = ContractSystem.Offers.Length;
        if (count == 0) return;
        instance.cursor = Mathf.Clamp(index, 0, count - 1);
        Debug.Log($"[Contract] 光标 → {instance.cursor}（{ContractSystem.Offers[instance.cursor].id}）");
    }

    public static void ForceOpen()
    {
        if (instance == null)
        {
            Debug.LogWarning("[Contract] 报价单实例不存在，ForceOpen 无效");
            return;
        }

        instance.EnsureRefs();
        instance.OpenNow();
    }

    /// <summary>立刻补齐场景引用：脚本自建得比场景对象早，不补的话 CanOpen 会判成「没停靠」。</summary>
    void EnsureRefs()
    {
        if (progress == null) progress = FindObjectOfType<Progression>();
        if (mission == null) mission = FindObjectOfType<MissionDirector>();
    }

    public static void CloseScreen()
    {
        if (instance != null) instance.Close();
    }

    bool askedHangar;

    void Toggle()
    {
        if (open) Close();
        else
        {
            // 决策卡开着时不开界面（跟改造/建造保持同一规矩）
            if (ChoiceCard.IsOpen || IndexScreen.IsOpen) return;
            OpenNow();
        }
    }

    /// <summary>
    /// 开报价单时把机库收起来：机库是整屏不透明页面，两个全屏面板叠在一起画谁在上面不由我们决定，
    /// 实测机库会盖掉报价单。决策卡当年也是靠「先收机库」解决的，沿用同一招。
    /// </summary>
    void OpenNow()
    {
        open = true;
        cursor = 0;
        message = "";

        askedHangar = progress != null && progress.LoadoutOpen;
        if (askedHangar) progress.CloseLoadout();

        UiFeedback.PanelOpenedQuiet();
        Debug.Log($"[Contract] 报价单打开 docked={(mission != null && mission.Current == MissionDirector.State.Docked)} 收机库={askedHangar}");
    }

    void Close()
    {
        if (!open) return;
        open = false;
        message = "";
        UiFeedback.PanelClosed();

        // 关掉报价单回到机库；已经出击了就不往回捞
        if (askedHangar && mission != null && mission.Current == MissionDirector.State.Docked
            && progress != null && !progress.LoadoutOpen)
        {
            progress.OpenLoadout();
        }
        askedHangar = false;
    }

    void Move(int step)
    {
        int count = ContractSystem.Offers.Length;
        if (count == 0) return;
        cursor = (cursor + step + count) % count;
        UiFeedback.Blip();
    }

    void TryAccept()
    {
        var offer = ContractSystem.Offers[Mathf.Clamp(cursor, 0, ContractSystem.Offers.Length - 1)];
        if (!ContractSystem.Accept(offer.id, out string reason))
        {
            Say(reason, UiTheme.Danger);
            UiFeedback.Error(reason);
            return;
        }

        Say("合同生效 · 回战区执行", UiTheme.Success);
    }

    void TryAbandon()
    {
        if (ContractSystem.Active == null)
        {
            Say("当前没有在执行的合同", UiTheme.TextMuted);
            return;
        }

        ContractSystem.Abandon();
        Say("已毁约 · 声望已扣", UiTheme.Danger);
    }

    void Say(string text, Color color)
    {
        message = text;
        messageUntil = Time.unscaledTime + 3f;
        Debug.Log("[Contract] " + text);
    }

    /// <summary>
    /// 报价单要压在机库之上。ScreenPanel 默认不设 GUI.depth，机库（order 100）和本面板（order 118）
    /// 同深度时谁先画不确定，实测机库会盖住报价单——所以这里显式取 -500：
    /// 高于 HUD 与机库（0），低于启动遮罩（-1000）和决策卡（-2000）。
    /// </summary>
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

        GUI.Label(new Rect(x, y, w, 34f),
            "<color=#FFD27A>STATION CONTRACTS</color>  空间站报价单", TitleStyle);
        GUI.Label(new Rect(x, y + 34f, w, 20f),
            $"<color={UiTheme.HexMuted}>同一批货，两份合同。接了其中一份，另一份立刻作废 · 合金 {Economy.Alloy}</color>", SmallStyle);

        float listY = y + 66f;
        float listH = panel.height - 66f - 96f;
        float listW = 470f;

        DrawSection(new Rect(x, listY, listW, listH), "可接合同", true);

        float rowH = 104f;
        for (int i = 0; i < ContractSystem.Offers.Length; i++)
        {
            float ry = listY + 34f + i * (rowH + 8f);
            if (ry + rowH > panel.yMax - 60f) break;

            var offer = ContractSystem.Offers[i];
            bool available = ContractSystem.CanAccept(offer, out string reason);
            bool active = ContractSystem.Active != null && ContractSystem.Active.id == offer.id;

            var rect = new Rect(x + 12f, ry, listW - 24f, rowH);
            bool selected = i == cursor;
            DrawRow(rect, selected, FactionColor(offer));

            var faction = FactionSystem.Get(offer.faction);
            string factionTag = faction != null ? faction.shortName : offer.faction;
            Color tint = available ? UiTheme.TextPrimary : UiTheme.TextMuted;
            string hex = UiTheme.Hex(tint);

            GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 20f),
                $"<color={UiTheme.Hex(FactionColor(offer))}>{factionTag}</color>  <color={hex}>{offer.title}</color>", BodyStyle);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, 46f),
                $"<color={UiTheme.HexMuted}>{offer.brief}</color>", WrapStyle);

            string state = active ? "执行中" : (available ? $"报酬 {offer.reward} 合金" : "不可接");
            Color stateColor = active ? UiTheme.Success : (available ? UiTheme.Amber : UiTheme.Danger);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 76f, rect.width - 24f, 18f),
                $"<color={UiTheme.Hex(stateColor)}>{state}</color> <color={UiTheme.HexMuted}>· {Requirement(offer)}</color>", SmallStyle);
        }

        float detailX = x + listW + 20f;
        float detailW = panel.xMax - pad - detailX;
        var detailRect = new Rect(detailX, listY, detailW, listH);
        DrawSection(detailRect, "条款", false);

        var current = ContractSystem.Offers[Mathf.Clamp(cursor, 0, ContractSystem.Offers.Length - 1)];
        DrawDetail(detailRect, current);

        // 底部：当前合同 + 操作提示
        var strip = new Rect(x, panel.yMax - 88f, w, 34f);
        DrawResourceStrip(strip, CurrentLine());

        DrawPanelFooter(FooterText());
    }

    string CurrentLine()
    {
        var active = ContractSystem.Active;
        if (active == null)
        {
            return $"<color={UiTheme.HexMuted}>当前没有在执行的合同 · 选一份，Enter 接单</color>";
        }

        var faction = FactionSystem.Get(active.faction);
        string tag = faction != null ? faction.shortName : active.faction;
        return $"<color={UiTheme.HexAmber}>执行中</color>  {tag} · {active.title}   " +
               $"<color={UiTheme.HexCyan}>{ContractSystem.ProgressText(active)}</color>   " +
               $"<color={UiTheme.HexMuted}>回站自动结算 · X 放弃</color>";
    }

    string FooterText()
    {
        if (!string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil)
        {
            return $"<color={UiTheme.HexAmber}>{message}</color>";
        }
        return $"↑/↓ 选合同 · Enter 接单 · X 放弃当前 · {InputBindings.KeyName(GameAction.OpenContracts)} / Esc 关闭";
    }

    void DrawDetail(Rect rect, ContractOffer offer)
    {
        float x = rect.x + 18f;
        float w = rect.width - 36f;
        float y = rect.y + 38f;
        string primary = UiTheme.Hex(UiTheme.TextPrimary);
        string muted = UiTheme.Hex(UiTheme.TextMuted);

        var faction = FactionSystem.Get(offer.faction);
        string factionName = faction != null ? faction.name : offer.faction;
        int rep = FactionSystem.Value(offer.faction);

        GUI.Label(new Rect(x, y, w, 26f),
            $"<color={UiTheme.Hex(FactionColor(offer))}>{factionName}</color>  <color={UiTheme.HexMuted}>/ {offer.broker}</color>", BodyStyle);
        y += 34f;

        GUI.Label(new Rect(x, y, w, 60f),
            $"<color={primary}>{offer.brief}</color>", BodyStyle);
        y += 66f;

        DrawKeyValue(x, y, w, "目标", TaskText(offer)); y += 26f;
        DrawKeyValue(x, y, w, "报酬", $"{offer.reward} 合金"); y += 26f;
        DrawKeyValue(x, y, w, "接单门槛", Requirement(offer)); y += 26f;
        DrawKeyValue(x, y, w, "当前声望", $"{FactionSystem.Signed(rep)} · {FactionSystem.Tier(rep)}"); y += 26f;

        if (ContractSystem.GroupTaken(offer.group, offer.id))
        {
            y += 8f;
            GUI.Label(new Rect(x, y, w, 20f), $"<color={UiTheme.HexDanger}>这份合同已被另一方买断，不会再有第二次机会</color>", SmallStyle);
            y += 24f;
        }

        y += 10f;
        GUI.Label(new Rect(x, y, w, 20f), $"<color={muted}>结算影响</color>", SmallStyle);
        y += 22f;
        GUI.Label(new Rect(x, y, w, 40f), $"<color={primary}>{RepText(offer.repDone)}</color>", SmallStyle);
        y += 24f;
        GUI.Label(new Rect(x, y, w, 40f), $"<color={UiTheme.HexDanger}>毁约：{RepText(offer.repFail)}</color>", SmallStyle);
    }

    void DrawKeyValue(float x, float y, float w, string key, string value)
    {
        GUI.Label(new Rect(x, y, 96f, 20f), $"<color={UiTheme.HexMuted}>{key}</color>", SmallStyle);
        GUI.Label(new Rect(x + 100f, y, w - 100f, 20f), value, SmallStyle);
    }

    static string TaskText(ContractOffer offer)
    {
        return offer.kind == ContractKind.Cull
            ? $"在战区击毁 {offer.target} 个目标"
            : $"在战区撑满 {offer.target} 秒（护航）";
    }

    static string Requirement(ContractOffer offer)
    {
        if (offer.outlawOnly) return "无籍团只看一件事：有没有毁过约";
        var faction = FactionSystem.Get(offer.faction);
        string tag = faction != null ? faction.shortName : offer.faction;
        return $"{tag} 声望 ≥ {FactionSystem.Signed(offer.requires)}";
    }

    static string RepText(StoryRep[] reps)
    {
        if (reps == null || reps.Length == 0) return "无";

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < reps.Length; i++)
        {
            var rep = reps[i];
            if (rep == null || string.IsNullOrEmpty(rep.id)) continue;
            var faction = FactionSystem.Get(rep.id);
            if (sb.Length > 0) sb.Append("   ");
            sb.Append(faction != null ? faction.shortName : rep.id).Append(' ').Append(FactionSystem.Signed(rep.delta));
        }
        return sb.Length == 0 ? "无" : sb.ToString();
    }

    static Color FactionColor(ContractOffer offer)
    {
        var faction = FactionSystem.Get(offer.faction);
        return faction != null ? faction.color : UiTheme.Amber;
    }
}
