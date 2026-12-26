using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 舰船设计（改造配置）：某型舰船装配的模块组合与配色/挂件。
/// Phase 0 只负责持久化与查询，改造界面在 Phase 1 接入。
/// </summary>
[Serializable]
public class ShipDesign
{
    public string id = "";
    public string name = "标准配置";
    public string shipId = "";
    public string hull = "";
    public string engine = "";
    public string weapon = "";
    public string shield = "";
    public string paint = "默认";
    public string[] attachments = new string[0];

    public string ModuleFor(string slot)
    {
        switch (slot)
        {
            case "hull": return hull;
            case "engine": return engine;
            case "weapon": return weapon;
            case "shield": return shield;
            default: return "";
        }
    }

    public void SetModule(string slot, string moduleId)
    {
        switch (slot)
        {
            case "hull": hull = moduleId ?? ""; break;
            case "engine": engine = moduleId ?? ""; break;
            case "weapon": weapon = moduleId ?? ""; break;
            case "shield": shield = moduleId ?? ""; break;
        }
    }
}

[Serializable]
class DesignTable
{
    public List<ShipDesign> designs = new List<ShipDesign>();
    public string activeId = "";
}

/// <summary>
/// 设计注册表：维护玩家的舰船改造配置，PlayerPrefs 作为运行时缓存，
/// 单槽存档在 SaveData.designs / activeDesignId 中持久化。
/// </summary>
public static class DesignRegistry
{
    public const string DefaultId = "standard";

    const string KeyRegistry = "design.registry";

    static bool loaded;

    public static List<ShipDesign> Designs { get; private set; } = new List<ShipDesign>();
    public static string ActiveDesignId { get; private set; } = "";

    public static ShipDesign Active
    {
        get
        {
            EnsureLoaded();
            return Find(ActiveDesignId) ?? (Designs.Count > 0 ? Designs[0] : null);
        }
    }

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        string raw = PlayerPrefs.GetString(KeyRegistry, "");
        if (!string.IsNullOrEmpty(raw))
        {
            try
            {
                var table = JsonUtility.FromJson<DesignTable>(raw);
                if (table != null)
                {
                    Designs = Sanitize(table.designs);
                    ActiveDesignId = table.activeId ?? "";
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[DesignRegistry] 设计缓存解析失败，使用默认配置：{exception.Message}");
            }
        }

        if (Designs.Count == 0) Designs.Add(CreateDefault());
        if (Find(ActiveDesignId) == null) ActiveDesignId = Designs[0].id;
    }

    public static ShipDesign Find(string id)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var design in Designs)
        {
            if (design.id == id) return design;
        }
        return null;
    }

    /// <summary>
    /// 取某型舰船的改造配置；首次访问时按标准模块创建一套并持久化。
    /// 舰船型号就是配置的归属，换舰后各型舰船互不影响。
    /// </summary>
    public static ShipDesign ForShip(string shipId)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(shipId)) return Active;

        foreach (var design in Designs)
        {
            if (design.shipId == shipId) return design;
        }

        string id = $"design_{shipId}";
        if (Find(id) != null) id = NextId();

        var created = CreateDefault();
        created.id = id;
        created.shipId = shipId;
        created.name = $"{shipId} 配置";

        Designs.Add(created);
        Persist();
        return created;
    }

    /// <summary>新增一套设计并返回它；id 冲突时自动加序号。</summary>
    public static ShipDesign Add(ShipDesign design)
    {
        EnsureLoaded();
        if (design == null) return null;

        if (string.IsNullOrEmpty(design.id)) design.id = NextId();
        else if (Find(design.id) != null) design.id = NextId();

        Designs.Add(design);
        Persist();
        return design;
    }

    public static bool Remove(string id)
    {
        EnsureLoaded();
        if (Designs.Count <= 1) return false;

        int index = Designs.FindIndex(design => design.id == id);
        if (index < 0) return false;

        Designs.RemoveAt(index);
        if (ActiveDesignId == id) ActiveDesignId = Designs[0].id;
        Persist();
        return true;
    }

    public static bool SetActive(string id)
    {
        EnsureLoaded();
        if (Find(id) == null || ActiveDesignId == id) return false;

        ActiveDesignId = id;
        Persist();
        return true;
    }

    public static ShipDesign[] Snapshot()
    {
        EnsureLoaded();
        return Designs.ToArray();
    }

    /// <summary>读档恢复：存档里没有设计时保留默认配置，重复读取结果一致。</summary>
    public static void Restore(ShipDesign[] designs, string activeId)
    {
        loaded = true;

        var restored = Sanitize(designs != null ? new List<ShipDesign>(designs) : null);
        if (restored.Count == 0) restored.Add(CreateDefault());

        Designs = restored;
        ActiveDesignId = Find(activeId) != null ? activeId : Designs[0].id;
        Persist();
    }

    static ShipDesign CreateDefault()
    {
        return new ShipDesign
        {
            id = DefaultId,
            name = "标准配置",
            shipId = "",
            hull = "hull_standard",
            engine = "engine_standard",
            weapon = "weapon_pulse",
            shield = "shield_standard"
        };
    }

    static List<ShipDesign> Sanitize(List<ShipDesign> source)
    {
        var result = new List<ShipDesign>();
        var seen = new HashSet<string>();
        if (source == null) return result;

        foreach (var design in source)
        {
            if (design == null) continue;
            if (string.IsNullOrEmpty(design.id) || !seen.Add(design.id)) continue;
            if (design.attachments == null) design.attachments = new string[0];
            if (string.IsNullOrEmpty(design.name)) design.name = "未命名配置";
            result.Add(design);
        }
        return result;
    }

    static string NextId()
    {
        int index = Designs.Count + 1;
        while (Find($"design_{index}") != null) index++;
        return $"design_{index}";
    }

    public static void Persist()
    {
        var table = new DesignTable { designs = Designs, activeId = ActiveDesignId };
        PlayerPrefs.SetString(KeyRegistry, JsonUtility.ToJson(table));
        PlayerPrefs.Save();
    }
}
