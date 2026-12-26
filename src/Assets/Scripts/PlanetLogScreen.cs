using UnityEngine;

/// <summary>
/// 星球档案（M2）：列出六颗行星的类型、距离、扫描状态与资源，
/// 选中一行看右侧详情。J 打开/关闭，↑/↓ 选择。
/// 扫描本身在 PlanetProximity 里做（要求飞到近轨），这里只负责「读」。
/// </summary>
public class PlanetLogScreen : ScreenPanel
{
    public static bool IsOpen { get; private set; }
    public static PlanetLogScreen Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PlanetLogScreen");
        go.AddComponent<PlanetLogScreen>();
    }

    int cursor;
    float openedAt;

    protected override bool IsPanelOpen => IsOpen;
    protected override float MaxPanelWidth => 1180f;
    protected override float MaxPanelHeight => 700f;

    void Awake()
    {
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (BootScreen.IsOpen) return;

        if (GameInput.ActionDown(GameAction.OpenPlanetLog))
        {
            if (IsOpen) Close();
            else Open();
            return;
        }

        if (!IsOpen || PauseMenu.IsOpen) return;

        if (GameInput.UiDown(KeyCode.UpArrow)) Move(-1);
        if (GameInput.UiDown(KeyCode.DownArrow)) Move(1);
    }

    public static void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (Instance != null) Instance.openedAt = Time.unscaledTime;
        UiFeedback.PanelOpened();
    }

    public static void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        UiFeedback.PanelClosed();
    }

    void Move(int delta)
    {
        int next = Mathf.Clamp(cursor + delta, 0, PlanetCatalog.All.Length - 1);
        if (next == cursor) return;
        cursor = next;
        UiFeedback.Blip();
    }

    /// <summary>行星到相机的表面距离；用于面板上的「距离」列。</summary>
    static float SurfaceDistance(PlanetDefinition def)
    {
        var cam = Camera.main;
        if (cam == null) return -1f;
        return Mathf.Max(0f, Vector3.Distance(cam.transform.position, def.position) - def.radius);
    }

    static string DistanceText(float meters)
    {
        if (meters < 0f) return "—";
        return meters < 1000f ? $"{meters:F0} m" : $"{meters / 1000f:F1} km";
    }

    protected override void DrawPage(int page)
    {
        var rect = PanelRect;
        float x = rect.x + 32f;
        float y = rect.y + 30f;
        float w = rect.width - 64f;

        GUI.Label(new Rect(x, y, 420f, 30f), $"<color={UiTheme.HexText}>星球档案</color>", TitleStyle);
        GUI.Label(new Rect(x + 200f, y + 4f, w - 200f, 24f),
            $"<color={UiTheme.HexMuted}>已建档 {PlanetKnowledge.ScannedCount}/{PlanetCatalog.All.Length} · " +
            $"{InputBindings.KeyName(GameAction.OpenPlanetLog)} 关闭</color>", SmallStyle);

        float listY = y + 44f;
        float rowH = 62f;
        float rowGap = 6f;
        float listW = 470f;
        float listH = PlanetCatalog.All.Length * (rowH + rowGap);

        for (int i = 0; i < PlanetCatalog.All.Length; i++)
        {
            var def = PlanetCatalog.All[i];
            var row = new Rect(x, listY + i * (rowH + rowGap), listW, rowH);
            bool selected = i == cursor;
            Color accent = PlanetCatalog.KindColor(def.kind);
            DrawRow(row, selected, accent);

            if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
            {
                if (cursor != i)
                {
                    cursor = i;
                    UiFeedback.Blip();
                }
                Event.current.Use();
            }

            string scannedTag = PlanetKnowledge.IsScanned(def.id)
                ? $"<color={UiTheme.HexSuccess}>已建档</color>"
                : $"<color={UiTheme.HexMuted}>未扫描</color>";
            GUI.Label(new Rect(row.x + 16f, row.y + 5f, row.width - 32f, 26f),
                $"<color={Hex(accent)}>{def.displayName}</color>  <color={UiTheme.HexSecondary}>{PlanetCatalog.KindLabel(def.kind)}</color>", BodyStyle);
            GUI.Label(new Rect(row.x + 16f, row.y + 31f, row.width - 150f, 20f),
                $"<color={UiTheme.HexMuted}>距离 {DistanceText(SurfaceDistance(def))} · 半径 {def.radius:N0} m</color>", SmallStyle);
            GUI.Label(new Rect(row.x + row.width - 130f, row.y + 31f, 114f, 20f), scannedTag, SmallStyle);
        }

        // 右侧详情
        float detailX = x + listW + 20f;
        float detailW = x + w - detailX;
        var detail = new Rect(detailX, listY, detailW, listH);
        DrawSection(detail, "天体详情", true);

        var selectedDef = PlanetCatalog.All[Mathf.Clamp(cursor, 0, PlanetCatalog.All.Length - 1)];
        float dy = detail.y + 38f;
        Color detailAccent = PlanetCatalog.KindColor(selectedDef.kind);

        GUI.Label(new Rect(detail.x + 20f, dy, detail.width - 40f, 40f),
            $"<color={Hex(detailAccent)}>{selectedDef.displayName}</color> <color={UiTheme.HexMuted}>· {PlanetCatalog.KindLabel(selectedDef.kind)}" +
            (selectedDef.hasRing ? " · 有环系" : "") + "</color>", BigStyle);
        dy += 46f;

        GUI.Label(new Rect(detail.x + 20f, dy, detail.width - 40f, 56f),
            $"<color={UiTheme.HexSecondary}>{selectedDef.desc}</color>", BodyStyle);
        dy += 64f;

        var line = new Rect(detail.x + 20f, dy, detail.width - 40f, 1f);
        Fill(line, UiTheme.Alpha(UiTheme.BorderSoft, 0.8f));
        dy += 14f;

        DrawKeyValue(detail.x + 20f, dy, detail.width - 40f, "半径", $"{selectedDef.radius:N0} m"); dy += 28f;
        DrawKeyValue(detail.x + 20f, dy, detail.width - 40f, "距相机", DistanceText(SurfaceDistance(selectedDef))); dy += 28f;
        DrawKeyValue(detail.x + 20f, dy, detail.width - 40f, "探明资源", PlanetCatalog.ResourceLine(selectedDef)); dy += 28f;
        var colony = ColonyService.Get(selectedDef.id);
        DrawKeyValue(detail.x + 20f, dy, detail.width - 40f, "殖民地",
            colony != null
                ? $"Lv {colony.level} · 每周期 +{ColonyService.OutputForLevel(colony.level)} 合金"
                : "未部署"); dy += 28f;
        DrawKeyValue(detail.x + 20f, dy, detail.width - 40f, "建筑",
            colony != null && colony.buildings != null ? string.Join(" · ", colony.buildings) : "—"); dy += 32f;

        string state;
        if (PlanetKnowledge.IsScanned(selectedDef.id))
        {
            state = colony != null
                ? (colony.level >= ColonyService.MaxLevel
                    ? $"<color={UiTheme.HexSuccess}>殖民舱 + 轨道站运行中</color> <color={UiTheme.HexMuted}>· 每 {Economy.ProductionCycleSeconds:0} 秒结算一次产出</color>"
                    : $"<color={UiTheme.HexSuccess}>殖民舱运行中</color> <color={UiTheme.HexMuted}>· 近轨内按 {InputBindings.KeyName(GameAction.DeployColony)} 可升级轨道站（{ColonyService.UpgradeCostAlloy} 合金）</color>")
                : $"<color={UiTheme.HexSuccess}>档案已建立</color> <color={UiTheme.HexMuted}>· 近轨内按 {InputBindings.KeyName(GameAction.DeployColony)} 可投放殖民舱（{ColonyService.DeployCostAlloy} 合金）</color>";
        }
        else
        {
            var proximity = PlanetProximity.Instance;
            bool inRange = proximity != null && proximity.NearestDef != null && proximity.NearestDef.id == selectedDef.id
                && proximity.Tier >= PlanetProximity.TierNear;
            if (inRange)
            {
                state = $"<color={UiTheme.HexAmber}>在近轨范围内 · 长按 {InputBindings.KeyName(GameAction.ScanPlanet)} 扫描建档</color>";
            }
            else
            {
                state = $"<color={UiTheme.HexMuted}>未扫描 · 需接近到 {PlanetProximity.ScanFactor:0.#} 倍半径以内</color>";
            }
        }
        GUI.Label(new Rect(detail.x + 20f, dy, detail.width - 40f, 44f), state, SmallStyle);

        string footer = $"<color={UiTheme.HexMuted}>↑/↓ 选择   " +
            $"<color={UiTheme.HexText}>{InputBindings.KeyName(GameAction.OpenPlanetLog)}</color>/Esc 关闭</color>";
        DrawPanelFooter(footer);
    }

    void DrawKeyValue(float x, float y, float width, string key, string value)
    {
        GUI.Label(new Rect(x, y, 110f, 22f), $"<color={UiTheme.HexMuted}>{key}</color>", SmallStyle);
        GUI.Label(new Rect(x + 112f, y, width - 112f, 22f), $"<color={UiTheme.HexText}>{value}</color>", SmallStyle);
    }
}
