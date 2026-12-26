using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 敌舰资产入库：把 Assets/Art/Enemies 下的 FBX 生成 PF_Enemy_* 预制体（含碰撞盒与材质映射），
/// 并刷新 Resources/EnemyModelCatalog.asset。菜单入口：Starship Graybox/敌舰/生成敌舰预制体与目录。
/// 批处理可调 BuildAll()。
/// </summary>
public static class EnemyAssetInstaller
{
    const string Root = "Assets/Art/Enemies";
    const string MatDir = "Assets/Materials";
    const string CatalogPath = "Assets/Resources/EnemyModelCatalog.asset";

    [MenuItem("Starship Graybox/敌舰/生成敌舰预制体与目录")]
    public static void BuildMenu()
    {
        int count = BuildAll();
        Debug.Log($"[EnemyAssets] 敌舰预制体已生成 {count} 个，目录 {CatalogPath}");
    }

    public static int BuildAll()
    {
        EnsureMaterials();
        AssetDatabase.Refresh();

        var models = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) models.Add(path);
        }

        var entries = new List<EnemyModelEntry>();
        int built = 0;
        foreach (string path in models)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            if (id.StartsWith("SM_E_", System.StringComparison.OrdinalIgnoreCase))
            {
                id = id.Substring(5);
            }
            id = id.ToLowerInvariant();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) continue;

            var instance = Object.Instantiate(model);
            instance.name = "PF_Enemy_" + id;
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;

            CenterPivot(instance);
            int faces = RemapMaterials(instance);

            var box = instance.GetComponent<BoxCollider>();
            if (box == null) box = instance.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = MeasureBounds(instance).size;
            // 碰撞盒略微收一点，避免外观棱角先于视觉命中
            box.size = new Vector3(box.size.x * 0.86f, Mathf.Max(0.4f, box.size.y * 0.86f), box.size.z * 0.86f);
            Vector3 boxSize = box.size;

            string target = $"{Root}/PF_Enemy_{id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, target);
            Object.DestroyImmediate(instance);
            built++;

            var entry = new EnemyModelEntry { id = id, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(target), flipYaw = true, fitCollider = false };
            entries.Add(entry);
            Debug.Log($"[EnemyAssets] {id}：{faces} 个网格部件，碰撞盒 {boxSize}，预制体 {target}");
        }

        // 玩家舰同源资产转敌方涂装：巡洋舰用破晓、护卫舰用泰坦（只换模型与涂装，不动数据）
        EnemyModelEntry derivative;
        if (BuildPlayerDerivative("daybreak", "daybreak", new Color(1.14f, 0.74f, 0.60f), new Color(0.55f, 0.18f, 0.06f), out derivative))
        {
            entries.Add(derivative);
            built++;
        }
        if (BuildPlayerDerivative("titan", "titan", new Color(1.12f, 0.72f, 0.58f), new Color(0.53f, 0.17f, 0.06f), out derivative))
        {
            entries.Add(derivative);
            built++;
        }

        AssetDatabase.SaveAssets();
        WriteCatalog(entries);
        AssetDatabase.Refresh();
        return built;
    }

    static void EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets", "Materials");
        MakeMaterial("M_EnemyHull", new Color(0.50f, 0.49f, 0.50f), 0.20f, 0.48f, new Color(0.50f, 0.49f, 0.50f) * 0.28f);
        MakeMaterial("M_EnemyArmor", new Color(0.42f, 0.17f, 0.12f), 0.12f, 0.50f, new Color(0.42f, 0.17f, 0.12f) * 0.26f);
        MakeMaterial("M_EnemyDark", new Color(0.16f, 0.16f, 0.17f), 0.28f, 0.45f, new Color(0.16f, 0.16f, 0.17f) * 0.25f);
        MakeMaterial("M_EnemyGlow", new Color(0.04f, 0.01f, 0.0f), 0.0f, 0.3f, new Color(1f, 0.30f, 0.08f) * 2.4f);
    }

    static void MakeMaterial(string name, Color color, float metallic, float gloss, Color? emission)
    {
        string path = $"{MatDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);

        var shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("[EnemyAssets] 找不到 Standard 着色器");
            return;
        }

        var mat = new Material(shader) { name = name };
        mat.color = color;
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Glossiness", gloss);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        AssetDatabase.CreateAsset(mat, path);
    }

    /// <summary>
    /// 用玩家舰预制体生成敌方专用版本：几何、LOD、挂点全部沿用，
    /// 只把材质换成"保留原贴图、整体染成锈红钢灰 + 橙红自发光"的敌方变体。
    /// </summary>
    static bool BuildPlayerDerivative(string sourceId, string enemyId, Color tint, Color emission, out EnemyModelEntry entry)
    {
        entry = null;
        string sourcePath = $"Assets/Art/Ships/PF_Ship_{sourceId}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            Debug.LogWarning($"[EnemyAssets] 找不到玩家舰预制体 {sourcePath}，跳过 {enemyId}");
            return false;
        }

        var instance = Object.Instantiate(source);
        instance.name = "PF_Enemy_" + enemyId;

        var swapped = new Dictionary<Material, Material>();
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var mats = renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) continue;

                if (!swapped.TryGetValue(src, out var tinted))
                {
                    tinted = CreateTintedVariant(src, enemyId, tint, emission);
                    swapped[src] = tinted;
                }
                mats[i] = tinted;
            }
            renderer.sharedMaterials = mats;
        }

        string target = $"{Root}/PF_Enemy_{enemyId}.prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, target);
        Object.DestroyImmediate(instance);

        entry = new EnemyModelEntry { id = enemyId, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(target), flipYaw = false, fitCollider = true };
        Debug.Log($"[EnemyAssets] {enemyId} ← {sourcePath}（敌方涂装 {swapped.Count} 个材质变体），预制体 {target}");
        return true;
    }

    static Material CreateTintedVariant(Material source, string enemyId, Color tint, Color emission)
    {
        string path = $"{MatDir}/M_EnemyP3_{enemyId}.mat";
        AssetDatabase.DeleteAsset(path);

        var mat = new Material(source);
        mat.name = $"M_EnemyP3_{enemyId}";
        // _Color 与主贴图相乘：保留贴图细节，同时把整船提亮到可辨认的锈红钢灰
        mat.color = tint;
        // 玩家舰材质金属度偏高，暗场里只剩剪影；降金属度让漫反射顶面亮起来
        mat.SetFloat("_Metallic", 0.12f);
        mat.SetFloat("_Glossiness", 0.42f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void WriteCatalog(List<EnemyModelEntry> entries)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

        var asset = AssetDatabase.LoadAssetAtPath<EnemyModelCatalog>(CatalogPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<EnemyModelCatalog>();
            AssetDatabase.CreateAsset(asset, CatalogPath);
        }

        asset.enemies.Clear();
        asset.enemies.AddRange(entries);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
    }

    /// <summary>把视觉网格整体平移，使包围盒中心落在根节点（枢轴在舰体中心）。</summary>
    static void CenterPivot(GameObject instance)
    {
        var bounds = MeasureBounds(instance);
        Vector3 center = instance.transform.InverseTransformPoint(bounds.center);
        if (center.magnitude < 0.01f) return;

        foreach (var child in instance.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent != instance.transform) continue;
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;
            child.localPosition -= center;
        }
    }

    static Bounds MeasureBounds(GameObject instance)
    {
        Bounds bounds = default;
        bool has = false;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.name.StartsWith("UCX_", System.StringComparison.OrdinalIgnoreCase)) continue;
            if (!has) { bounds = renderer.bounds; has = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    /// <summary>按 FBX 里的材质名归类到四个游戏材质，返回渲染器数量。</summary>
    static int RemapMaterials(GameObject instance)
    {
        var hull = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_EnemyHull.mat");
        var armor = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_EnemyArmor.mat");
        var dark = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_EnemyDark.mat");
        var glow = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_EnemyGlow.mat");

        int count = 0;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var originals = renderer.sharedMaterials;
            var mapped = new Material[Mathf.Max(1, originals.Length)];
            for (int i = 0; i < mapped.Length; i++)
            {
                string source = i < originals.Length && originals[i] != null ? originals[i].name.ToLowerInvariant() : "";
                if (!string.IsNullOrEmpty(source) && (source.Contains("glow") || source.Contains("emit") || source.Contains("light"))) mapped[i] = glow;
                else if (!string.IsNullOrEmpty(source) && source.Contains("armor")) mapped[i] = armor;
                else if (!string.IsNullOrEmpty(source) && (source.Contains("dark") || source.Contains("metal"))) mapped[i] = dark;
                else mapped[i] = hull;
            }
            renderer.sharedMaterials = mapped;
            count++;
        }
        return count;
    }
}










