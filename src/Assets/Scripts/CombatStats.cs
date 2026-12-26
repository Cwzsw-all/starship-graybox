using UnityEngine;

/// <summary>
/// 战斗统计，供 HUD 读取。
/// </summary>
public static class CombatStats
{
    public static int Kills;
    public static int Shots;
    public static int Hits;
    public static int HitsTaken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Kills = 0;
        Shots = 0;
        Hits = 0;
        HitsTaken = 0;
    }
}
