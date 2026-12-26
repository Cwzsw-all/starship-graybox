using UnityEngine;

/// <summary>
/// 星图导航：在战术星图上点一个位置 → 打上目标环 → 点「出发」→ 舰船自动转向并加速到巡航速度，
/// 抵达或被打断后回到手动飞行（打断时只关推力，惯性保留，速度自然衰减）。
///
/// 职责边界：本类只保存目标与状态，真正的飞行由 ShipController.DriveNav 执行；
/// 星图的点击换算与标记绘制在 StarMapScreen 里。
/// </summary>
public class NavDrive : MonoBehaviour
{
    public static NavDrive Instance { get; private set; }

    /// <summary>自动巡航速度上限（m/s）。比手动满油门 + 加速的 200 m/s 高，换取远程点选的可用性。</summary>
    public const float CruiseSpeed = 480f;
    /// <summary>进入这个半径开始线性降速，避免冲过头。</summary>
    public const float SlowRadius = 900f;
    /// <summary>到达判定半径。</summary>
    public const float ArriveRadius = 140f;
    /// <summary>每帧位置推进拆成几个子步，防止高速穿透薄结构。</summary>
    public const int SubSteps = 4;
    /// <summary>鼠标位移超过这个像素数视为玩家想接管（滤掉手抖）。</summary>
    public const float BreakMousePixels = 8f;
    /// <summary>单次导航最远可点选距离，配合世界流式半径。</summary>
    public const float MaxRange = 20000f;
    /// <summary>僚机比主舰晚出发的时间（用户指定 0.5 秒），编队不会挤在同一个点同时加速。</summary>
    public const float WingDelay = 0.5f;

    public bool HasPreview { get; private set; }
    public bool Flying { get; private set; }

    public Vector3 PreviewTarget { get; private set; }
    public string PreviewLabel { get; private set; } = "";

    public Vector3 Target { get; private set; }
    public string Label { get; private set; } = "";

    /// <summary>出发时刻的鼠标位置，用来判断玩家是否动了鼠标。</summary>
    Vector2 mouseAnchor;
    ShipController ship;
    SquadCommander squad;
    float stuckTimer;
    /// <summary>刚出发的免疫时间：在星图上点「出发」的那一下抬手，不能被当成接管。</summary>
    float armTimer;

    public static bool IsFlying => Instance != null && Instance.Flying;
    public static bool Active => Instance != null && Instance.Flying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("~NavDrive");
        DontDestroyOnLoad(go);
        go.AddComponent<NavDrive>();
    }

    void Awake() { Instance = this; }

    void OnEnable() { FloatingOrigin.Rebased += OnRebased; }

    void OnDisable() { FloatingOrigin.Rebased -= OnRebased; }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>浮动原点整体平移时，缓存的目标坐标要同步减掉，否则会飞向旧世界。</summary>
    void OnRebased(Vector3 delta)
    {
        if (HasPreview) PreviewTarget -= delta;
        if (Flying) Target -= delta;

        // 僚机各自缓存了目标坐标，也要一起平移
        if (squad != null)
        {
            for (int i = 0; i < squad.wingmen.Count; i++)
            {
                var wing = squad.wingmen[i];
                if (wing != null) wing.ShiftNavTarget(delta);
            }
        }
    }

    // ---------------------------------------------------------------- 选点

    /// <summary>星图上点一下：只标记，不出发。</summary>
    public void SetPreview(Vector3 worldTarget, string label)
    {
        // 目标压到可飞范围内，超出就收在最大半径线上
        Vector3 fromShip = worldTarget - ShipPosition;
        fromShip.y = 0f;
        if (fromShip.magnitude > MaxRange)
            worldTarget = ShipPosition + fromShip.normalized * MaxRange + Vector3.up * (worldTarget.y - ShipPosition.y);

        HasPreview = true;
        PreviewTarget = worldTarget;
        PreviewLabel = string.IsNullOrEmpty(label) ? "自由坐标" : label;
    }

    public void ClearPreview()
    {
        HasPreview = false;
        PreviewLabel = "";
    }

    public float PreviewDistance => HasPreview ? Vector3.Distance(ShipPosition, PreviewTarget) : 0f;

    /// <summary>按巡航速度粗算抵达秒数（含 3 秒加速）。</summary>
    public float PreviewEta
    {
        get
        {
            if (!HasPreview) return 0f;
            float d = PreviewDistance;
            float cruise = Mathf.Min(CruiseSpeed, Mathf.Max(120f, d / 4f));
            return 3f + d / Mathf.Max(60f, cruise);
        }
    }

    static Vector3 ShipPosition
    {
        get
        {
            var nav = Instance;
            if (nav != null && nav.ship != null) return nav.ship.transform.position;
            var s = Object.FindObjectOfType<ShipController>();
            if (nav != null && s != null) nav.ship = s;
            return s != null ? s.transform.position : Vector3.zero;
        }
    }

    // ---------------------------------------------------------------- 出发 / 结束

    /// <summary>点「出发」：把预览目标转成执行目标，交给 ShipController 接管。</summary>
    public bool Begin()
    {
        if (!HasPreview)
        {
            Debug.Log("[NAV] begin reject: no preview");
            return false;
        }

        if (ship == null) ship = Object.FindObjectOfType<ShipController>();
        if (ship == null)
        {
            Debug.Log("[NAV] begin reject: no ship");
            return false;
        }

        if (Time.timeScale <= 0f)
        {
            Debug.Log("[NAV] begin reject: docked timescale=" + Time.timeScale);
            UiFeedback.Toast("停靠状态下不能自动导航", UiTheme.Amber);
            return false;
        }

        Target = PreviewTarget;
        Label = PreviewLabel;
        Flying = true;
        stuckTimer = 0f;
        armTimer = 0.35f;
        mouseAnchor = Input.mousePosition;

        ship.navActive = true;
        Debug.Log($"[NAV] begin target={Target} dist={(Target - ShipPosition).magnitude:F0} cruise={CruiseSpeed:F0}");
        UiFeedback.Confirm("已锁定目标，自动巡航出发");

        TellSquadBegin();
        ClearPreview();
        return true;
    }

    /// <summary>编队一起吃导航：各舰收到同一目标，按 WingDelay 延迟起飞。</summary>
    void TellSquadBegin()
    {
        if (squad == null) squad = Object.FindObjectOfType<SquadCommander>();
        if (squad == null) return;

        // 各舰飞向「目标点 + 自己的阵位偏移」：整队以散开姿态一起飞过去，
        // 而不是十艘挤向同一个坐标、到点之后再互相穿插回位。
        Vector3 leaderPos = squad.leader != null ? squad.leader.position : Target;

        int count = 0;
        for (int i = 0; i < squad.wingmen.Count; i++)
        {
            var wing = squad.wingmen[i];
            if (wing == null || !wing.HasShip || !wing.IsAlive) continue;

            Vector3 offset = squad.GetSlotWorld(i) - leaderPos;
            // 阵位数据异常（离舰几十公里）时退回同一点，不把僚机送到别的星系
            if (offset.sqrMagnitude > 120f * 120f) offset = Vector3.zero;

            wing.BeginNav(Target + offset, WingDelay);
            count++;
        }

        if (count > 0) Debug.Log($"[NAV] squad begin wingmen={count} delay={WingDelay:F1}s");

        // 同盟护航不算编成，但导航时得跟着走，否则跃迁完只剩玩家自己
        squad.NavBeginAllies(Target, WingDelay);
    }

    /// <summary>主舰导航结束：僚机改飞主舰身边，到位后再交回编队跟随。</summary>
    void TellSquadEnd()
    {
        if (squad == null) return;

        int count = 0;
        for (int i = 0; i < squad.wingmen.Count; i++)
        {
            var wing = squad.wingmen[i];
            if (wing == null || !wing.InNav) continue;
            wing.RejoinLeader();
            count++;
        }

        if (count > 0) Debug.Log($"[NAV] squad rejoin wingmen={count}");

        squad.NavEndAllies();
    }

    /// <summary>抵达：正常收尾。</summary>
    public void Arrive()
    {
        End("已抵达目标点");
    }

    /// <summary>打断或受阻：关推力，惯性交给玩家。</summary>
    public void Cancel(string reason)
    {
        End(reason);
    }

    void End(string reason)
    {
        if (!Flying) return;
        Flying = false;

        if (ship != null)
        {
            ship.navActive = false;
            ship.ForceThrottle(0f);   // 只停推力，速度按惯性自然衰减
        }

        // 主舰停下后，僚机还要飞一段：到主舰身边才各自退出导航
        TellSquadEnd();

        Debug.Log($"[NAV] end reason={reason} speed={(ship != null ? ship.Speed : 0f):F0}");
        if (!string.IsNullOrEmpty(reason)) UiFeedback.Toast(reason, UiTheme.Cyan);
    }

    /// <summary>由 ShipController 每帧调用，返回 true 表示本帧被导航接管。</summary>
    public bool Drive(ShipController controller, float dt)
    {
        if (!Flying) return false;

        ship = controller;

        // 一、打断判定：任何飞行输入都算玩家想接管
        if (armTimer > 0f)
        {
            armTimer -= dt;
            mouseAnchor = Input.mousePosition;   // 免疫期内持续跟随指针，避免累计位移在结束后突然触发
        }
        if (WantBreak())
        {
            Cancel("导航已中断 · 推力已关闭");
            return false;
        }

        Vector3 toTarget = Target - controller.transform.position;
        float distance = toTarget.magnitude;

        // 二、抵达
        if (distance <= ArriveRadius)
        {
            Arrive();
            return false;
        }

        // 三、转向（限速，大舰不能瞬间调头）
        Vector3 dir = toTarget / Mathf.Max(0.001f, distance);
        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            controller.transform.rotation = Quaternion.Slerp(
                controller.transform.rotation, look, 1f - Mathf.Exp(-2.2f * dt));
        }

        // 四、巡航速度：远处顶速，接近时线性收油
        float cruise = CruiseSpeed * Mathf.Clamp01(distance / SlowRadius);
        cruise = Mathf.Max(cruise, 100f);
        controller.ForceThrottle(1f);

        Vector3 wanted = controller.transform.forward * cruise;
        controller.SetVelocity(Vector3.Lerp(controller.Velocity, wanted, 1f - Mathf.Exp(-controller.acceleration * dt)));

        // 五、分步推进 + 碰撞（沿用驻站与行星的实体解算）
        float step = dt / SubSteps;
        int blocked = 0;
        for (int i = 0; i < SubSteps; i++)
        {
            Vector3 previous = controller.transform.position;
            controller.transform.position += controller.Velocity * step;
            controller.ResolveWorldCollision(previous, out bool hit);
            if (hit) blocked++;
        }

        // 六、卡死保护：被几何挡住、连续 0.8 秒推不动就退出
        if (blocked >= SubSteps) stuckTimer += dt;
        else stuckTimer = 0f;
        if (stuckTimer > 0.8f)
        {
            Cancel("航线受阻，已退出导航");
            return false;
        }

        return true;
    }

    bool WantBreak()
    {
        if (GameInput.ActionDown(GameAction.ThrottleUp)
            || GameInput.ActionDown(GameAction.ThrottleDown)
            || GameInput.ActionDown(GameAction.YawLeft)
            || GameInput.ActionDown(GameAction.YawRight)
            || GameInput.ActionDown(GameAction.RollLeft)
            || GameInput.ActionDown(GameAction.RollRight)
            || GameInput.ActionDown(GameAction.Boost)
            || GameInput.ActionDown(GameAction.Brake)
            || GameInput.ActionDown(GameAction.ResetOrLaunch))
            return true;

        if (GameInput.UiDown(KeyCode.Escape)) return true;

        // 免疫期内不判指针，免得点「出发」的抬手动作把自己打断
        if (armTimer > 0f) return false;

        // 鼠标：位移超过阈值或视角轴有明确输入（桌面端才判，触屏靠摇杆的合成键）
        if (!GameInput.TouchPrimary)
        {
            Vector2 mouse = Input.mousePosition;
            if ((mouse - mouseAnchor).sqrMagnitude > BreakMousePixels * BreakMousePixels) return true;

            Vector2 look = GameInput.Look();
            if (Mathf.Abs(look.x) + Mathf.Abs(look.y) > 0.06f) return true;
        }

        return false;
    }
}
