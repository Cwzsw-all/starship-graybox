using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>武器表条目：伤害、射速与弹道参数。新增武器只需改 weapons.json。</summary>
[Serializable]
public class WeaponRecord
{
    public string id = "pulse";
    public string displayName = "脉冲炮";
    public float damage = 16f;
    public float fireInterval = 0.10f;
    public float projectileSpeed = 900f;
    public float projectileLife = 5f;
    public float spread = 0.0018f;
    public float convergence = 350f;
    public float aimAssistRadius = 7f;
    public float aimAssistRange = 600f;
}

/// <summary>敌舰原型：速度、站位、火力与重型武器的蓄力齐射参数。</summary>
[Serializable]
public class EnemyRecord
{
    public string id = "scout";
    public string displayName = "无人机";
    /// <summary>武器类型：burst（点射）或 heavy（蓄力齐射）。</summary>
    public string weapon = "burst";
    public float maxHealth = 100f;
    public float speed = 72f;
    public float acceleration = 40f;
    public float standoff = 165f;
    public float heightOffset = 10f;
    public float retargetInterval = 1.2f;
    public float range = 320f;
    public float damage = 12f;
    public float fireInterval = 3f;
    public float projectileSpeed = 220f;
    public float projectileLife = 4f;
    public float aimJitter = 1.2f;
    public float chargeTime = 1.6f;
    public int burstShots = 3;
    public float shotInterval = 0.12f;
    public float cooldown = 3.4f;
    public float spread = 0.022f;
    /// <summary>精细模型 id（EnemyModelCatalog 的键）；留空则保留灰盒外观。</summary>
    public string modelId = "";
    /// <summary>模型在场景里的目标长度（米）；0 表示按模型原始尺寸不缩放。</summary>
    public float length;
}

/// <summary>
/// 舰船模块：改造系统里可更换的部件。slot 为 hull / engine / weapon / shield，
/// 属性以乘算方式叠加到舰船基础值上，成本由碎片 + 合金两种资源构成。
/// </summary>
[Serializable]
public class ModuleRecord
{
    public string id = "";
    public string displayName = "";
    public string slot = "engine";
    public string rarity = "普通";
    public int fragmentCost;
    public int alloyCost;
    public float speedMultiplier = 1f;
    public float shieldMultiplier = 1f;
    public float hullMultiplier = 1f;
    public float damageMultiplier = 1f;
    public float fireRateMultiplier = 1f;
    /// <summary>可选：装配后覆盖舰船武器（对应 weapons.json 的 id），留空表示保持原武器。</summary>
    public string weapon = "";
    public string description = "";
}

/// <summary>行星殖民地的可建造建筑：建造成本、工期与资源产出。</summary>
[Serializable]
public class BuildingRecord
{
    public string id = "";
    public string displayName = "";
    public string category = "industry";
    public int fragmentCost;
    public int alloyCost;
    public int buildSeconds = 30;
    public int outputFragments;
    public int outputAlloy;
    public int maxLevel = 3;
    public string description = "";
}

/// <summary>空间站可建造设施：改造船坞、贸易站、模块实验室等。</summary>
[Serializable]
public class StationModuleRecord
{
    public string id = "";
    public string displayName = "";
    public string category = "facility";
    public int fragmentCost;
    public int alloyCost;
    public int buildSeconds = 45;
    /// <summary>建成后每个结算周期产出的合金。</summary>
    public int outputAlloy;
    /// <summary>平台类设施提供的结构强度。</summary>
    public float hullBonus;
    /// <summary>护盾模块提供的空间站护盾上限。</summary>
    public float shieldBonus;
    /// <summary>武器模块的单发伤害（0 表示不武装）。</summary>
    public float weaponDamage;
    public float weaponRange = 700f;
    public float weaponInterval = 1.1f;
    public string[] requires = new string[0];
    public string description = "";
}

[Serializable]
class ShipTable
{
    public List<ShipDefinition> ships = new List<ShipDefinition>();
}

[Serializable]
class WeaponTable
{
    public List<WeaponRecord> weapons = new List<WeaponRecord>();
}

[Serializable]
class EnemyTable
{
    public List<EnemyRecord> enemies = new List<EnemyRecord>();
    public List<DifficultyStage> stages = new List<DifficultyStage>();
}

[Serializable]
class ModuleTable
{
    public List<ModuleRecord> modules = new List<ModuleRecord>();
}

[Serializable]
class BuildingTable
{
    public List<BuildingRecord> buildings = new List<BuildingRecord>();
}

[Serializable]
class StationModuleTable
{
    public List<StationModuleRecord> stationModules = new List<StationModuleRecord>();
}

/// <summary>
/// 数据驱动的舰船/武器表：从 StreamingAssets/Data 读取 JSON。
/// 新增舰船或武器只需编辑数据表，不改代码；文件缺失或解析失败时回退到内置默认表。
/// </summary>
public static class GameData
{
    public const string ShipFile = "ships.json";
    public const string WeaponFile = "weapons.json";
    public const string EnemyFile = "enemies.json";
    public const string ModuleFile = "modules.json";
    public const string BuildingFile = "buildings.json";
    public const string StationModuleFile = "station_modules.json";

    public static List<ShipDefinition> Ships { get; private set; } = new List<ShipDefinition>();
    public static List<WeaponRecord> Weapons { get; private set; } = new List<WeaponRecord>();
    public static List<EnemyRecord> Enemies { get; private set; } = new List<EnemyRecord>();
    public static List<DifficultyStage> Stages { get; private set; } = new List<DifficultyStage>();
    public static List<ModuleRecord> Modules { get; private set; } = new List<ModuleRecord>();
    public static List<BuildingRecord> Buildings { get; private set; } = new List<BuildingRecord>();
    public static List<StationModuleRecord> StationModules { get; private set; } = new List<StationModuleRecord>();

    /// <summary>最近一次加载的问题描述，供调试查看。</summary>
    public static string LastError { get; private set; } = "";

    public static bool Loaded { get; private set; }

    public static string DataDirectory =>
        Path.Combine(Application.streamingAssetsPath, "Data");

    public static void EnsureLoaded()
    {
        if (Loaded) return;
        Loaded = true;

        Weapons = new List<WeaponRecord>();
        foreach (var weapon in ReadTable<WeaponTable>(WeaponFile)?.weapons ?? new List<WeaponRecord>())
        {
            if (weapon == null || string.IsNullOrEmpty(weapon.id)) continue;
            if (FindWeapon(weapon.id) != null)
            {
                Debug.LogWarning($"[GameData] 武器 id 重复，已忽略：{weapon.id}");
                continue;
            }
            Weapons.Add(weapon);
        }

        if (Weapons.Count == 0)
        {
            Weapons = DefaultWeapons();
            Debug.LogWarning($"[GameData] 未读到武器表，使用内置默认武器。{LastError}");
        }

        Ships = new List<ShipDefinition>();
        foreach (var ship in ReadTable<ShipTable>(ShipFile)?.ships ?? new List<ShipDefinition>())
        {
            if (ship == null || string.IsNullOrEmpty(ship.displayName)) continue;
            Ships.Add(ship);
        }

        if (Ships.Count == 0)
        {
            Ships = DefaultShips();
            Debug.LogWarning($"[GameData] 未读到舰船表，使用内置默认舰船。{LastError}");
        }

        foreach (var ship in Ships) BindWeapon(ship);

        var enemyTable = ReadTable<EnemyTable>(EnemyFile);

        Enemies = new List<EnemyRecord>();
        foreach (var enemy in enemyTable?.enemies ?? new List<EnemyRecord>())
        {
            if (enemy == null || string.IsNullOrEmpty(enemy.id)) continue;
            if (FindEnemy(enemy.id) != null)
            {
                Debug.LogWarning($"[GameData] 敌舰 id 重复，已忽略：{enemy.id}");
                continue;
            }
            Enemies.Add(enemy);
        }

        if (Enemies.Count == 0)
        {
            Enemies = DefaultEnemies();
            Debug.LogWarning($"[GameData] 未读到敌舰表，使用内置默认敌舰。{LastError}");
        }

        Stages = new List<DifficultyStage>();
        foreach (var stage in enemyTable?.stages ?? new List<DifficultyStage>())
        {
            if (stage != null) Stages.Add(stage);
        }

        if (Stages.Count == 0) Stages = DefaultStages();

        Modules = ReadRecords<ModuleTable, ModuleRecord>(ModuleFile, table => table.modules,
            item => item.id, DefaultModules);

        Buildings = ReadRecords<BuildingTable, BuildingRecord>(BuildingFile, table => table.buildings,
            item => item.id, DefaultBuildings);

        StationModules = ReadRecords<StationModuleTable, StationModuleRecord>(StationModuleFile,
            table => table.stationModules, item => item.id, DefaultStationModules);

        Debug.Log($"[GameData] 已加载舰船 {Ships.Count} 种、武器 {Weapons.Count} 种、敌舰 {Enemies.Count} 种、难度 {Stages.Count} 阶段、" +
                  $"模块 {Modules.Count} 个、建筑 {Buildings.Count} 种、空间站设施 {StationModules.Count} 种（{DataDirectory}）");
    }

    /// <summary>读取记录表并按 id 去重；缺失或为空时回退到内置默认表。</summary>
    static List<T> ReadRecords<TTable, T>(string file, Func<TTable, List<T>> select,
        Func<T, string> key, Func<List<T>> fallback) where TTable : class
    {
        var result = new List<T>();
        var seen = new HashSet<string>();
        var table = ReadTable<TTable>(file);

        foreach (var item in (table != null ? select(table) : null) ?? new List<T>())
        {
            if (item == null) continue;

            string id = key(item);
            if (string.IsNullOrEmpty(id)) continue;
            if (!seen.Add(id))
            {
                Debug.LogWarning($"[GameData] {file} 中存在重复 id，已忽略：{id}");
                continue;
            }
            result.Add(item);
        }

        if (result.Count == 0)
        {
            Debug.LogWarning($"[GameData] 未读到 {file}，使用内置默认表。{LastError}");
            return fallback();
        }
        return result;
    }

    public static EnemyRecord FindEnemy(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var enemy in Enemies)
        {
            if (enemy.id == id) return enemy;
        }
        return null;
    }

    public static WeaponRecord FindWeapon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var weapon in Weapons)
        {
            if (weapon.id == id) return weapon;
        }
        return null;
    }

    /// <summary>把舰船引用的武器参数解析到运行时字段；引用无效时退回第一件武器。</summary>
    static void BindWeapon(ShipDefinition ship)
    {
        var weapon = FindWeapon(ship.weapon) ?? (Weapons.Count > 0 ? Weapons[0] : new WeaponRecord());
        if (FindWeapon(ship.weapon) == null)
        {
            Debug.LogWarning($"[GameData] 舰船 {ship.displayName} 引用了未知武器「{ship.weapon}」，已回退到 {weapon.id}");
        }

        ship.damage = weapon.damage;
        ship.fireInterval = weapon.fireInterval;
        ship.projectileSpeed = weapon.projectileSpeed;
        ship.projectileLife = weapon.projectileLife;
        ship.spread = weapon.spread;
        ship.convergence = weapon.convergence;
        ship.aimAssistRadius = weapon.aimAssistRadius;
        ship.aimAssistRange = weapon.aimAssistRange;
    }

    /// <summary>给剧情等外部表复用同一套双路径读取（桌面 StreamingAssets 优先，WebGL 走 Resources）。</summary>
    public static T LoadTable<T>(string file) where T : class => ReadTable<T>(file);

    static T ReadTable<T>(string file) where T : class
    {
        // WebGL 里 streamingAssetsPath 是 URL，File.Exists / ReadAllText 一定失败，
        // 所以数据表在 Resources/Data 下放了一份同名副本，WebGL 直接走 TextAsset 同步读取。
        // 桌面端仍优先读 StreamingAssets，方便改表热更、不重打包。
#if UNITY_WEBGL && !UNITY_EDITOR
        return ReadTableFromResources<T>(file);
#else
        string path = Path.Combine(DataDirectory, file);
        try
        {
            if (File.Exists(path))
            {
                var table = JsonUtility.FromJson<T>(File.ReadAllText(path));
                if (table == null) LastError = $"数据表为空或格式错误：{path}";
                return table;
            }

            var fallback = ReadTableFromResources<T>(file);
            if (fallback == null && string.IsNullOrEmpty(LastError)) LastError = $"未找到数据表 {path}";
            return fallback;
        }
        catch (Exception e)
        {
            LastError = $"读取 {path} 失败：{e.Message}";
            Debug.LogWarning($"[GameData] {LastError}");
            return ReadTableFromResources<T>(file);
        }
#endif
    }

    /// <summary>从 Resources/Data/&lt;文件名&gt; 读数据表（WebGL 主路径，桌面端作兜底）。</summary>
    static T ReadTableFromResources<T>(string file) where T : class
    {
        string assetPath = "Data/" + Path.GetFileNameWithoutExtension(file);
        var asset = Resources.Load<TextAsset>(assetPath);
        if (asset == null)
        {
            LastError = $"未找到资源数据表 Resources/{assetPath}";
            return null;
        }

        try
        {
            var table = JsonUtility.FromJson<T>(asset.text);
            if (table == null) LastError = $"资源数据表为空或格式错误：Resources/{assetPath}";
            return table;
        }
        catch (Exception e)
        {
            LastError = $"解析 Resources/{assetPath} 失败：{e.Message}";
            Debug.LogWarning($"[GameData] {LastError}");
            return null;
        }
    }

    static List<WeaponRecord> DefaultWeapons()
    {
        return new List<WeaponRecord>
        {
            new WeaponRecord
            {
                id = "pulse", displayName = "脉冲炮", damage = 16f, fireInterval = 0.10f, projectileSpeed = 900f
            }
        };
    }

    static List<EnemyRecord> DefaultEnemies()
    {
        return new List<EnemyRecord>
        {
            new EnemyRecord
            {
                id = "scout", displayName = "无人机", weapon = "burst",
                maxHealth = 100f, speed = 72f, acceleration = 40f, standoff = 165f,
                heightOffset = 10f, retargetInterval = 1.2f,
                range = 320f, damage = 12f, fireInterval = 3f,
                projectileSpeed = 220f, projectileLife = 4f, aimJitter = 1.2f
            },
            new EnemyRecord
            {
                id = "cruiser", displayName = "重型巡洋舰", weapon = "heavy",
                maxHealth = 320f, speed = 22f, acceleration = 9f, standoff = 260f,
                heightOffset = 22f, retargetInterval = 1.6f,
                range = 400f, damage = 14f, projectileSpeed = 240f, projectileLife = 4f,
                aimJitter = 0.6f, chargeTime = 1.6f, burstShots = 3, shotInterval = 0.12f,
                cooldown = 3.4f, spread = 0.022f
            }
        };
    }

    static List<DifficultyStage> DefaultStages()
    {
        return new List<DifficultyStage>
        {
            new DifficultyStage { label = "T1", killsRequired = 0, droneCount = 4, heavyCount = 0, healthMultiplier = 1f, damageMultiplier = 0.65f },
            new DifficultyStage { label = "T2", killsRequired = 2, droneCount = 6, heavyCount = 0, healthMultiplier = 1.3f, damageMultiplier = 0.9f },
            new DifficultyStage { label = "T3", killsRequired = 4, droneCount = 6, heavyCount = 1, healthMultiplier = 1.7f, damageMultiplier = 1.25f },
            new DifficultyStage { label = "T4", killsRequired = 5, droneCount = 6, heavyCount = 2, healthMultiplier = 2.2f, damageMultiplier = 1.4f }
        };
    }

    static List<ModuleRecord> DefaultModules()
    {
        return new List<ModuleRecord>
        {
            new ModuleRecord
            {
                id = "engine_standard", displayName = "标准引擎", slot = "engine", rarity = "普通",
                description = "出厂配置，无额外加减成"
            },
            new ModuleRecord
            {
                id = "engine_ion", displayName = "离子推进器", slot = "engine", rarity = "稀有",
                fragmentCost = 60, alloyCost = 40, speedMultiplier = 1.15f,
                description = "提高 15% 最大航速"
            },
            new ModuleRecord
            {
                id = "weapon_pulse", displayName = "脉冲阵列", slot = "weapon", rarity = "普通",
                description = "出厂配置，保持舰船原有武器"
            },
            new ModuleRecord
            {
                id = "weapon_lance", displayName = "长矛速射炮", slot = "weapon", rarity = "稀有",
                fragmentCost = 70, alloyCost = 45, damageMultiplier = 1.15f, fireRateMultiplier = 1.1f,
                weapon = "lance", description = "伤害 +15%，射速 +10%"
            },
            new ModuleRecord
            {
                id = "shield_standard", displayName = "标准护盾", slot = "shield", rarity = "普通",
                description = "出厂配置，无额外加减成"
            },
            new ModuleRecord
            {
                id = "shield_aegis", displayName = "神盾发生器", slot = "shield", rarity = "史诗",
                fragmentCost = 140, alloyCost = 110, shieldMultiplier = 1.3f,
                description = "护盾上限 +30%"
            },
            new ModuleRecord
            {
                id = "hull_standard", displayName = "标准船体", slot = "hull", rarity = "普通",
                description = "出厂配置，无额外加减成"
            },
            new ModuleRecord
            {
                id = "hull_plating", displayName = "复合装甲", slot = "hull", rarity = "稀有",
                fragmentCost = 80, alloyCost = 60, hullMultiplier = 1.2f, speedMultiplier = 0.95f,
                description = "船体 +20%，航速 -5%"
            },
            new ModuleRecord
            {
                id = "hull_light", displayName = "轻量化船体", slot = "hull", rarity = "普通",
                fragmentCost = 40, alloyCost = 25, hullMultiplier = 0.9f, speedMultiplier = 1.1f,
                description = "航速 +10%，船体 -10%"
            }
        };
    }

    static List<BuildingRecord> DefaultBuildings()
    {
        return new List<BuildingRecord>
        {
            new BuildingRecord
            {
                id = "mine", displayName = "采矿站", category = "industry",
                fragmentCost = 80, alloyCost = 60, buildSeconds = 30, outputAlloy = 4,
                description = "持续产出合金"
            },
            new BuildingRecord
            {
                id = "refinery", displayName = "精炼厂", category = "industry",
                fragmentCost = 120, alloyCost = 90, buildSeconds = 45, outputAlloy = 8,
                description = "提高合金产出效率"
            },
            new BuildingRecord
            {
                id = "shipyard", displayName = "轨道船坞", category = "military",
                fragmentCost = 200, alloyCost = 150, buildSeconds = 60,
                description = "解锁该行星的舰船改造与建造"
            },
            new BuildingRecord
            {
                id = "defense", displayName = "防空炮台", category = "military",
                fragmentCost = 100, alloyCost = 70, buildSeconds = 40,
                description = "提升殖民地防御，减少袭击损失"
            }
        };
    }

    static List<StationModuleRecord> DefaultStationModules()
    {
        return new List<StationModuleRecord>
        {
            new StationModuleRecord
            {
                id = "platform", displayName = "空间站平台", category = "structure",
                fragmentCost = 5, alloyCost = 0, buildSeconds = 30, hullBonus = 600f,
                description = "扩建停靠平台，空间站结构强度 +600"
            },
            new StationModuleRecord
            {
                id = "refinery", displayName = "合金加工厂", category = "industry",
                fragmentCost = 8, alloyCost = 0, buildSeconds = 45, outputAlloy = 6,
                description = "每个结算周期产出 6 合金，并解锁碎片兑换合金"
            },
            new StationModuleRecord
            {
                id = "shipyard", displayName = "舰船建造厂", category = "military",
                fragmentCost = 12, alloyCost = 60, buildSeconds = 60,
                requires = new[] { "platform" },
                description = "解锁舰船建造与改装（停靠后可打开改造界面）"
            },
            new StationModuleRecord
            {
                id = "weapon", displayName = "空间站武器模块", category = "military",
                fragmentCost = 10, alloyCost = 40, buildSeconds = 50,
                weaponDamage = 26f, weaponRange = 700f, weaponInterval = 1.1f,
                requires = new[] { "platform" },
                description = "加装自动炮塔，攻击 700m 内的敌舰"
            },
            new StationModuleRecord
            {
                id = "shield", displayName = "空间站护盾模块", category = "defense",
                fragmentCost = 15, alloyCost = 80, buildSeconds = 70, shieldBonus = 800f,
                requires = new[] { "platform" },
                description = "空间站护盾 +800，脱战后自动回复"
            }
        };
    }

    static List<ShipDefinition> DefaultShips()
    {
        return new List<ShipDefinition>
        {
            new ShipDefinition
            {
                id = "dawnstar", displayName = "晨星级 护卫舰", shortName = "晨星级", rarity = "普通", weight = 40,
                maxSpeed = 96f, maxShield = 90f, maxHull = 90f, visualScale = 0.9f, perk = "高速拦截", weapon = "pulse"
            },
            new ShipDefinition
            {
                id = "spearhead", displayName = "长矛级 驱逐舰", shortName = "长矛级", rarity = "普通", weight = 26,
                maxSpeed = 84f, maxShield = 115f, maxHull = 110f, visualScale = 1f, perk = "均衡火力", weapon = "lance"
            },
            new ShipDefinition
            {
                id = "bulwark", displayName = "壁垒级 巡洋舰", shortName = "壁垒级", rarity = "稀有", weight = 14,
                maxSpeed = 70f, maxShield = 175f, maxHull = 145f, visualScale = 1.15f, perk = "重装护盾", weapon = "guardian"
            },
            new ShipDefinition
            {
                id = "titan", displayName = "泰坦级 战列舰", shortName = "泰坦级", rarity = "史诗", weight = 5,
                maxSpeed = 60f, maxShield = 250f, maxHull = 205f, visualScale = 3.6f, perk = "主炮齐射", weapon = "titan"
            },
            new ShipDefinition
            {
                id = "swarm", displayName = "蜂群级 护卫舰", shortName = "蜂群级", rarity = "普通", weight = 22,
                maxSpeed = 112f, maxShield = 70f, maxHull = 75f, visualScale = 0.8f, perk = "蜂群突袭", weapon = "swarm"
            },
            new ShipDefinition
            {
                id = "daybreak", displayName = "破晓级 突击舰", shortName = "破晓级", rarity = "稀有", weight = 10,
                maxSpeed = 88f, maxShield = 105f, maxHull = 120f, visualScale = 1.05f, perk = "突击火力", weapon = "dawn"
            }
        };
    }
}
