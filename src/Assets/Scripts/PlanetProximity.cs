using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 行星接近判定与扫描（M2）：
/// - 按相机到行星中心距离 / 半径分四档：远域、接近、近轨、环绕；
/// - 近轨以内可以长按扫描键建档，首次建档给一次碎片奖励；
/// - 左下角常驻一块「最近天体」读数，靠近时提示该做什么。
/// 场景不需要额外挂脚本：AfterSceneLoad 时自建一个常驻对象。
/// </summary>
public class PlanetProximity : MonoBehaviour
{
    public static PlanetProximity Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PlanetProximity");
        go.AddComponent<PlanetProximity>();
    }

    // 档位阈值（相对行星半径）
    public const float OrbitFactor = 2.2f;
    public const float NearFactor = 5f;
    public const float ApproachFactor = 10f;
    /// <summary>可以开始扫描的最大距离（相对半径）。</summary>
    public const float ScanFactor = 4f;

    public const int TierFar = 0;
    public const int TierApproach = 1;
    public const int TierNear = 2;
    public const int TierOrbit = 3;

    public PlanetVisual Nearest { get; private set; }
    public PlanetDefinition NearestDef { get; private set; }
    public float Distance { get; private set; } = float.MaxValue;
    public float RadiusFactor { get; private set; } = 999f;
    public int Tier { get; private set; } = TierFar;

    /// <summary>当前扫描进度 0~1；未在扫描时为 0。</summary>
    public float ScanProgress { get; private set; }
    public bool IsScanning => ScanProgress > 0.001f;

    /// <summary>扫描耗时（秒），比读条更短，保证高速掠过也能扫完。</summary>
    public float scanSeconds = 1.8f;

    List<PlanetVisual> planets = new List<PlanetVisual>();
    float refreshTimer;
    Camera cam;
    int lastTier = TierFar;
    string lastPlanetId = "";
    float scanDecay = 2.4f;

    GUIStyle titleStyle;
    GUIStyle lineStyle;
    GUIStyle tinyStyle;
    GUIStyle tierStyle;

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
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        refreshTimer -= Time.deltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 2f;
            RefreshPlanets();
        }

        Evaluate();

        bool blocked = IsOverlayOpen();

        if (!blocked && Tier >= TierNear && NearestDef != null && GameInput.ActionDown(GameAction.DeployColony))
        {
            TryColonyAction();
        }

        if (!blocked && Tier >= TierNear && InputBindings.Get(GameAction.ScanPlanet))
        {
            ScanProgress += Time.deltaTime / Mathf.Max(0.2f, scanSeconds);
            if (ScanProgress >= 1f)
            {
                ScanProgress = 1f;
                CompleteScan();
            }
        }
        else
        {
            ScanProgress = Mathf.Max(0f, ScanProgress - Time.deltaTime * scanDecay);
        }
    }

    void RefreshPlanets()
    {
        planets.Clear();
        // 远处行星根节点会被 WorldStreamer 关掉，这里必须带未激活对象，
        // 否则「最近天体」在远域永远是空的
        foreach (var visual in Resources.FindObjectsOfTypeAll<PlanetVisual>())
        {
            if (visual == null || !visual.gameObject.scene.IsValid()) continue;
            if (visual.planetId == null || visual.planetId.Length == 0) continue;
            planets.Add(visual);
        }
    }

    void Evaluate()
    {
        PlanetVisual best = null;
        float bestDistance = float.MaxValue;

        Vector3 camPos = cam.transform.position;
        foreach (var planet in planets)
        {
            if (planet == null) continue;
            float d = Vector3.Distance(camPos, planet.transform.position) - planet.Radius;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = planet;
            }
        }

        if (best == null)
        {
            Nearest = null;
            NearestDef = null;
            Tier = TierFar;
            return;
        }

        Nearest = best;
        NearestDef = PlanetCatalog.Find(best.planetId);
        Distance = Mathf.Max(0f, bestDistance);
        RadiusFactor = Distance / Mathf.Max(1f, best.Radius);
        Tier = RadiusFactor <= OrbitFactor ? TierOrbit
            : RadiusFactor <= NearFactor ? TierNear
            : RadiusFactor <= ApproachFactor ? TierApproach
            : TierFar;

        if (!string.IsNullOrEmpty(best.planetId) && (best.planetId != lastPlanetId || Tier != lastTier))
        {
            AnnounceTierChange(best, lastPlanetId, lastTier);
            lastPlanetId = best.planetId;
            lastTier = Tier;
        }
    }

    void AnnounceTierChange(PlanetVisual planet, string previousId, int previousTier)
    {
        // 只对「靠近新天体」做提示，远离时保持安静
        if (Tier <= previousTier && planet.planetId == previousId) return;

        string name = NearestDef != null ? NearestDef.displayName : planet.planetId;
        switch (Tier)
        {
            case TierApproach:
                UiFeedback.Toast($"接近 {name} · {PlanetCatalog.KindLabel(NearestDef != null ? NearestDef.kind : "")}", UiTheme.TextSecondary, 2.4f);
                break;
            case TierNear:
                string hint = PlanetKnowledge.IsScanned(planet.planetId)
                    ? $"进入 {name} 近轨 · 档案已建立"
                    : $"进入 {name} 近轨 · 长按 {InputBindings.KeyName(GameAction.ScanPlanet)} 扫描建档";
                UiFeedback.Toast(hint, UiTheme.Cyan, 3f);
                break;
            case TierOrbit:
                UiFeedback.Toast($"{name} 环绕轨道 · 注意环带残骸", UiTheme.Cyan, 2.6f);
                break;
        }
    }

    void TryColonyAction()
    {
        if (NearestDef == null) return;

        string name = NearestDef.displayName;
        if (!PlanetKnowledge.IsScanned(NearestDef.id))
        {
            UiFeedback.Toast($"{name} 还没建档 · 先长按 {InputBindings.KeyName(GameAction.ScanPlanet)} 扫描", UiTheme.Amber, 2.6f);
            return;
        }

        var colony = ColonyService.Get(NearestDef.id);
        if (colony == null)
        {
            string error = ColonyService.Deploy(NearestDef);
            if (error.Length > 0)
            {
                UiFeedback.Error(error);
                return;
            }
            UiFeedback.Confirm($"{name} 殖民舱已部署 · 每周期 +{ColonyService.OutputForLevel(1)} 合金");
            return;
        }

        if (colony.level < ColonyService.MaxLevel)
        {
            string error = ColonyService.Upgrade(NearestDef.id);
            if (error.Length > 0)
            {
                UiFeedback.Error(error);
                return;
            }
            UiFeedback.Confirm($"{name} 轨道站已建成 · 殖民地 Lv{ColonyService.MaxLevel} · 每周期 +{ColonyService.OutputForLevel(ColonyService.MaxLevel)} 合金");
            return;
        }

        UiFeedback.Toast($"{name} 殖民地已达最高等级（殖民舱 + 轨道站）", UiTheme.TextSecondary, 2.4f);
    }

    /// <summary>验收/截图用：按当前状态自动投放或升级一次殖民地。</summary>
    public bool DeployNow()
    {
        if (NearestDef == null) return false;
        if (!PlanetKnowledge.IsScanned(NearestDef.id)) return false;

        var colony = ColonyService.Get(NearestDef.id);
        string error = colony == null
            ? ColonyService.Deploy(NearestDef)
            : (colony.level < ColonyService.MaxLevel ? ColonyService.Upgrade(NearestDef.id) : "已经是最高等级");
        return error.Length == 0;
    }

    void CompleteScan()    {
        if (Nearest == null) return;

        string id = Nearest.planetId;
        bool first = PlanetKnowledge.MarkScanned(id);
        string name = NearestDef != null ? NearestDef.displayName : id;

        if (first)
        {
            int reward = 3;
            if (Progression.Instance != null && PlanetKnowledge.TryClaimReward(id))
            {
                Progression.Instance.AddFragments(reward);
                UiFeedback.Toast($"{name} 建档完成 · +{reward} 碎片", UiTheme.Success, 3.2f);
            }
            else
            {
                UiFeedback.Toast($"{name} 建档完成", UiTheme.Success, 3f);
            }
            Debug.Log($"[PlanetProximity] 扫描完成 {id}");
        }

        ScanProgress = 0f;
    }

    /// <summary>验收/截图用：直接在射程内判定一次扫描成功（不依赖真实按键）。</summary>
    public bool ScanNow()
    {
        if (Nearest == null || Tier < TierNear) return false;
        ScanProgress = 1f;
        CompleteScan();
        return true;
    }

    public static string TierLabel(int tier)
    {
        switch (tier)
        {
            case TierOrbit: return "环绕轨道";
            case TierNear: return "近轨";
            case TierApproach: return "接近中";
            default: return "远域";
        }
    }

    bool IsOverlayOpen()
    {
        if (BootScreen.IsOpen || PauseMenu.IsOpen) return true;
        if (Progression.Instance != null && (Progression.Instance.LoadoutOpen || Progression.Instance.DrawOpen)) return true;
        if (RefitScreen.IsOpen || StationBuildScreen.IsOpen || ShipViewerScreen.IsOpen) return true;
        if (PlanetLogScreen.IsOpen) return true;
        if (StarMapScreen.IsOpen) return true;
        return false;
    }

    // ---------------- HUD ----------------

    void OnGUI()
    {
        if (Nearest == null || IsOverlayOpen()) return;

        UiFont.ApplySkin();
        EnsureStyles();

        float scale = UiTheme.Scale;
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        const float width = 372f;
        const float height = 88f;
        // 落在底部操作提示条上方（提示条在 vh - Pad - 42）
        float x = UiTheme.Pad;
        float y = vh - UiTheme.Pad - 42f - height - 10f;

        var rect = new Rect(x, y, width, height);
        UiAtlas.Fill(rect, new Color(0.012f, 0.028f, 0.050f, 0.90f));
        UiAtlas.Frame(rect, UiTheme.Alpha(UiTheme.BorderSoft, 0.9f), 1f);
        UiAtlas.Fill(new Rect(rect.x, rect.y, 3f, rect.height), UiTheme.Alpha(PlanetCatalog.KindColor(NearestDef != null ? NearestDef.kind : ""), 0.95f));

        string name = NearestDef != null ? NearestDef.displayName : Nearest.planetId;
        string kind = PlanetCatalog.KindLabel(NearestDef != null ? NearestDef.kind : "");
        string dist = Distance < 1000f ? $"{Distance:F0} m" : $"{Distance / 1000f:F1} km";

        var headRect = new Rect(rect.x + 14f, rect.y + 7f, rect.width - 28f, 22f);
        GUI.Label(headRect, $"<color={UiTheme.HexCyan}>{name}</color>  <color={UiTheme.HexSecondary}>{kind}</color>", titleStyle);

        var tierRect = new Rect(rect.x + 14f, rect.y + 7f, rect.width - 28f, 22f);
        GUI.Label(tierRect, $"<color={UiTheme.HexMuted}>{TierLabel(Tier)} · {dist}</color>", tierStyle);

        ColonyRecord colony = ColonyService.Get(Nearest.planetId);
        string third;
        if (IsScanning)
        {
            third = $"<color={UiTheme.HexCyan}>扫描中 {Mathf.RoundToInt(ScanProgress * 100f)}%</color>";
        }
        else if (PlanetKnowledge.IsScanned(Nearest.planetId))
        {
            string colonyTag = colony != null
                ? (colony.level >= ColonyService.MaxLevel
                    ? $"<color={UiTheme.HexSuccess}>轨道站 Lv {colony.level}</color>"
                    : $"<color={UiTheme.HexSuccess}>殖民舱 Lv {colony.level}</color>")
                : $"<color={UiTheme.HexMuted}>未部署殖民舱</color>";
            third = $"{colonyTag}  <color={UiTheme.HexMuted}>{PlanetCatalog.ResourceLine(NearestDef)}</color>";
        }
        else if (Tier >= TierNear)
        {
            third = $"<color={UiTheme.HexAmber}>长按 {InputBindings.KeyName(GameAction.ScanPlanet)} 扫描建档</color>";
        }
        else
        {
            third = $"<color={UiTheme.HexMuted}>{PlanetCatalog.ResourceLine(NearestDef)}</color>";
        }
        GUI.Label(new Rect(rect.x + 14f, rect.y + 31f, rect.width - 28f, 20f), third, lineStyle);

        // 底部一行：扫描进度条，或扫描/档案/殖民快捷键提示
        var barRect = new Rect(rect.x + 14f, rect.y + 58f, rect.width - 28f, 6f);
        UiAtlas.Fill(barRect, new Color(0.05f, 0.09f, 0.14f, 0.95f));
        if (IsScanning)
        {
            UiAtlas.Fill(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(ScanProgress), barRect.height),
                UiTheme.Alpha(UiTheme.Cyan, 0.95f));
        }

        string actionHint;
        if (!PlanetKnowledge.IsScanned(Nearest.planetId))
        {
            actionHint = $"{InputBindings.KeyName(GameAction.ScanPlanet)} 扫描";
        }
        else if (colony == null)
        {
            actionHint = $"{InputBindings.KeyName(GameAction.DeployColony)} 投放殖民舱（{ColonyService.DeployCostAlloy} 合金）";
        }
        else if (colony.level < ColonyService.MaxLevel)
        {
            actionHint = $"{InputBindings.KeyName(GameAction.DeployColony)} 升级轨道站（{ColonyService.UpgradeCostAlloy} 合金）";
        }
        else
        {
            actionHint = $"殖民地满级 · 每周期 +{ColonyService.OutputForLevel(colony.level)} 合金";
        }
        string footer = $"<color={UiTheme.HexMuted}>{actionHint} · {InputBindings.KeyName(GameAction.OpenPlanetLog)} 档案</color>";
        GUI.Label(new Rect(rect.x + 14f, rect.y + 66f, rect.width - 28f, 16f), footer, tinyStyle);

        GUI.matrix = old;
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;

        tinyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = UiTheme.FontTiny,
            richText = true,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.TextMuted }
        };
        lineStyle = new GUIStyle(tinyStyle) { fontSize = UiTheme.FontSmall };
        titleStyle = new GUIStyle(tinyStyle) { fontSize = UiTheme.FontBody, fontStyle = FontStyle.Bold };
        tierStyle = new GUIStyle(tinyStyle) { alignment = TextAnchor.MiddleRight };
    }
}
