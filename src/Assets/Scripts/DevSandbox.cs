using UnityEngine;

/// <summary>
/// 体验服入口：桌面版带 <c>-sandbox</c> 启动时，一次性把进度拉满 ——
/// 99999 碎片 / 99999 合金 / 全图鉴战舰各 11 艘 / 空间站五类设施 Lv3。
/// 只写本机 PlayerPrefs，正式小游戏包不带该参数，行为不受影响。
/// </summary>
public static class DevSandbox
{
    /// <summary>WebGL（拿不到命令行参数）时的开关；桌面版走 -sandbox，保持 false。</summary>
    const bool AutoApply = false;

    const int GrantFragments = 99999;
    const int GrantAlloy = 99999;
    const int PerModel = 11;

    static bool applied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!AutoApply && !HasArg("-sandbox")) return;
        Apply();
    }

    public static void Apply()
    {
        if (applied) return;
        applied = true;

        if (Progression.Instance != null)
        {
            Progression.Instance.DevGrantAll(GrantFragments, PerModel);
        }
        else
        {
            Debug.LogWarning("[DevSandbox] 找不到 Progression，跳过滤镜与碎片发放");
        }

        Economy.DevGrant(GrantAlloy);
        MaxStationFacilities();

        int fragments = Progression.Instance != null ? Progression.Instance.Fragments : -1;
        Debug.Log($"[DevSandbox] 体验服就绪：碎片 {fragments}，合金 {Economy.Alloy}");
    }

    /// <summary>五类设施直接建到 Lv3；已建过的不会重复扣费。</summary>
    static void MaxStationFacilities()
    {
        var facilities = StationFacilities.Home;
        if (facilities == null)
        {
            Debug.LogWarning("[DevSandbox] 找不到 StationFacilities，跳过设施满级");
            return;
        }

        foreach (var id in StationFacilities.Order)
        {
            if (!facilities.IsBuilt(id)) facilities.Build(id);

            int guard = 0;
            while (facilities.LevelOf(id) < StationFacilities.MaxLevel && guard++ < 8)
            {
                int level;
                if (!facilities.Upgrade(id, out level)) break;
            }

            Debug.Log($"[DevSandbox] 设施 {id} → Lv{facilities.LevelOf(id)}");
        }
    }

    static bool HasArg(string key)
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == key) return true;
        }
        return false;
    }
}
