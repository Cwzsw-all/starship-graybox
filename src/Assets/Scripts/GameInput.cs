using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 输入访问归口：全工程读取键鼠的唯一入口。
///
/// 职责边界：
/// - 可改键动作（20 个 GameAction）仍然由 InputBindings 负责绑定与持久化，本类只做转发；
/// - 固定界面键（Esc/F5/F9/F11/Enter/小键盘 Enter/Tab/方向键/数字键/X/Alt）本类直接转发旧版 Input Manager；
/// - 鼠标轴与鼠标键集中在这里，便于后续在 WebGL 下补 Cursor.lockState 分支。
///
/// 阶段1a 为纯透传实现：本类不引入任何新的输入语义，引入前后手感必须逐位一致。
/// 阶段1b 在此基础上叠加了「合成键态」与「UI 优先级」：
/// - 合成键态（SetSynthetic）供触摸层/自动化写入虚拟键，键盘路径完全不受影响；
/// - UI 优先级：模态面板打开时抑制「连续飞行动作」，其余动作（切换面板、出击、编队等）照常。
///
/// 不经过本类的例外：PauseMenu.CaptureKey 需要遍历全部 KeyCode 捕获新键，
/// 若穿过本类会让改键界面失灵，因此那里保持直接读 Input。
/// </summary>
public static class GameInput
{
    // ---------- 合成键态（阶段1b：触摸 / 自动化注入） ----------

    /// <summary>当前合成键的持续按下态。</summary>
    static readonly Dictionary<KeyCode, bool> synthetic = new Dictionary<KeyCode, bool>();

    /// <summary>合成键的「本帧刚按下」边沿，值 = 触发该边沿的帧号。
    /// 用帧号打戳而非在帧首清空，是为了保证「触摸层先 SetSynthetic、游戏后读取」时边沿不被吞掉，
    /// 也避免依赖脚本执行顺序。帧号过期即失效，等价于 Input.GetKeyDown 的当帧语义。</summary>
    static readonly Dictionary<KeyCode, int> syntheticEdge = new Dictionary<KeyCode, int>();

    /// <summary>设置合成键态；down=false 表示抬起。键为 None 时忽略。</summary>
    public static void SetSynthetic(KeyCode key, bool down)
    {
        if (key == KeyCode.None) return;

        if (down)
        {
            if (!synthetic.ContainsKey(key)) syntheticEdge[key] = Time.frameCount;
            synthetic[key] = true;
        }
        else
        {
            synthetic.Remove(key);
        }
    }

    /// <summary>清空全部合成键态与边沿（退出界面 / 切换场景时调用）。</summary>
    public static void ClearSynthetic()
    {
        synthetic.Clear();
        syntheticEdge.Clear();
        syntheticLook = Vector2.zero;
        hasSyntheticLook = false;
        syntheticFire = false;
    }

    public static bool HasSynthetic => synthetic.Count > 0;

    /// <summary>按动作写入合成键态（触摸层用，自动解析该动作当前绑定的键）。</summary>
    public static void SetSyntheticAction(GameAction action, bool down)
    {
        SetSynthetic(InputBindings.GetKey(action), down);
    }

    // ---------- 合成视角（阶段2A：触摸摇杆驱动俯仰 / 偏航） ----------

    static Vector2 syntheticLook;
    static bool hasSyntheticLook;

    /// <summary>触摸摇杆写入本帧的视角增量（未乘灵敏度）。每帧由触摸层刷新，未调用时视为 0。</summary>
    public static void SetSyntheticLook(Vector2 delta)
    {
        syntheticLook = delta;
        hasSyntheticLook = delta.sqrMagnitude > 0f;
    }

    public static void ClearSyntheticLook()
    {
        syntheticLook = Vector2.zero;
        hasSyntheticLook = false;
    }

    public static bool HasSyntheticLook => hasSyntheticLook;

    static bool SyntheticHeld(KeyCode key)
    {
        return key != KeyCode.None && synthetic.ContainsKey(key);
    }

    static bool SyntheticEdge(KeyCode key)
    {
        return key != KeyCode.None && syntheticEdge.TryGetValue(key, out int frame) && frame == Time.frameCount;
    }

    // ---------- UI 优先级 ----------

    /// <summary>任一模态面板打开时为 true。</summary>
    public static bool ModalOpen =>
        BootScreen.IsOpen
        || PauseMenu.IsOpen
        || ShipViewerScreen.IsOpen
        || RefitScreen.IsOpen
        || StationBuildScreen.IsOpen
        || ContractBoard.IsOpen
        || IndexScreen.IsOpen
        || StarMapScreen.IsOpen
        || (Progression.Instance != null && (Progression.Instance.DrawOpen || Progression.Instance.LoadoutOpen));

    /// <summary>模态面板打开时需抑制的「连续飞行动作」。
    /// 这些动作只在 timeScale &gt; 0 时被消费（ShipController / WeaponSystem 在 timeScale &lt;= 0 时直接 return），
    /// 而面板只在停靠（timeScale = 0）时打开，故桌面端抑制前后无任何可观测差异；该抑制是为触摸端兜底。
    /// 面板切换 / 出击 / 编队等离散动作不在抑制名单内，避免「按 C 关不掉编成界面」这类回归。</summary>
    static bool SuppressDuringModal(GameAction action)
    {
        switch (action)
        {
            case GameAction.ThrottleUp:
            case GameAction.ThrottleDown:
            case GameAction.YawLeft:
            case GameAction.YawRight:
            case GameAction.RollLeft:
            case GameAction.RollRight:
            case GameAction.Boost:
            case GameAction.Brake:
                return true;
            default:
                return false;
        }
    }

    // ---------- 可改键动作 ----------

    static bool ActionHeld(GameAction action)
    {
        return InputBindings.Get(action) || SyntheticHeld(InputBindings.GetKey(action));
    }

    public static bool Action(GameAction action)
    {
        bool hit = !(ModalOpen && SuppressDuringModal(action)) && ActionHeld(action);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (hit) hitActions.Add(action);
#endif
        return hit;
    }

    public static bool ActionDown(GameAction action)
    {
        bool hit = !(ModalOpen && SuppressDuringModal(action))
            && (InputBindings.GetDown(action) || SyntheticEdge(InputBindings.GetKey(action)));
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (hit) hitActions.Add(action);
#endif
        return hit;
    }

    // ---------- 固定界面键 ----------

    public static bool Ui(KeyCode key)
    {
        bool hit = Input.GetKey(key) || SyntheticHeld(key);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (hit) hitUi.Add(key);
#endif
        return hit;
    }

    public static bool UiDown(KeyCode key)
    {
        bool hit = Input.GetKeyDown(key) || SyntheticEdge(key);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (hit) hitUi.Add(key);
#endif
        return hit;
    }

    // ---------- 鼠标 ----------

    static bool touchSeen;

    /// <summary>
    /// 触摸设备（含手机浏览器、平板、触屏笔记本）。
    /// 只要见过一次真实触摸就永久认定，之后不再把鼠标当输入源。
    /// 手机浏览器里每次触摸都会被 Unity 合成一次鼠标左键：若不屏蔽，点屏幕任意位置都会开火，
    /// 而且移动端偶发的「抬起后合成鼠标状态没跟上来」会让开火键一直按住（真机实测症状）。
    /// </summary>
    public static bool TouchPrimary
    {
        get
        {
            if (Input.touchCount > 0) touchSeen = true;
            return touchSeen || Application.isMobilePlatform;
        }
    }

    /// <summary>鼠标相对位移（未乘灵敏度）；触摸活跃时叠加合成视角增量。</summary>
    public static Vector2 Look()
    {
        Vector2 mouse = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        return hasSyntheticLook ? mouse + syntheticLook : mouse;
    }

    public static bool MouseHeld(int button)
    {
        // 触摸设备上鼠标键位是触摸的合成产物，不能被界面逻辑当成真实鼠标
        if (TouchPrimary) return false;
        return Input.GetMouseButton(button);
    }

    /// <summary>触摸层专用开火信号（独立于「开火 / 停靠」键，按下即开火，不触发停靠）。</summary>
    static bool syntheticFire;

    public static void SetSyntheticFire(bool down)
    {
        syntheticFire = down;
    }

    public static bool HasSyntheticFire => syntheticFire;

    /// <summary>
    /// 界面事件级开火（触摸层「开火」大键的 IMGUI 命中写入）。
    /// 与 syntheticFire 并列而不是互相覆盖：两条通道任一按着都算开火，
    /// 触摸坐标与画布像素不一致时（DPR / 缩放换算偏移）事件通道仍然可靠。
    /// </summary>
    static bool eventFire;

    public static void SetEventFire(bool down)
    {
        eventFire = down;
    }

    public static bool HasEventFire => eventFire;

    /// <summary>开火：鼠标左键与「开火 / 停靠」键等价（不参与 UI 优先级抑制）。</summary>
    public static bool FireHeld()
    {
        // 触摸端：只认触摸层的开火键（syntheticFire / eventFire）。
        // 桌面端：左键或 F 键，行为与改造前完全一致。
        if (syntheticFire || eventFire) return true;
        if (TouchPrimary)
        {
            // 见过触摸之后鼠标键位是触摸的合成产物，不能再当输入源；
            // 但屏幕上没有手指按着时，鼠标单独按下仍然算开火——桌面调试 / 模拟器否则永远打不响。
            return Input.touchCount == 0 && Input.GetMouseButton(0);
        }
        return ActionHeld(GameAction.FireOrDock) || Input.GetMouseButton(0);
    }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
    // ---------- 输入覆盖率诊断（仅编辑器 / 开发构建，发布构建编译剔除） ----------

    static readonly HashSet<GameAction> hitActions = new HashSet<GameAction>();
    static readonly HashSet<KeyCode> hitUi = new HashSet<KeyCode>();

    public static int HitActionCount => hitActions.Count;
    public static int HitUiCount => hitUi.Count;

    public static bool ActionHit(GameAction action) => hitActions.Contains(action);
    public static bool UiHit(KeyCode key) => hitUi.Contains(key);

    public static void ResetCoverage()
    {
        hitActions.Clear();
        hitUi.Clear();
    }

    /// <summary>逐项列出 20 个动作与全部固定键是否命中，返回可打印的报告文本。</summary>
    public static string CoverageReport()
    {
        var sb = new System.Text.StringBuilder();
        int actionHit = 0, actionTotal = 0;
        foreach (GameAction a in System.Enum.GetValues(typeof(GameAction)))
        {
            actionTotal++;
            if (hitActions.Contains(a)) actionHit++;
            sb.AppendLine($"[InputCoverage] action {a,-20} {(hitActions.Contains(a) ? "HIT" : "miss")}");
        }
        sb.AppendLine($"[InputCoverage] actions {actionHit}/{actionTotal}");

        int uiHit = 0;
        foreach (KeyCode k in InputDiagnostics.FixedKeys)
        {
            if (hitUi.Contains(k)) uiHit++;
            sb.AppendLine($"[InputCoverage] ui {k,-14} {(hitUi.Contains(k) ? "HIT" : "miss")}");
        }
        sb.AppendLine($"[InputCoverage] fixedKeys {uiHit}/{InputDiagnostics.FixedKeys.Length}");
        return sb.ToString();
    }
#endif
}
