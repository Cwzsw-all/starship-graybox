using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ShipModelEntry
{
    public string id;
    public GameObject prefab;
}

/// <summary>
/// 舰船模型目录：由资产管线（Starship Graybox/资产管线/由全部模型生成舰船预制体）自动生成，
/// 运行时通过 Resources.Load 读取，把舰船 id 映射到对应预制体。
/// </summary>
[CreateAssetMenu(fileName = "ShipModelCatalog", menuName = "Starship Graybox/舰船模型目录")]
public class ShipModelCatalog : ScriptableObject
{
    public List<ShipModelEntry> ships = new List<ShipModelEntry>();

    public GameObject Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (var ship in ships)
        {
            if (ship != null && ship.id == id) return ship.prefab;
        }
        return null;
    }
}
