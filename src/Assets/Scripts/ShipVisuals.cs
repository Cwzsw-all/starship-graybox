using UnityEngine;

/// <summary>
/// 运行时按舰船 id 挂载 M4 导出的模型：优先用 ShipModelCatalog 里的预制体替换灰盒外观，
/// 目录缺失或该型号没有模型时保留原有灰盒部件。
/// </summary>
public static class ShipVisuals
{
    const string CatalogResource = "ShipModelCatalog";

    /// <summary>灰盒舰船统一按这个长度（米）归一化模型，保证与碰撞体、炮口位置一致。</summary>
    public const float TargetLength = 7.4f;

    static ShipModelCatalog catalog;
    static bool catalogLoaded;

    public static ShipModelCatalog Catalog
    {
        get
        {
            if (!catalogLoaded)
            {
                catalogLoaded = true;
                catalog = Resources.Load<ShipModelCatalog>(CatalogResource);
            }
            return catalog;
        }
    }

    public static bool HasModel(string shipId)
    {
        return Catalog != null && Catalog.Find(shipId) != null;
    }

    /// <summary>
    /// 把 <paramref name="shipId"/> 的模型挂到 <paramref name="visualRoot"/> 下，并隐藏灰盒部件。
    /// 返回 false 表示没有可用模型（调用方保留灰盒外观）。
    /// </summary>
    public static bool Mount(string shipId, Transform visualRoot)
    {
        if (visualRoot == null || string.IsNullOrEmpty(shipId)) return false;

        string mountName = "Model_" + shipId;

        // 同一个挂点只允许存在一艘模型：换舰时先把上一个型号摘掉，
        // 否则新旧两艘船会同时留在 Visual 下，看起来像"新舰叠在旧舰上/下方"。
        int staleCount = 0;
        for (int i = visualRoot.childCount - 1; i >= 0; i--)
        {
            var child = visualRoot.GetChild(i);
            if (!child.name.StartsWith("Model_")) continue;
            if (child.name == mountName) continue;
            Object.Destroy(child.gameObject);
            staleCount++;
        }
        if (staleCount > 0)
        {
            Debug.Log($"[ShipVisuals] 换舰清理旧模型 {staleCount} 个（挂载 {shipId}）");
        }

        var existing = visualRoot.Find(mountName);
        if (existing != null)
        {
            if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
            HideGraybox(visualRoot);
            return true;
        }

        var prefab = Catalog != null ? Catalog.Find(shipId) : null;
        if (prefab == null) return false;

        // 先独立实例化再量尺寸，避免受父节点缩放影响
        var instance = Object.Instantiate(prefab);
        instance.name = mountName;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        float length = 0f;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var size = renderer.bounds.size;
            length = Mathf.Max(length, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
        }

        if (length > 0.001f)
        {
            instance.transform.localScale = Vector3.one * (TargetLength / length);
        }

        Debug.Log($"[ShipVisuals] 挂载 {shipId}：模型最长边 {length:F1} m，缩放 {instance.transform.localScale.x:F3}");

        // 模型碰撞体只做外观，命中判定沿用灰盒碰撞体
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        instance.transform.SetParent(visualRoot, false);

        // 隐藏灰盒部件（保留已挂载的模型与程序化尾焰）
        HideGraybox(visualRoot);

        return true;
    }

    /// <summary>灰盒占位部件只在没有模型时显示；模型与尾焰这类运行时对象不参与隐藏。</summary>
    static void HideGraybox(Transform visualRoot)
    {
        for (int i = 0; i < visualRoot.childCount; i++)
        {
            var child = visualRoot.GetChild(i);
            if (child.name.StartsWith("Model_")) continue;
            if (child.name.StartsWith("P2EngineGlow")) continue;
            child.gameObject.SetActive(false);
        }
    }

    /// <summary>移除已挂载的模型并恢复灰盒部件（舰船型号没有模型时使用）。</summary>
    public static void Unmount(Transform visualRoot)
    {
        if (visualRoot == null) return;

        for (int i = visualRoot.childCount - 1; i >= 0; i--)
        {
            var child = visualRoot.GetChild(i);
            if (!child.name.StartsWith("Model_")) continue;
            Object.Destroy(child.gameObject);
        }

        for (int i = 0; i < visualRoot.childCount; i++)
        {
            var child = visualRoot.GetChild(i);
            if (child.name.StartsWith("Model_")) continue;
            child.gameObject.SetActive(true);
        }
    }
}
