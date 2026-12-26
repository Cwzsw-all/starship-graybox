using UnityEngine;

/// <summary>
/// 场景装饰总入口：站体放大、广告屏矩阵、中立商船航线、行星夜侧城市灯，一次装配。
/// 全部运行时创建，不改场景 YAML；任何一步抛异常都只丢那一层，不会让整屏变黑。
/// </summary>
public static class WorldDressing
{
    /// <summary>站体放大倍数。1.2 是用户拍板值：够看出尺度变化，又不会把编队空域挤没。</summary>
    const float StationScale = 1.2f;

    static bool scaledThisRun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        try
        {
            ApplyStationScale();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[WorldDressing] 站体放大失败 " + e);
        }

        try
        {
            StationHerald.Create();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[WorldDressing] 广告屏失败 " + e);
        }

        try
        {
            NeutralTraffic.Create();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[WorldDressing] 商船航线失败 " + e);
        }

        try
        {
            PlanetNightLights.PushSunDirection();
            PlanetNightLights.AttachAll();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[WorldDressing] 行星夜灯失败 " + e);
        }

        var host = new GameObject("WorldDressingHost");
        Object.DontDestroyOnLoad(host);
        host.AddComponent<WorldDressingHost>();
    }

    static void ApplyStationScale()
    {
        var station = Object.FindObjectOfType<SpaceStation>();
        if (station == null)
        {
            Debug.LogWarning("[WorldDressing] 找不到空间站，跳过放大");
            return;
        }

        // 站体缩放是运行时状态，每次进场景都要重设一遍；同一进程内只做一次
        if (scaledThisRun) return;
        scaledThisRun = true;

        Vector3 before = station.transform.localScale;
        station.transform.localScale = before * StationScale;

        Debug.Log($"[WorldDressing] 站体放大 {StationScale:0.00}×：{before.x:F2} → {station.transform.localScale.x:F2}，世界半径 {station.WorldRadius:F0} m");
    }
}
