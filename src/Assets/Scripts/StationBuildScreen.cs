using UnityEngine;

/// <summary>
/// 空间站建造界面：停靠状态下按 N 打开，建造或升级平台/合金加工厂/舰船建造厂/武器/护盾模块。
/// 每种设施最高 Lv.3，升级会继续增强数值并扩展外形；合金加工厂建成后才能兑换合金。
/// </summary>
[DefaultExecutionOrder(114)]
public class StationBuildScreen : ScreenPanel
{
    public StationFacilities facilities;
    public StationHealth health;
    public MissionDirector mission;
    public Progression progress;

    static StationBuildScreen instance;
    static bool open;

    public static bool IsOpen => open;

    int cursor;
    string message = "";
    float messageUntil;

    protected override bool IsPanelOpen => open && facilities != null && mission != null
        && mission.Current == MissionDirector.State.Docked;

    protected override float DimAlpha => 0.86f;
    protected override float PanelInset => 40f;
    protected override float MaxPanelWidth => 1120f;
    protected override float MaxPanelHeight => 720f;

    void Awake()
    {
        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        open = false;
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        if (open && !IsPanelOpen)
        {
            open = false;
            return;
        }

        if (InputBindings.GetDown(GameAction.OpenStationBuild))
        {
            if (CanOpen) Toggle();
            else if (open) Close();
            return;
        }

        if (!open) return;
        if (RefitScreen.IsOpen) return;

        if (Input.GetKeyDown(KeyCode.X))
        {
            Exchange();
            return;
        }

        int count = GameData.StationModules.Count;
        if (count == 0) return;

        if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-1);
        if (Input.GetKeyDown(KeyCode.DownArrow)) Move(1);

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            BuildSelected();
        }
    }

    bool CanOpen => facilities != null && mission != null && mission.Current == MissionDirector.State.Docked;

    public static void CloseScreen()
    {
        if (instance != null) instance.Close();
    }

    void Toggle()
    {
        if (open) Close();
        else Open();
    }

    void Open()
    {
        // 决策卡开着时不开界面：Enter/Tab 那一刻属于卡
        if (ChoiceCard.IsOpen) return;
        if (RefitScreen.IsOpen) RefitScreen.CloseScreen();

        open = true;
        cursor = 0;
        message = "";
        UiFeedback.PanelOpened();
    }

    void Close()
    {
        if (!open) return;

        open = false;
        message = "";
        UiFeedback.PanelClosed();
    }

    void Move(int direction)
    {
        int count = GameData.StationModules.Count;
        int next = Mathf.Clamp(cursor + direction, 0, count - 1);
        if (next == cursor) return;

        cursor = next;
        UiFeedback.Blip();
    }

    StationModuleRecord Selected
    {
        get
        {
            var modules = GameData.StationModules;
            if (modules.Count == 0) return null;
            return modules[Mathf.Clamp(cursor, 0, modules.Count - 1)];
        }
    }

    void BuildSelected()
    {
        var record = Selected;
        if (facilities == null || record == null) return;

        if (facilities.IsBuilt(record.id))
        {
            int level = facilities.LevelOf(record.id);
            if (level >= StationFacilities.MaxLevel)
            {
                Show($"{record.displayName} 已满级");
                return;
            }

            var upgradeCost = StationFacilities.UpgradeCost(record, level + 1);
            if (!Economy.Spend(upgradeCost))
            {
                Show($"资源不足：升级需要 {upgradeCost.fragments} 碎片 + {upgradeCost.alloy} 合金");
                UiFeedback.Error("资源不足，无法升级");
                return;
            }

            facilities.Upgrade(record.id, out int newLevel);
            Show($"已升级 {record.displayName} 至 Lv.{newLevel}");
            UiFeedback.Confirm($"{record.displayName} 升级到 Lv.{newLevel}，外形与数值已更新");
            return;
        }

        if (!facilities.CanBuild(record))
        {
            Show($"前置设施未建成：{RequirementNames(record)}");
            UiFeedback.Error("需要先建造前置设施");
            return;
        }

        var cost = new ResourceCost(record.fragmentCost, record.alloyCost);
        if (!Economy.Spend(cost))
        {
            Show($"资源不足：需要 {record.fragmentCost} 碎片 + {record.alloyCost} 合金");
            UiFeedback.Error("资源不足");
            return;
        }

        facilities.Build(record.id);
        Show($"已建成 {record.displayName}");
        UiFeedback.Confirm($"{record.displayName} 建造完成，空间站外形已更新");
    }

    void Exchange()
    {
        if (facilities == null || !facilities.HasRefinery)
        {
            Show("需要先建造合金加工厂");
            UiFeedback.Error("需要先建造合金加工厂");
            return;
        }

        int batch = Economy.ExchangeBatchFragments;
        int gain = batch * Economy.AlloyPerFragment;

        if (Economy.ExchangeFragments(batch))
        {
            Show($"兑换完成：-{batch} 碎片 → +{gain} 合金");
            UiFeedback.Confirm($"兑换 {gain} 合金");
        }
        else
        {
            Show($"碎片不足：兑换需要 {batch} 碎片");
            UiFeedback.Error("碎片不足，无法兑换");
        }
    }

    void Show(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    static string RequirementNames(StationModuleRecord record)
    {
        if (record.requires == null || record.requires.Length == 0) return "无";

        string text = "";
        foreach (var id in record.requires)
        {
            var requirement = StationFacilities.FindRecord(id);
            if (text.Length > 0) text += "、";
            text += requirement != null ? requirement.displayName : id;
        }
        return text;
    }

    protected override void DrawPage(int page)
    {
        float w = PanelRect.width;
        float h = PanelRect.height;
        float x = PanelRect.x;
        float y = PanelRect.y;

        GUI.Label(new Rect(x, y + 14f, w, 44f), $"<color={UiTheme.HexAmber}>空 间 站 建 造</color>", TitleStyle);
        GUI.Label(new Rect(x, y + 58f, w, 24f),
            $"<color={UiTheme.HexCyan}>停靠中 · {InputBindings.KeyName(GameAction.OpenStationBuild)} / Esc 关闭 · Enter 建造 / 升级 · X 兑换合金</color>",
            CenterStyle);

        float innerX = x + 32f;
        float innerW = w - 64f;

        var resourceRect = new Rect(innerX, y + 88f, innerW, 46f);
        DrawResourceStrip(resourceRect,
            $"碎片 <color={UiTheme.HexAmber}>{Economy.Fragments}</color>    合金 <color={UiTheme.HexCyan}>{Economy.Alloy}</color>    " +
            $"结构 <color={UiTheme.HexSecondary}>{(health != null ? health.Hull : 0f):F0}/{(health != null ? health.MaxHull : 0f):F0}</color>    " +
            $"护盾 <color={UiTheme.HexSecondary}>{(health != null ? health.Shield : 0f):F0}/{(health != null ? health.MaxShield : 0f):F0}</color>");

        var modules = GameData.StationModules;
        float colY = y + 148f;
        float colH = h - 226f;
        const float gap = 18f;
        float leftW = innerW * 0.54f;
        float rightW = innerW - leftW - gap;

        DrawList(innerX, colY, leftW, colH, modules);
        DrawDetail(innerX + leftW + gap, colY, rightW, colH);

        DrawPanelFooter($"<color={UiTheme.HexAmber}>↑/↓ 选择设施    Enter 建造 / 升级    X 兑换（需合金加工厂）    Esc 关闭</color>");

        if (Time.unscaledTime < messageUntil)
        {
            GUI.Label(new Rect(x, y + h - 70f, w, 22f), $"<color={UiTheme.HexSuccess}>{message}</color>", CenterStyle);
        }
    }

    void DrawList(float x, float y, float width, float height, System.Collections.Generic.List<StationModuleRecord> modules)
    {
        DrawSection(new Rect(x, y, width, height), "可 建 造 设 施", false);

        float rowY = y + 32f;
        const float rowH = 72f;
        const float rowGap = 8f;

        for (int i = 0; i < modules.Count; i++)
        {
            var record = modules[i];
            bool selected = i == cursor;
            int level = facilities != null ? facilities.LevelOf(record.id) : 0;
            bool built = level > 0;
            bool maxed = level >= StationFacilities.MaxLevel;
            bool canBuild = facilities != null && facilities.CanBuild(record);

            ResourceCost cost = built
                ? (maxed ? null : StationFacilities.UpgradeCost(record, level + 1))
                : new ResourceCost(record.fragmentCost, record.alloyCost);
            bool affordable = cost == null || Economy.CanAfford(cost);

            var rect = new Rect(x + 10f, rowY + i * (rowH + rowGap), width - 20f, rowH);
            DrawRow(rect, selected);

            string status = built
                ? (maxed ? "<color=#BFE8B0>Lv.3 满级</color>" : $"<color=#FFD479>Lv.{level} 可升级</color>")
                : canBuild ? "<color=#8FB8C8>可建造</color>"
                : "<color=#FF8A7A>前置未满足</color>";

            GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 150f, 24f),
                $"<color=#6FE3FF>{record.displayName}</color>", BodyStyle);
            GUI.Label(new Rect(rect.xMax - 136f, rect.y + 8f, 124f, 22f), status, SmallStyle);

            string costText = cost == null ? "<color=#7F97A6>已满级 · 投入运行</color>"
                : $"<color={(affordable ? "#8FB8C8" : "#FF8A7A")}>{(built ? "升级：" : "")}" +
                  $"{cost.fragments} 碎片 + {cost.alloy} 合金</color>";
            GUI.Label(new Rect(rect.x + 12f, rect.y + 32f, rect.width - 24f, 20f), costText, SmallStyle);

            GUI.Label(new Rect(rect.x + 12f, rect.y + 50f, rect.width - 24f, 20f),
                $"<color=#7F97A6>{EffectText(record, Mathf.Max(1, level))}</color>", SmallStyle);
        }
    }

    void DrawDetail(float x, float y, float width, float height)
    {
        var record = Selected;
        if (record == null) return;

        // 站体状态
        var statusRect = new Rect(x, y, width, 104f);
        Fill(statusRect, new Color(0.035f, 0.06f, 0.10f, 0.90f));
        Hollow(statusRect, new Color(0.20f, 0.45f, 0.62f, 0.80f), 1f);
        GUI.Label(new Rect(statusRect.x + 12f, statusRect.y + 4f, statusRect.width - 24f, 24f),
            "<color=#8FB8C8>站 体 状 态</color>", SmallStyle);

        float hull = health != null ? health.Hull : 0f;
        float maxHull = health != null ? health.MaxHull : 0f;
        float shield = health != null ? health.Shield : 0f;
        float maxShield = health != null ? health.MaxShield : 0f;

        GUI.Label(new Rect(statusRect.x + 12f, statusRect.y + 30f, statusRect.width - 24f, 22f),
            $"<color=#BFE8B0>结构 {hull:F0} / {maxHull:F0}</color>", BodyStyle);
        GUI.Label(new Rect(statusRect.x + 12f, statusRect.y + 56f, statusRect.width - 24f, 22f),
            $"<color=#6FE3FF>护盾 {shield:F0} / {maxShield:F0}</color>", BodyStyle);
        GUI.Label(new Rect(statusRect.x + 12f, statusRect.y + 78f, statusRect.width - 24f, 20f),
            $"<color=#7F97A6>已建设施 {(facilities != null ? facilities.BuiltCount : 0)} / {StationFacilities.Order.Length}</color>",
            SmallStyle);

        // 设施详情
        var detailRect = new Rect(x, y + 118f, width, height - 118f - 104f);
        Fill(detailRect, new Color(0.035f, 0.06f, 0.10f, 0.90f));
        Hollow(detailRect, new Color(0.14f, 0.26f, 0.36f, 0.70f), 1f);

        int level = facilities != null ? facilities.LevelOf(record.id) : 0;
        bool built = level > 0;
        bool maxed = level >= StationFacilities.MaxLevel;

        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 6f, detailRect.width - 28f, 26f),
            $"<color=#FFD479>{record.displayName}</color>", BodyStyle);
        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 36f, detailRect.width - 28f, 22f),
            $"<color=#7F97A6>{record.description}</color>", SmallStyle);
        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 60f, detailRect.width - 28f, 22f),
            $"<color=#8FB8C8>前置：{RequirementNames(record)}</color>", SmallStyle);

        string slotText = record.id == "platform" ? "站体地基（不占外环槽位）" : "外环建造槽位";
        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 86f, detailRect.width - 28f, 22f),
            $"<color=#BFE8B0>等级 Lv.{Mathf.Max(1, level)} / {StationFacilities.MaxLevel}</color>" +
            $"    <color=#7F97A6>{slotText}</color>", SmallStyle);

        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 112f, detailRect.width - 28f, 22f),
            $"<color=#6FE3FF>当前：{EffectText(record, Mathf.Max(1, level))}</color>", SmallStyle);

        if (built && !maxed)
        {
            var upgrade = StationFacilities.UpgradeCost(record, level + 1);
            GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + 138f, detailRect.width - 28f, 22f),
                $"<color=#FFD479>升级：{upgrade.fragments} 碎片 + {upgrade.alloy} 合金 → " +
                $"{EffectText(record, level + 1)}</color>", SmallStyle);
        }

        string stateText = built
            ? (maxed ? "<color=#BFE8B0>已满级</color>"
                : Economy.CanAfford(StationFacilities.UpgradeCost(record, level + 1))
                    ? "<color=#8FB8C8>可以升级（Enter）</color>"
                    : "<color=#FF8A7A>资源不足，无法升级</color>")
            : facilities != null && facilities.CanBuild(record)
                ? (Economy.CanAfford(new ResourceCost(record.fragmentCost, record.alloyCost))
                    ? "<color=#8FB8C8>可以建造（Enter）</color>"
                    : "<color=#FF8A7A>资源不足，无法建造</color>")
                : "<color=#FF8A7A>前置设施未建成</color>";
        GUI.Label(new Rect(detailRect.x + 14f, detailRect.y + (built && !maxed ? 164f : 138f),
            detailRect.width - 28f, 22f), stateText, SmallStyle);

        // 合金兑换
        var exchangeRect = new Rect(x, y + height - 92f, width, 92f);
        Fill(exchangeRect, new Color(0.05f, 0.10f, 0.16f, 0.95f));
        Hollow(exchangeRect, new Color(0.20f, 0.45f, 0.62f, 0.80f), 1f);

        bool refinery = facilities != null && facilities.HasRefinery;
        GUI.Label(new Rect(exchangeRect.x + 12f, exchangeRect.y + 4f, exchangeRect.width - 24f, 24f),
            refinery ? "<color=#6FE3FF>合金兑换</color>" : "<color=#FF8A7A>合金兑换（需合金加工厂）</color>", SmallStyle);
        GUI.Label(new Rect(exchangeRect.x + 12f, exchangeRect.y + 32f, exchangeRect.width - 24f, 22f),
            $"<color=#8FB8C8>按 X：{Economy.ExchangeBatchFragments} 碎片 → " +
            $"{Economy.ExchangeBatchFragments * Economy.AlloyPerFragment} 合金</color>", SmallStyle);
        GUI.Label(new Rect(exchangeRect.x + 12f, exchangeRect.y + 56f, exchangeRect.width - 24f, 22f),
            $"<color=#7F97A6>合金加工厂每 60 秒产出 {AlloyOutput():F0} 合金</color>", SmallStyle);
    }

    /// <summary>设施当前等级下的效果文案。</summary>
    static string EffectText(StationModuleRecord record, int level)
    {
        if (record.outputAlloy > 0)
        {
            return $"每周期产出 {StationFacilities.OutputAlloy(record, level)} 合金";
        }

        if (record.weaponDamage > 0f)
        {
            return $"炮塔伤害 {StationFacilities.WeaponDamage(record, level):F0} · " +
                   $"射程 {StationFacilities.WeaponRange(record, level):F0}m · " +
                   $"间隔 {StationFacilities.WeaponInterval(record, level):F2}s";
        }

        if (record.shieldBonus > 0f) return $"站体护盾 +{StationFacilities.ShieldBonus(record, level):F0}";
        if (record.hullBonus > 0f) return $"站体结构 +{StationFacilities.HullBonus(record, level):F0}";
        return "功能设施";
    }

    float AlloyOutput()
    {
        if (facilities == null) return 0f;

        float total = 0f;
        foreach (var state in facilities.States)
        {
            var record = StationFacilities.FindRecord(state.moduleId);
            if (record != null) total += StationFacilities.OutputAlloy(record, state.level);
        }
        return total;
    }
}
