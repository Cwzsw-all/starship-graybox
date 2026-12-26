using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class EnemyModelEntry
{
    public string id;
    public GameObject prefab;
    /// <summary>模型机鼻是否落在 -Z，需要在挂载时补 180°；玩家舰与 P3 资产不需要，自建敌舰模型需要。</summary>
    public bool flipYaw;
    /// <summary>挂载后是否按模型实际包围盒重设根节点碰撞盒；玩家舰衍生模型比灰盒大，灰盒碰撞盒会明显偏大。</summary>
    public bool fitCollider;
}

/// <summary>
/// 敌舰模型目录：由 Editor 的 EnemyAssetInstaller 生成，运行时从 Resources 读取，
/// 把 enemies.json 里的 modelId 映射到对应预制体。缺项时敌舰保留灰盒外观。
/// </summary>
[CreateAssetMenu(fileName = "EnemyModelCatalog", menuName = "Starship Graybox/敌舰模型目录")]
public class EnemyModelCatalog : ScriptableObject
{
    public List<EnemyModelEntry> enemies = new List<EnemyModelEntry>();

    public EnemyModelEntry FindEntry(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null && enemies[i].id == id) return enemies[i];
        }
        return null;
    }

    public GameObject Find(string id)
    {
        var entry = FindEntry(id);
        return entry != null ? entry.prefab : null;
    }
}
