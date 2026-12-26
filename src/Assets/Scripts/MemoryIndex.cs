using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>一段恢复出来的记忆：标题、出处、正文。正文可以长，索引面板会换行显示。</summary>
[Serializable]
public class IndexFragment
{
    public string id = "";
    public string title = "";
    /// <summary>这一页是从哪来的：自检 / 击毁敌舰 / 铁穹条例 / 某份合同……</summary>
    public string source = "";
    public string body = "";
}

[Serializable]
public class IndexBook
{
    public IndexFragment[] fragments = new IndexFragment[0];
}

/// <summary>
/// 记忆索引（M2 后半）：把剧情和合同里「读到过的东西」落成可以回看的页。
///
/// 这一层不改任何玩法流程——它只是给已经在发生的事留一份底稿：
/// 剧情节点念完解锁一页，合同结算解锁一页，玩家在停靠时按 O 翻看。
/// 锁着的页不隐藏，显示成「未恢复」，让人知道还有多少缺口。
/// </summary>
public static class MemoryIndex
{
    public const string File = "index.json";
    const string KeyPrefix = "sb.index.";

    static IndexBook book;
    static bool tried;
    static readonly HashSet<string> unlocked = new HashSet<string>();

    public static IndexBook Book
    {
        get
        {
            if (!tried) Load();
            return book;
        }
    }

    public static IndexFragment[] All => Book.fragments;

    static void Load()
    {
        tried = true;
        book = GameData.LoadTable<IndexBook>(File) ?? new IndexBook();
        if (book.fragments == null) book.fragments = new IndexFragment[0];

        int count = 0;
        var seen = new HashSet<string>();
        foreach (var fragment in book.fragments)
        {
            if (fragment == null || string.IsNullOrEmpty(fragment.id)) continue;
            if (!seen.Add(fragment.id))
            {
                Debug.LogWarning("[Index] 记忆 id 重复：" + fragment.id);
                continue;
            }

            count++;
            if (PlayerPrefs.GetInt(KeyPrefix + fragment.id, 0) == 1) unlocked.Add(fragment.id);
        }

        Debug.Log($"[Index] 已加载 {count} 段记忆，其中已恢复 {unlocked.Count} 段（{File}）");
    }

    public static IndexFragment Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var list = All;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] != null && list[i].id == id) return list[i];
        }
        return null;
    }

    public static bool IsUnlocked(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (!tried) Load();
        return unlocked.Contains(id);
    }

    public static int UnlockedCount
    {
        get
        {
            if (!tried) Load();
            return unlocked.Count;
        }
    }

    public static int TotalCount => All.Length;

    /// <summary>
    /// 解锁一段记忆。已经恢复过就静默返回 false——同一段不会重复播「索引已更新」的提示。
    /// </summary>
    public static bool Unlock(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (!tried) Load();
        if (!unlocked.Add(id)) return false;

        PlayerPrefs.SetInt(KeyPrefix + id, 1);
        PlayerPrefs.Save();

        var fragment = Find(id);
        if (fragment == null)
        {
            Debug.LogWarning("[Index] 解锁了表里不存在的记忆：" + id);
            return true;
        }

        UiFeedback.Toast($"索引更新 · {fragment.title}", UiTheme.Cyan, 2.6f);
        Debug.Log($"[Index] 恢复 {id}（{fragment.title}）{UnlockedCount}/{TotalCount}");

        // 白塔枢机在收同一批档案：你每找回一页，他们就多认你一分（到 +60 封顶，不再往上加）
        int tower = FactionSystem.Value("tower");
        if (tower < 60)
        {
            int gained = FactionSystem.Add("tower", 6);
            tower = FactionSystem.Value("tower");
            Debug.Log($"[Index] 白塔校勘 +{gained}（白塔 {tower} · {FactionSystem.Tier(tower)}）");
            if (tower >= 20) StoryDirector.Signal("tower_archive");
        }
        return true;
    }

    /// <summary>清档（调试用）：所有记忆重新回到未恢复。</summary>
    public static void ResetProgress()
    {
        foreach (var fragment in All)
        {
            if (fragment == null || string.IsNullOrEmpty(fragment.id)) continue;
            PlayerPrefs.DeleteKey(KeyPrefix + fragment.id);
        }
        PlayerPrefs.Save();
        unlocked.Clear();
        tried = true;
        Debug.Log("[Index] 记忆索引已清空");
    }

    /// <summary>取证用：把能解锁的全解锁（含留白的原始编号），只为拍一张满页的图。</summary>
    public static void DebugUnlockAll()
    {
        if (!tried) Load();
        foreach (var fragment in All)
        {
            if (fragment == null || string.IsNullOrEmpty(fragment.id)) continue;
            unlocked.Add(fragment.id);
            PlayerPrefs.SetInt(KeyPrefix + fragment.id, 1);
        }
        PlayerPrefs.Save();
        Debug.Log("[Index] 调试解锁全部记忆 " + UnlockedCount + "/" + TotalCount);
    }
}
