using System;
using UnityEngine;

/// <summary>
/// 决策卡：全屏唯一的模态窗口，只在「靠站 / 机库里」这种绝对安全点弹出。
///
/// 这是整个剧情系统里**唯一允许暂停游戏**的东西（方案 6.4 第一条）。
/// 战斗中永远不弹——StoryDirector 只在 MissionDirector 停在 Docked 时把待决问题交给它。
/// 打开时记下打开前的 timeScale，关掉后原样还回去：从机库弹出（本来就是 0）不会被误恢复成 1。
/// </summary>
[DefaultExecutionOrder(220)]
public class ChoiceCard : MonoBehaviour
{
    public static ChoiceCard Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance.open;

    string question = "";
    string who = "";
    string[] options = new string[0];
    Action<int> onPick;
    Func<int, string> validate;   // 返回非空字符串 = 这一项现在不能选，内容是原因

    bool open;
    int selected;
    float openedAt;
    float prevTimeScale = 1f;

    GUIStyle titleStyle;
    GUIStyle whoStyle;
    GUIStyle questionStyle;
    GUIStyle rowStyle;
    GUIStyle indexStyle;
    GUIStyle footStyle;

    public static ChoiceCard Ensure()
    {
        if (Instance != null) return Instance;

        var host = new GameObject("ChoiceCard");
        DontDestroyOnLoad(host);
        return host.AddComponent<ChoiceCard>();
    }

    /// <summary>打开决策卡。回调参数是被选中的下标，-1 表示「稍后再说」。
    /// check 可以为空；返回非空字符串时这一项不落地，只弹提示——用来拦「合金不够」这类硬条件。</summary>
    public static void Show(string speaker, string text, string[] choices, Action<int> pick, Func<int, string> check = null)
    {
        var card = Ensure();
        card.who = string.IsNullOrEmpty(speaker) ? "通讯" : speaker;
        card.question = text;
        card.options = choices ?? new string[0];
        card.onPick = pick;
        card.validate = check;
        card.selected = 0;
        card.open = true;
        card.openedAt = Time.unscaledTime;

        // 停靠时默认会开着机库/建造界面，它们盖在卡上面会把选项吃掉：
        // 先收起来，答复完（或关掉卡）玩家再自己按 Tab / B 开回去
        if (RefitScreen.IsOpen) RefitScreen.CloseScreen();
        if (StationBuildScreen.IsOpen) StationBuildScreen.CloseScreen();
        if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();

        // 记下现场再暂停：机库里本来就是 0，不能关掉后把时间放起来
        card.prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (open) Time.timeScale = prevTimeScale;
    }

    void Update()
    {
        if (!open) return;

        // 开卡那一下的 Enter 不能同时算一次确认，否则玩家还没看清就被选了第一项
        if (Time.unscaledTime - openedAt < 0.25f) return;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            selected = (selected + options.Length - 1) % Mathf.Max(1, options.Length);
        }
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            selected = (selected + 1) % Mathf.Max(1, options.Length);
        }

        for (int i = 0; i < options.Length && i < 9; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                Confirm(i);
                return;
            }
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Confirm(selected);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close(-1);
        }
    }

    /// <summary>被结局演出顶掉：静默关掉，不回调、不提示，把时间刻度还回去。</summary>
    public void CloseForEnding()
    {
        if (!open) return;
        open = false;
        onPick = null;
        validate = null;
        Time.timeScale = prevTimeScale;
    }

    /// <summary>确认某一项：先过校验，不通过就只弹提示、卡留在原地。</summary>
    void Confirm(int index)
    {
        if (validate != null)
        {
            string reason = validate(index);
            if (!string.IsNullOrEmpty(reason))
            {
                UiFeedback.Toast(reason, UiTheme.Danger, 2.4f);
                return;
            }
        }

        Close(index);
    }

    /// <summary>取证/自动化用：直接选中某一项，等价于玩家按了对应数字键。</summary>
    public static void DebugPick(int index)
    {
        if (Instance != null && Instance.open) Instance.Close(index);
    }

    void Close(int index)
    {
        if (!open) return;

        open = false;
        Time.timeScale = prevTimeScale;

        var callback = onPick;
        onPick = null;
        validate = null;
        if (callback != null) callback(index);
    }

    void EnsureStyle()
    {
        if (rowStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.Amber }
        };
        whoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = UiTheme.TextMuted }
        };
        questionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            normal = { textColor = UiTheme.TextPrimary }
        };
        rowStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            normal = { textColor = UiTheme.TextPrimary }
        };
        indexStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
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

        UiFont.ApplySkin();
        EnsureStyle();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        // 停靠时机库/抽奖这类全屏页面会用不透明遮罩铺满屏幕，深度不抢先就会被整体盖住
        // （真机首测：卡确实开了，只是画在机库下面）。数值比 BootScreen 的 -1000 更靠前。
        int oldDepth = GUI.depth;
        GUI.depth = -2000;

        // 压暗整屏：决策时视线只留在卡上，但背后的机库还看得见，不切断现场
        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), new Color(0.004f, 0.008f, 0.016f, 0.62f));

        const float w = 820f;
        const float rowH = 56f;
        const float gap = 8f;
        float questionH = 74f;
        float h = 46f + questionH + options.Length * (rowH + gap) + 34f;
        float x = (vw - w) * 0.5f;
        float y = (vh - h) * 0.5f;

        var rect = new Rect(x, y, w, h);
        UiAtlas.Panel(rect, new Color(0.02f, 0.045f, 0.08f, 0.97f), UiTheme.BorderStrong);
        UiAtlas.Fill(new Rect(x + 14f, y, w - 28f, 2f), UiTheme.Alpha(UiTheme.Amber, 0.9f));
        UiAtlas.Bracket(new Rect(x + 10f, y + 10f, w - 20f, h - 20f), UiTheme.Alpha(UiTheme.BorderSoft, 0.7f), 1f, 16f);

        GUI.color = Color.white;
        GUI.Label(new Rect(x + 22f, y + 14f, 200f, 20f), "决策 // DECISION", titleStyle);
        GUI.Label(new Rect(x + w - 250f, y + 14f, 228f, 20f), who, whoStyle);

        GUI.Label(new Rect(x + 22f, y + 40f, w - 44f, questionH - 8f), question, questionStyle);

        float ry = y + 46f + questionH;
        for (int i = 0; i < options.Length; i++)
        {
            var row = new Rect(x + 22f, ry + i * (rowH + gap), w - 44f, rowH);
            bool active = i == selected;

            UiAtlas.Panel(row,
                active ? new Color(0.12f, 0.10f, 0.05f, 0.98f) : UiTheme.RowNormal,
                active ? UiTheme.BorderActive : UiTheme.BorderSoft);
            UiAtlas.Fill(new Rect(row.x, row.y + 8f, 3f, row.height - 16f),
                active ? UiTheme.Amber : UiTheme.Alpha(UiTheme.BorderSoft, 0.8f));

            GUI.color = active ? UiTheme.Amber : UiTheme.TextSecondary;
            GUI.Label(new Rect(row.x + 14f, row.y + 14f, 34f, 28f), (i + 1).ToString(), indexStyle);
            GUI.color = active ? Color.white : UiTheme.TextPrimary;
            GUI.Label(new Rect(row.x + 54f, row.y + 8f, row.width - 70f, row.height - 16f), options[i], rowStyle);
        }

        GUI.color = Color.white;
        GUI.Label(new Rect(x, y + h - 30f, w, 20f), "↑↓ 选择   Enter 确认   Esc 稍后再说", footStyle);

        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
        GUI.color = Color.white;
    }
}
