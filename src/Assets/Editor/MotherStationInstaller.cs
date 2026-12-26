using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 把 Blender 导出的精细空间站（MotherStation.fbx）装进母站视觉根节点。
/// 负责：导入设置、缩放到外环半径 230、旋转到入口朝 -Z、按游戏配色重映射材质、
/// 加简化碰撞体、标记静态以便合批。只用于母站；前哨站仍走灰盒 BuildStation。
/// </summary>
public static class MotherStationInstaller
{
    public const string ModelPath = "Assets/Art/Stations/MotherStation.fbx";
    /// <summary>与灰盒母站外环一致的半径（灰盒环半径 230，停泊口 -190 在环内）。</summary>
    public const float RingRadius = 230f;
    /// <summary>外环带在世界竖直方向的对齐高度（灰盒环中心约 +4）。</summary>
    public const float RingCenterY = 4f;
    /// <summary>入口在 Blender 里朝 -Y，导出后朝 +Z，需要绕 Y 轴翻半圈让它朝 -Z。</summary>
    public const float Yaw = 180f;

    static readonly string[] ColliderPrefixes =
    {
        "Ring_", "Core_", "Entrance_", "Modules_", "Connectors_", "Defense_"
    };

    public struct Result
    {
        public GameObject root;
        public float scale;
        public Vector3 centerOffset;
        public int renderers;
        public int colliders;
        public float mouthZ;
        public float mouthY;
        public float radius;
    }

    public static Result Install(Transform visualRoot, Material hull, Material armor, Material dark,
        Material panel, Material glowCyan, Material glowWarm)
    {
        var result = new Result();
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer != null)
        {
            // 非凸 MeshCollider 需要可读网格；其余保持默认，缩放基准交给安装逻辑自己算
            if (!importer.isReadable || importer.globalScale != 1f || importer.importAnimation)
            {
                importer.isReadable = true;
                importer.globalScale = 1f;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.SaveAndReimport();
            }
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null)
        {
            Debug.LogError("[MotherStationInstaller] 找不到模型 " + ModelPath);
            return result;
        }

        var model = Object.Instantiate(prefab);
        model.name = "StationModel";
        model.transform.SetParent(visualRoot, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        // 1) 用环形结构的包围盒定尺度
        var ring = Bounds(model.transform, "Ring_");
        float ringRadius = Mathf.Max(ring.size.x, ring.size.z) * 0.5f;
        if (ringRadius < 0.01f)
        {
            ring = Bounds(model.transform, null);
            ringRadius = Mathf.Max(ring.size.x, ring.size.z) * 0.5f;
        }
        float scale = RingRadius / Mathf.Max(ringRadius, 0.01f);
        model.transform.localScale = Vector3.one * scale;

        // 2) 入口朝 -Z
        model.transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);

        // 3) 让外环带中心落在 (0, RingCenterY, 0)
        var ringAfter = Bounds(model.transform, "Ring_");
        Vector3 stationPos = visualRoot.position;
        var offset = new Vector3(
            stationPos.x - ringAfter.center.x,
            RingCenterY - (ringAfter.center.y - stationPos.y),
            stationPos.z - ringAfter.center.z);
        model.transform.localPosition += offset;

        result.root = model;
        result.scale = scale;
        result.centerOffset = offset;
        result.radius = RingRadius;

        // 4) 配色：按 Blender 材质名归类到游戏里已有的深空藏青 / 浅灰装甲 / 青蓝发光
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                mats[i] = MapMaterial(mats[i] != null ? mats[i].name : string.Empty, hull, armor, dark, panel, glowCyan, glowWarm);
            renderer.sharedMaterials = mats;

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var go = renderer.gameObject;
            // 不要打 BatchingStatic：静态合批把世界坐标烘进合并网格，浮动原点重定位后
            // 站体渲染留在原地、根节点却搬走了，看起来就是"空间站跟着陨石一起换位置"。
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            result.renderers++;
        }

        // 5) 碰撞：只给环带 / 核心 / 入口 / 舱段 / 连接舱 / 炮台加非凸网格碰撞，
        //    太阳翼、天线、管线这类薄片不加，避免无意义的卡顿点
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!HasPrefix(filter.gameObject.name)) continue;
            if (filter.GetComponent<Collider>() != null) continue;
            var collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.convex = false;
            result.colliders++;
        }

        // 6) 入口平台（Blender 里从环内侧伸到 r=16 的通道）在缩放后的位置，供停泊口参考。
        //    包围盒是世界坐标，必须换算回站体本地，否则停泊口会被摆到站外上千米。
        var mouth = Bounds(model.transform, "Entrance_");
        result.mouthZ = mouth.min.z - stationPos.z;
        result.mouthY = mouth.center.y - stationPos.y;

        result.radius = RingRadius;
        Debug.Log($"[MotherStationInstaller] 装配完成 scale={scale:F2} 环半径={RingRadius:F0} 渲染器={result.renderers} 碰撞={result.colliders} " +
                  $"入口 z={result.mouthZ:F0} y={result.mouthY:F0} 偏移={offset}");
        return result;
    }

    static bool HasPrefix(string name)
    {
        for (int i = 0; i < ColliderPrefixes.Length; i++)
            if (name.StartsWith(ColliderPrefixes[i])) return true;
        return false;
    }

    /// <summary>汇总名字含给定前缀（空=全部）的渲染器包围盒。</summary>
    static Bounds Bounds(Transform root, string prefix)
    {
        bool has = false;
        var bounds = new Bounds(root.position, Vector3.zero);
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!string.IsNullOrEmpty(prefix) && !renderer.gameObject.name.Contains(prefix)) continue;
            if (!has) { bounds = renderer.bounds; has = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    /// <summary>Blender 材质名 → 游戏材质。名字保留中文，按关键词归类。</summary>
    static Material MapMaterial(string name, Material hull, Material armor, Material dark,
        Material panel, Material glowCyan, Material glowWarm)
    {
        if (string.IsNullOrEmpty(name)) return hull;

        if (name.Contains("舱窗") || name.Contains("舷窗") || name.Contains("观察窗") || name.Contains("发光"))
            return glowCyan;
        if (name.Contains("警示") || name.Contains("警灯"))
            return glowWarm;
        if (name.Contains("太阳能"))
            return panel;
        if (name.Contains("入口内部") || name.Contains("蚀刻缝") || name.Contains("缝黑"))
            return dark;
        if (name.Contains("装甲"))
            return armor;
        if (name.Contains("深色") || name.Contains("结构") || name.Contains("管线") || name.Contains("炮管") || name.Contains("构件"))
            return dark;
        if (name.Contains("科研舱") || name.Contains("设备箱") || name.Contains("炮台"))
            return armor;
        return hull;
    }
}
