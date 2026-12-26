using System;
using UnityEngine;

/// <summary>建造/改造所需资源：碎片来自击毁敌舰，合金来自殖民地与设施产出。</summary>
[Serializable]
public class ResourceCost
{
    public int fragments;
    public int alloy;

    public ResourceCost()
    {
    }

    public ResourceCost(int fragments, int alloy)
    {
        this.fragments = fragments;
        this.alloy = alloy;
    }

    public bool IsFree => fragments <= 0 && alloy <= 0;
}

/// <summary>
/// 双资源经济：碎片沿用 Progression 的长期进度，合金由殖民地/空间站产出。
/// 合金写入 PlayerPrefs 作为运行时缓存，单槽存档会把当前值写进 SaveData.alloy。
/// </summary>
public static class Economy
{
    const string KeyAlloy = "econ.alloy";

    /// <summary>兑换比例：1 碎片 = 10 合金（集中在这里便于调整）。</summary>
    public const int AlloyPerFragment = 10;

    /// <summary>兑换界面的单次批量：每次消耗 10 碎片。</summary>
    public const int ExchangeBatchFragments = 10;

    /// <summary>殖民地建筑与空间站设施的产出结算周期（秒）。</summary>
    public const float ProductionCycleSeconds = 60f;

    static bool loaded;
    static float productionTimer;

    public static int Alloy { get; private set; }

    public static int Fragments => Progression.Instance != null ? Progression.Instance.Fragments : 0;

    public static void EnsureLoaded()
    {
        if (loaded) return;

        loaded = true;
        Alloy = Mathf.Max(0, PlayerPrefs.GetInt(KeyAlloy, 0));
    }

    public static void AddAlloy(int amount)
    {
        EnsureLoaded();
        if (amount == 0) return;

        Alloy = Mathf.Max(0, Alloy + amount);
        Persist();
    }

    public static bool CanAfford(ResourceCost cost)
    {
        if (cost == null || cost.IsFree) return true;

        EnsureLoaded();
        return Fragments >= cost.fragments && Alloy >= cost.alloy;
    }

    /// <summary>整笔扣费：任一资源不足时不扣除任何资源。</summary>
    public static bool Spend(ResourceCost cost)
    {
        if (cost == null || cost.IsFree) return true;
        if (!CanAfford(cost)) return false;

        if (cost.fragments > 0 && (Progression.Instance == null || !Progression.Instance.SpendFragments(cost.fragments)))
        {
            return false;
        }

        if (cost.alloy > 0)
        {
            Alloy -= cost.alloy;
            Persist();
        }
        return true;
    }

    /// <summary>读档时恢复合金，并同步回 PlayerPrefs（保留旧键）。</summary>
    public static void Restore(int alloy)
    {
        loaded = true;
        Alloy = Mathf.Max(0, alloy);
        Persist();
    }

    /// <summary>体验服用：把合金直接设成指定值（不叠加、不扣费）。</summary>
    public static void DevGrant(int amount)
    {
        loaded = true;
        Alloy = Mathf.Max(0, amount);
        Persist();
    }

    /// <summary>用碎片兑换合金（1 碎片 = 10 合金）；碎片不足时不扣费。</summary>
    public static bool ExchangeFragments(int fragments)
    {
        EnsureLoaded();
        if (fragments <= 0) return false;
        if (Progression.Instance == null || !Progression.Instance.SpendFragments(fragments)) return false;

        AddAlloy(fragments * AlloyPerFragment);
        return true;
    }

    /// <summary>当前已建殖民地/设施每个结算周期的合金产出。</summary>
    public static int ProductionPerCycle(ColonyRecord[] colonies, StationModuleState[] stationModules)
    {
        GameData.EnsureLoaded();

        int total = 0;

        if (colonies != null)
        {
            foreach (var colony in colonies)
            {
                if (colony == null || colony.buildings == null) continue;

                foreach (var buildingId in colony.buildings)
                {
                    var building = FindBuilding(buildingId);
                    if (building != null) total += Mathf.Max(0, building.outputAlloy);
                }
            }
        }

        if (stationModules != null)
        {
            foreach (var module in stationModules)
            {
                if (module == null) continue;

                var record = FindStationModule(module.moduleId);
                if (record != null) total += StationFacilities.OutputAlloy(record, module.level);
            }
        }

        return total;
    }

    /// <summary>
    /// 按真实时间累计产出，每满一个结算周期发放一次合金。
    /// 没有殖民地/设施时产出为 0，不写 PlayerPrefs。
    /// </summary>
    public static void TickProduction(float unscaledDelta, ColonyRecord[] colonies, StationModuleState[] stationModules)
    {
        EnsureLoaded();

        productionTimer += Mathf.Max(0f, unscaledDelta);
        if (productionTimer < ProductionCycleSeconds) return;

        productionTimer -= ProductionCycleSeconds;

        int amount = ProductionPerCycle(colonies, stationModules);
        if (amount > 0) AddAlloy(amount);
    }

    static BuildingRecord FindBuilding(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var building in GameData.Buildings)
        {
            if (building.id == id) return building;
        }
        return null;
    }

    static StationModuleRecord FindStationModule(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var module in GameData.StationModules)
        {
            if (module.id == id) return module;
        }
        return null;
    }

    static void Persist()
    {
        PlayerPrefs.SetInt(KeyAlloy, Alloy);
        PlayerPrefs.Save();
    }
}
