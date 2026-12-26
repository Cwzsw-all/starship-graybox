using UnityEngine;

/// <summary>
/// 这一局的几笔零账：既不进任务击毁数，也不推任何合同、不掉碎片，
/// 只为了结局末页签名能写出「我干过什么」。
///
/// 为什么不直接塞进 CombatStats：CombatStats 是每局重来的运行时统计（SubsystemRegistration 里清零），
/// 而签名取的是存档里的持久值——玩家中途退出、下次接着飞，这两个数不能归零。
/// 存 PlayerPrefs 而不是 SaveData，和声望 / 合同 / 档案保持同一套账。
/// </summary>
public static class RunStats
{
    const string HeavyKey = "sb.stat.heavy";
    const string PatrolKey = "sb.stat.patrol";

    /// <summary>打沉的重巡（三段式 Boss 那种）数量。</summary>
    public static int HeavyKills => PlayerPrefs.GetInt(HeavyKey, 0);

    /// <summary>把一整支敌对巡逻队打光的次数。</summary>
    public static int PatrolClears => PlayerPrefs.GetInt(PatrolKey, 0);

    public static void AddHeavyKill()
    {
        PlayerPrefs.SetInt(HeavyKey, HeavyKills + 1);
        PlayerPrefs.Save();
    }

    public static void AddPatrolClear()
    {
        PlayerPrefs.SetInt(PatrolKey, PatrolClears + 1);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(HeavyKey);
        PlayerPrefs.DeleteKey(PatrolKey);
        PlayerPrefs.Save();
    }
}
