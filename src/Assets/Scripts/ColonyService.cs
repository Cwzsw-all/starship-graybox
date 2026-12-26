using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 行星殖民（M3）：在已建档行星的近轨投放殖民舱，按周期产出合金。
/// 记录量很小（最多六条），用 PlayerPrefs 存一行文本，读写都走同一份快照，
/// 存档服务（SaveService v3）读档时用它恢复。
/// </summary>
public static class ColonyService
{
    const string KeyState = "colony.state";

    /// <summary>殖民地建筑 id：殖民舱核心，产出合金。</summary>
    public const string CoreBuildingId = "colony_core";
    /// <summary>殖民地建筑 id：轨道站，二级殖民地的标志。</summary>
    public const string StationBuildingId = "orbital_station";

    /// <summary>投放殖民舱的合金成本。</summary>
    public const int DeployCostAlloy = 120;
    /// <summary>把殖民舱升级成轨道站的合金成本。</summary>
    public const int UpgradeCostAlloy = 180;
    /// <summary>殖民地最高等级（Lv2 = 殖民舱 + 轨道站）。</summary>
    public const int MaxLevel = 2;

    /// <summary>每座殖民舱每个结算周期的合金产出。</summary>
    public const int OutputPerCycle = 2;

    public static int OutputForLevel(int level)
    {
        return Mathf.Max(1, level) * OutputPerCycle;
    }

    static readonly List<ColonyRecord> records = new List<ColonyRecord>();
    static bool loaded;

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return records.Count;
        }
    }

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        records.Clear();
        string raw = PlayerPrefs.GetString(KeyState, "");
        if (string.IsNullOrEmpty(raw)) return;

        foreach (var chunk in raw.Split(';'))
        {
            if (string.IsNullOrEmpty(chunk)) continue;

            var parts = chunk.Split('|');
            if (parts.Length < 4) continue;

            int level;
            int.TryParse(parts[1], out level);
            var buildings = parts[3].Length == 0 ? new string[0] : parts[3].Split(',');
            records.Add(new ColonyRecord
            {
                planetId = parts[0],
                displayName = parts[2],
                level = Mathf.Max(1, level),
                buildings = buildings
            });
        }
    }

    public static ColonyRecord Get(string planetId)
    {
        EnsureLoaded();
        foreach (var record in records)
        {
            if (record.planetId == planetId) return record;
        }
        return null;
    }

    public static bool HasColony(string planetId)
    {
        return Get(planetId) != null;
    }

    /// <summary>投放殖民舱：要求行星已建档、合金足够；成功返回空字符串，失败返回原因。</summary>
    public static string Deploy(PlanetDefinition def)
    {
        EnsureLoaded();
        if (def == null) return "行星数据缺失";
        if (!PlanetKnowledge.IsScanned(def.id)) return "先扫描建档才能申请殖民舱";
        if (HasColony(def.id)) return "该行星已有殖民舱";

        Economy.EnsureLoaded();
        if (Economy.Alloy < DeployCostAlloy)
        {
            return $"合金不足：{Economy.Alloy}/{DeployCostAlloy}（殖民地与设施每 {Economy.ProductionCycleSeconds:0} 秒产出）";
        }

        Economy.AddAlloy(-DeployCostAlloy);

        records.Add(new ColonyRecord
        {
            planetId = def.id,
            displayName = def.displayName,
            level = 1,
            buildings = new[] { CoreBuildingId }
        });

        Persist();
        Debug.Log($"[ColonyService] 在 {def.displayName}（{def.id}）投放殖民舱，余额 {Economy.Alloy}");
        return "";
    }

    /// <summary>把 Lv1 殖民舱升级成带轨道站的 Lv2；成功返回空字符串。</summary>
    public static string Upgrade(string planetId)
    {
        EnsureLoaded();
        var record = Get(planetId);
        if (record == null) return "该行星还没有殖民舱";
        if (record.level >= MaxLevel) return "已经是最高等级";

        Economy.EnsureLoaded();
        if (Economy.Alloy < UpgradeCostAlloy)
        {
            return $"合金不足：{Economy.Alloy}/{UpgradeCostAlloy}";
        }

        Economy.AddAlloy(-UpgradeCostAlloy);
        record.level = MaxLevel;

        var list = new List<string>(record.buildings ?? new string[0]);
        if (!list.Contains(StationBuildingId)) list.Add(StationBuildingId);
        record.buildings = list.ToArray();

        Persist();
        Debug.Log($"[ColonyService] {record.displayName}（{planetId}）升级到 Lv{MaxLevel}，余额 {Economy.Alloy}");
        return "";
    }

    /// <summary>每周期总产出：既有殖民舱，也可叠加空间站设施（这里只统计殖民地）。</summary>
    public static int ProductionPerCycle()
    {
        EnsureLoaded();
        int total = 0;
        foreach (var record in records) total += OutputForLevel(record.level);
        return total;
    }

    static float timer;

    /// <summary>按真实时间结算殖民地产出；没有殖民地时不累加计时。</summary>
    public static void TickProduction(float unscaledDelta)
    {
        EnsureLoaded();
        if (records.Count == 0)
        {
            timer = 0f;
            return;
        }

        timer += Mathf.Max(0f, unscaledDelta);
        if (timer < Economy.ProductionCycleSeconds) return;

        timer -= Economy.ProductionCycleSeconds;
        int amount = ProductionPerCycle();
        if (amount > 0) Economy.AddAlloy(amount);
    }

    public static ColonyRecord[] Snapshot()
    {
        EnsureLoaded();
        var copy = new ColonyRecord[records.Count];
        for (int i = 0; i < records.Count; i++)
        {
            var source = records[i];
            copy[i] = new ColonyRecord
            {
                planetId = source.planetId,
                displayName = source.displayName,
                level = source.level,
                buildings = source.buildings == null ? new string[0] : (string[])source.buildings.Clone()
            };
        }
        return copy;
    }

    public static void Restore(ColonyRecord[] saved)
    {
        loaded = true;
        records.Clear();

        if (saved != null)
        {
            foreach (var record in saved)
            {
                if (record == null || string.IsNullOrEmpty(record.planetId)) continue;
                records.Add(new ColonyRecord
                {
                    planetId = record.planetId,
                    displayName = record.displayName,
                    level = Mathf.Max(1, record.level),
                    buildings = record.buildings ?? new string[0]
                });
            }
        }

        Persist();
    }

    static void Persist()
    {
        var chunks = new List<string>(records.Count);
        foreach (var record in records)
        {
            string buildings = record.buildings == null ? "" : string.Join(",", record.buildings);
            chunks.Add($"{record.planetId}|{record.level}|{record.displayName}|{buildings}");
        }

        PlayerPrefs.SetString(KeyState, string.Join(";", chunks));
        PlayerPrefs.Save();
    }
}
