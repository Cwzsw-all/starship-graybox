using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 卡池中的战舰定义：稀有度、抽取权重、出战属性。
/// </summary>
[System.Serializable]
public class ShipDefinition
{
    public string id;
    public string displayName;
    public string shortName;
    public string rarity;
    public int weight = 1;

    public float maxSpeed = 80f;
    public float maxShield = 100f;
    public float maxHull = 100f;
    public float visualScale = 1f;
    public string perk;

    /// <summary>引用的武器 id，对应 StreamingAssets/Data/weapons.json。</summary>
    public string weapon = "pulse";

    // 以下参数由武器表解析得到，不写进舰船表
    [System.NonSerialized] public float damage = 20f;
    [System.NonSerialized] public float fireInterval = 0.12f;
    [System.NonSerialized] public float projectileSpeed = 900f;
    [System.NonSerialized] public float projectileLife = 5f;
    [System.NonSerialized] public float spread = 0.0018f;
    [System.NonSerialized] public float convergence = 350f;
    [System.NonSerialized] public float aimAssistRadius = 7f;
    [System.NonSerialized] public float aimAssistRange = 600f;
}

/// <summary>
/// 长期进度：击毁敌舰获得碎片，10 碎片抽 1 次。
/// 同一型号战舰可以重复拥有，并同时编入舰队（1 艘主舰 + 3 艘僚舰）。
/// C 打开舰队编成，↑/↓ 选槽位，←/→ 换型号，Enter 确认出战。
/// </summary>
public class Progression : MonoBehaviour
{
    /// <summary>编队槽位总数：0 号主舰 + 1~10 号僚舰（僚舰可留空，0~10 艘自由配置）。</summary>
    public const int SlotCount = 11;

    /// <summary>临时验收开关：WebGL 里没有启动参数，也会补满 10 僚舰，验完必须改回 false。
    /// 用 const 而不是 static 字段：IL2CPP 会把 static 初值内联成常量后裁掉静态构造函数，
    /// 链接阶段报 undefined symbol: Progression__cctor_...，导致构建直接失败。</summary>
    public const bool DemoFill = false;

    public static Progression Instance { get; private set; }

    public int fragmentsPerKill = 1;
    public int fragmentsPerDraw = 10;

    /// <summary>卡池内容来自数据表（StreamingAssets/Data/ships.json），运行时填充。</summary>
    public List<ShipDefinition> pool = new List<ShipDefinition>();

    public int Fragments { get; private set; }
    public int DrawCount { get; private set; }

    // 每个型号的拥有数量，与 pool 下标对齐
    int[] owned;
    // 出战编成：0 号为主舰，1~10 号为僚舰，-1 表示空槽
    public int[] lineup = { 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1 };

    public bool LoadoutOpen { get; private set; }
    public int CursorSlot { get; private set; }

    /// <summary>独立的抽奖界面是否打开（与编队界面分离）。</summary>
    public bool DrawOpen { get; private set; }

    /// <summary>最近一次抽到的战舰与拥有数量，供抽奖界面展示。</summary>
    public ShipDefinition LastCard { get; private set; }
    public int LastCardOwned { get; private set; }
    public float LastDrawTime { get; private set; } = -999f;

    /// <summary>停靠整备中：机库强制打开，C 无法关闭，由任务流程决定何时出击。</summary>
    public bool HangarPinned { get; set; }

    public int TotalOwned
    {
        get
        {
            int total = 0;
            foreach (var count in owned) total += count;
            return total;
        }
    }

    public int DistinctOwned
    {
        get
        {
            int total = 0;
            foreach (var count in owned) if (count > 0) total++;
            return total;
        }
    }

    const string KeyFragments = "prog.fragments";
    const string KeyDraws = "prog.draws";
    const string KeyOwned = "prog.owned";
    const string KeyLineup = "prog.lineup";
    const string KeyFleet10 = "prog.fleet10";

    /// <summary>老存档扩编：4 槽时代的存档只拥有 3~4 艘，新版本每个舰队上场 10 艘僚舰，
    /// 一次性把首型号补足到 SlotCount 并铺满编队（此后玩家自己抽卡/编成）。
    /// 若要按运营策略收紧（例如只补到 4 艘起步），把这里改 false 或调整补足数量。</summary>
    const bool MigrateOldFleet = true;

    string message = "";
    float messageUntil;

    public string Message => Time.unscaledTime < messageUntil ? message : "";

    void Awake()
    {
        Instance = this;

        GameData.EnsureLoaded();
        pool = GameData.Ships;

        Fragments = PlayerPrefs.GetInt(KeyFragments, 0);
        DrawCount = PlayerPrefs.GetInt(KeyDraws, 0);
        owned = new int[pool.Count];

        // lineup 是 public 字段，场景文件里存的是旧的 4 槽数组，Unity 反序列化会覆盖字段初值，
        // 导致编队永远停在 4 槽（10 僚舰无法生效）。这里强制重建成 SlotCount 长度，旧值原样保留。
        if (lineup == null || lineup.Length != SlotCount)
        {
            int[] old = lineup;
            lineup = new int[SlotCount];
            for (int i = 0; i < SlotCount; i++)
            {
                lineup[i] = old != null && i < old.Length ? old[i] : -1;
            }
        }

        bool firstRun = !PlayerPrefs.HasKey(KeyOwned);
        if (firstRun)
        {
            // 初始编队：11 艘晨星级（1 主舰 + 10 僚舰），僚舰槽位可自由增减
            owned[0] = 11;
            lineup = new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        }
        else
        {
            LoadOwned();
            LoadLineup();
            SanitizeLineup();

            // 老存档只有 3~4 艘（4 槽时代），一次迁移补足 10 艘僚舰并铺满编队，
            // 用 prog.fleet10 标记，避免每次启动都覆盖玩家自己改过的编成。
            if (MigrateOldFleet && PlayerPrefs.GetInt(KeyFleet10, 0) == 0)
            {
                int model = Mathf.Clamp(FirstOwnedModel(), 0, owned.Length - 1);
                owned[model] = Mathf.Max(owned[model], SlotCount);
                for (int i = 0; i < lineup.Length; i++) lineup[i] = model;
                SanitizeLineup();
                PlayerPrefs.SetInt(KeyFleet10, 1);
                Save();
                Debug.Log($"[Progression] 编队扩编迁移：owned[{model}]={owned[model]}，槽位 {lineup.Length} 已铺满");
            }
        }

        // 开发用：启动参数 -fullfleet 直接把舰队补满 10 艘，便于验收编队与拖尾。
        // WebGL（IDE 模拟器）拿不到启动参数，用 DemoFill 开关走同一条补满逻辑，验收后一并关闭。
        if (HasArg("-fullfleet") || DemoFill) DevFillLineup();
    }

    /// <summary>开发用：把舰队补满 1 主舰 + 10 僚舰（同一型号），编排后立即生效。</summary>
    public void DevFillLineup()
    {
        int model = Mathf.Clamp(FirstOwnedModel(), 0, owned.Length - 1);
        owned[model] = Mathf.Max(owned[model], SlotCount);
        for (int i = 0; i < lineup.Length; i++) lineup[i] = model;
        SanitizeLineup();

        int filled = 0;
        for (int i = 0; i < lineup.Length; i++) if (lineup[i] >= 0) filled++;
        Debug.Log($"[Progression] 补满编队：owned[{model}]={owned[model]}，有效槽位 {filled}/{lineup.Length}");
    }

    /// <summary>
    /// 体验服一键发放：指定碎片数 + 每个型号都给足数量 + 编队按"稀有度→耐久"铺满。
    /// 只由 DevSandbox 在带 -sandbox 启动时调用，正常流程碰不到。
    /// </summary>
    public void DevGrantAll(int fragments, int perModel)
    {
        Fragments = Mathf.Max(0, fragments);

        for (int i = 0; i < owned.Length; i++) owned[i] = Mathf.Max(owned[i], perModel);

        var order = new List<int>();
        for (int i = 0; i < pool.Count; i++) order.Add(i);
        order.Sort((a, b) => ShipScore(b).CompareTo(ShipScore(a)));

        for (int slot = 0; slot < lineup.Length; slot++)
        {
            lineup[slot] = slot < order.Count ? order[slot] : -1;
        }

        SanitizeLineup();
        Save();

        string mainShip = lineup[0] >= 0 && lineup[0] < pool.Count ? pool[lineup[0]].displayName : "无";
        Debug.Log($"[Progression] 体验服发放：碎片 {Fragments}，图鉴 {DistinctOwned}/{owned.Length}，编队 {lineup.Length} 槽，主舰 {mainShip}");
    }

    int ShipScore(int index)
    {
        var def = pool[index];
        return RarityRank(def.rarity) * 100000 + Mathf.RoundToInt(def.maxHull + def.maxShield) * 10 + Mathf.RoundToInt(def.maxSpeed);
    }

    static int RarityRank(string rarity)
    {
        switch ((rarity ?? "").ToLowerInvariant())
        {
            case "legendary": return 5;
            case "epic": return 4;
            case "rare": return 3;
            case "uncommon": return 2;
            default: return 1;
        }
    }

    static bool HasArg(string key)    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == key) return true;
        }
        return false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (BootScreen.IsOpen) return; // 启动遮罩期间不响应抽卡/编成等离散指令
        if (PauseMenu.IsOpen) return;

        // 改造/建造/查看器界面独占键盘操作（方向键/Enter/Esc 由它们处理）
        if (RefitScreen.IsOpen || StationBuildScreen.IsOpen || ShipViewerScreen.IsOpen) return;

        if (GameInput.ActionDown(GameAction.OpenLoadout) && !HangarPinned) ToggleLoadout();

        // 抽奖使用独立界面；Esc 统一由 PauseMenu 分发
        if (GameInput.ActionDown(GameAction.OpenDraw)) ToggleDraw();

        if (DrawOpen)
        {
            if (GameInput.UiDown(KeyCode.Space) || GameInput.UiDown(KeyCode.Return) || GameInput.UiDown(KeyCode.KeypadEnter))
            {
                Draw();
            }
        }
        else if (LoadoutOpen)
        {
            if (GameInput.UiDown(KeyCode.UpArrow)) MoveSlot(-1);
            if (GameInput.UiDown(KeyCode.DownArrow)) MoveSlot(1);
            if (GameInput.UiDown(KeyCode.LeftArrow)) CycleModel(-1);
            if (GameInput.UiDown(KeyCode.RightArrow)) CycleModel(1);
            // 停靠整备时 Enter 交给 MissionDirector：先确认编成再出击
            if (!HangarPinned && (GameInput.UiDown(KeyCode.Return) || GameInput.UiDown(KeyCode.KeypadEnter))) ConfirmLineup();
        }
    }

    public int GetOwned(int index)
    {
        return index >= 0 && index < owned.Length ? owned[index] : 0;
    }

    /// <summary>该型号已编入出战编队的数量（含主舰）。</summary>
    public int LineupCount(int index)
    {
        int count = 0;
        foreach (var model in lineup)
        {
            if (model == index) count++;
        }
        return count;
    }

    /// <summary>该型号还可以再编入几艘。</summary>
    public int Available(int index)
    {
        return Mathf.Max(0, GetOwned(index) - LineupCount(index));
    }

    public int SlotModel(int slot)
    {
        return slot >= 0 && slot < lineup.Length ? lineup[slot] : -1;
    }

    /// <summary>每个型号的拥有数量副本，供存档写入。</summary>
    public int[] OwnedState()
    {
        return (int[])owned.Clone();
    }

    /// <summary>出战编成副本，供存档写入。</summary>
    public int[] LineupState()
    {
        return (int[])lineup.Clone();
    }

    /// <summary>读档时整体恢复进度，并同步回 PlayerPrefs（保留旧键，不调用 DeleteAll）。</summary>
    public void RestoreState(int fragments, int draws, int[] ownedCounts, int[] lineupSlots)
    {
        Fragments = Mathf.Max(0, fragments);
        DrawCount = Mathf.Max(0, draws);

        for (int i = 0; i < owned.Length; i++)
        {
            owned[i] = ownedCounts != null && i < ownedCounts.Length ? Mathf.Max(0, ownedCounts[i]) : 0;
        }

        if (TotalOwned <= 0) owned[0] = 1;

        for (int i = 0; i < lineup.Length; i++)
        {
            int model = lineupSlots != null && i < lineupSlots.Length ? lineupSlots[i] : -1;
            lineup[i] = model >= 0 && model < pool.Count ? model : -1;
        }

        SanitizeLineup();
        Save();
    }

    public void AddFragments(int amount)
    {
        Fragments += amount;
        Save();
    }

    /// <summary>扣除碎片；不足时返回 false 且不改变余额。</summary>
    public bool SpendFragments(int amount)
    {
        if (amount <= 0) return true;
        if (Fragments < amount) return false;

        Fragments -= amount;
        Save();
        return true;
    }

    public void Draw()
    {
        if (pool.Count == 0) return;

        if (Fragments < fragmentsPerDraw)
        {
            Show($"碎片不足：{Fragments}/{fragmentsPerDraw}");
            UiFeedback.Error($"碎片不足：{Fragments}/{fragmentsPerDraw}（击毁敌舰可获得碎片）");
            return;
        }

        Fragments -= fragmentsPerDraw;
        DrawCount++;

        var card = PickCard();
        int index = pool.IndexOf(card);
        owned[index]++;

        Show($"获得 {card.displayName}（拥有 {owned[index]} 艘，可在机库编入）");
        UiFeedback.DrawResult(card, owned[index]);

        LastCard = card;
        LastCardOwned = owned[index];
        LastDrawTime = Time.unscaledTime;
        Save();
    }

    /// <summary>打开独立的抽奖界面。</summary>
    public void OpenDraw()
    {
        if (DrawOpen) return;

        DrawOpen = true;
        UiFeedback.PanelOpened();
    }

    public void CloseDraw()
    {
        if (!DrawOpen) return;

        DrawOpen = false;
        UiFeedback.PanelClosed();
    }

    public void ToggleDraw()
    {
        if (DrawOpen) CloseDraw();
        else OpenDraw();
    }

    public void ToggleLoadout()
    {
        if (LoadoutOpen) CloseLoadout();
        else OpenLoadout();
    }

    /// <summary>打开机库/编队界面（停靠整备时由任务流程调用）。</summary>
    public void OpenLoadout()
    {
        if (LoadoutOpen) return;

        LoadoutOpen = true;
        CursorSlot = 0;
        UiFeedback.PanelOpened();
    }

    public void CloseLoadout()
    {
        if (!LoadoutOpen) return;

        LoadoutOpen = false;
        CloseDraw();
        UiFeedback.PanelClosed();
    }

    void MoveSlot(int direction)
    {
        int next = Mathf.Clamp(CursorSlot + direction, 0, SlotCount - 1);
        if (next == CursorSlot) return;

        CursorSlot = next;
        UiFeedback.Blip();
    }

    /// <summary>在"空槽 + 仍有可用数量的型号"之间循环切换当前槽位。</summary>
    void CycleModel(int direction)
    {
        int slot = CursorSlot;
        int current = lineup[slot];

        var candidates = new List<int>();
        if (slot > 0) candidates.Add(-1);

        for (int i = 0; i < pool.Count; i++)
        {
            int available = GetOwned(i) - LineupCount(i);
            if (i == current) available++;
            if (available > 0) candidates.Add(i);
        }

        if (candidates.Count <= 1)
        {
            UiFeedback.Error(slot == 0 ? "主舰没有其他可编入的战舰" : "没有其他可编入的战舰，试试抽奖");
            return;
        }

        int index = candidates.IndexOf(current);
        int next = index < 0 ? 0 : (index + direction + candidates.Count) % candidates.Count;
        lineup[slot] = candidates[next];

        UiFeedback.Switch();
        int model = lineup[slot];
        string slotName = slot == 0 ? "主舰" : $"僚舰{slot}";
        if (model < 0)
        {
            UiFeedback.Toast($"{slotName} → 空槽", new Color(0.66f, 0.72f, 0.80f), 1.8f);
        }
        else
        {
            var def = pool[model];
            UiFeedback.Toast($"{slotName} → {def.shortName}（拥有 {GetOwned(model)}，已编入 {LineupCount(model)}）",
                UiFeedback.RarityColor(def.rarity), 1.8f);
        }
    }

    /// <summary>把指定型号直接编入指定槽位（机库点插图时用），主舰槽位不接受空槽。</summary>
    public bool AssignModel(int slot, int modelIndex)
    {
        if (slot < 0 || slot >= lineup.Length) return false;
        if (modelIndex < 0 || modelIndex >= pool.Count) return false;

        int current = lineup[slot];
        int available = GetOwned(modelIndex) - LineupCount(modelIndex) + (current == modelIndex ? 1 : 0);
        if (available <= 0)
        {
            string why = GetOwned(modelIndex) <= 0
                ? $"{pool[modelIndex].shortName} 还没拥有，先去抽奖"
                : $"{pool[modelIndex].shortName} 已全部编入，没有空闲舰体";
            Show(why);
            UiFeedback.Error(why);
            return false;
        }

        if (current == modelIndex) return true;

        lineup[slot] = modelIndex;
        Save();
        UiFeedback.Switch();

        var def = pool[modelIndex];
        string slotName = slot == 0 ? "主舰" : $"僚舰{slot}";
        string text = $"{slotName} → {def.shortName}（拥有 {GetOwned(modelIndex)}，已编入 {LineupCount(modelIndex)}）";
        Show(text);
        UiFeedback.Toast(text, UiFeedback.RarityColor(def.rarity), 1.8f);
        return true;
    }

    public void ConfirmLineup()
    {
        if (lineup[0] < 0 || GetOwned(lineup[0]) <= 0)
        {
            UiFeedback.Error("主舰槽位不能为空");
            return;
        }

        Save();
        if (FleetLoadout.Instance != null) FleetLoadout.Instance.Apply(this);

        string summary = $"编成更新：{pool[lineup[0]].displayName} + {EscortSummary()}";
        Show(summary);
        UiFeedback.Confirm(summary);
    }

    string EscortSummary()
    {
        int count = 0;
        for (int i = 1; i < lineup.Length; i++)
        {
            if (lineup[i] >= 0) count++;
        }
        return $"{count} 艘僚舰";
    }

    ShipDefinition PickCard()
    {
        int total = 0;
        foreach (var card in pool) total += Mathf.Max(1, card.weight);

        int roll = Random.Range(0, total);
        foreach (var card in pool)
        {
            roll -= Mathf.Max(1, card.weight);
            if (roll < 0) return card;
        }

        return pool[pool.Count - 1];
    }

    void Show(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 3.5f;
        Debug.Log($"[Progression] {text}");
    }

    void LoadOwned()
    {
        string raw = PlayerPrefs.GetString(KeyOwned, "");
        var tokens = raw.Split(',');
        for (int i = 0; i < owned.Length; i++)
        {
            owned[i] = i < tokens.Length && int.TryParse(tokens[i], out int count) ? Mathf.Max(0, count) : 0;
        }

        if (TotalOwned <= 0) owned[0] = 1;
    }

    void LoadLineup()
    {
        string raw = PlayerPrefs.GetString(KeyLineup, "");
        var tokens = raw.Split(',');
        for (int i = 0; i < lineup.Length; i++)
        {
            lineup[i] = i < tokens.Length && int.TryParse(tokens[i], out int model) ? model : -1;
        }
    }

    /// <summary>保证编成不超过拥有数量，并释放无效/超额的槽位。</summary>
    void SanitizeLineup()
    {
        var used = new int[pool.Count];

        for (int slot = 0; slot < lineup.Length; slot++)
        {
            int model = lineup[slot];
            if (model < 0 || model >= pool.Count || used[model] >= owned[model])
            {
                lineup[slot] = -1;
                continue;
            }
            used[model]++;
        }

        if (lineup[0] < 0) lineup[0] = FirstOwnedModel();
    }

    int FirstOwnedModel()
    {
        for (int i = 0; i < owned.Length; i++)
        {
            if (owned[i] > 0) return i;
        }
        return 0;
    }

    void Save()
    {
        PlayerPrefs.SetInt(KeyFragments, Fragments);
        PlayerPrefs.SetInt(KeyDraws, DrawCount);
        PlayerPrefs.SetString(KeyOwned, string.Join(",", System.Array.ConvertAll(owned, v => v.ToString())));
        PlayerPrefs.SetString(KeyLineup, string.Join(",", System.Array.ConvertAll(lineup, v => v.ToString())));
        PlayerPrefs.Save();
    }
}
