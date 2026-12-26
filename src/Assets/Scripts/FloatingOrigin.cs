using System;
using UnityEngine;

/// <summary>
/// 浮动原点：当跟随目标离世界原点超过阈值时，把场景内所有根物体整体平移回原点，
/// 并累计偏移量。这样远距离飞行时局部坐标始终很小，避免浮点精度导致的抖动。
/// 世界坐标 = 局部坐标 + Offset。
/// </summary>
public class FloatingOrigin : MonoBehaviour
{
    public static FloatingOrigin Instance { get; private set; }

    /// <summary>跟随目标，通常是玩家舰船。</summary>
    public Transform target;

    /// <summary>触发重定位的距离（米）。太大精度不足，太小会让场景频繁整体平移。</summary>
    public float threshold = 2500f;

    /// <summary>从初始世界原点累计的偏移量。</summary>
    public Vector3 Offset { get; private set; }

    /// <summary>重定位发生时广播本帧的平移向量，供缓存了绝对坐标的组件同步修正。</summary>
    public static event Action<Vector3> Rebased;

    /// <summary>把局部坐标换算回世界坐标（用于 HUD 等需要真实距离的地方）。</summary>
    public Vector3 ToWorld(Vector3 localPosition)
    {
        return localPosition + Offset;
    }

    public float DistanceFromStart(Vector3 localPosition)
    {
        return ToWorld(localPosition).magnitude;
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        if (target == null) return;
        // 暂停/停靠时目标不会移动，也不该在暂停期间搬动整个场景
        if (Time.timeScale <= 0f) return;
        if (target.position.sqrMagnitude < threshold * threshold) return;

        Rebase(target.position);
    }

    /// <summary>把世界整体平移 -delta，并累计偏移。</summary>
    public void Rebase(Vector3 delta)
    {
        if (delta.sqrMagnitude <= 0.0001f) return;

        var scene = gameObject.scene;
        if (!scene.isLoaded) return;

        foreach (var root in scene.GetRootGameObjects())
        {
            root.transform.position -= delta;
        }

        Offset += delta;
        Rebased?.Invoke(delta);
    }
}
