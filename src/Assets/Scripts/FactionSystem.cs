using System;
using UnityEngine;

/// <summary>
/// 六大势力的声望（方案 5.1）：-100~+100，五档。
///
/// 这一版只解决「剧情选择要留下看得见的后果」：数值 + 档位 + HUD 读数，
/// 不做 Warfare tick、不做护航/巡逻刷怪——那些等合同系统落地再接。
/// 所有值落 PlayerPrefs，跟剧情进度一样不进 SaveData，老档不会因缺字段崩。
/// </summary>
public static class FactionSystem
{
    public const string KeyPrefix = "sb.faction.";

    public class Faction
    {
        public string id;
        public string name;
        public string shortName;
        public int initial;
        public bool locked;      // 铸灰者：不可变，永远敌对
        public Color color;
    }

    public static readonly Faction[] All =
    {
        new Faction { id = "iron",  name = "铁穹总督区", shortName = "铁穹", initial = -10, color = new Color(0.78f, 0.62f, 0.42f) },
        new Faction { id = "tower", name = "白塔枢机",   shortName = "白塔", initial = 0,   color = new Color(0.86f, 0.84f, 0.76f) },
        new Faction { id = "guild", name = "环带商盟",   shortName = "商盟", initial = 10,  color = new Color(0.44f, 0.86f, 0.70f) },
        new Faction { id = "free",  name = "碎星无籍团", shortName = "无籍", initial = -30, color = new Color(0.62f, 0.60f, 0.66f) },
        new Faction { id = "pact",  name = "自由星约",   shortName = "星约", initial = -40, color = new Color(0.56f, 0.74f, 0.98f) },
        new Faction { id = "ash",   name = "铸灰者",     shortName = "铸灰", initial = -100, locked = true, color = new Color(0.78f, 0.42f, 0.29f) }
    };

    static int[] values;
    static bool loaded;

    public static Faction Get(string id)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].id == id) return All[i];
        }
        return null;
    }

    static void Load()
    {
        if (loaded) return;

        values = new int[All.Length];
        for (int i = 0; i < All.Length; i++)
        {
            values[i] = PlayerPrefs.GetInt(KeyPrefix + All[i].id, All[i].initial);
        }
        loaded = true;
    }

    static int IndexOf(string id)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].id == id) return i;
        }
        return -1;
    }

    public static int Value(string id)
    {
        Load();
        int index = IndexOf(id);
        return index < 0 ? 0 : values[index];
    }

    /// <summary>改声望，返回实际变化量（锁定的势力返回 0）。</summary>
    public static int Add(string id, int delta)
    {
        Load();
        int index = IndexOf(id);
        if (index < 0 || All[index].locked || delta == 0) return 0;

        int before = values[index];
        values[index] = Mathf.Clamp(before + delta, -100, 100);
        PlayerPrefs.SetInt(KeyPrefix + All[index].id, values[index]);
        PlayerPrefs.Save();
        return values[index] - before;
    }

    public static void Set(string id, int value)
    {
        Load();
        int index = IndexOf(id);
        if (index < 0 || All[index].locked) return;

        values[index] = Mathf.Clamp(value, -100, 100);
        PlayerPrefs.SetInt(KeyPrefix + All[index].id, values[index]);
        PlayerPrefs.Save();
    }

    /// <summary>五档：敌对 / 冷淡 / 中立 / 友好 / 同盟。</summary>
    public static string Tier(int value)
    {
        if (value >= 60) return "同盟";
        if (value >= 20) return "友好";
        if (value > -20) return "中立";
        if (value > -60) return "冷淡";
        return "敌对";
    }

    public static Color TierColor(int value)
    {
        if (value >= 60) return UiTheme.Success;
        if (value >= 20) return UiTheme.Cyan;
        if (value > -20) return UiTheme.TextMuted;
        if (value > -60) return UiTheme.Amber;
        return UiTheme.Danger;
    }

    public static string Signed(int value)
    {
        return value > 0 ? "+" + value : value.ToString();
    }

    /// <summary>把一串变化拼成一句「铁穹 +40  星约 -20」，给 Toast 用。</summary>
    public static string Describe(int[] deltaByIndex)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < All.Length && i < deltaByIndex.Length; i++)
        {
            if (deltaByIndex[i] == 0) continue;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(All[i].shortName).Append(' ').Append(Signed(deltaByIndex[i]));
        }
        return sb.ToString();
    }

    /// <summary>按 id 找下标，给 StoryDirector 批量落声望时用。</summary>
    public static int IndexOfPublic(string id)
    {
        return IndexOf(id);
    }
}
