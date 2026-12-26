using UnityEngine;

public enum StoryEnding
{
    None,
    Reign,    // 复辟：白塔 ≥ 60
    Accord,   // 星约：星约 ≥ 60
    Ark       // 方舟：文明档案 ≥ 80%
}

/// <summary>
/// 终局门：判断这一局能不能收，以及收在哪一个结局上。
///
/// 三条门槛来自方案第 4 章：复辟要白塔同盟、星约要星约同盟、方舟不看任何关系只看档案完整度。
/// 判定只在**停靠**时做——结局演出是全屏的，飞行中拉起就等于打断玩家，硬规则不让。
/// 三个条件同时满足时按 复辟 &gt; 星约 &gt; 方舟 收，同时在日志里把三家的数字都打出来，
/// 方便验收时确认「是有意取这个，不是算错」。
/// </summary>
[DefaultExecutionOrder(130)]
public class EndingDirector : MonoBehaviour
{
    public static EndingDirector Instance { get; private set; }

    const string EndedKey = "sb.story.ended";
    const string EndingKey = "sb.story.ending";
    const string SigKey = "sb.story.end.sig";
    const string HistKey = "sb.story.end.hist";

    /// <summary>历次签名的分隔符（ASCII 记录分隔符，正文与标点里都不会出现）。</summary>
    const char HistSep = '\u001E';

    /// <summary>最多留几局。再老的就被最老的挤掉——档案要有边界，不能一直长。</summary>
    const int HistMax = 6;

    /// <summary>这一局是否已经收过场（收过就不再触发，结局不可回头）。</summary>
    public static bool Ended => PlayerPrefs.GetInt(EndedKey, 0) == 1;

    /// <summary>已经收在哪个结局上；没收过返回 None。</summary>
    public static StoryEnding Chosen
    {
        get
        {
            if (!Ended) return StoryEnding.None;
            string s = PlayerPrefs.GetString(EndingKey, "");
            switch (s)
            {
                case "reign": return StoryEnding.Reign;
                case "accord": return StoryEnding.Accord;
                case "ark": return StoryEnding.Ark;
                default: return StoryEnding.None;
            }
        }
    }

    /// <summary>结局名，写进档案末页与提示里。</summary>
    public static string EndingName
    {
        get
        {
            switch (Chosen)
            {
                case StoryEnding.Reign: return "复辟";
                case StoryEnding.Accord: return "星约";
                case StoryEnding.Ark: return "方舟";
                default: return "";
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        if (Instance != null) return;
        var host = new GameObject("EndingDirector");
        DontDestroyOnLoad(host);
        host.AddComponent<EndingDirector>();
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>当前达成的结局；都不满足返回 None。</summary>
    public static StoryEnding Ready()
    {
        if (FactionSystem.Value("tower") >= 60) return StoryEnding.Reign;
        if (FactionSystem.Value("pact") >= 60) return StoryEnding.Accord;
        if (Civilization.ArchivePercent >= 80) return StoryEnding.Ark;
        return StoryEnding.None;
    }

    /// <summary>差多少才够——挂在停机坪提示里用，让玩家知道往哪使劲。</summary>
    public static string Hint()
    {
        return $"复辟 白塔{FactionSystem.Value("tower")}/60 · 星约 星约{FactionSystem.Value("pact")}/60 · " +
               $"方舟 档案{Civilization.ArchivePercent}/80";
    }

    public static void MarkEnded(StoryEnding ending)
    {
        if (ending == StoryEnding.None) return;
        PlayerPrefs.SetInt(EndedKey, 1);
        PlayerPrefs.SetString(EndingKey, ending == StoryEnding.Reign ? "reign"
            : ending == StoryEnding.Accord ? "accord" : "ark");
        string sig = BuildSignature(ending);
        PlayerPrefs.SetString(SigKey, sig);
        AppendHistory(sig);
        PlayerPrefs.Save();
    }

    /// <summary>把这一局的签名接进历次档案：新的一局压在最上面（数组末尾），最老的到上限就被挤掉。</summary>
    static void AppendHistory(string sig)
    {
        if (string.IsNullOrEmpty(sig)) return;

        string hist = PlayerPrefs.GetString(HistKey, "");
        string joined = string.IsNullOrEmpty(hist) ? sig : hist + HistSep + sig;

        string[] pages = joined.Split(HistSep);
        if (pages.Length > HistMax)
        {
            string[] keep = new string[HistMax];
            for (int i = 0; i < HistMax; i++) keep[i] = pages[pages.Length - HistMax + i];
            joined = string.Join(HistSep.ToString(), keep);
        }

        PlayerPrefs.SetString(HistKey, joined);
    }

    /// <summary>留了几局签名。老存档只有当前这一张（没有历次档），按 1 计。</summary>
    public static int SignatureCount
    {
        get
        {
            string hist = PlayerPrefs.GetString(HistKey, "");
            if (!string.IsNullOrEmpty(hist)) return hist.Split(HistSep).Length;
            return string.IsNullOrEmpty(Snapshot) ? 0 : 1;
        }
    }

    /// <summary>取第 index 局的签名，0 是最老的一局。</summary>
    public static string SignatureAt(int index)
    {
        string hist = PlayerPrefs.GetString(HistKey, "");
        if (string.IsNullOrEmpty(hist)) return index == 0 ? Snapshot : "";
        string[] pages = hist.Split(HistSep);
        if (index < 0 || index >= pages.Length) return "";
        return pages[index];
    }

    /// <summary>这局走的哪条路——档案翻页时抬头要跟着那一局变。</summary>
    public static string RouteOf(string sig)
    {
        if (string.IsNullOrEmpty(sig)) return "已签署";
        foreach (string row in sig.Split('\n'))
        {
            if (row.StartsWith("路线 · ", System.StringComparison.Ordinal))
                return row.Substring(5).Trim();
        }
        return "已签署";
    }

    /// <summary>
    /// 签名必须当场落账：玩家收场之后还会接着飞、声望和档案都会继续变，
    /// 末页上留下的应该是「签字那一刻」的数字，不是现在的数字。
    /// </summary>
    static string BuildSignature(StoryEnding ending)
    {
        string route = ending == StoryEnding.Reign ? "复辟" : ending == StoryEnding.Accord ? "星约" : "方舟";

        var prog = Progression.Instance;
        string ship = "未知";
        if (prog != null && prog.pool != null && prog.lineup != null && prog.lineup.Length > 0)
        {
            int model = prog.lineup[0];
            if (model >= 0 && model < prog.pool.Count) ship = prog.pool[model].displayName;
        }

        // 签名这一行的段数要含末页本身：签完名末页才算恢复，
        // 否则正文上写 2/9、面板抬头写 3/9，两个数字打架
        int total = MemoryIndex.TotalCount;
        int shown = MemoryIndex.UnlockedCount + (MemoryIndex.IsUnlocked("frag_arc9") ? 0 : 1);
        int percent = total > 0 ? Mathf.Clamp(Mathf.RoundToInt(shown * 100f / total), 0, 100) : 0;

        // 「这一局做过什么」：全是现成的账，不在签名时另存计数器，直接读当时的值
        int done = 0, failed = 0;
        foreach (var offer in ContractSystem.Offers)
        {
            if (offer == null) continue;
            if (ContractSystem.IsDone(offer.id)) done++;
            if (ContractSystem.IsFailed(offer.id)) failed++;
        }

        int heavy = RunStats.HeavyKills;
        int patrol = RunStats.PatrolClears;

        string deeds = $"这一局 · 击毁 {CombatStats.Kills} 艘 · 合同完成 {done}/{ContractSystem.Offers.Length} 份" +
                       $"{(failed > 0 ? $" · 毁约 {failed} 次" : "")}";

        // 重舰和巡逻队不是每局都有，没有就整段不写，免得签名上挂两个恒为 0 的字段
        if (heavy > 0 || patrol > 0)
        {
            deeds += "\n战果 · " +
                     (heavy > 0 ? $"重舰 {heavy} 艘" : "") +
                     (heavy > 0 && patrol > 0 ? " · " : "") +
                     (patrol > 0 ? $"击退巡逻 {patrol} 次" : "");
        }

        return $"路线 · {route}\n" +
               $"当时 · 铁穹{FactionSystem.Signed(FactionSystem.Value("iron"))} " +
               $"商盟{FactionSystem.Signed(FactionSystem.Value("guild"))} " +
               $"星约{FactionSystem.Signed(FactionSystem.Value("pact"))} " +
               $"白塔{FactionSystem.Signed(FactionSystem.Value("tower"))} " +
               $"无籍{FactionSystem.Signed(FactionSystem.Value("free"))}\n" +
               $"当时 · 主舰 {ship} · 档案 {shown}/{total} 段（{percent}%）\n" +
               deeds + "\n" +
               $"签署 · {System.DateTime.Now:yyyy.MM.dd}";
    }

    /// <summary>签字那一刻的快照，逐行画在末页上。</summary>
    public static string Snapshot => PlayerPrefs.GetString(SigKey, "");

    /// <summary>
    /// 收起演出时补正签名里的「档案 N/M 段」：末页是收起时才解锁的，演出期间剧情还可能再解几页，
    /// 签名写早了就会和面板抬头差一段。只改这一行，声望 / 战果 / 签署日期仍是签字那一刻的值。
    /// </summary>
    public static void RefreshSignatureArchive()
    {
        string sig = PlayerPrefs.GetString(SigKey, "");
        if (string.IsNullOrEmpty(sig)) return;

        int total = MemoryIndex.TotalCount;
        int shown = MemoryIndex.UnlockedCount;
        int percent = total > 0 ? Mathf.Clamp(Mathf.RoundToInt(shown * 100f / total), 0, 100) : 0;

        string fixedSig = ReplaceArchiveRow(sig, shown, total, percent);
        if (fixedSig == sig) return;

        PlayerPrefs.SetString(SigKey, fixedSig);

        // 历次档案里的最后一张就是这一局，一并换掉，免得翻到「最新」时又看见旧数字
        string hist = PlayerPrefs.GetString(HistKey, "");
        if (!string.IsNullOrEmpty(hist))
        {
            string[] pages = hist.Split(HistSep);
            pages[pages.Length - 1] = fixedSig;
            PlayerPrefs.SetString(HistKey, string.Join(HistSep.ToString(), pages));
        }

        PlayerPrefs.Save();
    }

    static string ReplaceArchiveRow(string sig, int shown, int total, int percent)
    {
        string[] rows = sig.Split('\n');
        for (int i = 0; i < rows.Length; i++)
        {
            int shipAt = rows[i].IndexOf("主舰 ", System.StringComparison.Ordinal);
            int archAt = rows[i].IndexOf(" · 档案 ", System.StringComparison.Ordinal);
            if (shipAt < 0 || archAt < 0 || archAt < shipAt) continue;

            string ship = rows[i].Substring(shipAt + 3, archAt - shipAt - 3);
            rows[i] = $"当时 · 主舰 {ship} · 档案 {shown}/{total} 段（{percent}%）";
            return string.Join("\n", rows);
        }
        return sig;
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(EndedKey);
        PlayerPrefs.DeleteKey(EndingKey);
        PlayerPrefs.DeleteKey(SigKey);
        PlayerPrefs.Save();
        RunStats.ResetProgress();
    }

    /// <summary>
    /// 连历次档案一起抹掉。清一局不等于抹掉档案——玩家换一局接着飞，
    /// 之前那几页签名应该还在末页后面排着；只有取证 / 彻底重装这种场景才需要全清。
    /// </summary>
    public static void ResetHistory()
    {
        PlayerPrefs.DeleteKey(HistKey);
        PlayerPrefs.DeleteKey(SigKey);
        PlayerPrefs.Save();
    }

    MissionDirector mission;
    float nextFindAt;
    float dockedAt;
    bool armed;
    bool hintShown;

    void Update()
    {
        // 已经收过场，或者演出正开着：什么都不做
        if (Ended || EndingScreen.IsOpen) return;

        if (mission == null && Time.unscaledTime >= nextFindAt)
        {
            mission = FindObjectOfType<MissionDirector>();
            nextFindAt = Time.unscaledTime + 1f;
        }
        if (mission == null) return;

        if (mission.Current != MissionDirector.State.Docked)
        {
            armed = false;
            return;
        }

        // 第三幕的「记忆索引」是终局前置：没走到那一步，谈结局还太早
        if (!StoryDirector.HasPlayed("a3_index")) return;

        var ready = Ready();
        if (ready == StoryEnding.None)
        {
            // 还没够门槛：靠站时给一行「差多少」，只在每次靠站说一次，不刷屏
            if (!hintShown)
            {
                hintShown = true;
                UiFeedback.Toast("终局条件 · " + Hint(), UiTheme.TextMuted, 3.2f);
                Debug.Log($"[Ending] 终局未达成：{Hint()}");
            }
            return;
        }

        // 停靠动画和机库面板刚起来的那一下不抢：等 2 秒，让玩家看清自己在站里
        if (!armed)
        {
            armed = true;
            dockedAt = Time.unscaledTime;
            Debug.Log($"[Ending] 终局达成：{ready}（{Hint()}）· 2 秒后开演");
            return;
        }

        if (Time.unscaledTime - dockedAt < 2f) return;
        if (ChoiceCard.IsOpen) return;   // 还有别的问题没答完，先让玩家答

        MarkEnded(ready);
        EndingScreen.Begin(ready);
    }
}
