using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 空间站设施：维护设施等级、按外环槽位生成三级灰盒外观，并提供舰船建造厂/合金加工厂等解锁查询。
/// 等级与已建状态随存档保存，读档时按记录重建外形与站体属性。
/// </summary>
[DefaultExecutionOrder(50)]
public class StationFacilities : MonoBehaviour
{
    /// <summary>设施在列表中的固定顺序（也是建造界面的顺序）。</summary>
    public static readonly string[] Order = { "platform", "refinery", "shipyard", "weapon", "shield" };

    /// <summary>每种设施的最高等级。</summary>
    public const int MaxLevel = 3;

    /// <summary>外环建造槽位数量（模块当前挂在其中 4 个槽位上）。</summary>
    public const int SlotCount = 8;

    /// <summary>模块中心到空间站中心的距离。</summary>
    const float ModuleRadius = 300f;

    /// <summary>平台甲板上表面高度（空间站本地坐标），停放的战舰底部贴在这里。</summary>
    const float PlatformDeckTop = -46f;
    /// <summary>停放舰队所在的一排位置。</summary>
    const float DisplayRowZ = 150f;
    const float DisplaySpacing = 72f;
    /// <summary>平台上展示的舰船长度（米），比实战尺寸放大以便观察。</summary>
    const float DisplayLength = 44f;
    const float PadDiameter = 50f;

    public string stationId = "Station_Home";
    public bool isHome;
    public Transform visualRoot;
    public Material hullMaterial;
    public Material armorMaterial;
    public Material glowMaterial;
    /// <summary>深色构件（管线、支架、塔身），缺省退回装甲。</summary>
    public Material darkMaterial;
    /// <summary>太阳能板 / 深蓝面板。</summary>
    public Material panelMaterial;
    /// <summary>暖橙警示与信标。</summary>
    public Material warmMaterial;
    public StationHealth health;
    public GameObject projectilePrefab;

    StationFacilityKit.Palette Kit
    {
        get
        {
            return new StationFacilityKit.Palette
            {
                hull = hullMaterial,
                armor = armorMaterial,
                dark = darkMaterial,
                panel = panelMaterial,
                glow = glowMaterial,
                warm = warmMaterial
            };
        }
    }

    static StationFacilities home;

    /// <summary>主空间站（舰船建造厂门禁与建造界面默认目标）。</summary>
    public static StationFacilities Home => home;

    readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    readonly List<GameObject> parts = new List<GameObject>();

    StationModuleState[] states = new StationModuleState[0];
    Transform modulesRoot;
    Transform platformDisplayRoot;
    int displaySignature = int.MinValue;
    float nextDisplayCheck;
    SpaceStation station;
    float nextShot;

    public bool HasShipyard => IsBuilt("shipyard");
    public bool HasRefinery => IsBuilt("refinery");
    public bool HasWeapon => IsBuilt("weapon");
    public int BuiltCount => levels.Count;
    public StationModuleState[] States => states;

    void Awake()
    {
        if (isHome) home = this;
        if (health == null) health = GetComponent<StationHealth>();
        station = GetComponent<SpaceStation>();
        EnsureModulesRoot();
    }

    void OnDestroy()
    {
        if (home == this) home = null;
    }

    void Update()
    {
        // 平台建成后把出战舰队摆到甲板上，编成变化时自动刷新
        TickPlatformDisplay();

        if (!HasWeapon || projectilePrefab == null) return;
        if (Time.time < nextShot) return;

        float damage = 0f;
        float range = 0f;
        float interval = float.MaxValue;

        foreach (var pair in levels)
        {
            var record = FindRecord(pair.Key);
            if (record == null || record.weaponDamage <= 0f) continue;

            damage += WeaponDamage(record, pair.Value);
            range = Mathf.Max(range, WeaponRange(record, pair.Value));
            interval = Mathf.Min(interval, WeaponInterval(record, pair.Value));
        }

        if (damage <= 0f || range <= 0f) return;

        var target = TargetDrone.FindNearest(transform.position, range);
        if (target == null) return;

        nextShot = Time.time + Mathf.Max(0.25f, interval);

        Vector3 origin = transform.position;
        if (station != null)
        {
            Vector3 outward = target.transform.position - transform.position;
            outward.y = 0f;
            // 从站体上方、外环之外的炮位出射，避免弹丸一出膛就撞到设施或支撑臂
            origin += (outward.sqrMagnitude > 0.001f ? outward.normalized : transform.forward) * (station.WorldRadius + 60f);
            origin += Vector3.up * 30f;
        }

        Vector3 direction = (target.transform.position - origin).normalized;
        var projectile = ProjectilePool.Spawn(projectilePrefab, origin, Quaternion.LookRotation(direction));
        if (projectile != null) projectile.Initialize(direction, 520f, damage, 5f, false);
    }

    // ---------- 等级与数值 ----------

    public static float ValueScale(int level)
    {
        if (level >= 3) return 2.2f;
        return level == 2 ? 1.6f : 1f;
    }

    public static float RangeScale(int level)
    {
        if (level >= 3) return 1.2f;
        return level == 2 ? 1.1f : 1f;
    }

    public static float IntervalScale(int level)
    {
        if (level >= 3) return 0.8f;
        return level == 2 ? 0.9f : 1f;
    }

    public static int OutputAlloy(StationModuleRecord record, int level)
    {
        if (record == null) return 0;
        return Mathf.RoundToInt(Mathf.Max(0, record.outputAlloy) * ValueScale(level));
    }

    public static float HullBonus(StationModuleRecord record, int level)
    {
        if (record == null) return 0f;
        return Mathf.Max(0f, record.hullBonus) * ValueScale(level);
    }

    public static float ShieldBonus(StationModuleRecord record, int level)
    {
        if (record == null) return 0f;
        return Mathf.Max(0f, record.shieldBonus) * ValueScale(level);
    }

    public static float WeaponDamage(StationModuleRecord record, int level)
    {
        if (record == null) return 0f;
        return Mathf.Max(0f, record.weaponDamage) * ValueScale(level);
    }

    public static float WeaponRange(StationModuleRecord record, int level)
    {
        if (record == null) return 0f;
        return Mathf.Max(0f, record.weaponRange) * RangeScale(level);
    }

    public static float WeaponInterval(StationModuleRecord record, int level)
    {
        if (record == null) return 1f;
        return Mathf.Max(0.2f, record.weaponInterval) * IntervalScale(level);
    }

    /// <summary>从 level 升到 targetLevel 的消耗（以基础造价为基准递增）。</summary>
    public static ResourceCost UpgradeCost(StationModuleRecord record, int targetLevel)
    {
        if (record == null) return new ResourceCost(0, 0);

        targetLevel = Mathf.Clamp(targetLevel, 2, MaxLevel);
        int fragments = Mathf.CeilToInt(record.fragmentCost * (targetLevel == 2 ? 1.5f : 2f));
        int alloy = record.alloyCost + (targetLevel == 2 ? 20 : 40);
        return new ResourceCost(fragments, alloy);
    }

    // ---------- 查询与操作 ----------

    public static StationModuleRecord FindRecord(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        GameData.EnsureLoaded();
        foreach (var record in GameData.StationModules)
        {
            if (record.id == id) return record;
        }
        return null;
    }

    public bool IsBuilt(string id)
    {
        return !string.IsNullOrEmpty(id) && levels.ContainsKey(id);
    }

    public int LevelOf(string id)
    {
        return !string.IsNullOrEmpty(id) && levels.TryGetValue(id, out int level) ? level : 0;
    }

    public bool CanBuild(StationModuleRecord record)
    {
        if (record == null || IsBuilt(record.id)) return false;

        if (record.requires != null)
        {
            foreach (var requirement in record.requires)
            {
                if (!IsBuilt(requirement)) return false;
            }
        }
        return true;
    }

    /// <summary>立即建成 Lv.1（费用由建造界面扣除）。</summary>
    public bool Build(string id)
    {
        var record = FindRecord(id);
        if (!CanBuild(record)) return false;

        levels[id] = 1;
        RefreshStates();
        Rebuild();
        StoryDirector.Build();
        return true;
    }

    /// <summary>升一级（费用由建造界面扣除）。</summary>
    public bool Upgrade(string id, out int newLevel)
    {
        newLevel = LevelOf(id);
        if (newLevel <= 0 || newLevel >= MaxLevel) return false;

        newLevel++;
        levels[id] = newLevel;
        RefreshStates();
        Rebuild();
        return true;
    }

    public void Restore(StationModuleState[] all)
    {
        levels.Clear();

        if (all != null)
        {
            foreach (var state in all)
            {
                if (state == null || string.IsNullOrEmpty(state.moduleId)) continue;
                if (!string.IsNullOrEmpty(state.stationId) && state.stationId != stationId) continue;
                if (FindRecord(state.moduleId) == null || levels.ContainsKey(state.moduleId)) continue;

                levels[state.moduleId] = Mathf.Clamp(state.level <= 0 ? 1 : state.level, 1, MaxLevel);
            }
        }

        RefreshStates();
        Rebuild();
    }

    void RefreshStates()
    {
        var list = new List<StationModuleState>(levels.Count);
        foreach (var pair in levels)
        {
            list.Add(new StationModuleState { stationId = stationId, moduleId = pair.Key, level = pair.Value });
        }
        states = list.ToArray();
    }

    void EnsureModulesRoot()
    {
        Transform parent = visualRoot;
        if (parent == null)
        {
            parent = transform.Find("Visual");
            if (parent == null) parent = transform;
        }

        var existing = parent.Find("Modules");
        if (existing == null)
        {
            var root = new GameObject("Modules");
            root.transform.SetParent(parent, false);
            existing = root.transform;
        }

        modulesRoot = existing;
    }

    void Rebuild()
    {
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            if (parts[i] != null) Destroy(parts[i]);
        }
        parts.Clear();

        EnsureModulesRoot();

        foreach (var id in Order)
        {
            if (levels.ContainsKey(id)) BuildVisual(id, levels[id]);
        }

        if (health != null)
        {
            float hull = 0f;
            float shield = 0f;

            foreach (var pair in levels)
            {
                var record = FindRecord(pair.Key);
                if (record == null) continue;

                hull += HullBonus(record, pair.Value);
                shield += ShieldBonus(record, pair.Value);
            }

            health.ApplyModules(hull, shield);
        }

        // 平台外观变化后，甲板上的停放舰队也要按新甲板重建
        displaySignature = int.MinValue;
        nextDisplayCheck = 0f;
    }

    // ---------- 外形 ----------

    void BuildVisual(string id, int level)
    {
        switch (id)
        {
            case "platform": BuildPlatform(level); break;
            case "refinery": BuildRefinery(NewAnchor(id), level); break;
            case "shipyard": BuildShipyard(NewAnchor(id), level); break;
            case "weapon": BuildWeaponPods(NewAnchor(id), level); break;
            case "shield": BuildShieldEmitters(NewAnchor(id), level); break;
        }
    }

    /// <summary>外环槽位角度：避开 -Z 方向的停泊口。</summary>
    static float SlotAngle(string id)
    {
        switch (id)
        {
            case "shipyard": return 60f;
            case "refinery": return 120f;
            case "weapon": return 240f;
            case "shield": return 300f;
            default: return 0f;
        }
    }

    Transform NewAnchor(string id)
    {
        var anchor = new GameObject(id + "_Module");
        anchor.transform.SetParent(modulesRoot, false);

        float angle = SlotAngle(id);
        anchor.transform.localPosition = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, ModuleRadius) + new Vector3(0f, 6f, 0f);
        anchor.transform.localRotation = Quaternion.Euler(0f, angle, 0f);

        parts.Add(anchor);
        return anchor.transform;
    }

    /// <summary>模块与空间站外环之间的连接支架（模块本地 +Z 朝外）。</summary>
    void BuildStrut(Transform anchor)
    {
        StationFacilityKit.BuildStrut(anchor, Kit);
    }

    void BuildPlatform(int level)
    {
        // 精细甲板：上表面固定在 PlatformDeckTop，停放舰队的泊位仍然沿用原来的常量
        StationFacilityKit.BuildPlatform(modulesRoot, level, Kit, parts);
    }

    void BuildRefinery(Transform anchor, int level)
    {
        StationFacilityKit.BuildStrut(anchor, Kit);
        StationFacilityKit.BuildRefinery(anchor, level, Kit);
    }

    void BuildShipyard(Transform anchor, int level)
    {
        StationFacilityKit.BuildStrut(anchor, Kit);
        StationFacilityKit.BuildShipyard(anchor, level, Kit);
    }

    void BuildWeaponPods(Transform anchor, int level)
    {
        StationFacilityKit.BuildStrut(anchor, Kit);
        StationFacilityKit.BuildWeaponPods(anchor, level, Kit);
    }

    void BuildShieldEmitters(Transform anchor, int level)
    {
        StationFacilityKit.BuildStrut(anchor, Kit);
        StationFacilityKit.BuildShieldEmitters(anchor, level, Kit);
    }

    // ---------- 平台停放舰队 ----------

    /// <summary>
    /// 平台建成后，把玩家出战编成里的战舰模型摆到甲板泊位上；
    /// 编成或平台等级变化时自动重建。
    /// </summary>
    void TickPlatformDisplay()
    {
        if (Time.unscaledTime < nextDisplayCheck) return;
        nextDisplayCheck = Time.unscaledTime + 0.4f;

        int level = LevelOf("platform");
        if (level <= 0)
        {
            if (platformDisplayRoot != null)
            {
                Destroy(platformDisplayRoot.gameObject);
                platformDisplayRoot = null;
            }
            displaySignature = int.MinValue;
            return;
        }

        var progression = Progression.Instance;
        if (progression == null || modulesRoot == null) return;

        int signature = level;
        foreach (int model in progression.lineup) signature = signature * 31 + (model + 1);

        if (signature == displaySignature && platformDisplayRoot != null) return;

        displaySignature = signature;
        RebuildPlatformDisplay(progression);
    }

    void RebuildPlatformDisplay(Progression progression)
    {
        if (platformDisplayRoot != null) Destroy(platformDisplayRoot.gameObject);

        var root = new GameObject("PlatformShips");
        root.transform.SetParent(modulesRoot, false);
        platformDisplayRoot = root.transform;

        // 编队扩到 11 个槽位后按可用跨度收窄间距，避免停机坪排到平台外
        float spanSpacing = Progression.SlotCount > 1
            ? Mathf.Min(DisplaySpacing, 560f / (Progression.SlotCount - 1))
            : DisplaySpacing;
        int slots = Mathf.Min(Progression.SlotCount, progression.lineup.Length);
        for (int slot = 0; slot < slots; slot++)
        {
            int model = progression.lineup[slot];
            if (model < 0 || model >= progression.pool.Count) continue;

            float x = (slot - (Progression.SlotCount - 1) * 0.5f) * spanSpacing;
            BuildLandingPad(platformDisplayRoot, x);

            var definition = progression.pool[model];
            var prefab = ShipVisuals.Catalog != null ? ShipVisuals.Catalog.Find(definition.id) : null;
            if (prefab == null) continue;

            var instance = Instantiate(prefab);
            instance.name = "Parked_" + definition.id;
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            var bounds = MeasureBounds(instance);
            float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (longest > 0.001f)
            {
                instance.transform.localScale = Vector3.one * (DisplayLength / longest);
                bounds = MeasureBounds(instance);
            }

            // 用偏航把模型转成统一的停放朝向，几何中心对齐到甲板挂点上方
            var yaw = Quaternion.Euler(0f, 180f, 0f);
            var holder = new GameObject($"ParkedSlot{slot}").transform;
            holder.SetParent(platformDisplayRoot, false);
            holder.localPosition = new Vector3(x, PlatformDeckTop + bounds.extents.y, DisplayRowZ);

            instance.transform.SetParent(holder, false);
            instance.transform.localRotation = yaw;
            instance.transform.localPosition = -(yaw * bounds.center);
        }
    }

    /// <summary>甲板泊位：圆形停机垫 + 四角引导灯。</summary>
    void BuildLandingPad(Transform root, float x)
    {
        Part(root, "LandingPad", PrimitiveType.Cylinder,
            new Vector3(x, PlatformDeckTop + 0.5f, DisplayRowZ),
            new Vector3(PadDiameter, 0.5f, PadDiameter), armorMaterial, Vector3.zero, false);

        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, PadDiameter * 0.42f);
            Part(root, "PadGuide", PrimitiveType.Cube,
                new Vector3(x, PlatformDeckTop + 0.9f, DisplayRowZ) + offset,
                new Vector3(6f, 0.6f, 2f), glowMaterial, new Vector3(0f, angle, 0f), false);
        }
    }

    static Bounds MeasureBounds(GameObject target)
    {
        var renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);

        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale,
        Material material, Vector3 localEuler, bool collide = true)
    {
        var part = FxMesh.CreatePrimitiveLike(type, name, collide);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.Euler(localEuler);
        part.transform.localScale = localScale;

        var meshRenderer = part.GetComponent<Renderer>();
        if (meshRenderer != null)
        {
            if (material != null) meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        if (parent == modulesRoot) parts.Add(part);
        return part;
    }
}
