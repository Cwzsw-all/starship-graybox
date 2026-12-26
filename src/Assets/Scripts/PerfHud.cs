using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗 HUD：左上舰船状态、右上任务与波次、中下编队卡、中心目标框、右下战术雷达。
/// 全部 OnGUI 绘制；样式与图集只创建一次，动态文本按 5Hz 缓存，避免逐帧分配。
/// </summary>
public class PerfHud : MonoBehaviour
{
    public Transform ship;
    public Transform planet;
    public float planetRadius = 1500f;
    public PlayerDefense defense;
    public SquadCommander squad;
    public WaveDirector wave;
    public Progression progress;
    public MissionDirector mission;
    public WorldStreamer streamer;

    const float RadarRange = 1200f;
    const int RadarSize = 190;
    const float RefreshInterval = 0.2f;

    ShipController controller;
    Camera cam;

    TargetDrone nearestEnemy;
    string targetName = "";
    float nearestRange = -1f;
    float scanTimer;
    float refreshTimer;
    float fps;

    // 行星方位角缓存：只在 0.5Hz 刷新，避免每帧 FindObjectsOfType
    float planetProbeTimer;
    readonly List<Vector3> planetPositions = new List<Vector3>();
    readonly List<Color> planetColors = new List<Color>();
    readonly List<Vector3> jammerPositions = new List<Vector3>();

    // 编队上限是 SquadCommander.MaxWingmen（10），这里不能再写死 3 个：
    // 编队槽位多于数组长度时，阵亡僚机的缺口标记会 IndexOutOfRange，OnGUI 每帧刷异常
    readonly string[] wingName = new string[SquadCommander.MaxWingmen];
    readonly string[] wingState = new string[SquadCommander.MaxWingmen];
    readonly string[] wingGapText = new string[SquadCommander.MaxWingmen];
    readonly Color[] wingColor = new Color[SquadCommander.MaxWingmen];

    static readonly string[] WingTitles = { "僚舰 1", "僚舰 2", "僚舰 3" };

    string fpsText = "";
    string shipName = "-";
    string shieldText = "-";
    string hullText = "-";
    string speedText = "-";
    string throttleText = "";
    string objectiveText = "-";
    string waveText = "-";
    string killText = "0/0";
    string resourceText = "-";
    string squadText = "";
    string rangeText = "";
    string stationText = "";
    string stationBehindText = "";
    string hintLine1 = "";
    string hintLine2 = "";
    string radarIcon = "";

    GUIStyle hudTiny;
    GUIStyle hudTinyRight;
    GUIStyle hudTinyCenter;
    GUIStyle hudBody;
    GUIStyle hudSmall;
    GUIStyle hudShip;
    GUIStyle hudObjective;
    GUIStyle hudJump;

    void Start()
    {
        if (ship != null) controller = ship.GetComponent<ShipController>();
        cam = Camera.main;
        radarIcon = $"<color={UiTheme.HexCyan}>▲</color>";
        BuildHintText();
        RefreshText();
    }

    void Update()
    {
        if (ship != null && controller == null) controller = ship.GetComponent<ShipController>();
        if (cam == null) cam = Camera.main;

        float instant = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        fps = fps <= 0f ? instant : Mathf.Lerp(fps, instant, 0.08f);

        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = 0.35f;
            ScanEnemies();
        }

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = RefreshInterval;
            RefreshText();
        }
    }

    void ScanEnemies()
    {
        nearestEnemy = null;
        nearestRange = -1f;
        if (ship == null) return;

        Vector3 origin = ship.position;
        float best = float.MaxValue;
        IReadOnlyList<TargetDrone> enemies = TargetDrone.Active;

        for (int i = 0; i < enemies.Count; i++)
        {
            var drone = enemies[i];
            if (drone == null || !drone.IsAlive) continue;

            float distance = Vector3.Distance(origin, drone.transform.position);
            if (distance < best)
            {
                best = distance;
                nearestEnemy = drone;
            }
        }

        if (nearestEnemy != null) nearestRange = best;

        targetName = "";
        if (nearestEnemy != null)
        {
            var profile = nearestEnemy.GetComponent<EnemyProfile>();
            string archetype = profile != null ? profile.archetype : "";
            targetName = archetype == "cruiser" ? "空壳 巡洋舰"
                : archetype == "scout" ? "空壳 侦察机"
                : "空壳 单位";
        }
    }

    void RefreshText()
    {
        fpsText = $"{fps:F0} FPS";

        shipName = "-";
        if (progress != null)
        {
            int main = progress.SlotModel(0);
            if (main >= 0 && main < progress.pool.Count) shipName = progress.pool[main].displayName;
        }

        shieldText = defense != null ? $"{defense.Shield:F0}" : "-";
        hullText = defense != null ? $"{defense.Hull:F0}" : "-";
        speedText = controller != null ? $"{controller.Speed:F0} m/s" : "-";
        throttleText = controller != null
            ? (controller.BoostFactor > 1f ? $"油门 {controller.Throttle * 100f:F0}%  [BOOST]" : $"油门 {controller.Throttle * 100f:F0}%")
              + (controller.navActive ? "  [NAV]" : "")
            : "";

        objectiveText = mission != null ? mission.ObjectiveText : "-";
        killText = mission != null ? $"{mission.KillsThisMission}/{mission.killTarget}" : "0/0";
        waveText = wave != null
            ? $"阶段 {wave.StageLabel}    HP×{wave.HealthMultiplier:F1}    重型 {wave.HeavyCount}    存活 {TargetDrone.AliveCount}"
            : "阶段 -";

        resourceText = progress != null
            ? $"碎片 {progress.Fragments}   合金 {Economy.Alloy}   击毁 {CombatStats.Kills}"
            : "-";

        squadText = squad != null
            ? $"编队 {squad.FormationName} · {squad.OrderName} · 僚机 {squad.AliveCount}/{squad.ConfiguredCount}"
            : "";

        rangeText = nearestEnemy != null ? $"{nearestRange:N0} m" : "";

        if (mission != null && mission.station != null && mission.StationDistance >= 0f)
        {
            stationText = mission.DockPromptActive
                ? $"空间站 {mission.StationDistance:N0} m · 按 {InputBindings.KeyName(GameAction.FireOrDock)} 停靠"
                : $"空间站 {mission.StationDistance:N0} m";
            stationBehindText = $"空间站位于身后 {mission.StationDistance:N0} m";
        }
        else
        {
            stationText = "";
            stationBehindText = "";
        }

        for (int i = 0; i < wingName.Length; i++)
        {
            var wing = squad != null ? squad.GetWingman(i) : null;
            wingGapText[i] = wing != null && wing.HasShip && !wing.IsAlive
                ? $"僚舰{i + 1} {wing.ShipName} 缺口"
                : "";

            if (wing == null)
            {
                wingName[i] = "未接入";
                wingState[i] = "";
                wingColor[i] = UiTheme.TextDisabled;
                continue;
            }

            if (!wing.HasShip)
            {
                wingName[i] = "空槽";
                wingState[i] = "出击前编入";
                wingColor[i] = UiTheme.TextDisabled;
                continue;
            }

            wingName[i] = wing.ShipName;
            if (wing.IsAlive)
            {
                wingState[i] = $"{Mathf.RoundToInt(wing.HealthRatio * 100f)}%";
                wingColor[i] = UiTheme.TextPrimary;
            }
            else
            {
                wingState[i] = $"重生 {wing.RespawnRemaining:F1}s";
                wingColor[i] = UiTheme.Danger;
            }
        }
    }

    void OnGUI()
    {
        if (BootScreen.IsOpen) return;
        if (PauseMenu.IsOpen) return;
        if (mission != null && mission.Current == MissionDirector.State.Docked) return;
        if (progress != null && (progress.LoadoutOpen || progress.DrawOpen)) return;
        if (ShipViewerScreen.IsOpen) return;
        if (PlanetLogScreen.IsOpen) return;
        if (StarMapScreen.IsOpen) return;

        UiFont.ApplySkin();
        EnsureStyles();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        DrawStatusCard(UiTheme.Pad, UiTheme.Pad);
        DrawStandingStrip(UiTheme.Pad, UiTheme.Pad + 132f + 6f);
        DrawContractStrip(UiTheme.Pad, UiTheme.Pad + 132f + 6f + 22f + 6f);
        DrawEscortStrip(UiTheme.Pad, UiTheme.Pad + 132f + 6f + 22f + 6f + 22f + 6f);
        DrawPatrolStrip(UiTheme.Pad, UiTheme.Pad + 132f + 6f + 22f + 6f + 22f + 6f + 22f + 6f);
        DrawObjectiveCard(vw - UiTheme.Pad - 372f, UiTheme.Pad);
        DrawSquadCards(vw, vh);
        DrawRadar(vw - UiTheme.Pad - RadarSize, vh - UiTheme.Pad - RadarSize);
        DrawHints(UiTheme.Pad, vh - UiTheme.Pad - 42f, vw - RadarSize - UiTheme.Pad * 3f);
        DrawStationMarker(scale);
        DrawWingmanMarkers(scale);
        DrawTargetFrame(scale);
        DrawCrosshair(vw, vh);
        DrawJumpOverlay(vw, vh);

        GUI.matrix = oldMatrix;
    }

    // ---------- 卡片 ----------

    void DrawStatusCard(float x, float y)
    {
        var rect = new Rect(x, y, 340f, 132f);
        UiAtlas.Panel(rect, UiTheme.PanelFill, UiTheme.BorderSoft);
        UiAtlas.Fill(new Rect(rect.x + 10f, rect.y, rect.width - 20f, 2f), UiTheme.Alpha(UiTheme.Cyan, 0.85f));
        UiAtlas.Fill(new Rect(rect.x, rect.y + 10f, 2f, rect.height - 20f), UiTheme.Alpha(UiTheme.Cyan, 0.35f));

        GUI.Label(new Rect(rect.x + 14f, rect.y + 8f, 220f, 18f), "VANTAGE-7 // 舰载系统", hudTiny);
        GUI.Label(new Rect(rect.xMax - 90f, rect.y + 8f, 76f, 18f), fpsText, hudTinyRight);

        GUI.Label(new Rect(rect.x + 14f, rect.y + 26f, rect.width - 28f, 24f), shipName, hudShip);

        float shield = defense != null && defense.maxShield > 0f ? defense.Shield / defense.maxShield : 0f;
        float hull = defense != null && defense.maxHull > 0f ? defense.Hull / defense.maxHull : 0f;

        DrawStatBar(rect.x + 14f, rect.y + 58f, rect.width - 28f, "护盾", shield, shieldText, UiTheme.Cyan);
        DrawStatBar(rect.x + 14f, rect.y + 82f, rect.width - 28f, "结构", hull, hullText, HullColor(hull));

        GUI.Label(new Rect(rect.x + 14f, rect.y + 106f, rect.width - 28f, 18f),
            $"速度 {speedText}   {throttleText}", hudSmall);
    }

    /// <summary>舰况卡下面一行势力读数：铁穹 / 商盟 / 星约，值按档位变色。
    /// 只常驻这三个——第一幕真正会动到的就是它们，六行会把左边塞满。</summary>
    void DrawStandingStrip(float x, float y)
    {
        float w = 340f;
        var rect = new Rect(x, y, w, 22f);
        UiAtlas.Panel(rect, UiTheme.Alpha(UiTheme.PanelFill, 0.72f), UiTheme.Alpha(UiTheme.BorderSoft, 0.7f));

        GUI.Label(new Rect(rect.x + 10f, rect.y + 2f, 44f, 18f), "关系", hudTiny);

        string[] ids = { "iron", "guild", "pact" };
        float cell = (w - 60f) / ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            var faction = FactionSystem.Get(ids[i]);
            if (faction == null) continue;

            int value = FactionSystem.Value(faction.id);
            var style = hudTiny;
            Color old = style.normal.textColor;
            style.normal.textColor = FactionSystem.TierColor(value);

            GUI.Label(new Rect(rect.x + 54f + i * cell, rect.y + 2f, cell - 8f, 18f),
                $"{faction.shortName} {FactionSystem.Signed(value)}", style);

            style.normal.textColor = old;
        }
    }

    /// <summary>关系条下面一行合同读数：接着谁的单、做到哪一步。没有合同就提示去报价单。</summary>
    void DrawContractStrip(float x, float y)
    {
        const float w = 340f;
        var rect = new Rect(x, y, w, 22f);

        bool has = ContractSystem.Active != null;
        UiAtlas.Panel(rect, UiTheme.Alpha(UiTheme.PanelFill, 0.72f),
            UiTheme.Alpha(has ? UiTheme.BorderStrong : UiTheme.BorderSoft, 0.7f));

        var style = hudTiny;
        Color old = style.normal.textColor;
        style.normal.textColor = has ? UiTheme.Amber : UiTheme.TextMuted;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 2f, rect.width - 20f, 18f), ContractSystem.StripText(), style);
        style.normal.textColor = old;
    }

    /// <summary>同盟护航条：只在真有人跟着的时候画，没同盟就整行不出现，不占视觉。</summary>
    void DrawEscortStrip(float x, float y)
    {
        var faction = FactionEscort.Best();
        if (faction == null) return;

        const float w = 340f;
        var rect = new Rect(x, y, w, 22f);
        UiAtlas.Panel(rect, UiTheme.Alpha(UiTheme.PanelFill, 0.72f), UiTheme.Alpha(faction.color, 0.6f));

        var style = hudTiny;
        Color old = style.normal.textColor;
        style.normal.textColor = faction.color;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 2f, rect.width - 20f, 18f),
            $"护航 · {faction.name} {FactionEscort.Ships} 艘（同盟）", style);
        style.normal.textColor = old;
    }

    /// <summary>敌对巡逻条：跟你敌对的那家派人来了才画，红色边框，和护航是对称的一行。</summary>
    void DrawPatrolStrip(float x, float y)
    {
        int count = HostilePatrolSquad.ActiveCount;
        if (count <= 0) return;

        const float w = 340f;
        var rect = new Rect(x, y, w, 22f);
        UiAtlas.Panel(rect, UiTheme.Alpha(UiTheme.PanelFill, 0.72f), UiTheme.Alpha(UiTheme.Danger, 0.6f));

        var style = hudTiny;
        Color old = style.normal.textColor;
        style.normal.textColor = UiTheme.Danger;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 2f, rect.width - 20f, 18f),
            $"敌情 · {HostilePatrolSquad.FactionName}巡逻队 {count} 艘（敌对）", style);
        style.normal.textColor = old;
    }

    void DrawObjectiveCard(float x, float y)
    {
        var rect = new Rect(x, y, 372f, 132f);
        UiAtlas.Panel(rect, UiTheme.PanelFill, UiTheme.BorderSoft);
        UiAtlas.Fill(new Rect(rect.x + 10f, rect.y, rect.width - 20f, 2f), UiTheme.Alpha(UiTheme.Amber, 0.85f));
        UiAtlas.Fill(new Rect(rect.xMax - 2f, rect.y + 10f, 2f, rect.height - 20f), UiTheme.Alpha(UiTheme.Amber, 0.35f));

        GUI.Label(new Rect(rect.x + 14f, rect.y + 8f, rect.width - 28f, 18f), StoryDirector.Headline, hudTiny);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 26f, rect.width - 28f, 40f), objectiveText, hudObjective);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 66f, rect.width - 28f, 18f), waveText, hudTiny);

        var barRect = new Rect(rect.x + 14f, rect.y + 90f, rect.width - 28f, 6f);
        float ratio = mission != null && mission.killTarget > 0 ? mission.KillsThisMission / (float)mission.killTarget : 0f;
        UiAtlas.Bar(barRect, ratio, UiTheme.Amber, UiTheme.Alpha(UiTheme.Armor, 0.9f));
        GUI.Label(new Rect(rect.x + 14f, rect.y + 100f, 160f, 18f), $"击毁 {killText}", hudTiny);
        GUI.Label(new Rect(rect.xMax - 260f, rect.y + 100f, 246f, 18f), resourceText, hudTinyRight);
    }

    void DrawStatBar(float x, float y, float width, string label, float ratio, string value, Color color)
    {
        GUI.Label(new Rect(x, y, 44f, 18f), label, hudTiny);
        GUI.Label(new Rect(x + width - 76f, y, 76f, 18f), value, hudTinyRight);

        var bar = new Rect(x + 48f, y + 5f, width - 128f, 7f);
        UiAtlas.Bar(bar, ratio, color, UiTheme.Alpha(UiTheme.Armor, 0.95f));
    }

    static Color HullColor(float ratio)
    {
        if (ratio <= 0.3f) return UiTheme.Danger;
        return UiTheme.Amber;
    }

    void DrawSquadCards(float vw, float vh)
    {
        int slots = squad != null ? squad.wingmen.Count : 0;
        if (slots <= 0) return;

        const float cardH = 58f;
        const float gap = 6f;
        float avail = Mathf.Min(vw * 0.68f, 780f);
        float cardW = Mathf.Clamp((avail - gap * (slots - 1)) / slots, 46f, 96f);
        float total = cardW * slots + gap * (slots - 1);
        float x = (vw - total) * 0.5f;
        float y = vh - UiTheme.Pad - 42f - 10f - cardH;

        GUI.Label(new Rect(x, y - 20f, total, 18f), squadText, hudTinyCenter);

        for (int i = 0; i < slots; i++)
        {
            var card = new Rect(x + i * (cardW + gap), y, cardW, cardH);
            var wing = squad.GetWingman(i);
            bool filled = wing != null && wing.HasShip;
            bool alive = filled && wing.IsAlive;

            UiAtlas.Panel(card, filled ? UiTheme.RowNormal : UiTheme.PanelFillSoft,
                alive ? UiTheme.BorderSoft : (filled ? UiTheme.Alpha(UiTheme.Danger, 0.85f) : UiTheme.BorderSoft));
            UiAtlas.Fill(new Rect(card.x, card.y + 6f, 2f, card.height - 12f),
                alive ? UiTheme.Alpha(UiTheme.Cyan, 0.8f) : UiTheme.Alpha(filled ? UiTheme.Danger : UiTheme.BorderSoft, 0.7f));

            GUI.Label(new Rect(card.x + 8f, card.y + 4f, card.width - 16f, 16f), $"僚舰 {i + 1}", hudTiny);
            GUI.Label(new Rect(card.x + 8f, card.y + 20f, card.width - 16f, 20f),
                filled ? wing.ShipName : "空槽", hudBody);
            GUI.Label(new Rect(card.x + 8f, card.y + 38f, card.width - 16f, 16f),
                !filled ? "未编入" : (alive ? $"{Mathf.RoundToInt(wing.HealthRatio * 100f)}%" : $"缺 {wing.RespawnRemaining:F0}s"),
                hudTiny);

            if (alive)
            {
                var healthBar = new Rect(card.x + 8f, card.yMax - 6f, card.width - 16f, 3f);
                float ratio = wing.HealthRatio;
                UiAtlas.Fill(healthBar, UiTheme.Alpha(UiTheme.Armor, 0.95f));
                UiAtlas.Fill(new Rect(healthBar.x, healthBar.y, healthBar.width * ratio, healthBar.height),
                    ratio > 0.5f ? UiTheme.Success : (ratio > 0.25f ? UiTheme.Amber : UiTheme.Danger));
            }
        }
    }

    // ---------- 雷达 ----------

    void DrawRadar(float x, float y)
    {
        var rect = new Rect(x, y, RadarSize, RadarSize);
        UiAtlas.Panel(rect, UiTheme.PanelFill, UiTheme.BorderSoft);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 40f, 18f),
            "战术雷达 · 1.2 km", hudTiny);
        GUI.Label(new Rect(rect.xMax - 28f, rect.y + 5f, 20f, 18f),
            $"<color={UiTheme.HexAmber}>M</color>", hudTinyRight);

        float area = RadarSize - 34f;
        var areaRect = new Rect(rect.x + (RadarSize - area) * 0.5f, rect.y + 28f, area, area);
        UiAtlas.Ring(areaRect, UiTheme.Alpha(UiTheme.Cyan, 0.45f));

        Vector2 center = areaRect.center;
        float radius = area * 0.5f - 4f;

        // 内圈 600 m 参考环
        float inner = radius * 0.5f;
        UiAtlas.Ring(new Rect(center.x - inner, center.y - inner, inner * 2f, inner * 2f),
            UiTheme.Alpha(UiTheme.BorderSoft, 0.45f));

        if (ship == null) return;
        float scale = radius / RadarRange;

        IReadOnlyList<TargetDrone> enemies = TargetDrone.Active;
        for (int i = 0; i < enemies.Count; i++)
        {
            var drone = enemies[i];
            if (drone == null || !drone.IsAlive) continue;

            Vector2 point = ToRadar(ship, drone.transform.position, center, scale, radius, out bool clamped);
            Color color = drone == nearestEnemy ? UiTheme.Amber : UiTheme.Violet;
            if (clamped) color = UiTheme.Alpha(color, 0.35f);
            UiAtlas.Dot(point, drone == nearestEnemy ? 11f : 9f, new Color(0.02f, 0.03f, 0.05f, 0.85f));
            UiAtlas.Dot(point, drone == nearestEnemy ? 7f : 6f, color);
        }

        // 敌对巡逻队：不进敌舰表，所以不画圆点，画会闪的空心方框——「有东西在，但不是任务目标」
        jammerPositions.Clear();
        if (HostilePatrolSquad.CollectShips(jammerPositions) > 0)
        {
            for (int i = 0; i < jammerPositions.Count; i++)
            {
                Vector2 p = ToRadar(ship, jammerPositions[i], center, scale, radius, out bool outOfRange);
                float blink = 0.4f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f + i * 1.7f));
                Color jam = UiTheme.Alpha(UiTheme.Danger, outOfRange ? blink * 0.45f : blink);
                UiAtlas.Fill(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), new Color(0.02f, 0.03f, 0.05f, 0.6f));
                UiAtlas.Frame(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), jam, 1.2f);
                UiAtlas.Fill(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), UiTheme.Alpha(UiTheme.Danger, 0.8f));
            }
        }

        if (mission != null && mission.station != null)
        {
            Vector2 point = ToRadar(ship, mission.station.transform.position, center, scale, radius, out bool clamped);
            Color color = clamped ? UiTheme.Alpha(UiTheme.Amber, 0.35f) : UiTheme.Amber;
            UiAtlas.Fill(new Rect(point.x - 3f, point.y - 3f, 6f, 6f), color);
        }

        if (squad != null)
        {
            for (int i = 0; i < squad.WingmanCount; i++)
            {
                var wing = squad.GetWingman(i);
                if (wing == null || !wing.HasShip || !wing.IsAlive) continue;

                Vector2 point = ToRadar(ship, wing.transform.position, center, scale, radius, out bool clamped);
                UiAtlas.Dot(point, 4f, clamped ? UiTheme.Alpha(UiTheme.Cyan, 0.35f) : UiTheme.Cyan);
            }

            if (squad.priorityTarget != null && squad.priorityTarget.IsAlive)
            {
                Vector2 point = ToRadar(ship, squad.priorityTarget.transform.position, center, scale, radius, out _);
                UiAtlas.Frame(new Rect(point.x - 5f, point.y - 5f, 10f, 10f), UiTheme.Amber, 1.5f);
            }
        }

        // 行星：范围内画球，范围外只在外圈留方位刻度（完整星图按 M）
        planetProbeTimer -= Time.unscaledDeltaTime;
        if (planetProbeTimer <= 0f)
        {
            planetProbeTimer = 2f;
            ProbePlanets();
        }

        for (int i = 0; i < planetPositions.Count; i++)
        {
            Vector2 offset = new Vector2(
                planetPositions[i].x - ship.position.x,
                -(planetPositions[i].z - ship.position.z));
            float distance = offset.magnitude;
            if (distance < 1f) continue;

            Color color = planetColors[i];
            Vector2 direction = offset / distance;

            if (distance <= RadarRange)
            {
                Vector2 p = center + offset * scale;
                TacticalMap.DrawSphere(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), color);
            }
            else
            {
                UiAtlas.Fill(new Rect(center.x + direction.x * radius - 2f,
                    center.y + direction.y * radius - 2f, 4f, 4f), UiTheme.Alpha(color, 0.95f));
                UiAtlas.Fill(new Rect(center.x + direction.x * (radius - 7f) - 1f,
                    center.y + direction.y * (radius - 7f) - 1f, 2f, 2f), UiTheme.Alpha(color, 0.45f));
            }
        }

        GUI.Label(new Rect(center.x - 10f, center.y - 11f, 20f, 20f), radarIcon, hudTinyCenter);
    }

    Vector2 ToRadar(Transform origin, Vector3 world, Vector2 center, float scale, float radius, out bool clamped)
    {
        // 北向固定俯视：世界 +X 朝右、+Z 朝上，与全屏星图同一套方位，避免舰体姿态带着雷达转
        Vector2 offset = new Vector2(world.x - origin.position.x, -(world.z - origin.position.z)) * scale;
        float length = offset.magnitude;

        clamped = length > radius;
        if (clamped) offset *= radius / Mathf.Max(length, 0.001f);
        return center + offset;
    }

    void ProbePlanets()
    {
        planetPositions.Clear();
        planetColors.Clear();

        foreach (var visual in FindObjectsOfType<PlanetVisual>())
        {
            var def = PlanetCatalog.Find(visual.planetId);
            if (def == null) continue;
            planetPositions.Add(visual.transform.position);
            planetColors.Add(TacticalMap.PlanetColor(def));
        }
    }

    // ---------- 屏幕标记 ----------

    void DrawTargetFrame(float scale)
    {
        if (nearestEnemy == null || cam == null) return;

        Vector3 projected = cam.WorldToScreenPoint(nearestEnemy.transform.position);
        if (projected.z <= 0f) return;

        float sx = projected.x / scale;
        float sy = (Screen.height - projected.y) / scale;
        const float half = 24f;

        UiAtlas.Bracket(new Rect(sx - half, sy - half, half * 2f, half * 2f), UiTheme.Amber, 1.5f, 9f);

        float health = nearestEnemy.maxHealth > 0f ? nearestEnemy.Health / nearestEnemy.maxHealth : 0f;
        var bar = new Rect(sx - 40f, sy + half + 8f, 80f, 4f);
        UiAtlas.Bar(bar, health, health > 0.35f ? UiTheme.Violet : UiTheme.Danger, UiTheme.Alpha(UiTheme.DeepSpace, 0.7f));

        var labelRect = new Rect(sx + half + 6f, sy - 28f, 96f, 40f);
        UiAtlas.Fill(labelRect, new Color(0.01f, 0.02f, 0.04f, 0.58f));
        GUI.Label(new Rect(labelRect.x + 6f, labelRect.y + 1f, labelRect.width, 18f), targetName, hudTiny);
        GUI.Label(new Rect(labelRect.x + 6f, labelRect.y + 20f, labelRect.width, 18f), rangeText, hudTiny);
    }

    void DrawStationMarker(float scale)
    {
        if (mission == null || mission.station == null || cam == null || ship == null) return;

        Vector3 projected = cam.WorldToScreenPoint(mission.station.transform.position);
        bool near = mission.DockPromptActive;

        if (projected.z > 0f)
        {
            float sx = projected.x / scale;
            float sy = (Screen.height - projected.y) / scale;

            UiAtlas.Bracket(new Rect(sx - 28f, sy - 28f, 56f, 56f),
                near ? UiTheme.Success : UiTheme.Cyan, 2f, 12f);

            var stationLabel = new Rect(sx - 46f, sy - 50f, 220f, 20f);
            UiAtlas.Fill(stationLabel, new Color(0.01f, 0.02f, 0.04f, 0.52f));
            GUI.Label(new Rect(stationLabel.x + 6f, stationLabel.y + 1f, stationLabel.width, 18f), stationText, hudTiny);
        }
        else if (mission.Current == MissionDirector.State.ToStation)
        {
            GUI.Label(new Rect(Screen.width * 0.5f / scale - 180f, Screen.height / scale - 150f, 360f, 20f),
                stationBehindText, hudTinyCenter);
        }
    }

    void DrawWingmanMarkers(float scale)
    {
        if (squad == null || cam == null) return;

        for (int i = 0; i < squad.WingmanCount; i++)
        {
            var wing = squad.GetWingman(i);
            if (wing == null || !wing.HasShip) continue;

            if (!wing.IsAlive)
            {
                Vector3 gap = cam.WorldToScreenPoint(squad.GetSlotWorld(i));
                if (gap.z <= 0f) continue;

                float gx = gap.x / scale;
                float gy = (Screen.height - gap.y) / scale;
                UiAtlas.Bracket(new Rect(gx - 16f, gy - 16f, 32f, 32f), UiTheme.Danger, 1.5f, 8f);
                GUI.Label(new Rect(gx + 22f, gy - 9f, 180f, 18f), wingGapText[i], hudTiny);
                continue;
            }

            Vector3 projected = cam.WorldToScreenPoint(wing.transform.position);
            if (projected.z <= 0f) continue;

            float sx = projected.x / scale;
            float sy = (Screen.height - projected.y) / scale;
            var bar = new Rect(sx - 16f, sy + 20f, 32f, 4f);

            UiAtlas.Bar(bar, wing.HealthRatio,
                wing.HealthRatio > 0.5f ? UiTheme.Success : UiTheme.Amber,
                UiTheme.Alpha(UiTheme.DeepSpace, 0.6f));
        }
    }

    // ---------- 准星与跃迁 ----------

    void DrawCrosshair(float vw, float vh)
    {
        float cx = vw * 0.5f;
        float cy = vh * 0.5f;
        Color color = UiTheme.Alpha(UiTheme.Cyan, 0.85f);

        UiAtlas.Fill(new Rect(cx - 16f, cy - 1f, 11f, 2f), color);
        UiAtlas.Fill(new Rect(cx + 5f, cy - 1f, 11f, 2f), color);
        UiAtlas.Fill(new Rect(cx - 1f, cy - 16f, 2f, 11f), color);
        UiAtlas.Fill(new Rect(cx - 1f, cy + 5f, 2f, 11f), color);
        UiAtlas.Fill(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), UiTheme.Alpha(UiTheme.TextPrimary, 0.9f));
    }

    void DrawJumpOverlay(float vw, float vh)
    {
        if (mission == null) return;

        float flash = mission.JumpFlash;
        if (flash <= 0f) return;

        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), new Color(0.78f, 0.92f, 1f, flash * 0.92f));
        GUI.Label(new Rect(vw * 0.5f - 200f, vh * 0.5f - 20f, 400f, 40f), "跃 迁 中…", hudJump);
    }

    // ---------- 提示与样式 ----------

    void DrawHints(float x, float y, float width)
    {
        UiAtlas.Fill(new Rect(x - 10f, y - 6f, width + 20f, 48f), new Color(0.01f, 0.02f, 0.04f, 0.42f));
        UiAtlas.Fill(new Rect(x - 10f, y - 6f, 2f, 48f), UiTheme.Alpha(UiTheme.Cyan, 0.55f));
        GUI.Label(new Rect(x + 2f, y, width, 18f), hintLine1, hudTiny);
        GUI.Label(new Rect(x + 2f, y + 19f, width, 18f), hintLine2, hudTiny);
    }

    void BuildHintText()
    {
        hintLine1 =
            $"{InputBindings.KeyName(GameAction.ThrottleUp)}/{InputBindings.KeyName(GameAction.ThrottleDown)} 油门   " +
            $"鼠标 转向   {InputBindings.KeyName(GameAction.Boost)} 加速   {InputBindings.KeyName(GameAction.Brake)} 刹车   " +
            $"左键 / {InputBindings.KeyName(GameAction.FireOrDock)} 开火 · 停靠";
        hintLine2 =
            $"{InputBindings.KeyName(GameAction.FormationWedge)}/{InputBindings.KeyName(GameAction.FormationLineAbreast)}/{InputBindings.KeyName(GameAction.FormationLineAstern)} 队形   " +
            $"{InputBindings.KeyName(GameAction.Attack)} 攻击   {InputBindings.KeyName(GameAction.Follow)} 跟随   " +
            $"{InputBindings.KeyName(GameAction.CycleTarget)} 目标   {InputBindings.KeyName(GameAction.OpenDraw)} 抽奖   " +
            $"{InputBindings.KeyName(GameAction.OpenLoadout)} 编成   {InputBindings.KeyName(GameAction.OpenPlanetLog)} 档案   " +
            $"{InputBindings.KeyName(GameAction.OpenStarMap)} 星图   {InputBindings.KeyName(GameAction.OpenContracts)} 合同   " +
            $"{InputBindings.KeyName(GameAction.OpenIndex)} 索引   Esc 菜单";
    }

    void EnsureStyles()
    {
        if (hudTiny != null) return;

        hudTiny = new GUIStyle(GUI.skin.label)
        {
            fontSize = UiTheme.FontTiny,
            richText = true,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.TextMuted }
        };
        hudTinyRight = new GUIStyle(hudTiny) { alignment = TextAnchor.MiddleRight };
        hudTinyCenter = new GUIStyle(hudTiny) { alignment = TextAnchor.MiddleCenter };
        hudBody = new GUIStyle(hudTiny)
        {
            fontSize = UiTheme.FontSmall,
            normal = { textColor = UiTheme.TextPrimary }
        };
        hudSmall = new GUIStyle(hudBody) { normal = { textColor = UiTheme.TextSecondary } };
        hudShip = new GUIStyle(hudBody)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            normal = { textColor = UiTheme.TextPrimary }
        };
        hudObjective = new GUIStyle(hudBody)
        {
            fontSize = UiTheme.FontSmall,
            wordWrap = true,
            normal = { textColor = UiTheme.Amber }
        };
        hudJump = new GUIStyle(hudTinyCenter)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.04f, 0.10f, 0.15f) }
        };
    }
}
