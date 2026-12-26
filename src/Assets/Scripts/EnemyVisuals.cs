using UnityEngine;

/// <summary>
/// 敌舰精细模型挂载：按原型把模型实例化到敌舰的 Visual 节点下，并隐藏灰盒部件。
/// 与 ShipVisuals 的区别是**目标长度由数据表按原型给定**——玩家舰统一 7.4 m，
/// 敌舰从 7 m 的无人机到 45 m 的旗舰都有，硬编码会把巡洋舰缩成小船。
/// </summary>
public static class EnemyVisuals
{
    const string CatalogResource = "EnemyModelCatalog";
    static EnemyModelCatalog catalog;
    static bool catalogLoaded;

    public static EnemyModelCatalog Catalog
    {
        get
        {
            if (!catalogLoaded)
            {
                catalogLoaded = true;
                catalog = Resources.Load<EnemyModelCatalog>(CatalogResource);
            }
            return catalog;
        }
    }

    public static bool HasModel(string modelId)
    {
        return Catalog != null && Catalog.Find(modelId) != null;
    }

    /// <summary>
    /// 把 modelId 对应的模型挂到 visualRoot 下。targetLength ≤ 0 时按模型原始尺寸，不缩放。
    /// 返回 false 表示没有可用模型，调用方保留灰盒外观。
    /// </summary>
    public static bool Mount(string modelId, float targetLength, Transform visualRoot)
    {
        if (visualRoot == null || string.IsNullOrEmpty(modelId)) return false;

        string mountName = "Model_" + modelId;
        for (int i = visualRoot.childCount - 1; i >= 0; i--)
        {
            var child = visualRoot.GetChild(i);
            if (!child.name.StartsWith("Model_")) continue;
            if (child.name == mountName) continue;
            Object.Destroy(child.gameObject);
        }

        var existing = visualRoot.Find(mountName);
        if (existing != null)
        {
            if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
            HideGraybox(visualRoot);
            return true;
        }

        var entry = Catalog != null ? Catalog.FindEntry(modelId) : null;
        var prefab = entry != null ? entry.prefab : null;
        if (prefab == null)
        {
            Debug.LogWarning($"[EnemyVisuals] 没有敌舰模型「{modelId}」，保留灰盒");
            return false;
        }

        var instance = Object.Instantiate(prefab);
        instance.name = mountName;
        instance.transform.localPosition = Vector3.zero;
        // 自建敌舰模型机鼻落在 -Z，统一转 180° 让舰艏对准 +Z；玩家舰同源模型不需要翻
        instance.transform.localRotation = entry.flipYaw ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        if (targetLength > 0.01f)
        {
            float length = 0f;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var size = renderer.bounds.size;
                length = Mathf.Max(length, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            }

            // 敌舰根节点（重型巡洋舰）带缩放，目标长度要按父级 worldScale 折算，否则会被放大 1.6 倍
            float parentScale = Mathf.Abs(visualRoot.lossyScale.x);
            if (parentScale < 0.001f) parentScale = 1f;

            if (length > 0.01f)
            {
                instance.transform.localScale = Vector3.one * (targetLength / length / parentScale);
            }
            Debug.Log($"[EnemyVisuals] 挂载 {modelId}：模型最长边 {length:F1} m，缩放到 {targetLength:F1} m（父级 {parentScale:F2}）");
        }

        // 命中判定沿用敌舰根上的 BoxCollider，模型自带碰撞体只做外观
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        instance.transform.SetParent(visualRoot, false);
        HideGraybox(visualRoot);

        // 玩家舰衍生模型比灰盒大得多，碰撞盒按模型真实包围盒重设，避免"打空了也算命中"
        if (entry.fitCollider) FitCollider(instance, visualRoot.parent);

        return true;
    }

    /// <summary>按模型世界包围盒重设敌舰根节点的 BoxCollider，尺寸折算掉根节点缩放。</summary>
    static void FitCollider(GameObject instance, Transform target)
    {
        if (target == null) return;
        var box = target.GetComponent<BoxCollider>();
        if (box == null) return;

        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        Vector3 scale = target.lossyScale;
        box.size = new Vector3(
            bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
            bounds.size.z / Mathf.Max(0.001f, Mathf.Abs(scale.z))) * 0.9f;
        box.center = target.InverseTransformPoint(bounds.center);

        Debug.Log($"[EnemyVisuals] 碰撞盒按模型重设：{bounds.size.x:F1}×{bounds.size.y:F1}×{bounds.size.z:F1} m（缩减 90%）");
    }

    /// <summary>灰盒占位部件只在没有模型时显示；模型与运行时尾焰不参与隐藏。</summary>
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
}


