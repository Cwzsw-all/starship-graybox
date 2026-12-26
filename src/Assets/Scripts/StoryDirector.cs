using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 剧情总控：监听游戏里已经在发生的事情（开局、击毁、建造、出击、Boss 换段），
/// 从 story.json 里挑出该出场的节点，把台词一句句送进左侧通讯窗。
///
/// 设计原则：剧情只「借用」现成事件，不改任务流程、不暂停、不弹窗、不夺输入。
/// 玩家可以完全不理字幕照常打，剧情照样往下走；进度写在 PlayerPrefs，重开不重播。
/// </summary>
[DefaultExecutionOrder(140)]
public class StoryDirector : MonoBehaviour
{
    public static StoryDirector Instance { get; private set; }

    const string NodeKeyPrefix = "sb.story.node.";
    const string KillKey = "sb.story.kills";
    const string FlagKeyPrefix = "sb.story.flag.";

    static int kills;
    static bool booted;
    static readonly HashSet<string> played = new HashSet<string>();
    static bool loadedProgress;

    readonly Queue<StoryNode> queue = new Queue<StoryNode>();
    StoryNode node;
    StoryNode pendingChoice;
    int lineIndex;
    float nextLineAt;

    float awakeAt;
    float nextMissionFindAt;
    float choiceWaitLoggedAt;
    bool choiceHintShown;
    MissionDirector mission;

    /// <summary>任务目标卡左上角的小标题：有剧情时显示章节名，没有就还是「任务目标」。</summary>
    public static string Headline
    {
        get
        {
            LoadProgress();
            return string.IsNullOrEmpty(headline) ? "任务目标" : headline;
        }
    }

    static string headline;

    /// <summary>按「已播到的最远章节」刷新小标题，只在进度变化时算一次，不在每帧拼字符串。</summary>
    static void RefreshChapter()
    {
        StoryChapter latest = null;

        foreach (var chapter in StoryData.Book.chapters)
        {
            if (chapter?.nodes == null) continue;
            foreach (var candidate in chapter.nodes)
            {
                if (candidate != null && played.Contains(candidate.id)) latest = chapter;
            }
        }

        headline = latest == null ? null : $"{latest.title} // 任务目标";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        Ensure();
    }

    public static StoryDirector Ensure()
    {
        if (Instance != null) return Instance;

        var host = new GameObject("StoryDirector");
        DontDestroyOnLoad(host);
        var director = host.AddComponent<StoryDirector>();
        CommPanel.Ensure();
        return director;
    }

    void Awake()
    {
        Instance = this;
        awakeAt = Time.unscaledTime;
        LoadProgress();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        float now = Time.unscaledTime;

        // 标题界面/暂停菜单期间整体挂起：不念、不推进，回来接着念，不会一口气补播。
        if (BootScreen.IsOpen || PauseMenu.IsOpen)
        {
            nextLineAt += Time.unscaledDeltaTime;
            awakeAt += Time.unscaledDeltaTime;
            return;
        }

        // 开场自检：等跃迁结束、真正进战斗的那一下开始念。
        // 不能只等标题界面——小游戏里冷启动的加载画面盖在游戏上，按时间触发会把整段序章念在
        // 玩家还看不见的时候。读 MissionDirector 的阶段最稳：Jumping 结束才算「玩家到了」。
        if (!booted && now - awakeAt > 0.8f)
        {
            if (mission == null && now - awakeAt > 1.2f) mission = FindObjectOfType<MissionDirector>();
            bool playable = mission != null
                ? mission.Current != MissionDirector.State.Jumping
                : now - awakeAt > 8f;

            if (playable)
            {
                booted = true;
                Fire("boot", 0);
            }
        }

        // 有待决的问题：玩家一靠站（机库里，绝对安全）就把决策卡推上去，战斗中绝不弹。
        if (pendingChoice != null && !ChoiceCard.IsOpen)
        {
            // 任务脚本可能在场景加载后才生成，找一次找不到不能就此认定「没有」——
            // 否则决策卡永远等不到 Docked（真机首测就是这里卡住）。
            if (mission == null && now >= nextMissionFindAt)
            {
                mission = FindObjectOfType<MissionDirector>();
                nextMissionFindAt = now + 1f;
            }

            if (mission != null && mission.Current == MissionDirector.State.Docked) OpenChoice(pendingChoice);
            else
            {
                // 在飞的时候不弹卡，但要让人知道「有人等你回话」，否则玩家不知道要回去靠站
                if (!choiceHintShown)
                {
                    choiceHintShown = true;
                    UiFeedback.Toast("通讯请求待接入 · 靠站后可答复", UiTheme.Cyan, 3f);
                }

                if (now - choiceWaitLoggedAt > 3f)
                {
                    choiceWaitLoggedAt = now;
                    Debug.Log("[Story] 待决问题挂在停靠口：" + (mission != null ? mission.Current.ToString() : "任务脚本未找到"));
                }
            }
            return;
        }

        if (node == null)
        {
            if (queue.Count == 0) return;
            Begin(queue.Dequeue());
            return;
        }

        if (now < nextLineAt) return;

        if (lineIndex >= node.lines.Length)
        {
            End();
            return;
        }

        StoryLine line = node.lines[lineIndex++];
        if (line == null || string.IsNullOrEmpty(line.text))
        {
            nextLineAt = now;
            return;
        }

        Color color = StoryData.ParseColor(line.color,
            line.who == "星盒" ? UiTheme.Cyan : UiTheme.Amber);
        float hold = HoldFor(line.text);

        CommPanel.Show(line.who, line.text, color, hold);
        nextLineAt = now + CommPanel.Duration(line.text, hold);
    }

    static float HoldFor(string text)
    {
        // 短句快过、长句略停，整体压在 2.6 秒内——字幕是背景信息，不是朗读会。
        return Mathf.Clamp(1.0f + text.Length * 0.02f, 1.0f, 2.6f);
    }

    void Begin(StoryNode started)
    {
        node = started;
        lineIndex = 0;
        nextLineAt = Time.unscaledTime + 0.15f;
        Debug.Log("[Story] 起节点 " + started.id + "（台词 " + started.lines.Length + "）");
    }

    void End()
    {
        if (node == null) return;

        // 带选项的节点：念完先挂着，等玩家在停靠状态做完选择才落账（中途退出就重播）。
        if (node.choices != null && node.choices.Length > 0)
        {
            pendingChoice = node;
            node = null;
            return;
        }

        FinishNode(node);
        node = null;
    }

    void FinishNode(StoryNode finished)
    {
        if (finished == null) return;
        played.Add(finished.id);
        PlayerPrefs.SetInt(NodeKeyPrefix + finished.id, 1);
        PlayerPrefs.Save();
        RefreshChapter();

        // 这段念完顺带落一页索引：剧情负责「发生」，索引负责「留下」。
        if (!string.IsNullOrEmpty(finished.fragment)) MemoryIndex.Unlock(finished.fragment);
    }

    /// <summary>把待决问题交给决策卡；选中后落 flag、扣合金、改声望、播后续台词、再给节点记账。</summary>
    void OpenChoice(StoryNode target)
    {
        var picks = new string[target.choices.Length];
        for (int i = 0; i < target.choices.Length; i++)
        {
            var choice = target.choices[i];
            if (choice == null) { picks[i] = "……"; continue; }

            // 有代价的选项把「要花多少 / 手里有多少」直接写在选项上，免得玩家点完才知道不够
            picks[i] = choice.cost > 0
                ? $"{choice.text}（需 {choice.cost} 合金 · 持有 {Economy.Alloy}）"
                : choice.text;
        }

        string who = !string.IsNullOrEmpty(target.who)
            ? target.who
            : (target.lines != null && target.lines.Length > 0 ? target.lines[target.lines.Length - 1].who : "通讯");
        string question = string.IsNullOrEmpty(target.question) ? "你打算怎么回应？" : target.question;

        ChoiceCard.Show(who, question, picks, index => Decide(target, index), index => Validate(target, index));
    }

    /// <summary>选之前先验：合金不够就当场拦下来，卡不关，让玩家去攒钱而不是误触扣光。</summary>
    static string Validate(StoryNode target, int index)
    {
        if (index < 0 || index >= target.choices.Length) return null;

        var pick = target.choices[index];
        if (pick == null || pick.cost <= 0) return null;
        if (Economy.Alloy >= pick.cost) return null;

        return $"合金不足：还差 {pick.cost - Economy.Alloy}";
    }

    void Decide(StoryNode target, int index)
    {
        pendingChoice = null;
        choiceHintShown = false;

        if (index >= 0 && index < target.choices.Length)
        {
            var pick = target.choices[index];
            if (pick != null)
            {
                // 代价放在最前：验过一遍，这里再兜一次，避免别的路径绕开校验
                if (pick.cost > 0)
                {
                    if (Economy.Alloy < pick.cost)
                    {
                        UiFeedback.Toast($"合金不足：还差 {pick.cost - Economy.Alloy}", UiTheme.Danger, 2.6f);
                        pendingChoice = target;   // 没选成，问题还挂着
                        return;
                    }
                    Economy.AddAlloy(-pick.cost);
                }

                if (!string.IsNullOrEmpty(pick.flag))
                {
                    PlayerPrefs.SetInt(FlagKeyPrefix + pick.flag, 1);
                    PlayerPrefs.Save();
                }

                // 声望：只记实际变化量，同一条选项里的增减一起拼进 Toast
                var deltas = new int[FactionSystem.All.Length];
                if (pick.rep != null)
                {
                    for (int r = 0; r < pick.rep.Length; r++)
                    {
                        var rep = pick.rep[r];
                        if (rep == null || string.IsNullOrEmpty(rep.id)) continue;

                        int changed = FactionSystem.Add(rep.id, rep.delta);
                        int slot = FactionSystem.IndexOfPublic(rep.id);
                        if (slot >= 0) deltas[slot] += changed;
                    }
                }

                string repText = FactionSystem.Describe(deltas);
                string toast = pick.toast;
                if (!string.IsNullOrEmpty(repText)) toast = string.IsNullOrEmpty(toast) ? repText : toast + " · " + repText;
                if (!string.IsNullOrEmpty(toast)) UiFeedback.Toast(toast, UiTheme.Amber, 2.8f);

                var followup = FindNode(pick.followup);
                if (followup != null) queue.Enqueue(followup);

                Debug.Log($"[Story] 决策 {target.id} → {index + 1}. {pick.text}（flag={pick.flag} cost={pick.cost} 声望={repText} 合金={Economy.Alloy}）");
            }
        }
        else
        {
            Debug.Log($"[Story] 决策 {target.id} 被推迟，下次靠站再问");
        }

        FinishNode(target);
    }

    StoryNode FindNode(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var chapter in StoryData.Book.chapters)
        {
            if (chapter?.nodes == null) continue;
            foreach (var candidate in chapter.nodes)
            {
                if (candidate != null && candidate.id == id) return candidate;
            }
        }
        return null;
    }

    /// <summary>调试/取证用：不看门禁直接播一个节点（正式流程不走这里）。</summary>
    public static void DebugPlay(string id)
    {
        var director = Ensure();
        var target = director.FindNode(id);
        if (target == null)
        {
            Debug.LogWarning($"[Story] DebugPlay 找不到节点 {id}");
            return;
        }

        director.queue.Clear();
        director.node = null;
        director.pendingChoice = null;
        director.Begin(target);
    }

    /// <summary>某个分支是否已经选过。</summary>
    public static bool HasFlag(string flag)
    {
        return !string.IsNullOrEmpty(flag) && PlayerPrefs.GetInt(FlagKeyPrefix + flag, 0) == 1;
    }

    /// <summary>某个节点是否已经念完（终局门禁用它判断第三幕走到哪了）。</summary>
    public static bool HasPlayed(string id)
    {
        return !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(NodeKeyPrefix + id, 0) == 1;
    }

    // ── 外部触发（各接一行） ─────────────────────────────────────────────

    /// <summary>玩家击毁一艘敌舰。</summary>
    public static void Kill()
    {
        kills++;
        PlayerPrefs.SetInt(KillKey, kills);
        Ensure()?.Fire("kills", kills);
    }

    /// <summary>空间站设施建成或升级完成。</summary>
    public static void Build()
    {
        Ensure()?.Fire("build", 0);
    }

    /// <summary>从机库出击回到战场。</summary>
    public static void Launch()
    {
        Ensure()?.Fire("launch", 0);
    }

    /// <summary>停靠完成（机库界面已开）。</summary>
    public static void Dock()
    {
        Ensure()?.Fire("dock", 0);
    }

    /// <summary>重巡进入第 n 段（0 基）。</summary>
    public static void BossPhase(int phase)
    {
        Ensure()?.Fire("boss", phase);
    }

    /// <summary>
    /// 外部系统的通用触发口（合同接单 / 结算等）：按 trigger 名点火，value 恒 0。
    /// 合同系统只报「发生了什么」，台词怎么写、什么时候该出场仍然归 story.json 管。
    /// </summary>
    public static void Signal(string trigger)
    {
        if (string.IsNullOrEmpty(trigger)) return;
        Ensure()?.Fire(trigger, 0);
    }

    /// <summary>清档（调试用）：所有节点重新可播。</summary>
    public static void ResetProgress()
    {
        var book = StoryData.Book;
        foreach (var chapter in book.chapters)
        {
            if (chapter?.nodes == null) continue;
            foreach (var candidate in chapter.nodes)
            {
                if (candidate == null) continue;
                PlayerPrefs.DeleteKey(NodeKeyPrefix + candidate.id);

                if (candidate.choices == null) continue;
                foreach (var choice in candidate.choices)
                {
                    if (choice != null && !string.IsNullOrEmpty(choice.flag))
                    {
                        PlayerPrefs.DeleteKey(FlagKeyPrefix + choice.flag);
                    }
                }
            }
        }
        PlayerPrefs.DeleteKey(KillKey);
        PlayerPrefs.Save();

        played.Clear();
        RefreshChapter();
        kills = 0;
        booted = false;
        loadedProgress = true;

        if (Instance != null)
        {
            Instance.queue.Clear();
            Instance.node = null;
            Instance.pendingChoice = null;
            CommPanel.Clear();
        }
    }

    // ── 匹配与排队 ───────────────────────────────────────────────────────

    void Fire(string trigger, int value)
    {
        var book = StoryData.Book;
        var hits = new List<StoryNode>();

        foreach (var chapter in book.chapters)
        {
            if (chapter?.nodes == null) continue;
            foreach (var candidate in chapter.nodes)
            {
                if (candidate == null || candidate.trigger != trigger) continue;
                if (IsPlayed(candidate.id)) continue;
                if (!string.IsNullOrEmpty(candidate.requires) && !IsPlayed(candidate.requires)) continue;
                if (trigger == "kills" || trigger == "boss")
                {
                    if (candidate.at > value) continue;
                }
                if (queue.Contains(candidate) || node == candidate) continue;
                hits.Add(candidate);
            }
        }

        // 同一次触发命中多句时按阈值从小到大念，别把「第一次击毁」放到「威胁清除」后面。
        hits.Sort((a, b) => a.at.CompareTo(b.at));
        foreach (var hit in hits) queue.Enqueue(hit);
    }

    static bool IsPlayed(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        LoadProgress();
        return played.Contains(id);
    }

    static void LoadProgress()
    {
        if (loadedProgress) return;
        loadedProgress = true;
        kills = PlayerPrefs.GetInt(KillKey, 0);

        var book = StoryData.Book;
        foreach (var chapter in book.chapters)
        {
            if (chapter?.nodes == null) continue;
            foreach (var candidate in chapter.nodes)
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.id)) continue;
                if (PlayerPrefs.GetInt(NodeKeyPrefix + candidate.id, 0) == 1) played.Add(candidate.id);
            }
        }

        RefreshChapter();
    }
}
