using UnityEngine;

/// <summary>
/// 声望的第二个出口（M2.5）：同盟势力在你出击时真的派人来。
///
/// 第一个出口是"能不能接这单活"（合同门槛），第二个出口得让玩家在驾驶舱里直接看见：
/// 声望 ≥ +60 的那家会派两艘护航舰，挂在编队尾部跟着你打——不用按任何键，也不占编成槽位。
///
/// 只在铁穹 / 商盟 / 星约三家之间挑（HUD 上常驻的那三家）；
/// 白塔与无籍的出场时机还没设计，先不放进候选。
/// </summary>
public static class FactionEscort
{
    public const int Ships = 2;
    public const int AllyThreshold = 60;

    /// <summary>护航舰型号：小队里最常见的「破晓」，模型与属性都现成。</summary>
    public const string ShipId = "dawnstar";

    static readonly string[] Candidates = { "iron", "guild", "pact" };

    static ShipDefinition cachedShip;
    static bool shipTried;

    /// <summary>当前声望最高且到「同盟」的势力；没有就返回 null。</summary>
    public static FactionSystem.Faction Best()
    {
        FactionSystem.Faction best = null;
        int bestValue = AllyThreshold - 1;

        for (int i = 0; i < Candidates.Length; i++)
        {
            int value = FactionSystem.Value(Candidates[i]);
            if (value < AllyThreshold || value <= bestValue) continue;
            bestValue = value;
            best = FactionSystem.Get(Candidates[i]);
        }
        return best;
    }

    public static ShipDefinition Ship
    {
        get
        {
            if (shipTried) return cachedShip;
            shipTried = true;

            GameData.EnsureLoaded();
            for (int i = 0; i < GameData.Ships.Count; i++)
            {
                if (GameData.Ships[i] != null && GameData.Ships[i].id == ShipId)
                {
                    cachedShip = GameData.Ships[i];
                    break;
                }
            }

            // 表里没有就退回舰队池第一艘：宁可用错型号，也别让护航整队消失
            if (cachedShip == null && GameData.Ships.Count > 0) cachedShip = GameData.Ships[0];
            if (cachedShip == null) Debug.LogWarning("[Escort] 找不到可用舰型，护航无法出场");
            return cachedShip;
        }
    }
}
