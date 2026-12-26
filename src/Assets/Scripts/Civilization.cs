using UnityEngine;

/// <summary>
/// 文明档案：把「恢复了多少记忆」折成一个 0~100 的数。
///
/// 这是方案里第三个结局（方舟）的门槛，也是唯一一个不靠任何势力关系的终局条件——
/// 玩家可以谁都不讨好，只要把九段记忆全捞回来，依然能走到方舟。
/// 算法故意做得极简：已恢复段数 / 总段数。段数一变，百分比自然跟着变，不需要另存存档。
/// </summary>
public static class Civilization
{
    /// <summary>文明档案完整度（0~100）。索引里每恢复一段，它就往上抬一截。</summary>
    public static int ArchivePercent
    {
        get
        {
            int total = MemoryIndex.TotalCount;
            if (total <= 0) return 0;
            int unlocked = MemoryIndex.UnlockedCount;
            // 四舍五入，避免 8/9 停在 88、最后一段才凑到 100 这种观感问题
            return Mathf.Clamp(Mathf.RoundToInt(unlocked * 100f / total), 0, 100);
        }
    }

    /// <summary>「8/9 段 · 88%」这种给人看的短串。</summary>
    public static string Label =>
        $"{MemoryIndex.UnlockedCount}/{MemoryIndex.TotalCount} 段 · {ArchivePercent}%";
}
