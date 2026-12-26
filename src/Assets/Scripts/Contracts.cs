using System.Collections.Generic;
using UnityEngine;

/// <summary>合同类型：Cull = 打掉 N 个目标；Hold = 在战区撑住 N 秒。</summary>
public enum ContractKind { Cull, Hold }

public class ContractOffer
{
    public string id;
    public string faction;     // FactionSystem 的 id
    public string title;       // 「护航」「截货」这种短名
    public string broker;      // 雇主联系人（对话模块里的说话人）
    public string brief;       // 一句话动机，写在报价单上
    public ContractKind kind;
    public int target;
    public int reward;
    public int requires;       // 声望下限：低于这个数连报价单都不给看
    public bool outlawOnly;    // 只跟「毁过约的人」做生意：不看声望，只看这一条
    public string group;       // 互斥组：同一批货只能接一份
    public string storyAccept; // 接单时点火的 trigger 名（story.json 里对应节点的 trigger 写成同一个词）
    public string storyDone;   // 结算时点火的 trigger 名
    public string fragmentDone; // 结算后落进记忆索引的页（index.json 的 id）
    public string fragmentFail; // 毁约后落进记忆索引的页；留空表示毁约不留下东西
    public StoryRep[] repAccept;
    public StoryRep[] repDone;
    public StoryRep[] repFail;
}

/// <summary>
/// 合同系统（M2 的第一块）：把声望从「只影响显示」变成「能不能接这单活」。
///
/// 第一幕的核心设计是「同一批货、两份合同」：商盟让你把货驳送过去，星约让你把押运的护航舰打掉。
/// 接了其中一份，另一份立刻被标成「已被另一方买断」，声望也随之偏到一边。
/// 合同只在停靠点接、只在停靠点结算——飞行和战斗里永远不弹任何东西。
/// </summary>
public static class ContractSystem
{
    const string ActiveKey = "sb.contract.active";
    const string ProgressKey = "sb.contract.progress";
    const string DonePrefix = "sb.contract.done.";
    const string FailedPrefix = "sb.contract.failed.";
    const string GroupPrefix = "sb.contract.group.";
    const string OutlawKey = "sb.free.outlaw";

    public static readonly ContractOffer[] Offers =
    {
        new ContractOffer
        {
            id = "guild_convoy", faction = "guild", title = "护航合同", broker = "商盟调度 温叙",
            brief = "三艘货驳要过封锁线，商盟缺护航舰。",
            kind = ContractKind.Hold, target = 150, reward = 2600, requires = 0, group = "convoy",
            storyAccept = "contract_guild_convoy", storyDone = "done_guild_convoy",
            fragmentDone = "frag_manifest",
            repDone = new[] { new StoryRep { id = "guild", delta = 25 }, new StoryRep { id = "pact", delta = -15 } },
            repFail = new[] { new StoryRep { id = "guild", delta = -20 } }
        },
        new ContractOffer
        {
            id = "pact_raid", faction = "pact", title = "截货合同", broker = "星约干事 沙伊",
            brief = "同一批货，星约出价更高：把押运的护航舰打掉。",
            kind = ContractKind.Cull, target = 4, reward = 3200, requires = -60, group = "convoy",
            storyAccept = "contract_pact_raid", storyDone = "done_pact_raid",
            fragmentDone = "frag_pact_ledger",
            repDone = new[] { new StoryRep { id = "pact", delta = 25 }, new StoryRep { id = "guild", delta = -25 } },
            repFail = new[] { new StoryRep { id = "pact", delta = -20 } }
        },
        new ContractOffer
        {
            id = "iron_patrol", faction = "iron", title = "巡防合同", broker = "铁穹中尉 赫连铎",
            brief = "总督区要有人替它清剿这片空域。登记过的单元优先。",
            kind = ContractKind.Cull, target = 6, reward = 2000, requires = 20, group = "",
            storyAccept = "contract_iron_patrol", storyDone = "",
            fragmentDone = "frag_patrol",
            repDone = new[] { new StoryRep { id = "iron", delta = 15 }, new StoryRep { id = "free", delta = -10 } },
            repFail = new[] { new StoryRep { id = "iron", delta = -15 } }
        },
        new ContractOffer
        {
            id = "free_scrap", faction = "free", title = "拾荒合同", broker = "无籍船头 老鸦",
            brief = "战场上飘着值钱的东西，谁捡谁拿，别把追兵引过来。",
            kind = ContractKind.Hold, target = 90, reward = 1800, requires = -100, outlawOnly = true, group = "",
            storyAccept = "contract_free_scrap", storyDone = "",
            fragmentDone = "frag_scrap",
            repDone = new[] { new StoryRep { id = "free", delta = 20 }, new StoryRep { id = "iron", delta = -10 } },
            repFail = new[] { new StoryRep { id = "free", delta = -10 } }
        }
    };

    static bool loaded;
    static string activeId;
    static float progress;

    public static ContractOffer Active
    {
        get
        {
            Load();
            return Find(activeId);
        }
    }

    public static float Progress
    {
        get { Load(); return progress; }
    }

    public static ContractOffer Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < Offers.Length; i++)
        {
            if (Offers[i].id == id) return Offers[i];
        }
        return null;
    }

    static void Load()
    {
        if (loaded) return;
        activeId = PlayerPrefs.GetString(ActiveKey, "");
        progress = PlayerPrefs.GetFloat(ProgressKey, 0f);
        loaded = true;
    }

    static void SaveActive()
    {
        PlayerPrefs.SetString(ActiveKey, activeId ?? "");
        PlayerPrefs.SetFloat(ProgressKey, progress);
        PlayerPrefs.Save();
    }

    public static bool IsDone(string id)
    {
        return !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(DonePrefix + id, 0) == 1;
    }

    public static bool IsFailed(string id)
    {
        return !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(FailedPrefix + id, 0) == 1;
    }

    /// <summary>身上有没有「毁约记录」。无籍团只认这一条，不认声望。</summary>
    public static bool Outlaw => PlayerPrefs.GetInt(OutlawKey, 0) == 1;

    /// <summary>同一批货的另一份合同是否已经被别人买断。</summary>
    public static bool GroupTaken(string group, string exceptId)
    {
        if (string.IsNullOrEmpty(group)) return false;
        string taken = PlayerPrefs.GetString(GroupPrefix + group, "");
        return !string.IsNullOrEmpty(taken) && taken != exceptId;
    }

    /// <summary>能不能接：把原因说清楚，别让玩家只看到一个灰按钮。</summary>
    public static bool CanAccept(ContractOffer offer, out string reason)
    {
        reason = null;
        if (offer == null) { reason = "没有这份合同"; return false; }

        if (Active != null && Active.id != offer.id) { reason = "已有在执行的合同，先结算或放弃"; return false; }
        if (IsDone(offer.id)) { reason = "这份合同已经结算"; return false; }
        if (IsFailed(offer.id)) { reason = "这份合同已经作废"; return false; }
        if (GroupTaken(offer.group, offer.id)) { reason = "已被另一方买断"; return false; }

        if (offer.outlawOnly && !Outlaw)
        {
            reason = "无籍团不跟登记过的人做生意：先毁一次约";
            return false;
        }

        int rep = FactionSystem.Value(offer.faction);
        if (rep < offer.requires)
        {
            var faction = FactionSystem.Get(offer.faction);
            reason = $"{faction.shortName} 声望不足：需要 {FactionSystem.Signed(offer.requires)}，当前 {FactionSystem.Signed(rep)}";
            return false;
        }
        return true;
    }

    public static bool Accept(string id, out string reason)
    {
        Load();
        var offer = Find(id);
        if (!CanAccept(offer, out reason)) return false;

        activeId = id;
        progress = 0f;
        SaveActive();

        if (!string.IsNullOrEmpty(offer.group))
        {
            PlayerPrefs.SetString(GroupPrefix + offer.group, id);
            PlayerPrefs.Save();
        }

        ApplyRep(offer.repAccept, "接单");
        string who = !string.IsNullOrEmpty(offer.broker) ? offer.broker : "合同";
        UiFeedback.Confirm($"{who}：合同已生效 · {offer.title}");
        Debug.Log($"[Contract] 接单 {id}（{offer.title}）声望={FactionSystem.Value(offer.faction)}");

        StoryDirector.Signal(offer.storyAccept);
        return true;
    }

    /// <summary>击毁一个目标（Cull 合同推进）。</summary>
    public static void ReportCull()
    {
        Load();
        var offer = Active;
        if (offer == null || offer.kind != ContractKind.Cull) return;

        progress = Mathf.Min(offer.target, progress + 1f);
        SaveActive();

        if (progress >= offer.target) UiFeedback.Toast("合同目标达成 · 回站结算", UiTheme.Success, 3f);
    }

    /// <summary>在战区停留（Hold 合同推进），由 MissionDirector 在战斗状态里逐帧喂。</summary>
    public static void TickHold(float delta)
    {
        Load();
        var offer = Active;
        if (offer == null || offer.kind != ContractKind.Hold || delta <= 0f) return;
        if (progress >= offer.target) return;

        progress = Mathf.Min(offer.target, progress + delta);
        SaveActive();

        if (progress >= offer.target) UiFeedback.Toast("合同目标达成 · 回站结算", UiTheme.Success, 3f);
    }

    /// <summary>停靠即结算：目标达成就发钱发声望，没达成就只提示还差多少，合同继续挂着。</summary>
    public static void Deliver()
    {
        Load();
        var offer = Active;
        if (offer == null) return;

        if (progress + 0.01f < offer.target)
        {
            UiFeedback.Toast($"合同未完成：{ProgressText(offer)} · 回战区继续", UiTheme.Amber, 2.6f);
            return;
        }

        activeId = "";
        progress = 0f;
        SaveActive();
        PlayerPrefs.SetInt(DonePrefix + offer.id, 1);
        PlayerPrefs.Save();

        Economy.AddAlloy(offer.reward);
        ApplyRep(offer.repDone, "结算");
        UiFeedback.Confirm($"{offer.title}结算：+{offer.reward} 合金");
        Debug.Log($"[Contract] 结算 {offer.id} 奖励={offer.reward} 合金={Economy.Alloy}");

        // 结算单本身也是一页索引：钱到手，纸留下。
        if (!string.IsNullOrEmpty(offer.fragmentDone)) MemoryIndex.Unlock(offer.fragmentDone);

        StoryDirector.Signal(offer.storyDone);
    }

    /// <summary>放弃：声望按合同条款扣，互斥组也一起放掉（对方那边也已经不认你了）。</summary>
    public static void Abandon()
    {
        Load();
        var offer = Active;
        if (offer == null) return;

        activeId = "";
        progress = 0f;
        SaveActive();
        PlayerPrefs.SetInt(FailedPrefix + offer.id, 1);
        PlayerPrefs.Save();

        ApplyRep(offer.repFail, "毁约");
        UiFeedback.Error($"{offer.title}已放弃，对方记下了这次毁约");
        Debug.Log($"[Contract] 放弃 {offer.id}");

        // 毁约这件事会被无籍团听见：他们不看你得罪了谁，只看你肯不肯翻脸
        bool first = !Outlaw;
        PlayerPrefs.SetInt(OutlawKey, 1);
        PlayerPrefs.Save();
        int gained = FactionSystem.Add("free", 5);
        int freeValue = FactionSystem.Value("free");
        if (first)
        {
            UiFeedback.Toast("频道里有人笑了一声：毁约的人，我们这儿有活", UiTheme.Amber, 3.2f);
            Debug.Log($"[Contract] 无籍团开门（毁约记录）· 无籍 {freeValue}（+{gained}）");
            StoryDirector.Signal("free_outlaw");
        }
        else
        {
            Debug.Log($"[Contract] 再次毁约 · 无籍 {freeValue}（+{gained}）");
        }

        if (!string.IsNullOrEmpty(offer.fragmentFail)) MemoryIndex.Unlock(offer.fragmentFail);
    }

    public static string ProgressText(ContractOffer offer)
    {
        if (offer == null) return "-";
        Load();
        if (offer.kind == ContractKind.Cull) return $"击毁 {(int)progress}/{offer.target}";
        return $"护航 {(int)progress}/{offer.target} 秒";
    }

    /// <summary>HUD 一行：没有合同时给「去报价单看看」。</summary>
    public static string StripText()
    {
        var offer = Active;
        if (offer == null) return "合同  空";
        var faction = FactionSystem.Get(offer.faction);
        string tag = faction != null ? faction.shortName : "";
        return $"合同  {tag}{offer.title}  {ProgressText(offer)}";
    }

    static void ApplyRep(StoryRep[] deltas, string reason)
    {
        if (deltas == null || deltas.Length == 0) return;

        var slots = new int[FactionSystem.All.Length];
        for (int i = 0; i < deltas.Length; i++)
        {
            var rep = deltas[i];
            if (rep == null || string.IsNullOrEmpty(rep.id) || rep.delta == 0) continue;

            string id = rep.id;
            int delta = rep.delta;

            int changed = FactionSystem.Add(id, delta);
            int slot = FactionSystem.IndexOfPublic(id);
            if (slot >= 0) slots[slot] += changed;
        }

        string text = FactionSystem.Describe(slots);
        if (!string.IsNullOrEmpty(text)) UiFeedback.Toast($"{reason} · {text}", UiTheme.Amber, 2.8f);
    }

    /// <summary>取证用：把当前合同进度直接拉到目标值（不改玩法路径，只为验证结算）。</summary>
    public static void DebugReachTarget()
    {
        Load();
        var offer = Active;
        if (offer == null) return;

        progress = offer.target;
        SaveActive();
        Debug.Log($"[Contract] 调试拉满 {offer.id} {ProgressText(offer)}");
    }

    /// <summary>清档（调试用）。</summary>
    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(ActiveKey);
        PlayerPrefs.DeleteKey(ProgressKey);
        PlayerPrefs.DeleteKey(OutlawKey);
        foreach (var offer in Offers)
        {
            PlayerPrefs.DeleteKey(DonePrefix + offer.id);
            PlayerPrefs.DeleteKey(FailedPrefix + offer.id);
            if (!string.IsNullOrEmpty(offer.group)) PlayerPrefs.DeleteKey(GroupPrefix + offer.group);
        }
        PlayerPrefs.Save();
        activeId = "";
        progress = 0f;
        loaded = true;
    }
}
