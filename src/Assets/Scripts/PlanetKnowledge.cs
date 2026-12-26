using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 行星档案进度：记录哪些行星已经扫描建档。
/// 用 PlayerPrefs 存一行逗号分隔的 id，量级很小（6 颗），便于与旧存档兼容、不引入版本迁移。
/// </summary>
public static class PlanetKnowledge
{
    const string KeyScanned = "planet.scanned";
    const string KeyReward = "planet.scanReward";

    static HashSet<string> scanned;
    static HashSet<string> rewarded;

    static void EnsureLoaded()
    {
        if (scanned != null) return;

        scanned = new HashSet<string>();
        rewarded = new HashSet<string>();

        foreach (var id in Split(PlayerPrefs.GetString(KeyScanned, ""))) scanned.Add(id);
        foreach (var id in Split(PlayerPrefs.GetString(KeyReward, ""))) rewarded.Add(id);
    }

    static IEnumerable<string> Split(string raw)
    {
        foreach (var token in raw.Split(','))
        {
            string id = token.Trim();
            if (id.Length > 0) yield return id;
        }
    }

    public static bool IsScanned(string id)
    {
        EnsureLoaded();
        return scanned.Contains(id);
    }

    public static int ScannedCount
    {
        get
        {
            EnsureLoaded();
            return scanned.Count;
        }
    }

    /// <summary>标记建档，返回 true 表示这是第一次（用于发一次性奖励与提示）。</summary>
    public static bool MarkScanned(string id)
    {
        EnsureLoaded();
        if (scanned.Contains(id)) return false;

        scanned.Add(id);
        PlayerPrefs.SetString(KeyScanned, string.Join(",", scanned));
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>首次扫描是否已经发过奖励（避免重复进入领碎片）。</summary>
    public static bool TryClaimReward(string id)
    {
        EnsureLoaded();
        if (rewarded.Contains(id)) return false;

        rewarded.Add(id);
        PlayerPrefs.SetString(KeyReward, string.Join(",", rewarded));
        PlayerPrefs.Save();
        return true;
    }

    public static void ResetAll()
    {
        scanned = new HashSet<string>();
        rewarded = new HashSet<string>();
        PlayerPrefs.SetString(KeyScanned, "");
        PlayerPrefs.SetString(KeyReward, "");
        PlayerPrefs.Save();
    }
}
