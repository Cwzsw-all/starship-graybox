using System;
using UnityEngine;

/// <summary>行星殖民地状态：记录某颗行星已建成的建筑与等级。</summary>
[Serializable]
public class ColonyRecord
{
    public string planetId = "";
    public string displayName = "";
    public int level = 1;
    public string[] buildings = new string[0];
}

/// <summary>空间站设施状态：记录某座空间站已建成的设施与等级。</summary>
[Serializable]
public class StationModuleState
{
    public string stationId = "";
    public string moduleId = "";
    public int level = 1;
}
