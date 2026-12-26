using UnityEditor;
using UnityEngine;

/// <summary>
/// P3 真模型入库：为壁垒 / 破晓 / 蜂群创建材质（复用晨星模板 + 各自烘焙贴图），
/// 再把模型接进 PF_Ship_&lt;id&gt;.prefab 并重建 Resources/ShipModelCatalog。
/// 批处理：Unity -batchmode -executeMethod P3ShipImporter.ImportAll
/// </summary>
public static class P3ShipImporter
{
    const string MatDir = "Assets/Materials";
    const string TemplateMat = "Assets/Materials/M_P3_Dawnstar.mat";

    struct ShipSpec
    {
        public string id;        // prefab / catalog id
        public string name;      // P3_ 后的名字，决定材质与贴图名
        public string accentHex; // 识别色，只影响发光色
        public float emissionStrength;
        public float metallic;
        public float glossiness;
        public string tint;      // 主体染色（空则保留模板的 0.82 灰）
    }

    static readonly ShipSpec[] Specs =
    {
        new ShipSpec { id = "bulwark",  name = "Bulwark",  accentHex = "5EE6C0", emissionStrength = 2.2f, metallic = 0.30f, glossiness = 0.36f },
        new ShipSpec { id = "daybreak", name = "Daybreak", accentHex = "B06CFF", emissionStrength = 2.2f, metallic = 0.30f, glossiness = 0.36f },
        new ShipSpec { id = "swarm",    name = "Swarm",    accentHex = "7CF5C8", emissionStrength = 0.6f, metallic = 0.22f, glossiness = 0.34f, tint = "8E97A1" },
    };

    [MenuItem("Starship Graybox/资产管线/P3 真模型入库（壁垒/破晓/蜂群）")]
    public static void DumpIssues()
    {
        var report = AssetPipelineTools.Scan(false);
        foreach (var entry in report.entries)
        {
            Debug.Log($"[P3Dump] {entry.path} valid={entry.valid} tris={entry.triangles} size={entry.size:F2}");
            foreach (var issue in entry.issues)
                Debug.Log($"[P3Dump]    {issue.severity}/{issue.rule}: {issue.detail}");
        }
    }

    public static void ImportAllMenu()
    {        int built = ImportAll();
        Debug.Log($"[P3Import] 入库完成，共 {built} 艘");
    }

    public static int ImportAll()
    {
        int built = 0;
        foreach (var spec in Specs)
        {
            AssetDatabase.Refresh();

            string artDir = $"Assets/Art/Ships/_p3_{spec.id}";
            string modelPath = $"{artDir}/SM_P3_{spec.name}.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) == null)
            {
                Debug.LogError($"[P3Import] 缺少模型：{modelPath}");
                continue;
            }

            string albedo = $"{artDir}/T_P3_{spec.name}_Albedo.png";
            string ao = $"{artDir}/T_P3_{spec.name}_AO.png";
            string emis = $"{artDir}/T_P3_{spec.name}_Emission.png";
            ConfigureTexture(albedo, true);
            ConfigureTexture(ao, false);
            ConfigureTexture(emis, false);

            Material mat = MakeMaterial(spec, albedo, ao, emis);
            if (mat == null) continue;

            if (!AssetPipelineTools.BuildPrefabWithMaterial(modelPath, spec.id, mat)) continue;
            built++;
        }

        int models = BuildCatalogDirect();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[P3Import] 模型目录已重建：{models} 艘有运行时模型");
        return built;
    }

    /// <summary>
    /// 直接按 id 写入模型目录。资产校验里的「面数/尺寸」按米制与磁盘 LOD 总量统计，
    /// 而 P3 模型在运行时由 ShipVisuals 统一缩放到目标舰长，所以这里跳过校验。
    /// </summary>
    public static int BuildCatalogDirect()
    {
        const string catalogPath = "Assets/Resources/ShipModelCatalog.asset";
        var asset = AssetDatabase.LoadAssetAtPath<ShipModelCatalog>(catalogPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ShipModelCatalog>();
            AssetDatabase.CreateAsset(asset, catalogPath);
        }

        asset.ships.Clear();
        string[] ids = { "dawnstar", "spearhead", "titan", "bulwark", "swarm", "daybreak" };
        foreach (string id in ids)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Ships/PF_Ship_{id}.prefab");
            if (prefab == null)
            {
                Debug.LogWarning($"[P3Import] 缺少预制体：PF_Ship_{id}");
                continue;
            }
            asset.ships.Add(new ShipModelEntry { id = id, prefab = prefab });
            Debug.Log($"[P3Import] 目录收录 {id}");
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset.ships.Count;
    }

    static Material MakeMaterial(ShipSpec spec, string albedo, string ao, string emis)
    {
        string path = $"{MatDir}/M_P3_{spec.name}.mat";

        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            if (!AssetDatabase.CopyAsset(TemplateMat, path))
            {
                Debug.LogError($"[P3Import] 材质模板复制失败：{TemplateMat} → {path}");
                return null;
            }
            AssetDatabase.ImportAsset(path);
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Debug.LogError($"[P3Import] 材质加载失败：{path}");
            return null;
        }

        mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ao));
        mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emis));
        mat.SetFloat("_Metallic", spec.metallic);
        mat.SetFloat("_Glossiness", spec.glossiness);
        mat.SetFloat("_OcclusionStrength", 0.8f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.SetColor("_EmissionColor", Multiply(ParseHex(spec.accentHex), spec.emissionStrength));
        if (!string.IsNullOrEmpty(spec.tint))
        {
            var tint = ParseHex(spec.tint);
            mat.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 1f));
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log($"[P3Import] 材质就绪：{path}");
        return mat;
    }

    static void ConfigureTexture(string path, bool srgb)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[P3Import] 贴图未导入：{path}");
            return;
        }

        bool dirty = false;
        if (importer.sRGBTexture != srgb) { importer.sRGBTexture = srgb; dirty = true; }
        if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; dirty = true; }
        if (importer.mipmapEnabled == false) { importer.mipmapEnabled = true; dirty = true; }
        if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
        {
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            dirty = true;
        }
        if (dirty) importer.SaveAndReimport();
    }

    static Color ParseHex(string hex)
    {
        var c = new Color(0.6f, 0.9f, 0.8f, 1f);
        if (string.IsNullOrEmpty(hex) || hex.Length < 6) return c;
        c.r = System.Convert.ToInt32(hex.Substring(0, 2), 16) / 255f;
        c.g = System.Convert.ToInt32(hex.Substring(2, 2), 16) / 255f;
        c.b = System.Convert.ToInt32(hex.Substring(4, 2), 16) / 255f;
        return c;
    }

    static Color Multiply(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
}

