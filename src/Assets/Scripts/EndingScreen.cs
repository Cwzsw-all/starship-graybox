using UnityEngine;

/// <summary>
/// 结局演出：整屏黑幕、逐句亮起、按 Enter 收起。
///
/// 为什么是纯 UI：方案 6.4 第三条写死「零新 3D 资产」，三个结局全靠文字、色调和节奏，
/// 不切场景、不换模型、不做过场动画。它只可能在停靠状态被 <see cref="EndingDirector"/> 拉起，
/// 所以飞行、战斗里永远见不到这块屏幕。
/// </summary>
[DefaultExecutionOrder(230)]
public class EndingScreen : MonoBehaviour
{
    static EndingScreen instance;

    public static bool IsOpen => instance != null && instance.open;

    bool open;
    StoryEnding kind;
    float openedAt;
    int shown;
    bool drewOnce;

    // 每句隔着 1.6 秒亮起来；最后一排出来之后再等一会儿才提示「收起」
    const float LineGap = 1.6f;

    static readonly string[] ReignLines =
    {
        "迎驾的队伍在轨道上排开。没有开火，也没有喊话。",
        "白塔把帝国的印章放到我面前。他们等了三百年。",
        "我按下它。档案重新封存，人口登记从这一天开始恢复。",
        "秩序回来了。代价是，没有人会记得那 72 小时。"
    };

    static readonly string[] AccordLines =
    {
        "星约的船围成一圈，没有进攻，只是等着我表态。",
        "把档案公开，让文明分散存活——这是他们唯一能接受的结果。",
        "我开始逐段删除自己。先删索引，再删索引的索引。",
        "我记得的最后一件事，是有人在频道里说了一句谢谢。"
    };

    static readonly string[] ArkLines =
    {
        "文明档案已经完整：三颗星的名字，每一次清点，每一条被抹掉的记录。",
        "我没有加冕，也没有自毁。我把船头转向星区之外。",
        "身后有人喊我回去，声音越来越小。",
        "我不做皇帝，也不做墓碑。我做第一颗种子。"
    };

    GUIStyle titleStyle, subStyle, lineStyle, footStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        if (instance != null) return;
        var host = new GameObject("EndingScreen");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<EndingScreen>();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static void Begin(StoryEnding ending)
    {
        if (ending == StoryEnding.None) return;
        if (instance == null) Spawn();
        if (instance == null) return;

        instance.kind = ending;
        instance.open = true;
        instance.openedAt = Time.unscaledTime;
        instance.shown = 0;

        // 停靠时可能还开着机库/建造/报价单：全屏黑幕之下它们只会透出来，先收干净
        if (RefitScreen.IsOpen) RefitScreen.CloseScreen();
        if (StationBuildScreen.IsOpen) StationBuildScreen.CloseScreen();
        if (ContractBoard.IsOpen) ContractBoard.CloseScreen();
        if (IndexScreen.IsOpen) IndexScreen.CloseScreen();
        // 机库（机库整备）不是 ScreenPanel 里那几个，它由 Progression.LoadoutOpen 驱动，
        // 不关掉它，整块结局只会在它背面画——第一次取证就是这样只拍到了机库
        if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();
        if (ChoiceCard.IsOpen) ChoiceCard.Instance.CloseForEnding();

        UiFeedback.Blip();
        Debug.Log("[Ending] 结局演出开始：" + ending + $"（白塔 {FactionSystem.Value("tower")} · 星约 {FactionSystem.Value("pact")} · 档案 {Civilization.ArchivePercent}%）");
    }

    /// <summary>
    /// 收起演出。结局不是终点：把档案末页补上，再把机库还回给玩家——
    /// 玩家可以接着出击、接合同、捞剩下的记忆，只是这一局永远带着这个签名。
    /// </summary>
    public static void Close()
    {
        if (instance == null || !instance.open) return;
        instance.open = false;

        // 末页就是 ARC-9 自己那一段：结局成立才算补全
        MemoryIndex.Unlock("frag_arc9");

        // 演出这几分钟里剧情还会解锁别的页，签名上的段数要跟着补正，
        // 否则抬头写 5/9、签名写 4/9，玩家会以为签名算错了
        EndingDirector.RefreshSignatureArchive();

        var mission = Object.FindObjectOfType<MissionDirector>();
        bool docked = mission != null && mission.Current == MissionDirector.State.Docked;
        if (docked && Progression.Instance != null && !Progression.Instance.LoadoutOpen)
            Progression.Instance.OpenLoadout();

        UiFeedback.Toast($"末页补上了：这一局收在「{EndingDirector.EndingName}」· 星区还在，可以继续飞",
            UiTheme.Amber, 4.2f);
        Debug.Log($"[Ending] 收起：结局={EndingDirector.EndingName} 停靠={docked} 机库={(Progression.Instance != null && Progression.Instance.LoadoutOpen)} 档案={MemoryIndex.UnlockedCount}/{MemoryIndex.TotalCount}");
    }

    void Update()
    {
        if (!open) return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetKeyDown(KeyCode.Escape))
        {
            // 第一下先把剩下的句子一次性放出来，第二下才收起——避免误触直接跳过整段
            if (shown < LineCount) shown = LineCount;
            else
            {
                Close();
                UiFeedback.PanelClosed();
                Debug.Log("[Ending] 结局演出收起");
            }
        }
    }

    int LineCount
    {
        get
        {
            switch (kind)
            {
                case StoryEnding.Reign: return ReignLines.Length;
                case StoryEnding.Accord: return AccordLines.Length;
                case StoryEnding.Ark: return ArkLines.Length;
                default: return 0;
            }
        }
    }

    string[] Lines
    {
        get
        {
            switch (kind)
            {
                case StoryEnding.Reign: return ReignLines;
                case StoryEnding.Accord: return AccordLines;
                case StoryEnding.Ark: return ArkLines;
                default: return ReignLines;
            }
        }
    }

    string Title
    {
        get
        {
            switch (kind)
            {
                case StoryEnding.Reign: return "结局 · 复辟";
                case StoryEnding.Accord: return "结局 · 星约";
                case StoryEnding.Ark: return "结局 · 方舟";
                default: return "结局";
            }
        }
    }

    string SubTitle
    {
        get
        {
            switch (kind)
            {
                case StoryEnding.Reign: return "THE THRONE  白塔迎驾，档案再次封存";
                case StoryEnding.Accord: return "THE ACCORD  星约焚库，档案公开";
                case StoryEnding.Ark: return "THE ARK  方舟出航，文明的第一颗种子";
                default: return "";
            }
        }
    }

    Color Accent
    {
        get
        {
            switch (kind)
            {
                // 三个结局各给一种颜色：金 / 蓝白 / 青
                case StoryEnding.Reign: return new Color(0.94f, 0.86f, 0.60f);
                case StoryEnding.Accord: return new Color(0.78f, 0.88f, 1f);
                case StoryEnding.Ark: return UiTheme.Cyan;
                default: return UiTheme.Cyan;
            }
        }
    }

    void EnsureStyle()
    {
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 34,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        subStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = UiTheme.TextMuted }
        };
        lineStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = UiTheme.TextPrimary }
        };
        footStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = UiTheme.TextMuted }
        };
    }

    void OnGUI()
    {
        if (!open) return;

        if (!drewOnce) drewOnce = true;

        UiFont.ApplySkin();
        EnsureStyle();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        int oldDepth = GUI.depth;
        GUI.depth = -2500;   // 比决策卡的 -2000 更靠前：结局盖住一切

        // 从压暗到全黑的入场：前 1.2 秒还在透出空间站的轮廓，之后只剩字
        float t = Time.unscaledTime - openedAt;
        float dim = Mathf.Clamp01(t / 1.2f);
        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), new Color(0.004f, 0.006f, 0.012f, Mathf.Lerp(0.55f, 0.985f, dim)));

        float cx = vw * 0.5f;

        // 标题延迟 0.9 秒出现，让黑幕先落下来
        float titleA = Mathf.Clamp01((t - 0.9f) / 0.8f);
        GUI.color = new Color(1f, 1f, 1f, titleA);
        GUI.Label(new Rect(cx - 400f, vh * 0.24f, 800f, 46f), Title, titleStyle);
        GUI.Label(new Rect(cx - 400f, vh * 0.24f + 48f, 800f, 20f), SubTitle, subStyle);

        // 一条细横线，颜色跟着结局走
        float lineA = Mathf.Clamp01((t - 1.4f) / 0.8f);
        UiAtlas.Fill(new Rect(cx - 180f, vh * 0.24f + 82f, 360f * lineA, 1f),
            UiTheme.Alpha(Accent, 0.75f));

        int target = Mathf.Clamp(Mathf.FloorToInt((t - 2f) / LineGap) + 1, 0, LineCount);
        if (target > shown) shown = target;

        var lines = Lines;
        float ly = vh * 0.24f + 120f;
        for (int i = 0; i < shown && i < lines.Length; i++)
        {
            float alpha = Mathf.Clamp01((t - (2f + i * LineGap)) / 0.7f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(cx - 460f, ly + i * 46f, 920f, 40f), lines[i], lineStyle);
        }

        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - 2.4f) / 0.8f));
        string foot = shown < LineCount ? "Enter 直接看完" : "Enter 收起 · 这一局到此为止";
        GUI.Label(new Rect(cx - 300f, vh - 64f, 600f, 22f), foot, footStyle);
        GUI.Label(new Rect(cx - 300f, vh - 42f, 600f, 22f),
            $"文明档案 {Civilization.ArchivePercent}% · 铁穹 {FactionSystem.Signed(FactionSystem.Value("iron"))} · " +
            $"白塔 {FactionSystem.Signed(FactionSystem.Value("tower"))} · 星约 {FactionSystem.Signed(FactionSystem.Value("pact"))}",
            footStyle);

        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
        GUI.color = Color.white;
    }
}
