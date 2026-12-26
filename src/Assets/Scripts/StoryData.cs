using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>一句通讯：谁说的、说什么、什么颜色。台词一律短句，超过 42 字会在日志里报警。</summary>
[Serializable]
public class StoryLine
{
    public string who = "星盒";
    public string text = "";
    /// <summary>可选的说话人颜色 #RRGGBB；留空按默认（星盒青、其他琥珀）。</summary>
    public string color = "";
}

/// <summary>一个选项的声望变动：势力 id + 增减值。</summary>
[Serializable]
public class StoryRep
{
    public string id = "";
    public int delta;
}

/// <summary>
/// 一个选项：文案 + 数值代价 + 声望变动 + 落哪个 flag + 选完立刻接哪段台词。
/// cost 是合金支出（不够时卡不会让你选），rep 逐条落到 FactionSystem。
/// </summary>
[Serializable]
public class StoryChoice
{
    public string text = "";
    public string flag = "";
    public string followup = "";
    public string toast = "";
    public int cost;
    public StoryRep[] rep = new StoryRep[0];
}

/// <summary>
/// 一个剧情节点：什么时候触发、说什么。全部由 story.json 驱动，改文案不用动代码。
/// trigger 取值：boot（开局自检）/ kills（累计击毁数达到 at）/ build（首次建成设施）/
/// launch（机库出击）/ dock（停靠完成）/ boss（重巡进入第 at 段）。
/// requires 指向另一节点的 id，只有那个节点播过，这个节点才会出场。
/// 带 choices 的节点念完不解锁，等玩家在停靠状态做完选择才落账。
/// </summary>
[Serializable]
public class StoryNode
{
    public string id = "";
    public string trigger = "boot";
    public int at;
    public string requires = "";
    public string question = "";
    /// <summary>决策卡右上角显示的对话方；留空则用最后一句台词的说话人。</summary>
    public string who = "";
    /// <summary>这段念完解锁哪一页记忆索引（index.json 里的 id）；留空表示不产出记忆。</summary>
    public string fragment = "";
    public StoryLine[] lines = new StoryLine[0];
    public StoryChoice[] choices = new StoryChoice[0];
}

/// <summary>一章：标题进任务目标卡，objective 决定后续章节目标的文案。</summary>
[Serializable]
public class StoryChapter
{
    public string id = "";
    public string title = "";
    public string objective = "";
    public StoryNode[] nodes = new StoryNode[0];
}

[Serializable]
public class StoryBook
{
    public StoryChapter[] chapters = new StoryChapter[0];
}

/// <summary>story.json 的读取与校验。读表走 GameData 的双路径（桌面 StreamingAssets / WebGL Resources）。</summary>
public static class StoryData
{
    public const string File = "story.json";

    static StoryBook book;
    static bool tried;

    public static StoryBook Book
    {
        get
        {
            if (!tried) Load();
            return book;
        }
    }

    static void Load()
    {
        tried = true;
        book = GameData.LoadTable<StoryBook>(File) ?? new StoryBook();
        if (book.chapters == null) book.chapters = new StoryChapter[0];

        int nodes = 0;
        var seen = new HashSet<string>();

        foreach (var chapter in book.chapters)
        {
            if (chapter == null) continue;
            if (chapter.nodes == null) chapter.nodes = new StoryNode[0];

            foreach (var node in chapter.nodes)
            {
                if (node == null) continue;
                if (string.IsNullOrEmpty(node.id))
                {
                    Debug.LogWarning($"[Story] {chapter.id} 有节点缺 id，已忽略");
                    continue;
                }
                if (!seen.Add(node.id))
                {
                    Debug.LogWarning($"[Story] 节点 id 重复：{node.id}");
                    continue;
                }

                nodes++;
                if (node.lines == null) node.lines = new StoryLine[0];
                if (node.choices == null) node.choices = new StoryChoice[0];

                foreach (var choice in node.choices)
                {
                    if (choice != null && string.IsNullOrEmpty(choice.text))
                    {
                        Debug.LogWarning($"[Story] {node.id} 有选项缺文案，仍会显示为空行");
                    }
                }

                foreach (var line in node.lines)
                {
                    if (line == null) continue;
                    if (string.IsNullOrEmpty(line.text)) continue;
                    // 手机上超过两行会被战斗信息挤掉，读不完等于没写——超过就提醒，不拦。
                    if (line.text.Length > 42)
                    {
                        Debug.LogWarning($"[Story] {node.id} 台词 {line.text.Length} 字，超过 42 字上限：{line.text}");
                    }
                }
            }
        }

        Debug.Log($"[Story] 已加载 {book.chapters.Length} 章、{nodes} 个节点（{File}）");
    }

    /// <summary>把 #RRGGBB 解析成颜色；失败返回 fallback，不抛异常。</summary>
    public static Color ParseColor(string hex, Color fallback)
    {
        if (string.IsNullOrEmpty(hex)) return fallback;
        string text = hex[0] == '#' ? hex.Substring(1) : hex;
        if (text.Length != 6) return fallback;
        try
        {
            int r = Convert.ToInt32(text.Substring(0, 2), 16);
            int g = Convert.ToInt32(text.Substring(2, 2), 16);
            int b = Convert.ToInt32(text.Substring(4, 2), 16);
            return new Color(r / 255f, g / 255f, b / 255f);
        }
        catch
        {
            return fallback;
        }
    }
}
