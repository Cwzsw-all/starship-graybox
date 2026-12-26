using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 舰船资产管线：Blender/建模导出的资产在进入游戏前统一过一遍规则。
/// 约定：模型 SM_Ship_&lt;id&gt;（静态）/ SK_Ship_&lt;id&gt;（骨骼），预制体 PF_Ship_&lt;id&gt;，
/// 根节点缩放为 1（米制），必须有碰撞体（UCX_ 网格或 BoxCollider）、材质齐全、最长边 4~120 m。
/// 预算按舰种分级（Assets/Art/pipeline_budget.json）：面数、贴图尺寸、材质数；LOD 与挂点缺失先记警告。
/// 菜单：Starship Graybox/资产管线/*
/// </summary>
public static class AssetPipelineTools
{
    const string ShipRoot = "Assets/Art/Ships";
    const string BudgetPath = "Assets/Art/pipeline_budget.json";
    const string CatalogPath = "Assets/StreamingAssets/Data/asset_catalog.json";
    const string ResourcesCatalogPath = "Assets/Resources/ShipModelCatalog.asset";
    const string ReportPath = "Reports/asset_validation.json";
    const float MinSize = 4f;
    const float MaxSize = 120f;

    static readonly Regex FileRule = new Regex(@"^(PF|SM|SK)_Ship_([a-z0-9_]+)$");
    static readonly Regex PrefabRule = new Regex(@"^PF_Ship_([a-z0-9_]+)$");
    static readonly Regex LodChildRule = new Regex(@"_LOD([0-3])$", RegexOptions.IgnoreCase);
    static readonly string[] TextureProps =
    {
        "_MainTex", "_BaseMap", "_BumpMap", "_NormalMap",
        "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap"
    };
    static readonly float[] LodHeights = { 1f, 0.5f, 0.25f, 0.1f };

    [Serializable]
    public class Issue
    {
        public string rule;
        public string severity = "error";
        public string detail;
        public bool fixedNow;
    }

    [Serializable]
    public class Entry
    {
        public string path;
        public string id;
        public string kind;
        public bool valid;
        public int triangles;
        public float size;
        public List<Issue> issues = new List<Issue>();
    }

    [Serializable]
    public class Report
    {
        public string generatedAt;
        public int scanned;
        public int invalid;
        public List<Entry> entries = new List<Entry>();
    }

    [Serializable]
    public class CatalogEntry
    {
        public string id;
        public string prefab;
    }

    [Serializable]
    public class Catalog
    {
        public List<CatalogEntry> ships = new List<CatalogEntry>();
    }

    /// <summary>资产预算配置（Assets/Art/pipeline_budget.json），缺失时使用内置默认值。</summary>
    [Serializable]
    public class Budget
    {
        public int fighterTriangles = 40000;
        public int capitalTriangles = 120000;
        public int heroTriangles = 200000;
        public int textureSize = 2048;
        public int heroTextureSize = 4096;
        public int maxMaterials = 6;
        public int lodLevels = 4;
        public string[] capitalIds = new string[0];
        public string[] heroIds = new string[0];
    }

    [MenuItem("Starship Graybox/资产管线/校验舰船资产")]
    public static void ValidateMenu()
    {
        var report = Scan(false);
        WriteReport(report);
        Debug.Log($"[AssetPipeline] 校验完成：{report.scanned} 个资产，{report.invalid} 个不合规；报告：{ReportPath}");
    }

    [MenuItem("Starship Graybox/资产管线/校验并自动修复碰撞体")]
    public static void FixMenu()
    {
        var report = Scan(true);
        WriteReport(report);
        int fixedCount = 0;
        foreach (var entry in report.entries)
        {
            foreach (var issue in entry.issues)
            {
                if (issue.fixedNow) fixedCount++;
            }
        }
        Debug.Log($"[AssetPipeline] 校验并修复完成：{report.scanned} 个资产，自动修复 {fixedCount} 项，剩余 {report.invalid} 个不合规");
    }

    [MenuItem("Starship Graybox/资产管线/严格校验（含 LOD 与挂点）")]
    public static void ValidateStrictMenu()
    {
        var report = Scan(false, true);
        WriteReport(report);
        Debug.Log($"[AssetPipeline] 严格校验完成：{report.scanned} 个资产，{report.invalid} 个不合规（LOD/挂点警告按错误计）；报告：{ReportPath}");
    }

    [MenuItem("Starship Graybox/资产管线/生成默认预算配置")]
    public static void WriteDefaultBudgetMenu()
    {
        WriteDefaultBudget();
    }

    /// <summary>预算配置文件缺失时写入默认值；已存在则不覆盖。</summary>
    public static void WriteDefaultBudget()
    {
        if (File.Exists(BudgetPath))
        {
            Debug.LogWarning($"[AssetPipeline] 预算配置已存在，未覆盖：{BudgetPath}");
            return;
        }

        string full = Path.GetFullPath(BudgetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonUtility.ToJson(new Budget(), true));
        AssetDatabase.ImportAsset(BudgetPath);
        Debug.Log($"[AssetPipeline] 已生成默认预算配置：{BudgetPath}");
    }

    /// <summary>读取预算配置；文件缺失或损坏时回落到内置默认值。</summary>
    static Budget LoadBudget()
    {
        if (!File.Exists(BudgetPath)) return new Budget();
        try
        {
            var budget = JsonUtility.FromJson<Budget>(File.ReadAllText(BudgetPath));
            return budget ?? new Budget();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[AssetPipeline] 预算配置解析失败，使用默认值：{exception.Message}");
            return new Budget();
        }
    }

    [MenuItem("Starship Graybox/资产管线/生成舰船目录")]
    public static void BuildCatalogMenu()
    {
        int count = BuildCatalog(CatalogPath);
        int models = BuildModelCatalogAsset();
        Debug.Log($"[AssetPipeline] 舰船目录已生成：{CatalogPath}（{count} 艘合规战舰，运行时模型 {models} 艘）");
    }

    [MenuItem("Starship Graybox/资产管线/由全部模型生成舰船预制体")]
    public static void BuildAllPrefabsMenu()
    {
        int prefabs = BuildAllPrefabs();
        var report = Scan(false);
        WriteReport(report);
        int catalog = BuildCatalog(CatalogPath);
        int models = BuildModelCatalogAsset();
        Debug.Log($"[AssetPipeline] 批量生成完成：预制体 {prefabs} 个，目录 {catalog} 艘，运行时模型 {models} 艘，不合规 {report.invalid} 个");
    }

    /// <summary>批处理入口：全量生成预制体/目录/校验报告，有不合规资产时退出码为 1。</summary>
    public static void BatchBuildAll()
    {
        int prefabs = BuildAllPrefabs();
        var report = Scan(false);
        WriteReport(report);
        int catalog = BuildCatalog(CatalogPath);
        int models = BuildModelCatalogAsset();

        Debug.Log($"[AssetPipeline][Batch] 预制体 {prefabs} 个，目录条目 {catalog} 个，运行时模型 {models} 个，不合规 {report.invalid} 个");

        if (Application.isBatchMode) EditorApplication.Exit(report.invalid > 0 ? 1 : 0);
    }

    /// <summary>把 ShipRoot 下所有模型重新生成合规预制体（覆盖同名预制体）。</summary>
    public static int BuildAllPrefabs()
    {
        EnsureFolder(ShipRoot);
        AssetDatabase.Refresh();

        var models = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ShipRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) &&
                !path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)) continue;
            models.Add(path);
        }

        int built = 0;
        foreach (string path in models)
        {
            string id = ShipIdFrom(path);
            if (string.IsNullOrEmpty(id)) continue;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) continue;

            string target = $"{ShipRoot}/PF_Ship_{id}.prefab";

            var prefab = BuildShipInstance(model, id);
            PrefabUtility.SaveAsPrefabAsset(prefab, target);
            UnityEngine.Object.DestroyImmediate(prefab);
            built++;

            Debug.Log($"[AssetPipeline] 已生成舰船预制体：{target}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return built;
    }

    /// <summary>用指定材质生成单个舰船预制体（P3 真模型入库用，避免全量重建覆盖既有材质）。</summary>
    public static bool BuildPrefabWithMaterial(string modelPath, string id, Material mat)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            Debug.LogError($"[AssetPipeline] 找不到模型：{modelPath}");
            return false;
        }

        var prefab = BuildShipInstance(model, id);
        if (mat != null)
        {
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        string target = $"{ShipRoot}/PF_Ship_{id}.prefab";
        PrefabUtility.SaveAsPrefabAsset(prefab, target);
        UnityEngine.Object.DestroyImmediate(prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[AssetPipeline] 材质入库：{target} ← {mat?.name}");
        return true;
    }

    /// <summary>生成运行时资源目录（Resources/ShipModelCatalog.asset），只收录通过校验的预制体。</summary>
    public static int BuildModelCatalogAsset()
    {
        EnsureFolder("Assets/Resources");

        var asset = AssetDatabase.LoadAssetAtPath<ShipModelCatalog>(ResourcesCatalogPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ShipModelCatalog>();
            AssetDatabase.CreateAsset(asset, ResourcesCatalogPath);
        }

        asset.ships.Clear();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ShipRoot }))
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            var match = PrefabRule.Match(Path.GetFileNameWithoutExtension(assetPath));
            if (!match.Success) continue;

            var entry = Inspect(assetPath, false);
            if (entry == null || !entry.valid) continue;

            string id = match.Groups[1].Value;
            if (asset.ships.Exists(s => s.id == id)) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) continue;
            asset.ships.Add(new ShipModelEntry { id = id, prefab = prefab });
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset.ships.Count;
    }

    /// <summary>把 Project 中选中的模型转成合规预制体：统一命名、根缩放置 1、按包围盒补碰撞体。</summary>
    [MenuItem("Starship Graybox/资产管线/由选中模型生成舰船预制体")]
    public static void CreatePrefabFromSelection()
    {
        var model = Selection.activeObject as GameObject;
        if (model == null)
        {
            Debug.LogError("[AssetPipeline] 请先在 Project 窗口选中一个模型（fbx / obj）");
            return;
        }

        string sourcePath = AssetDatabase.GetAssetPath(model);
        if (!sourcePath.StartsWith(ShipRoot, StringComparison.Ordinal))
        {
            Debug.LogError($"[AssetPipeline] 模型需放在 {ShipRoot} 下，当前：{sourcePath}");
            return;
        }

        EnsureFolder(ShipRoot);

        string id = ShipIdFrom(sourcePath);
        string target = $"{ShipRoot}/PF_Ship_{id}.prefab";

        var prefab = BuildShipInstance(model, id);

        PrefabUtility.SaveAsPrefabAsset(prefab, target);
        UnityEngine.Object.DestroyImmediate(prefab);
        AssetDatabase.Refresh();

        Debug.Log($"[AssetPipeline] 已生成舰船预制体：{target}（id={id}）");
        BuildCatalog(CatalogPath);
    }

    /// <summary>
    /// 以独立根节点承载模型实例：枢轴、LODGroup 与碰撞体都挂在外层根上，
    /// 模型自身的旋转/层级保持导入原样，避免直接改动 FBX 实例的根变换。
    /// </summary>
    static GameObject BuildShipInstance(GameObject model, string id)
    {
        var root = new GameObject($"PF_Ship_{id}");
        var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        modelInstance.transform.SetParent(root.transform, false);

        PrepareInstance(root);
        return root;
    }

    /// <summary>扫描 ShipRoot 下所有模型与预制体，按规则生成报告；fix=true 时补碰撞体，strict=true 时警告也判为不合规。</summary>
    public static Report Scan(bool fix, bool strict = false)
    {
        EnsureFolder(ShipRoot);

        var report = new Report
        {
            generatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ShipRoot }))
        {
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ShipRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) &&
                !path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)) continue;
            paths.Add(path);
        }

        foreach (string path in paths)
        {
            var entry = Inspect(path, fix, strict);
            if (entry == null) continue;

            report.entries.Add(entry);
            if (!entry.valid) report.invalid++;
        }

        report.scanned = report.entries.Count;
        return report;
    }

    /// <summary>校验单个资产；返回 null 表示无法加载。strict 为真时 LOD/挂点警告也判为不合规。</summary>
    static Entry Inspect(string path, bool fix, bool strict = false)
    {
        bool isPrefab = path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (root == null) return null;

        var budget = LoadBudget();
        var entry = new Entry
        {
            path = path,
            kind = isPrefab ? "prefab" : "model"
        };

        string file = Path.GetFileNameWithoutExtension(path);
        var match = FileRule.Match(file);
        bool skinned = root.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        if (!match.Success)
        {
            entry.issues.Add(Error("命名",
                "应为 PF_Ship_<id>（预制体）、SM_Ship_<id>（静态模型）或 SK_Ship_<id>（骨骼模型），id 仅小写字母/数字/下划线"));
        }
        else
        {
            entry.id = match.Groups[2].Value;
            string prefix = file.Substring(0, 2).ToUpperInvariant();
            if (skinned && prefix == "SM")
            {
                entry.issues.Add(Error("命名", "包含骨骼网格，应命名为 SK_Ship_<id>"));
            }
            if (!skinned && prefix == "SK")
            {
                entry.issues.Add(Error("命名", "没有骨骼网格，不应使用 SK_Ship_<id>"));
            }
        }

        float scaleDelta = (root.transform.localScale - Vector3.one).magnitude;
        if (scaleDelta > 0.001f)
        {
            entry.issues.Add(Error("单位",
                $"根节点缩放应为 1（当前 {root.transform.localScale}），模型请按米制导出"));
        }

        var colliders = root.GetComponentsInChildren<Collider>(true);
        int ucxCount = 0;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase)) ucxCount++;
        }

        if (colliders.Length == 0 && isPrefab)
        {
            var issue = Error("碰撞体", ucxCount > 0
                ? $"{ucxCount} 个 UCX_ 网格尚未生成碰撞体"
                : "缺少 Collider，玩家炮火与停靠检测无法命中");
            if (fix && AddColliderToPrefab(root, path)) issue.fixedNow = true;
            entry.issues.Add(issue);
        }

        int triangles = 0;
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        bool missingMaterial = false;
        bool hasBounds = false;
        Bounds bounds = default;

        foreach (var renderer in renderers)
        {
            if (renderer.sharedMaterial == null) missingMaterial = true;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }

        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if (mesh != null) triangles += mesh.triangles.Length / 3;
        }
        foreach (var skinnedRenderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = skinnedRenderer.sharedMesh;
            if (mesh != null) triangles += mesh.triangles.Length / 3;
        }

        entry.triangles = triangles;
        entry.size = hasBounds ? Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) : 0f;

        if (missingMaterial)
        {
            entry.issues.Add(Error("材质", "存在未赋材质的 Renderer，导入后会显示默认材质"));
        }

        bool capital = IsCapital(entry.id, budget);
        bool hero = IsHero(entry.id, budget);
        int triangleBudget = hero ? budget.heroTriangles : capital ? budget.capitalTriangles : budget.fighterTriangles;
        if (triangles > triangleBudget)
        {
            string kindName = hero ? "主角舰" : capital ? "主力舰" : "战机";
            entry.issues.Add(Error("面数", $"三角面 {triangles}，超出{kindName}预算 {triangleBudget}"));
        }

        if (hasBounds && (entry.size < MinSize || entry.size > MaxSize))
        {
            entry.issues.Add(Error("尺寸",
                $"最长边 {entry.size:F1} m，应在 {MinSize}~{MaxSize} m（排查厘米/米单位）"));
        }

        // 枢轴、LODGroup 属于预制体级装配信息，模型文件本身不承载，仅在预制体上校验
        if (isPrefab && hasBounds)
        {
            float offset = root.transform.InverseTransformPoint(bounds.center).magnitude;
            float limit = entry.size * 0.05f;
            if (offset > limit)
            {
                entry.issues.Add(Warn("枢轴",
                    $"枢轴偏离包围盒中心 {offset:F2} m，超过最长边 5% 的偏差（{limit:F2} m）"));
            }
        }

        var materials = new HashSet<Material>();
        foreach (var renderer in renderers)
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material != null) materials.Add(material);
            }
        }

        if (materials.Count > budget.maxMaterials)
        {
            entry.issues.Add(Error("材质", $"材质数 {materials.Count}，超出预算 {budget.maxMaterials}"));
        }

        int textureLimit = hero ? budget.heroTextureSize : budget.textureSize;
        foreach (var material in materials)
        {
            foreach (string property in TextureProps)
            {
                if (!material.HasProperty(property)) continue;
                var texture = material.GetTexture(property);
                if (texture == null) continue;
                if (texture.width <= textureLimit && texture.height <= textureLimit) continue;
                entry.issues.Add(Error("贴图",
                    $"{material.name}.{property} 为 {texture.width}×{texture.height}，超出 {textureLimit} 上限"));
            }
        }

        var lodGroup = root.GetComponent<LODGroup>();
        int lodChildCount = 0;
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != root.transform && LodChildRule.IsMatch(child.name)) lodChildCount++;
        }

        if (isPrefab)
        {
            if (lodGroup == null)
            {
                entry.issues.Add(Warn("LOD", lodChildCount > 0
                    ? "存在 _LOD 子网格但未配置 LODGroup，运行时不会切换层级"
                    : $"缺少 LODGroup 与 _LOD0~_LOD{budget.lodLevels - 1} 子网格"));
            }
            else if (lodGroup.GetLODs().Length < budget.lodLevels)
            {
                entry.issues.Add(Warn("LOD", $"LOD 级数 {lodGroup.GetLODs().Length}，应为 {budget.lodLevels} 级"));
            }
        }

        bool hasEngineSocket = false;
        bool hasWeaponSocket = false;
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith("SOCK_Engine", StringComparison.OrdinalIgnoreCase)) hasEngineSocket = true;
            else if (child.name.StartsWith("SOCK_Weapon", StringComparison.OrdinalIgnoreCase)) hasWeaponSocket = true;
        }

        if (!hasEngineSocket)
        {
            entry.issues.Add(Warn("挂点", "缺少 SOCK_Engine_*（引擎喷口/尾焰挂点）"));
        }
        if (!hasWeaponSocket)
        {
            entry.issues.Add(Warn("挂点", "缺少 SOCK_Weapon_*（武器炮口挂点）"));
        }

        entry.valid = !entry.issues.Exists(i => i.severity == "error" || (strict && i.severity == "warn"));
        return entry;
    }

    static Issue Error(string rule, string detail)
    {
        return new Issue { rule = rule, severity = "error", detail = detail };
    }

    static Issue Warn(string rule, string detail)
    {
        return new Issue { rule = rule, severity = "warn", detail = detail };
    }

    static bool IsHero(string id, Budget budget)
    {
        return Contains(budget.heroIds, id);
    }

    static bool IsCapital(string id, Budget budget)
    {
        if (Contains(budget.capitalIds, id)) return true;
        string value = (id ?? "").ToLowerInvariant();
        return value.Contains("capital") || value.Contains("titan") || value.Contains("cruiser") ||
               value.Contains("battleship") || value.Contains("dreadnought");
    }

    static bool Contains(string[] values, string id)
    {
        if (values == null || string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < values.Length; i++)
        {
            if (string.Equals(values[i], id, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>统一处理导入实例：隐藏 UCX_ 渲染、对齐枢轴、补挂点、建立 LOD 链、补碰撞体。</summary>
    static void PrepareInstance(GameObject instance)
    {
        DisableUcxRenderers(instance);
        AlignPivot(instance);
        EnsureSockets(instance);
        BuildLodChain(instance);
        EnsureCollider(instance);
    }

    /// <summary>
    /// 缺少 SOCK_ 挂点时按包围盒自动生成：尾部两个引擎挂点、首部两个武器挂点。
    /// 模型自带挂点（Blender 导出的空物体）时保留原样，不重复生成。
    /// 约定舰船朝向 +Z，包围盒在 AlignPivot 后已与根原点对齐。
    /// </summary>
    static void EnsureSockets(GameObject root)
    {
        bool hasEngine = false;
        bool hasWeapon = false;
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith("SOCK_Engine", StringComparison.OrdinalIgnoreCase)) hasEngine = true;
            else if (child.name.StartsWith("SOCK_Weapon", StringComparison.OrdinalIgnoreCase)) hasWeapon = true;
        }

        if (hasEngine && hasWeapon) return;

        bool hasBounds = false;
        Bounds bounds = default;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            // 只统计视觉网格：碰撞（UCX_）与挂点（SOCK_）不参与包围盒
            if (renderer.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase) ||
                renderer.name.StartsWith("SOCK_", StringComparison.OrdinalIgnoreCase)) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds) return;

        Vector3 center = root.transform.InverseTransformPoint(bounds.center);
        Vector3 size = root.transform.InverseTransformVector(bounds.size);
        float halfZ = Mathf.Abs(size.z) * 0.5f;
        float offsetX = Mathf.Abs(size.x) * 0.28f;

        int created = 0;
        if (!hasEngine)
        {
            CreateSocket(root, "SOCK_Engine_01", center + new Vector3(-offsetX, 0f, -halfZ * 0.9f));
            CreateSocket(root, "SOCK_Engine_02", center + new Vector3(offsetX, 0f, -halfZ * 0.9f));
            created += 2;
        }
        if (!hasWeapon)
        {
            CreateSocket(root, "SOCK_Weapon_01", center + new Vector3(-offsetX, 0f, halfZ * 0.9f));
            CreateSocket(root, "SOCK_Weapon_02", center + new Vector3(offsetX, 0f, halfZ * 0.9f));
            created += 2;
        }

        Debug.Log($"[AssetPipeline] {root.name} 自动生成 {created} 个 SOCK_ 挂点（引擎/武器各 2）");
    }

    static void CreateSocket(GameObject root, string name, Vector3 localPosition)
    {
        var socket = new GameObject(name);
        socket.transform.SetParent(root.transform, false);
        socket.transform.localPosition = localPosition;
        socket.transform.localRotation = Quaternion.identity;
    }

    /// <summary>UCX_ 网格只用于碰撞，不参与渲染。</summary>
    static void DisableUcxRenderers(GameObject instance)
    {
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase)) renderer.enabled = false;
        }
    }

    /// <summary>整体平移视觉网格，使包围盒中心与根节点重合，即枢轴落在舰船重心。</summary>
    static bool AlignPivot(GameObject instance)
    {
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (IsAuxiliary(renderer.transform)) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds) return false;

        Vector3 center = instance.transform.InverseTransformPoint(bounds.center);
        float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (center.magnitude <= size * 0.05f) return false;

        foreach (var child in instance.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent != instance.transform) continue;
            if (IsAuxiliary(child)) continue;
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;
            child.localPosition -= center;
        }

        var box = instance.GetComponent<BoxCollider>();
        if (box != null) box.center = Vector3.zero;

        Debug.Log($"[AssetPipeline] {instance.name} 枢轴已对齐重心，平移 {center.magnitude:F2} m");
        return true;
    }

    /// <summary>
    /// 建立 4 级 LOD 链：资产自带 _LOD0~_LOD3 时直接使用，
    /// 否则（灰盒占位）复制视觉网格为 _LOD1~3，共用同一网格资产，仅保证结构与切换逻辑可用。
    /// </summary>
    static void BuildLodChain(GameObject root)
    {
        if (root.GetComponent<LODGroup>() != null) return;

        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != root.transform && LodChildRule.IsMatch(child.name))
            {
                ApplyLodGroup(root);
                return;
            }
        }

        var sources = new List<Transform>();
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent != root.transform) continue;
            if (IsAuxiliary(child)) continue;
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;
            sources.Add(child);
        }
        if (sources.Count == 0) return;

        var lods = new List<LOD>();
        var level0 = new List<Renderer>();
        foreach (var source in sources) level0.AddRange(source.GetComponentsInChildren<Renderer>(true));
        lods.Add(new LOD(LodHeights[0], level0.ToArray()));

        for (int level = 1; level < LodHeights.Length; level++)
        {
            var levelRenderers = new List<Renderer>();
            foreach (var source in sources)
            {
                var copy = UnityEngine.Object.Instantiate(source.gameObject, root.transform);
                copy.name = $"{source.name}_LOD{level}";
                levelRenderers.AddRange(copy.GetComponentsInChildren<Renderer>(true));
            }
            lods.Add(new LOD(LodHeights[level], levelRenderers.ToArray()));
        }

        var group = root.AddComponent<LODGroup>();
        group.SetLODs(lods.ToArray());
        group.RecalculateBounds();
        Debug.Log($"[AssetPipeline] {root.name} 已建立 {lods.Count} 级 LOD 链（灰盒占位）");
    }

    /// <summary>判断节点是否为碰撞、挂点或 LOD 层级等非视觉对象。</summary>
    static bool IsAuxiliary(Transform transform)
    {
        return transform.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase) ||
               transform.name.StartsWith("SOCK_", StringComparison.OrdinalIgnoreCase) ||
               LodChildRule.IsMatch(transform.name);
    }

    /// <summary>按 _LOD0~_LOD3 子节点自动配置 LODGroup；缺少任一级时不改动。</summary>
    static void ApplyLodGroup(GameObject root)
    {
        if (root.GetComponent<LODGroup>() != null) return;

        var lods = new List<LOD>();
        for (int level = 0; level < LodHeights.Length; level++)
        {
            Transform node = null;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                var match = LodChildRule.Match(child.name);
                if (match.Success && int.Parse(match.Groups[1].Value) == level)
                {
                    node = child;
                    break;
                }
            }

            if (node == null) return;
            var renderers = node.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            lods.Add(new LOD(LodHeights[level], renderers));
        }

        var group = root.AddComponent<LODGroup>();
        group.SetLODs(lods.ToArray());
        group.RecalculateBounds();
        Debug.Log($"[AssetPipeline] {root.name} 已按 _LOD0~_LOD3 配置 {lods.Count} 级 LODGroup");
    }

    /// <summary>优先按 UCX_ 网格生成 MeshCollider，没有 UCX_ 时按包围盒补 BoxCollider。</summary>
    static bool EnsureCollider(GameObject instance)
    {
        if (instance.GetComponentInChildren<Collider>(true) != null) return false;

        var ucxFilters = new List<MeshFilter>();
        foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase) && filter.sharedMesh != null)
            {
                ucxFilters.Add(filter);
            }
        }

        if (ucxFilters.Count > 0)
        {
            foreach (var filter in ucxFilters)
            {
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
            }
            return true;
        }

        return AddColliderFromBounds(instance);
    }

    /// <summary>按所有 Renderer 的包围盒补一个 BoxCollider（仅在实例上，不负责保存）。</summary>
    static bool AddColliderFromBounds(GameObject instance)
    {
        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return false;
        if (instance.GetComponent<Collider>() != null) return false;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        var box = instance.AddComponent<BoxCollider>();
        box.center = instance.transform.InverseTransformPoint(bounds.center);
        box.size = bounds.size;
        return true;
    }

    /// <summary>在预制体实例上补碰撞体并写回资产。</summary>
    static bool AddColliderToPrefab(GameObject prefab, string path)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        bool added = EnsureCollider(instance);
        if (added) PrefabUtility.SaveAsPrefabAsset(instance, path);
        UnityEngine.Object.DestroyImmediate(instance);
        if (added) AssetDatabase.ImportAsset(path);
        return added;
    }

    /// <summary>把合规的 PF_Ship_&lt;id&gt; 预制体写入目录，供后续运行时按 id 装配。</summary>
    public static int BuildCatalog(string path)
    {
        var catalog = new Catalog();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ShipRoot }))
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            var match = PrefabRule.Match(Path.GetFileNameWithoutExtension(assetPath));
            if (!match.Success) continue;

            var entry = Inspect(assetPath, false);
            if (entry == null || !entry.valid) continue;

            bool duplicate = catalog.ships.Exists(s => s.id == match.Groups[1].Value);
            if (duplicate) continue;

            catalog.ships.Add(new CatalogEntry { id = match.Groups[1].Value, prefab = assetPath });
        }

        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonUtility.ToJson(catalog, true));

        if (path.StartsWith("Assets/", StringComparison.Ordinal)) AssetDatabase.ImportAsset(path);
        return catalog.ships.Count;
    }

    static void WriteReport(Report report)
    {
        string full = Path.GetFullPath(ReportPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonUtility.ToJson(report, true));

        foreach (var entry in report.entries)
        {
            foreach (var issue in entry.issues)
            {
                string tag = issue.fixedNow ? "已修复" : issue.severity == "warn" ? "警告" : "问题";
                Debug.LogWarning($"[AssetPipeline][{tag}] {entry.path} / {issue.rule}：{issue.detail}");
            }
        }
    }

    /// <summary>批处理自检：生成合规/不合规两个样例，验证扫描、修复、LOD/挂点规则与目录过滤。</summary>
    public static void SelfTest()
    {
        EnsureFolder(ShipRoot);

        string good = $"{ShipRoot}/PF_Ship_testbed.prefab";
        string bad = $"{ShipRoot}/BadShip.prefab";
        CreateTestPrefab(good, true);
        CreateTestPrefab(bad, false);
        AssetDatabase.Refresh();

        bool ok = true;

        var report = Scan(false);
        var goodEntry = report.entries.Find(e => e.path == good);
        var badEntry = report.entries.Find(e => e.path == bad);

        bool goodValid = goodEntry != null && goodEntry.valid;
        bool goodNoWarning = goodEntry != null && !goodEntry.issues.Exists(i => i.severity == "warn");
        bool badNameFlagged = badEntry != null && badEntry.issues.Exists(i => i.rule == "命名");
        bool badColliderFlagged = badEntry != null && badEntry.issues.Exists(i => i.rule == "碰撞体");
        bool badLodWarned = badEntry != null && badEntry.issues.Exists(i => i.rule == "LOD" && i.severity == "warn");
        bool badSocketWarned = badEntry != null && badEntry.issues.Exists(i => i.rule == "挂点" && i.severity == "warn");
        ok &= goodValid && goodNoWarning && badNameFlagged && badColliderFlagged && badLodWarned && badSocketWarned;

        var strictReport = Scan(false, true);
        var strictGood = strictReport.entries.Find(e => e.path == good);
        var strictBad = strictReport.entries.Find(e => e.path == bad);
        bool strictOk = strictGood != null && strictGood.valid && strictBad != null && !strictBad.valid;
        ok &= strictOk;

        var fixedReport = Scan(true);
        var fixedBad = fixedReport.entries.Find(e => e.path == bad);
        bool colliderFixed = fixedBad != null && fixedBad.issues.Exists(i => i.rule == "碰撞体" && i.fixedNow);
        ok &= colliderFixed;

        string tempCatalog = Path.Combine(Path.GetTempPath(), "ship_catalog_selftest.json");
        BuildCatalog(tempCatalog);
        string json = File.Exists(tempCatalog) ? File.ReadAllText(tempCatalog) : "";
        bool catalogOk = json.Contains("\"testbed\"") && !json.Contains("BadShip");
        ok &= catalogOk;

        AssetDatabase.DeleteAsset(good);
        AssetDatabase.DeleteAsset(bad);
        AssetDatabase.Refresh();
        if (File.Exists(tempCatalog)) File.Delete(tempCatalog);

        Debug.Log($"[AssetPipeline][SelfTest] {(ok ? "PASS" : "FAIL")}：合规样例通过={goodValid}，" +
                  $"无警告={goodNoWarning}，命名违规={badNameFlagged}，碰撞缺失={badColliderFlagged}，" +
                  $"LOD 警告={badLodWarned}，挂点警告={badSocketWarned}，严格模式={strictOk}，" +
                  $"碰撞自动修复={colliderFixed}，目录过滤={catalogOk}");
    }

    /// <summary>创建自检样例：合规样例含 4 级 LOD、自动生成的引擎/武器挂点与碰撞体，不合规样例只有裸网格。</summary>
    static void CreateTestPrefab(string path, bool compliant)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));

        if (!compliant)
        {
            var bare = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bare.name = "Mesh";
            bare.transform.SetParent(root.transform, false);
            bare.transform.localScale = Vector3.one * 10f;
            UnityEngine.Object.DestroyImmediate(bare.GetComponent<Collider>());
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return;
        }

        for (int level = 0; level < LodHeights.Length; level++)
        {
            var lod = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lod.name = $"Hull_LOD{level}";
            lod.transform.SetParent(root.transform, false);
            lod.transform.localScale = Vector3.one * 10f;
            UnityEngine.Object.DestroyImmediate(lod.GetComponent<Collider>());
        }

        ApplyLodGroup(root);
        EnsureSockets(root);
        EnsureCollider(root);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
    }

    /// <summary>从 SM_Ship_&lt;id&gt;.fbx / PF_Ship_&lt;id&gt;.prefab 提取舰船 id。</summary>
    static string ShipIdFrom(string path)
    {
        string file = Path.GetFileNameWithoutExtension(path);
        const string modelPrefix = "SM_Ship_";
        const string skinnedPrefix = "SK_Ship_";
        const string prefabPrefix = "PF_Ship_";

        if (file.StartsWith(modelPrefix, StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith(skinnedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            file = file.Substring(modelPrefix.Length);
        }
        else if (file.StartsWith(prefabPrefix, StringComparison.OrdinalIgnoreCase))
        {
            file = file.Substring(prefabPrefix.Length);
        }

        return Slug(file);
    }

    static string Slug(string value)
    {
        string lower = value.ToLowerInvariant();
        var builder = new System.Text.StringBuilder();
        foreach (char c in lower)
        {
            builder.Append((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '_');
        }
        return builder.ToString().Trim('_');
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
