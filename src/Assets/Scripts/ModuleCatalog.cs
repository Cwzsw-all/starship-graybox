using System.Collections.Generic;
using UnityEngine;

/// <summary>改造后的实际属性：舰船基础值 × 四个槽位模块的乘算结果。</summary>
public class RefitStats
{
    public float maxSpeed = 80f;
    public float maxShield = 100f;
    public float maxHull = 100f;
    public float damage = 20f;
    public float fireInterval = 0.12f;
    public float projectileSpeed = 900f;
    public float projectileLife = 5f;
    public float spread = 0.0018f;
    public float convergence = 350f;
    public float aimAssistRadius = 7f;
    public float aimAssistRange = 600f;

    /// <summary>四槽位叠加后的航速倍率，僚机按同一比例调整。</summary>
    public float speedMultiplier = 1f;
}

/// <summary>
/// 舰船模块目录：只读查询 modules.json 的条目，供改造界面与设计配置使用。
/// 数据缺失时由 GameData 回退到内置默认模块表。
/// </summary>
public static class ModuleCatalog
{
    public static List<ModuleRecord> All
    {
        get
        {
            GameData.EnsureLoaded();
            return GameData.Modules;
        }
    }

    public static ModuleRecord Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var module in All)
        {
            if (module.id == id) return module;
        }
        return null;
    }

    /// <summary>按槽位列举模块（hull / engine / weapon / shield）。</summary>
    public static List<ModuleRecord> ForSlot(string slot)
    {
        var result = new List<ModuleRecord>();
        foreach (var module in All)
        {
            if (module.slot == slot) result.Add(module);
        }
        return result;
    }

    public static ResourceCost CostOf(ModuleRecord module)
    {
        return module == null ? new ResourceCost() : new ResourceCost(module.fragmentCost, module.alloyCost);
    }

    public static bool CanAfford(ModuleRecord module)
    {
        return Economy.CanAfford(CostOf(module));
    }

    /// <summary>巡航系数：整体压低玩家舰航速，做出"星空中缓慢航行"的观感；各舰之间的相对快慢仍保留。</summary>
    public const float CruiseSpeedScale = 0.5f;

    public static string SlotName(string slot)
    {
        switch (slot)
        {
            case "hull": return "船体";
            case "engine": return "引擎";
            case "weapon": return "武器";
            case "shield": return "护盾";
            default: return slot;
        }
    }

    /// <summary>
    /// 计算某型舰船在某套设计下的实际属性。模块倍率按四个槽位连乘；
    /// 武器模块指定了 weapons.json 条目时覆盖舰船原武器，再叠加伤害/射速倍率。
    /// </summary>
    public static RefitStats Evaluate(ShipDefinition ship, ShipDesign design)
    {
        var stats = new RefitStats();
        if (ship == null) return stats;

        float speed = 1f;
        float shield = 1f;
        float hull = 1f;
        float damage = 1f;
        float fireRate = 1f;
        ModuleRecord weaponModule = null;

        foreach (var slot in new[] { "hull", "engine", "weapon", "shield" })
        {
            var module = Find(design != null ? design.ModuleFor(slot) : "");
            if (module == null) continue;

            speed *= Positive(module.speedMultiplier);
            shield *= Positive(module.shieldMultiplier);
            hull *= Positive(module.hullMultiplier);
            damage *= Positive(module.damageMultiplier);
            fireRate *= Positive(module.fireRateMultiplier);

            if (slot == "weapon") weaponModule = module;
        }

        var weapon = weaponModule != null && !string.IsNullOrEmpty(weaponModule.weapon)
            ? GameData.FindWeapon(weaponModule.weapon)
            : null;
        if (weapon == null) weapon = GameData.FindWeapon(ship.weapon);

        stats.speedMultiplier = speed;
        stats.maxSpeed = ship.maxSpeed * speed * CruiseSpeedScale;
        stats.maxShield = ship.maxShield * shield;
        stats.maxHull = ship.maxHull * hull;
        stats.damage = (weapon != null ? weapon.damage : ship.damage) * damage;
        stats.fireInterval = Mathf.Max(0.02f,
            (weapon != null ? weapon.fireInterval : ship.fireInterval) / Mathf.Max(0.01f, fireRate));

        if (weapon != null)
        {
            stats.projectileSpeed = weapon.projectileSpeed;
            stats.projectileLife = weapon.projectileLife;
            stats.spread = weapon.spread;
            stats.convergence = weapon.convergence;
            stats.aimAssistRadius = weapon.aimAssistRadius;
            stats.aimAssistRange = weapon.aimAssistRange;
        }
        else
        {
            stats.projectileSpeed = ship.projectileSpeed;
            stats.projectileLife = ship.projectileLife;
            stats.spread = ship.spread;
            stats.convergence = ship.convergence;
            stats.aimAssistRadius = ship.aimAssistRadius;
            stats.aimAssistRange = ship.aimAssistRange;
        }

        return stats;
    }

    static float Positive(float value)
    {
        return value > 0f ? value : 1f;
    }
}

