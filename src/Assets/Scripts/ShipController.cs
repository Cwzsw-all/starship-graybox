using UnityEngine;

/// <summary>
/// 灰盒阶段的飞船操控：半牛顿飞行（有阻尼），用于验证手感。
/// W/S 推拉油门，鼠标俯仰偏航，A/D 偏航，Q/E 滚转，Shift 加速，Space 刹车，R 复位。
/// </summary>
public class ShipController : MonoBehaviour
{
    [Header("推进")]
    public float maxSpeed = 80f;
    public float acceleration = 1.9f;
    public float boostMultiplier = 2.5f;
    public float throttleSpeed = 0.6f;

    [Header("转向")]
    public float pitchSpeed = 55f;
    public float yawSpeed = 40f;
    public float rollSpeed = 80f;
    public float mouseSensitivity = 3f;
    public float inputSmoothing = 8f;

    [Header("姿态")]
    [Tooltip("偏航时自动向转弯内侧压坡的最大角度（度）。玩家手动 Q/E 滚转时自动坡度为 0。")]
    public float autoBank = 17f;
    [Tooltip("自动坡度跟随输入的速度")]
    public float autoBankRate = 3.6f;

    public float Throttle { get; private set; }
    public Vector3 Velocity => velocity;
    public float Speed => velocity.magnitude;
    public float BoostFactor => (isBoosting || forceBoost) ? boostMultiplier : 1f;

    /// <summary>自动飞行接管：停靠动画期间由任务流程驱动位置与姿态。</summary>
    [System.NonSerialized] public bool autopilot;

    /// <summary>调试/自动化截图用：强制加速，不需要真的按键。</summary>
    [System.NonSerialized] public bool forceBoost;

    /// <summary>星图导航接管中：由 <see cref="NavDrive"/> 写入，飞行逻辑改走 DriveNav。</summary>
    [System.NonSerialized] public bool navActive;

    /// <summary>给自动化脚本设置目标油门（正常游戏仍由输入控制）。</summary>
    public void SetThrottleTarget(float value)
    {
        throttleTarget = Mathf.Clamp01(value);
    }

    Vector3 velocity;
    float throttleTarget;
    float pitchInput;
    float yawInput;
    float rollInput;
    bool isBoosting;

    // 自动坡度：转向时船体朝弯内侧倾斜，像战斗机/大舰进弯压舱，比纯偏航更有重量感
    float autoBankAngle;
    float appliedBank;

    Vector3 spawnPosition;
    Quaternion spawnRotation;

    void Awake()
    {
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
    }

    void OnEnable()
    {
        FloatingOrigin.Rebased += OnOriginRebased;
    }

    void OnDisable()
    {
        FloatingOrigin.Rebased -= OnOriginRebased;
    }

    /// <summary>浮动原点重定位后，复位点也要同步平移，否则按 R 会跳回旧世界坐标。</summary>
    void OnOriginRebased(Vector3 delta)
    {
        spawnPosition -= delta;
    }

    void Update()
    {
        // 停靠整备（timeScale = 0）时保持舰船吸附在停泊口，不响应飞行输入
        if (Time.timeScale <= 0f || autopilot) return;

        float dt = Time.deltaTime;

        // 星图导航接管：Drive 返回 true 表示本帧由它推进；返回 false 表示刚结束（抵达或被玩家打断）
        if (navActive)
        {
            var nav = NavDrive.Instance;
            if (nav != null && nav.Drive(this, dt)) return;
            navActive = false;
        }

        // 角度输入：鼠标为主，A/D、Q/E 为辅
        Vector2 look = GameInput.Look() * mouseSensitivity;

        float targetPitch = Mathf.Clamp(-look.y, -1f, 1f);
        float targetYaw = Mathf.Clamp(look.x + (GameInput.Action(GameAction.YawRight) ? 1f : 0f) - (GameInput.Action(GameAction.YawLeft) ? 1f : 0f), -1f, 1f);
        float targetRoll = (GameInput.Action(GameAction.RollRight) ? 1f : 0f) - (GameInput.Action(GameAction.RollLeft) ? 1f : 0f);

        float smooth = 1f - Mathf.Exp(-inputSmoothing * dt);
        pitchInput = Mathf.Lerp(pitchInput, targetPitch, smooth);
        yawInput = Mathf.Lerp(yawInput, targetYaw, smooth);
        rollInput = Mathf.Lerp(rollInput, targetRoll, smooth);

        // 自动坡度：偏航输入驱动船体向弯内侧倾斜；玩家手动滚转时让位，避免两股滚转打架
        float bankTarget = Mathf.Abs(rollInput) > 0.08f ? 0f : Mathf.Clamp(-yawInput * autoBank, -autoBank, autoBank);
        autoBankAngle = Mathf.Lerp(autoBankAngle, bankTarget, 1f - Mathf.Exp(-autoBankRate * dt));
        float bankDelta = autoBankAngle - appliedBank;
        appliedBank = autoBankAngle;

        transform.Rotate(
            pitchInput * pitchSpeed * dt,
            yawInput * yawSpeed * dt,
            rollInput * rollSpeed * dt + bankDelta,
            Space.Self);

        // 油门
        if (GameInput.Action(GameAction.ThrottleUp)) throttleTarget += throttleSpeed * dt;
        if (GameInput.Action(GameAction.ThrottleDown)) throttleTarget -= throttleSpeed * 1.5f * dt;
        if (GameInput.Action(GameAction.Brake)) throttleTarget = Mathf.MoveTowards(throttleTarget, 0f, 1.5f * dt);
        throttleTarget = Mathf.Clamp01(throttleTarget);
        Throttle = Mathf.MoveTowards(Throttle, throttleTarget, 0.8f * dt);

        isBoosting = GameInput.Action(GameAction.Boost);

        // 速度：向目标速度收敛，保留惯性
        Vector3 desiredVelocity = transform.forward * (Throttle * maxSpeed * BoostFactor);
        velocity = Vector3.Lerp(velocity, desiredVelocity, 1f - Mathf.Exp(-acceleration * dt));
        Vector3 previousPosition = transform.position;
        transform.position += velocity * dt;

        // 空间站建筑是实体：撞到轮毂/支撑臂/外环/设施会被挡住并反弹，结构缝隙可穿过
        SpaceStation.ResolveBounce(transform, previousPosition, ref velocity, 8f);
        // 行星同样按实体处理：进入球面范围会被推回并弹开，不再穿模
        PlanetSurface.Resolve(transform, previousPosition, ref velocity, 8f);

        if (GameInput.ActionDown(GameAction.ResetOrLaunch))
        {
            ResetFlight(spawnPosition, spawnRotation);
        }
    }

    public void ResetFlight(Vector3 position, Quaternion rotation)
    {
        autopilot = false;
        navActive = false;
        transform.position = position;
        transform.rotation = rotation;
        velocity = Vector3.zero;
        throttleTarget = 0f;
        Throttle = 0f;
        pitchInput = 0f;
        yawInput = 0f;
        rollInput = 0f;
        autoBankAngle = 0f;
        appliedBank = 0f;

        // 复位也算一次打断：导航状态与僚机的跟飞一起收尾
        var nav = NavDrive.Instance;
        if (nav != null && nav.Flying) nav.Cancel("已复位，导航结束");
    }

    // ---------------------------------------------------------------- 导航接口

    /// <summary>直接写入速度（导航用；正常飞行仍走 Update 里的收敛）。</summary>
    public void SetVelocity(Vector3 value) { velocity = value; }

    /// <summary>直接写入油门显示值与目标值，避免导航期间 HUD 还显示 0%。</summary>
    public void ForceThrottle(float value)
    {
        throttleTarget = Mathf.Clamp01(value);
        Throttle = throttleTarget;
    }

    /// <summary>按一次子步的位置推进做驻站 / 行星解算，返回是否被挡住并修正了位置。</summary>
    public void ResolveWorldCollision(Vector3 previousPosition, out bool hit)
    {
        Vector3 before = transform.position;
        SpaceStation.ResolveBounce(transform, previousPosition, ref velocity, 8f);
        PlanetSurface.Resolve(transform, previousPosition, ref velocity, 8f);
        hit = (transform.position - before).sqrMagnitude > 0.0001f;
    }
}
