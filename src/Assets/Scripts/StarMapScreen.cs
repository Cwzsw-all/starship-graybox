using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全屏战术星图（3D 可视、固定俯视）：把六颗行星、母站/前哨站、敌舰与我方僚舰按真实坐标
/// 铺在一张俯视图上，竖向用高度线表达起伏。M 开关，Tab 切图层，+/- 缩放。
/// 不新建相机：星球用程序化球体贴图染行星色，其余对象用光点/方框，全部走 OnGUI。
/// </summary>
public class StarMapScreen : ScreenPanel
{
    public static bool IsOpen { get; private set; }
    public static StarMapScreen Instance { get; private set; }

    const int LayerAll = 0;
    const int LayerHostile = 1;
    const int LayerCelestial = 2;
    const int LayerMission = 3;
    static readonly string[] LayerNames = { "全部", "敌情", "天体", "任务" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("StarMapScreen");
        go.AddComponent<StarMapScreen>();
    }

    protected override bool IsPanelOpen => IsOpen;
    protected override float MaxPanelWidth => 1360f;
    protected override float MaxPanelHeight => 820f;
    protected override float DimAlpha => 0.90f;

    bool TouchUi => Input.touchSupported || TouchControls.ForceActive;

    int layer = LayerAll;
    float zoom = 1f;
    readonly List<Rect> labelSlots = new List<Rect>();
    Rect navStripRect;
    readonly List<TargetDrone> enemyDrones = new List<TargetDrone>();
    readonly List<Vector2> enemyPoints = new List<Vector2>();

    Transform ship;
    SquadCommander squad;
    float refreshTimer;
    float galaxyRadius = 20000f;

    readonly List<Celestial> celestials = new List<Celestial>();

    // 触摸端自带操作条：关掉全局模态按键层（方向键 + TAB/ESC/OK），避免压住星图面板
    static readonly string[] TouchLabels = { "关闭", "图层", "放大", "缩小" };
    int pendingTouch = -1;

    struct Celestial
    {
        public Vector3 position;
        public float radius;
        public string name;
        public PlanetDefinition planet;
        public bool isStation;
        public bool outpost;
    }

    void Awake()
    {
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsOpen) TouchControls.SuppressModal = false;
    }

    void Update()
    {
        // 星图打开时关掉全局模态按键层，改用面板自带的触摸操作条
        TouchControls.SuppressModal = IsOpen;

        if (BootScreen.IsOpen) return;

        if (GameInput.ActionDown(GameAction.OpenStarMap))
        {
            if (IsOpen) Close();
            else Open();
            return;
        }

        if (!IsOpen || PauseMenu.IsOpen) return;

        // 已标记目标时 Enter 直接出发
        if (NavDrive.Instance != null && NavDrive.Instance.HasPreview && GameInput.UiDown(KeyCode.Return))
        {
            if (NavDrive.Instance.Begin()) Close();
            return;
        }

        // 面板内的触摸按钮在 OnGUI 里由 IMGUI 命中，这里只负责执行上一帧收到的点击
        if (pendingTouch >= 0)
        {
            int tap = pendingTouch;
            pendingTouch = -1;
            if (tap == 0) { Close(); return; }
            if (tap == 1)
            {
                layer = (layer + 1) % LayerNames.Length;
                UiFeedback.Blip();
            }
            if (tap == 2) zoom = Mathf.Clamp(zoom * 1.25f, 0.35f, 3f);
            if (tap == 3) zoom = Mathf.Clamp(zoom / 1.25f, 0.35f, 3f);
        }

        if (GameInput.UiDown(KeyCode.Tab))
        {
            layer = (layer + 1) % LayerNames.Length;
            UiFeedback.Blip();
        }

        if (GameInput.UiDown(KeyCode.Equals) || GameInput.UiDown(KeyCode.KeypadPlus))
        {
            zoom = Mathf.Clamp(zoom * 1.25f, 0.35f, 3f);
            UiFeedback.Blip();
        }
        if (GameInput.UiDown(KeyCode.Minus) || GameInput.UiDown(KeyCode.KeypadMinus))
        {
            zoom = Mathf.Clamp(zoom / 1.25f, 0.35f, 3f);
            UiFeedback.Blip();
        }
    }

    public static void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (Instance != null) Instance.pendingTouch = -1;
        UiFeedback.PanelOpened();
    }

    public static void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        UiFeedback.PanelClosed();
    }

    /// <summary>验收用：直接切到指定图层与缩放（截图脚本调用）。</summary>
    public static void ForceView(int layerIndex, float zoomValue)
    {
        if (Instance == null) return;
        Instance.layer = Mathf.Clamp(layerIndex, 0, LayerNames.Length - 1);
        Instance.zoom = Mathf.Clamp(zoomValue, 0.35f, 3f);
    }

    void RefreshWorld()
    {
        ship = PlayerLoadout.Instance != null ? PlayerLoadout.Instance.transform : null;
        if (ship == null)
        {
            var controller = Object.FindObjectOfType<ShipController>();
            if (controller != null) ship = controller.transform;
        }
        if (squad == null) squad = Object.FindObjectOfType<SquadCommander>();

        celestials.Clear();
        galaxyRadius = 12000f;

        // 行星：读真实根节点坐标（浮动原点会整体平移，不能用定义里的静态坐标）
        var visuals = new Dictionary<string, PlanetVisual>();
        foreach (var visual in Resources.FindObjectsOfTypeAll<PlanetVisual>())
        {
            if (visual == null || !visual.gameObject.scene.IsValid()) continue;
            visuals[visual.planetId] = visual;
        }

        foreach (var def in PlanetCatalog.All)
        {
            var visual = visuals.TryGetValue(def.id, out var found) ? found : null;
            Vector3 position = visual != null ? visual.transform.position : def.position;

            celestials.Add(new Celestial
            {
                position = position,
                radius = def.radius,
                name = def.displayName,
                planet = def
            });
        }

        foreach (var station in Resources.FindObjectsOfTypeAll<SpaceStation>())
        {
            if (station == null || !station.gameObject.scene.IsValid()) continue;

            celestials.Add(new Celestial
            {
                position = station.transform.position,
                radius = Mathf.Max(60f, station.WorldRadius),
                name = station.name.Contains("Outpost") ? "前哨站" : "母站",
                isStation = true,
                outpost = station.name.Contains("Outpost")
            });
        }

        Vector3 origin = ship != null ? ship.transform.position : Vector3.zero;
        foreach (var c in celestials)
        {
            float reach = new Vector2(c.position.x - origin.x, c.position.z - origin.z).magnitude + c.radius;
            galaxyRadius = Mathf.Max(galaxyRadius, reach);
        }
        if (ship != null)
        {
            galaxyRadius = Mathf.Max(galaxyRadius, new Vector2(origin.x, origin.z).magnitude);
        }
        galaxyRadius *= 1.12f;
    }

    protected override void DrawPage(int page)
    {
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 1.5f;
            RefreshWorld();
        }

        var rect = PanelRect;
        float x = rect.x + 34f;
        float y = rect.y + 26f;

        GUI.Label(new Rect(x, y, 200f, 32f), $"<color={UiTheme.HexCyan}>战术星图</color>", TitleStyle);
        GUI.Label(new Rect(x + 200f, y + 8f, rect.width - 260f, 24f),
            $"<color={UiTheme.HexMuted}>{InputBindings.KeyName(GameAction.OpenStarMap)} 关闭 · Tab 图层 · +/- 缩放 · 固定俯视 + 高度轴</color>",
            SmallStyle);

        float mapSize = Mathf.Clamp(Mathf.Min(rect.width - 400f, rect.height - 212f), 380f, 640f);
        var mapRect = new Rect(x + 12f, y + 62f, mapSize, mapSize);
        // 底部导航信息带：浮在地图内侧底沿，先记下位置，选点逻辑要避开它
        navStripRect = new Rect(mapRect.x + 4f, mapRect.yMax - 48f, mapSize - 8f, 44f);

        DrawMap(mapRect);
        DrawSidePanel(new Rect(mapRect.xMax + 24f, mapRect.y, rect.width - (mapSize + 100f), mapSize));
        DrawNavStrip(navStripRect);
        DrawTouchBar(rect, mapRect);

        DrawPanelFooter($"<color={UiTheme.HexMuted}>行星按真实坐标铺在俯视面上 · 竖线表示高度差（向上琥珀 / 向下青） · 当前图层 <b>{LayerNames[layer]}</b></color>");
    }

    /// <summary>触摸端操作条：关闭 / 图层 / 放大 / 缩小，放在地图下沿与底部提示条之间的空白带里，不压地图。</summary>
    void DrawTouchBar(Rect panel, Rect mapRect)
    {
        if (!TouchUi) return;

        float w = 88f, h = 44f, g = 10f;
        float y = panel.yMax - 40f - h - 8f;
        float x = panel.x + 24f;

        for (int i = 0; i < TouchLabels.Length; i++)
        {
            Rect r = new Rect(x + i * (w + g), y, w, h);

            UiAtlas.Fill(r, new Color(0.06f, 0.20f, 0.28f, 0.92f));
            UiAtlas.Frame(r, UiTheme.Alpha(UiTheme.BorderActive, 0.85f), 1.5f);
            GUI.Label(r, $"<color={UiTheme.HexCyan}>{TouchLabels[i]}</color>", CenterStyle);

            // 交给 IMGUI 命中：它和面板一样处在 GUI.matrix 缩放里，不需要自己换算触摸坐标
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) pendingTouch = i;
        }
    }

    // ---------------- 地图 ----------------

    void DrawMap(Rect mapRect)
    {
        UiAtlas.Fill(mapRect, new Color(0.015f, 0.030f, 0.055f, 0.96f));
        UiAtlas.Frame(mapRect, UiTheme.Alpha(UiTheme.BorderSoft, 0.9f), 1f);

        Vector2 center = mapRect.center;
        float drawRadius = mapRect.width * 0.5f - 18f;
        float viewRadius = galaxyRadius / Mathf.Max(0.01f, zoom);
        float scale = drawRadius / Mathf.Max(1f, viewRadius);

        labelSlots.Clear();

        DrawGrid(center, drawRadius, viewRadius);
        DrawAltitudeRuler(mapRect, center);

        // 行星
        for (int i = 0; i < celestials.Count; i++)
        {
            var c = celestials[i];
            if (c.isStation)
            {
                if (layer == LayerHostile) continue;
                DrawStation(c, center, scale, mapRect);
            }
            else
            {
                if (layer == LayerHostile) continue;
                DrawPlanet(c, center, scale, mapRect);
            }
        }

        // 敌舰：全图缩放下多艘挤在一两个像素内会糊成一团，这里做一次最小间距展开（保留方位）
        if (layer != LayerCelestial)
        {
            var enemies = TargetDrone.Active;
            enemyPoints.Clear();
            enemyDrones.Clear();
            for (int i = 0; i < enemies.Count; i++)
            {
                var drone = enemies[i];
                if (drone == null || !drone.IsAlive) continue;
                enemyDrones.Add(drone);
                enemyPoints.Add(Vector2.zero);
            }

            // 投影
            for (int i = 0; i < enemyDrones.Count; i++)
            {
                Vector3 offset = enemyDrones[i].transform.position - shipPos;
                enemyPoints[i] = TacticalMap.TopDown(ClampToDisc(offset, viewRadius), scale, center);
            }

            SpreadTightPoints(enemyPoints, 16f);

            for (int i = 0; i < enemyDrones.Count; i++)
                DrawEnemy(enemyDrones[i], enemyPoints[i], mapRect);

            if (layer == LayerHostile && enemyDrones.Count == 0)
            {
                GUI.Label(new Rect(mapRect.x + 16f, mapRect.center.y - 10f, mapRect.width - 32f, 20f),
                    $"<color={UiTheme.HexMuted}>当前没有活动敌舰</color>", CenterStyle);
            }
        }

        // 我方僚舰
        if (squad != null && layer != LayerHostile)
        {
            for (int i = 0; i < squad.WingmanCount; i++)
            {
                var wing = squad.GetWingman(i);
                if (wing == null || !wing.HasShip || !wing.IsAlive) continue;

                Vector2 p = TacticalMap.TopDown(ClampToDisc(wing.transform.position - shipPos, viewRadius), scale, center);
                TacticalMap.DrawDot(p, 7f, UiTheme.Alpha(UiTheme.Cyan, 0.85f));
            }
        }

        // 玩家舰：只画四角准星，中心留空，身旁的敌舰光点才不会被盖住
        Vector2 shipPoint = center;
        if (ship != null)
        {
            shipPoint = TacticalMap.TopDown(ClampToDisc(Vector3.zero, viewRadius), scale, center);
            DrawCornerBrackets(shipPoint, 13f, UiTheme.Alpha(UiTheme.Cyan, 0.95f), 6f);

            // 贴身敌舰提示：满图缩放下敌方光点会挤在中心，这里补一句数量与最近距离
            float nearest = float.MaxValue;
            int near = 0;
            var enemies = TargetDrone.Active;
            for (int i = 0; i < enemies.Count; i++)
            {
                var drone = enemies[i];
                if (drone == null || !drone.IsAlive) continue;
                float d = Vector3.Distance(drone.transform.position, shipPos);
                if (d > 3000f) continue;
                near++;
                nearest = Mathf.Min(nearest, d);
            }
            if (near > 0)
            {
                string text = near > 1
                    ? $"敌舰 ×{near} · 最近 {(nearest >= 1000f ? $"{nearest / 1000f:F1} km" : $"{nearest:F0} m")}"
                    : $"敌舰 · {(nearest >= 1000f ? $"{nearest / 1000f:F1} km" : $"{nearest:F0} m")}";

                var want = new Rect(shipPoint.x + 16f, shipPoint.y + 18f, 190f, 20f);
                Rect placed;
                if (!PlaceLabel(want, out placed)) placed = want;
                GUI.Label(placed, $"<color={UiTheme.HexViolet}>{text}</color>", BodyStyle);
            }
        }

        // 导航：先画预览标记，再铺一层透明按钮接管地图内的点击
        DrawNavPreview(center, scale, mapRect);
        HandleMapInput(mapRect, center, scale);
    }

    // ---------------- 星图导航 ----------------

    /// <summary>地图区的点击：只标记目标，不出发；出发由侧栏的「出发」按钮或 Enter 触发。</summary>
    void HandleMapInput(Rect mapRect, Vector2 center, float scale)
    {
        // 选点热区避开底部那条导航信息带：它叠在地图内侧底沿，上面要留给「出发 / 取消标记」按钮
        var pickRect = new Rect(mapRect.x, mapRect.y, mapRect.width, mapRect.height - 52f);
        if (!GUI.Button(pickRect, GUIContent.none, GUIStyle.none)) return;

        // Event 坐标在部分构建里是原始屏幕像素，按缩放换算；换算后若不落在地图内则用原值兜底
        Vector2 p = Event.current.mousePosition;
        if (UiTheme.Scale != 1f) p /= UiTheme.Scale;
        if (!pickRect.Contains(p)) p = Event.current.mousePosition;
        if (!pickRect.Contains(p)) return;

        // 底部那条导航信息带浮在星图上，点在上面是点「出发 / 取消标记」，不能当成选点
        if (navStripRect.Contains(p)) return;

        Debug.Log($"[NAVUI] pick rect={pickRect} p={p}");
        ApplyPick(p, center, scale);
    }

    void ApplyPick(Vector2 p, Vector2 center, float scale)
    {
        var nav = NavDrive.Instance;
        if (nav == null) return;

        Vector3 shipAt = shipPos;
        Vector3 offset = new Vector3((p.x - center.x) / Mathf.Max(0.001f, scale), 0f,
                                     -(p.y - center.y) / Mathf.Max(0.001f, scale));

        Vector3 target = shipAt + offset;
        string label = "自由坐标";

        // 点在天体/站点图标的吸附半径内就锁到该目标外侧，避免目标点落在球体里
        float bestPixels = 26f;
        float viewRadius = galaxyRadius / Mathf.Max(0.01f, zoom);
        for (int i = 0; i < celestials.Count; i++)
        {
            var c = celestials[i];
            Vector2 cp = TacticalMap.TopDown(ClampToDisc(c.position - shipAt, viewRadius), scale, center);
            float d = Vector2.Distance(cp, p);
            if (d >= bestPixels) continue;

            bestPixels = d;
            Vector3 outward = shipAt - c.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1f) outward = Vector3.forward;
            target = c.position + outward.normalized * (c.radius * 1.25f + 60f);
            label = c.name;
        }

        target.y = shipAt.y;
        nav.SetPreview(target, label);
        UiFeedback.Blip();
    }

    void DrawNavPreview(Vector2 center, float scale, Rect mapRect)
    {
        var nav = NavDrive.Instance;
        if (nav == null) return;

        if (nav.Flying)
        {
            Vector3 flying = nav.Target - shipPos;
            Vector2 fp = TacticalMap.TopDown(ClampToDisc(flying, galaxyRadius / Mathf.Max(0.01f, zoom)), scale, center);
            DrawDashedLine(center, fp, UiTheme.Alpha(UiTheme.Success, 0.55f));
            UiAtlas.Ring(new Rect(fp.x - 11f, fp.y - 11f, 22f, 22f), UiTheme.Success);
            GUI.Label(new Rect(fp.x + 18f, fp.y - 9f, 220f, 18f),
                $"<color={UiTheme.HexSuccess}>巡航 {nav.Label} · {DistanceText(flying.magnitude)}</color>",
                SmallStyle);
            return;
        }

        if (!nav.HasPreview) return;

        Vector3 preview = nav.PreviewTarget - shipPos;
        Vector2 p = TacticalMap.TopDown(ClampToDisc(preview, galaxyRadius / Mathf.Max(0.01f, zoom)), scale, center);

        DrawDashedLine(center, p, UiTheme.Alpha(UiTheme.Cyan, 0.5f));
        UiAtlas.Ring(new Rect(p.x - 13f, p.y - 13f, 26f, 26f), UiTheme.Cyan);
        UiAtlas.Ring(new Rect(p.x - 19f, p.y - 19f, 38f, 38f), UiTheme.Alpha(UiTheme.Cyan, 0.40f));
        TacticalMap.DrawDot(p, 7f, UiTheme.Cyan);

        var want = new Rect(p.x + 20f, p.y - 9f, 210f, 18f);
        Rect placed;
        if (!PlaceLabel(want, out placed)) placed = want;
        GUI.Label(placed,
            $"<color={UiTheme.HexCyan}>{nav.PreviewLabel}</color> " +
            $"<color={UiTheme.HexMuted}>{DistanceText(nav.PreviewDistance)} · {nav.PreviewEta:F0}s</color>",
            SmallStyle);
    }

    /// <summary>用 2px 小点铺一条虚线（IMGUI 没有旋转线段，短点更省事）。</summary>
    static void DrawDashedLine(Vector2 a, Vector2 b, Color color)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 2f) return;
        Vector2 n = d / len;

        for (float t = 0f; t < len; t += 10f)
        {
            float tail = Mathf.Min(5f, len - t);
            for (float k = 0f; k < tail; k += 3f)
            {
                Vector2 s = a + n * (t + k);
                UiAtlas.Fill(new Rect(s.x - 1f, s.y - 1f, 2f, 2f), color);
            }
        }
    }

    static string DistanceText(float meters)
    {
        return meters >= 1000f ? $"{meters / 1000f:F1} km" : $"{meters:F0} m";
    }

    /// <summary>地图下方一条横向导航条：左侧目标信息，右侧「出发 / 取消（中止）」。</summary>
    void DrawNavStrip(Rect rect)
    {
        var nav = NavDrive.Instance;
        bool flying = nav != null && nav.Flying;

        UiAtlas.Fill(rect, new Color(0.020f, 0.040f, 0.070f, 0.94f));
        UiAtlas.Frame(rect, UiTheme.Alpha(UiTheme.BorderSoft, 0.85f), 1f);
        UiAtlas.Fill(new Rect(rect.x, rect.y, 3f, rect.height),
            UiTheme.Alpha(flying ? UiTheme.Success : UiTheme.Cyan, 0.85f));


        const float pad = 14f;
        const float btnW = 92f;
        const float btnH = 34f;
        const float gap = 8f;
        int buttons = nav == null ? 0 : (flying ? 1 : (nav.HasPreview ? 2 : 0));

        float textW = rect.width - pad * 2f - buttons * (btnW + gap) - 18f;
        float tx = rect.x + pad;
        float ty = rect.y + 6f;

        string line1;
        string line2;

        if (nav == null)
        {
            line1 = "导航系统未就绪";
            line2 = "";
        }
        else if (flying)
        {
            float remaining = Vector3.Distance(shipPos, nav.Target);
            line1 = $"巡航中 · {nav.Label} · 剩余 {DistanceText(remaining)} · 约 {remaining / NavDrive.CruiseSpeed:F0}s";
            line2 = "任意飞行输入或 Esc 可中断，推力立即关闭";
        }
        else if (nav.HasPreview)
        {
            line1 = $"目标 {nav.PreviewLabel} · {DistanceText(nav.PreviewDistance)} · 约 {nav.PreviewEta:F0}s";
            line2 = "点「出发」或按 Enter 开始自动巡航";
        }
        else
        {
            line1 = "在地图上点选目标位置（点上去只做标记，不会立刻起飞）";
            line2 = $"标记后按「出发」或 Enter 出发 · 巡航 {NavDrive.CruiseSpeed:F0} m/s";
        }

        GUI.Label(new Rect(tx, ty, textW, 17f), $"<color={UiTheme.HexText}>{line1}</color>", SmallStyle);
        if (!string.IsNullOrEmpty(line2))
            GUI.Label(new Rect(tx, ty + 17f, textW, 17f), $"<color={UiTheme.HexMuted}>{line2}</color>", SmallStyle);

        float bx = rect.xMax - pad - buttons * btnW - (buttons - 1) * gap;
        float by = rect.y + (rect.height - btnH) * 0.5f;

        if (flying)
        {
            var stop = new Rect(bx, by, btnW, btnH);
            UiAtlas.Fill(stop, UiTheme.RowNormal);
            UiAtlas.Frame(stop, UiTheme.Alpha(UiTheme.Amber, 0.9f), 1.5f);
            GUI.Label(stop, $"<color={UiTheme.HexAmber}>中止</color>", CenterStyle);
            if (StripClick(stop, "中止")) nav.Cancel("已中止巡航");
        }
        else if (nav != null && nav.HasPreview)
        {
            var go = new Rect(bx, by, btnW, btnH);
            UiAtlas.Fill(go, new Color(0.07f, 0.20f, 0.17f, 0.95f));
            UiAtlas.Frame(go, UiTheme.Alpha(UiTheme.Success, 0.9f), 1.5f);
            GUI.Label(go, $"<color={UiTheme.HexSuccess}>出发</color>", CenterStyle);
            if (StripClick(go, "出发"))
            {
                if (nav.Begin()) Close();
            }

            var clear = new Rect(bx + btnW + gap, by, btnW, btnH);
            UiAtlas.Fill(clear, UiTheme.RowNormal);
            UiAtlas.Frame(clear, UiTheme.BorderSoft, 1f);
            GUI.Label(clear, $"<color={UiTheme.HexSecondary}>取消标记</color>", CenterStyle);
            if (StripClick(clear, "取消标记"))
            {
                nav.ClearPreview();
                UiFeedback.Blip();
            }
        }
    }

    /// <summary>导航条按钮的点击：按 rect 直接判定，不依赖 IMGUI 的 hot 状态，触摸端更稳。</summary>
    static bool StripClick(Rect r, string tag)
    {
        var e = Event.current;
        if (e == null) return false;
        if (e.type != EventType.MouseDown && e.type != EventType.MouseUp) return false;

        // 事件坐标与 GUI 矩合同域，不做二次缩放；只按 rect 判定，抬起时触发
        if (!r.Contains(e.mousePosition)) return false;
        if (e.type != EventType.MouseUp) return false;

        e.Use();
        return true;
    }


    /// <summary>四角准星：四条短边，中心不填充。</summary>
    static void DrawCornerBrackets(Vector2 p, float size, Color color, float arm)
    {
        float half = size;
        // 左上
        UiAtlas.Fill(new Rect(p.x - half, p.y - half, arm, 1.5f), color);
        UiAtlas.Fill(new Rect(p.x - half, p.y - half, 1.5f, arm), color);
        // 右上
        UiAtlas.Fill(new Rect(p.x + half - arm, p.y - half, arm, 1.5f), color);
        UiAtlas.Fill(new Rect(p.x + half - 1.5f, p.y - half, 1.5f, arm), color);
        // 左下
        UiAtlas.Fill(new Rect(p.x - half, p.y + half - 1.5f, arm, 1.5f), color);
        UiAtlas.Fill(new Rect(p.x - half, p.y + half - arm, 1.5f, arm), color);
        // 右下
        UiAtlas.Fill(new Rect(p.x + half - arm, p.y + half - 1.5f, arm, 1.5f), color);
        UiAtlas.Fill(new Rect(p.x + half - 1.5f, p.y + half - arm, 1.5f, arm), color);
    }

    Vector3 shipPos
    {
        get { return ship != null ? ship.position : Vector3.zero; }
    }

    /// <summary>超视野的目标压到画框内圈，保留方位。</summary>
    static Vector3 ClampToDisc(Vector3 offset, float viewRadius)
    {
        float flat = new Vector2(offset.x, offset.z).magnitude;
        if (flat <= viewRadius || flat <= 0.001f) return offset;

        float factor = viewRadius / flat;
        return new Vector3(offset.x * factor, offset.y, offset.z * factor);
    }

    void DrawGrid(Vector2 center, float drawRadius, float viewRadius)
    {
        for (int i = 1; i <= 4; i++)
        {
            float t = i / 4f;
            float r = drawRadius * t;
            var ringRect = new Rect(center.x - r, center.y - r, r * 2f, r * 2f);
            UiAtlas.Ring(ringRect, UiTheme.Alpha(UiTheme.BorderSoft, i == 4 ? 0.85f : 0.4f));

            float km = viewRadius * t / 1000f;
            string label = km >= 10f ? $"{km:F0} km" : $"{km:F1} km";
            GUI.Label(new Rect(center.x + 6f, center.y - r - 8f, 70f, 16f),
                $"<color={UiTheme.HexMuted}>{label}</color>", TinyStyle());
        }

        UiAtlas.Fill(new Rect(center.x - drawRadius, center.y - 0.5f, drawRadius * 2f, 1f),
            UiTheme.Alpha(UiTheme.BorderSoft, 0.35f));
        UiAtlas.Fill(new Rect(center.x - 0.5f, center.y - drawRadius, 1f, drawRadius * 2f),
            UiTheme.Alpha(UiTheme.BorderSoft, 0.35f));

        GUI.Label(new Rect(center.x + drawRadius - 26f, center.y + 4f, 26f, 16f),
            $"<color={UiTheme.HexMuted}>+Z</color>", TinyStyle());
        GUI.Label(new Rect(center.x + 6f, center.y + drawRadius - 20f, 26f, 16f),
            $"<color={UiTheme.HexMuted}>+X</color>", TinyStyle());
    }

    /// <summary>竖立高度尺：屏幕上方为高空、下方为低空，标出 ±2 km / ±4 km。</summary>
    void DrawAltitudeRuler(Rect mapRect, Vector2 center)
    {
        const float pixelsPerMeter = 0.03f;
        const float maxPixels = 56f;

        float x = mapRect.xMax - 14f;
        UiAtlas.Fill(new Rect(x - 0.75f, center.y - maxPixels, 1.5f, maxPixels * 2f),
            UiTheme.Alpha(UiTheme.BorderStrong, 0.55f));

        foreach (float km in new[] { 4f, 2f, -2f, -4f })
        {
            float dy = -km * 1000f * pixelsPerMeter;
            if (Mathf.Abs(dy) > maxPixels) continue;

            UiAtlas.Fill(new Rect(x - 5f, center.y + dy - 0.75f, 10f, 1.5f),
                UiTheme.Alpha(UiTheme.BorderStrong, 0.7f));

            GUI.Label(new Rect(x - 44f, center.y + dy - 8f, 34f, 16f),
                $"<color={UiTheme.HexMuted}>{km:+0;-0} km</color>", TinyStyle2());
        }
    }

    void DrawPlanet(Celestial c, Vector2 center, float scale, Rect mapRect)
    {
        Vector3 offset = c.position - shipPos;
        Vector2 p = TacticalMap.TopDown(ClampToDisc(offset, galaxyRadius / Mathf.Max(0.01f, zoom)), scale, center);

        float drawR = Mathf.Clamp(c.radius * scale, 11f, 46f);
        var disc = new Rect(p.x - drawR, p.y - drawR, drawR * 2f, drawR * 2f);

        // 未扫描的行星压暗，扫描建档过的正常亮度
        bool known = PlanetKnowledge.IsScanned(c.planet.id);
        Color color = TacticalMap.PlanetColor(c.planet);
        TacticalMap.DrawSphere(disc, known ? color : UiTheme.Alpha(color, 0.55f));

        if (c.planet.hasRing)
        {
            TacticalMap.DrawRing(p, drawR * c.planet.ringOuter, drawR * c.planet.ringOuter * 0.34f,
                c.planet.ringColor, c.planet.ringTilt);
        }

        if (ColonyService.Get(c.planet.id) != null)
        {
            UiAtlas.Ring(new Rect(p.x - drawR - 4f, p.y - drawR - 4f, drawR * 2f + 8f, drawR * 2f + 8f),
                UiTheme.Alpha(UiTheme.Success, 0.75f));
        }

        float alt = TacticalMap.AltitudePixels(c.position.y - shipPos.y, 0.03f, 56f);
        TacticalMap.AltitudeStem(p, alt, UiTheme.Alpha(UiTheme.Amber, 0.5f));

        float distance = new Vector2(offset.x, offset.z).magnitude;
        string dist = distance >= 1000f ? $"{distance / 1000f:F1} km" : $"{distance:F0} m";
        string altText = AltitudeText(c.position.y - shipPos.y);

        float wantX = p.x + drawR + 8f;
        if (wantX + 150f > mapRect.xMax - 6f) wantX = p.x - drawR - 8f - 150f;

        var want = new Rect(wantX, p.y - 8f, 150f, 17f);
        Rect placed;
        if (!PlaceLabel(want, out placed)) placed = want;

        GUI.Label(placed,
            $"<color={UiTheme.HexText}>{c.name}</color> <color={UiTheme.HexMuted}>{dist}{altText}</color>",
            SmallStyle);
    }

    /// <summary>
    /// 最小间距展开：一组点若全挤在很小范围（远距离俯视时常见），
    /// 按各自方位把它们推到半径 spacing 的小圆上，避免几艘舰糊成一个点。
    /// </summary>
    static void SpreadTightPoints(List<Vector2> points, float spacing)
    {
        if (points.Count < 2) return;

        Vector2 centroid = Vector2.zero;
        for (int i = 0; i < points.Count; i++) centroid += points[i];
        centroid /= points.Count;

        float maxDistance = 0f;
        for (int i = 0; i < points.Count; i++)
            maxDistance = Mathf.Max(maxDistance, Vector2.Distance(points[i], centroid));

        if (maxDistance >= spacing) return;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 dir = points[i] - centroid;
            if (dir.sqrMagnitude < 0.0001f)
            {
                float angle = i * Mathf.PI * 2f / points.Count;
                dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            points[i] = centroid + dir.normalized * spacing;
        }
    }

    static string AltitudeText(float deltaY)
    {
        if (Mathf.Abs(deltaY) < 80f) return "";
        string km = Mathf.Abs(deltaY) >= 1000f
            ? $"{Mathf.Abs(deltaY) / 1000f:F1}k"
            : $"{Mathf.Abs(deltaY):F0}m";
        return deltaY > 0f ? $"  ↑{km}" : $"  ↓{km}";
    }

    /// <summary>标签简单避让：与已放置标签重叠时向下错 16 px，最多挪三次。</summary>
    bool PlaceLabel(Rect want, out Rect placed)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var candidate = new Rect(want.x, want.y + attempt * 16f, want.width, want.height);
            bool overlap = false;
            for (int i = 0; i < labelSlots.Count; i++)
            {
                if (labelSlots[i].Overlaps(candidate)) { overlap = true; break; }
            }
            if (!overlap)
            {
                labelSlots.Add(candidate);
                placed = candidate;
                return true;
            }
        }
        placed = want;
        return false;
    }

    void DrawStation(Celestial c, Vector2 center, float scale, Rect mapRect)
    {
        Vector3 offset = c.position - shipPos;
        Vector2 p = TacticalMap.TopDown(ClampToDisc(offset, galaxyRadius / Mathf.Max(0.01f, zoom)), scale, center);

        Color color = c.outpost ? UiTheme.Alpha(UiTheme.Amber, 0.75f) : UiTheme.Amber;
        UiAtlas.Frame(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), color, 2f);
        UiAtlas.Ring(new Rect(p.x - 11f, p.y - 11f, 22f, 22f), UiTheme.Alpha(color, 0.5f));

        float alt = TacticalMap.AltitudePixels(c.position.y - shipPos.y, 0.03f, 56f);
        TacticalMap.AltitudeStem(p, alt, UiTheme.Alpha(color, 0.55f));

        float distance = offset.magnitude;
        string dist = distance >= 1000f ? $"{distance / 1000f:F1} km" : $"{distance:F0} m";
        string altText = AltitudeText(c.position.y - shipPos.y);

        float wantX = p.x + 16f;
        if (wantX + 170f > mapRect.xMax - 6f) wantX = p.x - 16f - 170f;

        var want = new Rect(wantX, p.y - 8f, 170f, 17f);
        Rect placed;
        if (!PlaceLabel(want, out placed)) placed = want;

        GUI.Label(placed,
            $"<color={UiTheme.HexAmber}>{c.name}</color> <color={UiTheme.HexMuted}>{dist}{altText}</color>",
            SmallStyle);
    }

    void DrawEnemy(TargetDrone drone, Vector2 p, Rect mapRect)
    {
        var profile = drone.GetComponent<EnemyProfile>();
        string archetype = profile != null ? profile.archetype : "scout";
        Color color = TacticalMap.EnemyColor(archetype);

        float size = archetype == "cruiser" ? 14f : (archetype == "corvette" ? 12f : 10f);
        TacticalMap.DrawDot(p, size + 5f, new Color(0.02f, 0.03f, 0.05f, 0.9f));
        TacticalMap.DrawDot(p, size, color);

        float alt = TacticalMap.AltitudePixels(drone.transform.position.y - shipPos.y, 0.03f, 56f);
        TacticalMap.AltitudeStem(p, alt, UiTheme.Alpha(color, 0.5f));

        // 舰艏朝向短线，能看出它正往哪边压
        Vector3 fwd = drone.transform.forward;
        Vector2 dir = new Vector2(fwd.x, fwd.z).normalized;
        if (dir.sqrMagnitude > 0.01f)
        {
            UiAtlas.Fill(new Rect(p.x + dir.x * size * 0.6f - 1f, p.y + dir.y * size * 0.6f - 1f, 2f, 2f),
                UiTheme.Alpha(color, 0.6f));
        }

        float ratio = drone.maxHealth > 0f ? drone.Health / drone.maxHealth : 1f;
        if (archetype != "scout" && ratio < 0.985f)
        {
            UiAtlas.Bar(new Rect(p.x + size * 0.7f, p.y + size * 0.45f, 22f, 2f),
                ratio, color, new Color(0.08f, 0.12f, 0.16f, 0.9f));
        }
    }

    // ---------------- 右侧信息栏 ----------------

    void DrawSidePanel(Rect rect)
    {
        float x = rect.x + 8f;
        float w = rect.width - 16f;

        DrawSection(new Rect(x, rect.y, w, 120f), "图层", true);
        for (int i = 0; i < LayerNames.Length; i++)
        {
            var row = new Rect(x + 10f, rect.y + 30f + i * 22f, w - 20f, 21f);
            bool active = i == layer;
            if (active) UiAtlas.Fill(row, UiTheme.RowSelected);
            GUI.Label(new Rect(row.x + 8f, row.y, row.width - 16f, 22f),
                $"<color={(active ? UiTheme.HexAmber : UiTheme.HexSecondary)}>{i + 1}. {LayerNames[i]}</color>",
                SmallStyle);
        }
        float y = rect.y + 130f;
        DrawSection(new Rect(x, y, w, 100f), "计数", false);

        int enemyCount = 0;
        var enemies = TargetDrone.Active;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null && enemies[i].IsAlive) enemyCount++;
        }

        int scanned = 0;
        for (int i = 0; i < PlanetCatalog.All.Length; i++)
        {
            if (PlanetKnowledge.IsScanned(PlanetCatalog.All[i].id)) scanned++;
        }

        GUI.Label(new Rect(x + 14f, y + 30f, w - 28f, 20f),
            $"<color={UiTheme.HexText}>行星 {PlanetCatalog.All.Length}</color>  <color={UiTheme.HexMuted}>已建档 {scanned}</color>", SmallStyle);
        GUI.Label(new Rect(x + 14f, y + 52f, w - 28f, 20f),
            $"<color={UiTheme.HexText}>敌舰 {enemyCount}</color>  <color={UiTheme.HexMuted}>活动目标</color>", SmallStyle);
        GUI.Label(new Rect(x + 14f, y + 74f, w - 28f, 20f),
            $"<color={UiTheme.HexText}>全图半径 {galaxyRadius / Mathf.Max(0.01f, zoom) / 1000f:F1} km</color>", SmallStyle);

        y += 110f;
        DrawSection(new Rect(x, y, w, 148f), "图例", false);

        float rowY = y + 30f;
        LegendRow(x + 14f, rowY, UiTheme.Cyan, "我方战舰 / 僚舰");
        rowY += 22f;
        LegendRow(x + 14f, rowY, UiTheme.Violet, "无人机（scout）");
        rowY += 22f;
        LegendRow(x + 14f, rowY, UiTheme.Danger, "护卫舰（corvette）");
        rowY += 22f;
        LegendRow(x + 14f, rowY, new Color(1f, 0.56f, 0.26f), "巡洋舰（cruiser）");
        rowY += 22f;
        LegendRow(x + 14f, rowY, UiTheme.Amber, "空间站 / 前哨站");

        y += 158f;
        DrawSection(new Rect(x, y, w, 104f), "高度轴", false);
        GUI.Label(new Rect(x + 14f, y + 28f, w - 28f, 18f),
            $"<color={UiTheme.HexAmber}>向上</color> 目标高于你，竖线朝上", SmallStyle);
        GUI.Label(new Rect(x + 14f, y + 47f, w - 28f, 18f),
            $"<color={UiTheme.HexCyan}>向下</color> 目标低于你，竖线朝下", SmallStyle);
        GUI.Label(new Rect(x + 14f, y + 66f, w - 28f, 18f),
            $"<color={UiTheme.HexMuted}>每 1 km ≈ 30 px，上限 56 px</color>", SmallStyle);
        GUI.Label(new Rect(x + 14f, y + 85f, w - 28f, 18f),
            $"<color={UiTheme.HexMuted}>俯视不旋转：+Z 朝上、+X 朝右 · Tab 切图层</color>", SmallStyle);
    }

    void LegendRow(float x, float y, Color color, string label)
    {
        TacticalMap.DrawDot(new Vector2(x + 6f, y + 9f), 11f, color);
        GUI.Label(new Rect(x + 19f, y, 220f, 18f),
            $"<color={UiTheme.HexSecondary}>{label}</color>", SmallStyle);
    }

    // 小字号样式（星图刻度用，比面板正文再小一档）
    GUIStyle tiny;
    GUIStyle tinyRight;

    GUIStyle TinyStyle()
    {
        if (tiny == null)
        {
            tiny = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = UiTheme.TextMuted }
            };
        }
        return tiny;
    }

    GUIStyle TinyStyle2()
    {
        if (tinyRight == null)
        {
            tinyRight = new GUIStyle(TinyStyle()) { alignment = TextAnchor.MiddleRight };
        }
        return tinyRight;
    }
}
