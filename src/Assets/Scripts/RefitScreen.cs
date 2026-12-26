using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 舰船改造界面：停靠且建成舰船建造厂后按 B 打开，按舰船型号保存四个槽位（船体/引擎/武器/护盾）的模块配置。
/// Tab 切换焦点，←/→ 选槽位，↑/↓ 选模块，Enter 装配并扣费，Esc 关闭。
/// </summary>
[DefaultExecutionOrder(112)]
public class RefitScreen : ScreenPanel
{
    static readonly string[] Slots = { "hull", "engine", "weapon", "shield" };

    public Progression progress;
    public FleetLoadout fleet;
    public MissionDirector mission;

    static RefitScreen instance;
    static bool open;

    public static bool IsOpen => open;

    readonly List<int> models = new List<int>();

    int modelCursor;
    int slotCursor;
    int moduleCursor;
    bool focusModels;
    string message = "";
    float messageUntil;

    protected override bool IsPanelOpen => open && progress != null && progress.LoadoutOpen;

    protected override float DimAlpha => 0.86f;
    protected override float PanelInset => 36f;
    protected override float MaxPanelWidth => 1220f;
    protected override float MaxPanelHeight => 740f;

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

        if (InputBindings.GetDown(GameAction.OpenRefit))
        {
            if (CanOpen) Toggle();
            else UiFeedback.Error(OpenRequirement());
            return;
        }

        if (!open) return;

        // 建造界面打开时让出键盘
        if (StationBuildScreen.IsOpen) return;

        RefreshModels();

        if (Input.GetKeyDown(KeyCode.Tab))
        {
            focusModels = !focusModels;
            UiFeedback.Blip();
            return;
        }

        if (focusModels)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow)) MoveModel(-1);
            if (Input.GetKeyDown(KeyCode.DownArrow)) MoveModel(1);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Equip();
            return;
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow)) MoveSlot(-1);
        if (Input.GetKeyDown(KeyCode.RightArrow)) MoveSlot(1);
        if (Input.GetKeyDown(KeyCode.UpArrow)) MoveModule(-1);
        if (Input.GetKeyDown(KeyCode.DownArrow)) MoveModule(1);
    }

    /// <summary>改造必须在停靠状态、且空间站已建成舰船建造厂。</summary>
    bool CanOpen => progress != null && progress.LoadoutOpen
        && mission != null && mission.Current == MissionDirector.State.Docked
        && StationFacilities.Home != null && StationFacilities.Home.HasShipyard;

    string OpenRequirement()
    {
        if (mission == null || mission.Current != MissionDirector.State.Docked) return "需要先停靠空间站";
        if (StationFacilities.Home == null || !StationFacilities.Home.HasShipyard) return "需要先在空间站建造舰船建造厂";
        return "当前无法打开改造界面";
    }

    /// <summary>供暂停菜单 Esc 分支关闭改造界面。</summary>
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
        // 决策卡开着时不开界面：停靠自动开机库的那一下也要让位给卡
        if (ChoiceCard.IsOpen) return;

        open = true;
        focusModels = false;
        slotCursor = 0;
        moduleCursor = 0;
        message = "";

        RefreshModels();
        moduleCursor = InstalledIndex();
        UiFeedback.PanelOpened();
    }

    void Close()
    {
        if (!open) return;

        open = false;
        message = "";
        UiFeedback.PanelClosed();
    }

    void RefreshModels(bool resetCursor = false)
    {
        models.Clear();
        if (progress == null) return;

        for (int i = 0; i < progress.pool.Count; i++)
        {
            if (progress.GetOwned(i) > 0) models.Add(i);
        }

        if (models.Count == 0)
        {
            modelCursor = 0;
            return;
        }

        if (resetCursor || modelCursor >= models.Count) modelCursor = 0;
    }

    ShipDefinition CurrentShip
    {
        get
        {
            if (progress == null || models.Count == 0) return null;
            int index = models[Mathf.Clamp(modelCursor, 0, models.Count - 1)];
            return index >= 0 && index < progress.pool.Count ? progress.pool[index] : null;
        }
    }

    ShipDesign CurrentDesign
    {
        get
        {
            var ship = CurrentShip;
            return ship != null ? DesignRegistry.ForShip(ship.id) : null;
        }
    }

    int InstalledIndex()
    {
        var design = CurrentDesign;
        string slot = Slots[Mathf.Clamp(slotCursor, 0, Slots.Length - 1)];
        if (design == null) return 0;

        var candidates = ModuleCatalog.ForSlot(slot);
        string installed = design.ModuleFor(slot);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].id == installed) return i;
        }
        return 0;
    }

    void MoveModel(int direction)
    {
        if (models.Count <= 1) return;

        int next = Mathf.Clamp(modelCursor + direction, 0, models.Count - 1);
        if (next == modelCursor) return;

        modelCursor = next;
        moduleCursor = InstalledIndex();
        UiFeedback.Blip();
    }

    void MoveSlot(int direction)
    {
        int next = Mathf.Clamp(slotCursor + direction, 0, Slots.Length - 1);
        if (next == slotCursor) return;

        slotCursor = next;
        moduleCursor = InstalledIndex();
        UiFeedback.Blip();
    }

    void MoveModule(int direction)
    {
        var candidates = ModuleCatalog.ForSlot(Slots[slotCursor]);
        if (candidates.Count == 0) return;

        int next = Mathf.Clamp(moduleCursor + direction, 0, candidates.Count - 1);
        if (next == moduleCursor) return;

        moduleCursor = next;
        UiFeedback.Blip();
    }

    void Equip()
    {
        var ship = CurrentShip;
        var design = CurrentDesign;
        if (ship == null || design == null) return;

        string slot = Slots[slotCursor];
        var candidates = ModuleCatalog.ForSlot(slot);
        if (candidates.Count == 0) return;

        var module = candidates[Mathf.Clamp(moduleCursor, 0, candidates.Count - 1)];
        if (design.ModuleFor(slot) == module.id)
        {
            Show("该模块已装配");
            return;
        }

        if (!Economy.Spend(ModuleCatalog.CostOf(module)))
        {
            Show($"资源不足：需要 {module.fragmentCost} 碎片 + {module.alloyCost} 合金");
            UiFeedback.Error("资源不足，先击毁敌舰或在空间站兑换合金");
            return;
        }

        design.SetModule(slot, module.id);
        DesignRegistry.Persist();

        // 立即刷新主舰与僚舰属性（停靠整备时护盾/船体会补满）
        if (fleet != null && progress != null) fleet.Apply(progress);

        Show($"已装配 {module.displayName}（{ModuleCatalog.SlotName(slot)}）");
        UiFeedback.Confirm($"{ship.shortName}：{ModuleCatalog.SlotName(slot)} → {module.displayName}");
    }

    void Show(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    protected override void DrawPage(int page)
    {
        float w = PanelRect.width;
        float h = PanelRect.height;
        float x = PanelRect.x;
        float y = PanelRect.y;

        GUI.Label(new Rect(x, y + 14f, w, 44f), $"<color={UiTheme.HexAmber}>舰 船 改 造</color>", TitleStyle);
        GUI.Label(new Rect(x, y + 58f, w, 24f),
            $"<color={UiTheme.HexCyan}>停靠整备 · 按舰船型号保存四槽位模块 · {InputBindings.KeyName(GameAction.OpenRefit)} / Esc 关闭</color>",
            CenterStyle);

        float innerX = x + 32f;
        float innerW = w - 64f;
        var resourceRect = new Rect(innerX, y + 88f, innerW, 46f);
        DrawResourceStrip(resourceRect,
            $"碎片 <color={UiTheme.HexAmber}>{Economy.Fragments}</color>    合金 <color={UiTheme.HexCyan}>{Economy.Alloy}</color>    " +
            $"<color={UiTheme.HexSecondary}>合金可在空间站建造界面的合金加工厂兑换</color>");

        RefreshModels();

        float colY = y + 148f;
        float colH = h - 226f;
        const float gap = 14f;
        float leftW = innerW * 0.29f;
        float midW = innerW * 0.29f;
        float rightW = innerW - leftW - midW - gap * 2f;

        DrawModels(innerX, colY, leftW, colH);
        DrawSlots(innerX + leftW + gap, colY, midW, colH);
        DrawModules(innerX + leftW + midW + gap * 2f, colY, rightW, colH);

        DrawPanelFooter($"<color={UiTheme.HexAmber}>Tab 切换焦点    ←/→ 选择槽位    ↑/↓ 选择模块    Enter 装配    Esc 关闭</color>");

        if (Time.unscaledTime < messageUntil)
        {
            GUI.Label(new Rect(x, y + h - 70f, w, 22f), $"<color={UiTheme.HexSuccess}>{message}</color>", CenterStyle);
        }
    }

    void DrawModels(float x, float y, float w, float h)
    {
        DrawSection(new Rect(x, y, w, h), "机 库 舰 型", focusModels);

        float rowY = y + 34f;
        const float rowH = 54f;
        const float rowGap = 6f;

        for (int i = 0; i < models.Count; i++)
        {
            var ship = progress.pool[models[i]];
            var design = DesignRegistry.ForShip(ship.id);
            bool selected = i == modelCursor;

            var rect = new Rect(x + 10f, rowY + i * (rowH + rowGap), w - 20f, rowH);
            DrawRow(rect, selected);

            string hex = Hex(UiFeedback.RarityColor(ship.rarity));
            GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 24f, 24f),
                $"<color={hex}>{ship.shortName}</color>  <color=#7F97A6>{ship.rarity}</color>", BodyStyle);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, 20f),
                $"<color=#7F97A6>改造 {CountEquipped(design)}/4 槽 · 拥有 {progress.GetOwned(models[i])}</color>",
                SmallStyle);
        }

        float detailY = rowY + models.Count * (rowH + rowGap) + 8f;
        var current = CurrentShip;
        if (current == null)
        {
            GUI.Label(new Rect(x + 12f, detailY, w - 24f, 22f),
                "<color=#7A8794>机库中没有可改造的舰船</color>", SmallStyle);
            return;
        }

        var stats = ModuleCatalog.Evaluate(current, DesignRegistry.ForShip(current.id));
        GUI.Label(new Rect(x + 12f, detailY, w - 24f, 22f), "<color=#6FE3FF>改造后属性</color>", SmallStyle);
        GUI.Label(new Rect(x + 12f, detailY + 22f, w - 24f, 22f),
            $"<color=#8FB8C8>速度 {stats.maxSpeed:F0}    护盾 {stats.maxShield:F0}    船体 {stats.maxHull:F0}</color>",
            SmallStyle);
        GUI.Label(new Rect(x + 12f, detailY + 44f, w - 24f, 22f),
            $"<color=#8FB8C8>伤害 {stats.damage:F1}    射速 {stats.fireInterval:F2}s</color>", SmallStyle);
    }

    void DrawSlots(float x, float y, float w, float h)
    {
        bool active = !focusModels;
        DrawSection(new Rect(x, y, w, h), "改 造 槽 位", active);

        var design = CurrentDesign;
        float rowY = y + 34f;
        const float rowH = 88f;
        const float rowGap = 8f;

        for (int i = 0; i < Slots.Length; i++)
        {
            string slot = Slots[i];
            var module = design != null ? ModuleCatalog.Find(design.ModuleFor(slot)) : null;
            bool selected = i == slotCursor;

            var rect = new Rect(x + 10f, rowY + i * (rowH + rowGap), w - 20f, rowH);
            DrawRow(rect, selected, selected && active ? UiTheme.BorderActive : UiTheme.BorderSoft);

            GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 24f),
                $"<color={(selected ? "#FFD479" : "#6FE3FF")}>{ModuleCatalog.SlotName(slot)}</color>", SmallStyle);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 30f, rect.width - 24f, 26f),
                module != null ? module.displayName : "<color=#7A8794>未装配</color>", BodyStyle);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 60f, rect.width - 24f, 20f),
                $"<color=#7F97A6>{(module != null ? module.description : "")}</color>", SmallStyle);
        }
    }

    void DrawModules(float x, float y, float w, float h)
    {
        string slot = Slots[slotCursor];
        DrawSection(new Rect(x, y, w, h), $"{ModuleCatalog.SlotName(slot)} 模 块", !focusModels);

        var design = CurrentDesign;
        var candidates = ModuleCatalog.ForSlot(slot);
        if (design == null || candidates.Count == 0) return;

        float rowY = y + 34f;
        const float rowH = 58f;
        const float rowGap = 6f;
        int installed = InstalledIndex();

        for (int i = 0; i < candidates.Count; i++)
        {
            var module = candidates[i];
            bool selected = i == moduleCursor;
            bool equipped = i == installed;
            var cost = ModuleCatalog.CostOf(module);
            bool affordable = Economy.CanAfford(cost);

            var rect = new Rect(x + 10f, rowY + i * (rowH + rowGap), w - 20f, rowH);
            DrawRow(rect, selected);

            string hex = Hex(UiFeedback.RarityColor(module.rarity));
            string equippedTag = equipped ? "  <color=#BFE8B0>● 已装配</color>" : "";
            GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 24f, 24f),
                $"<color={hex}>{module.displayName}</color>{equippedTag}", BodyStyle);

            string costText = cost.IsFree
                ? "<color=#7F97A6>出厂配置（免费）</color>"
                : $"<color={(affordable ? "#8FB8C8" : "#FF8A7A")}>{module.fragmentCost} 碎片 + {module.alloyCost} 合金</color>";
            GUI.Label(new Rect(rect.x + 12f, rect.y + 30f, rect.width - 24f, 20f), costText, SmallStyle);
        }

        float detailY = rowY + candidates.Count * (rowH + rowGap) + 6f;
        if (moduleCursor >= 0 && moduleCursor < candidates.Count)
        {
            GUI.Label(new Rect(x + 12f, detailY, w - 24f, 20f),
                $"<color=#6FE3FF>{candidates[moduleCursor].description}</color>", SmallStyle);
        }
    }

    static int CountEquipped(ShipDesign design)
    {
        if (design == null) return 0;

        int count = 0;
        foreach (var slot in Slots)
        {
            if (!string.IsNullOrEmpty(design.ModuleFor(slot))) count++;
        }
        return count;
    }
}
