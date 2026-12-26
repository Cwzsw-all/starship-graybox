using UnityEngine;

/// <summary>
/// 垂直切片任务流程：跃迁进入 → 击毁目标数量敌舰 → 实体停靠空间站 → 机库整备 → 出击。
/// 靠近停泊口按 F 可随时实体停靠（舰船吸附挂接、战斗冻结），Enter/R 再次出击。
/// </summary>
public class MissionDirector : MonoBehaviour
{
    public enum State { Jumping, Combat, ToStation, Docked, Docking }

    public Transform ship;
    public ShipController controller;
    public PlayerDefense defense;
    public SpaceStation station;
    public Progression progress;
    public WaveDirector wave;

    public int killTarget = 6;
    public float jumpDuration = 2.2f;
    /// <summary>停靠动画时长：接近机库入口 → 对齐 → 滑入泊位 → 固定。</summary>
    public float dockDuration = 2.8f;

    public State Current { get; private set; } = State.Jumping;
    public int KillsThisMission { get; private set; }
    public float Elapsed { get; private set; }

    Vector3 jumpPosition;
    Quaternion jumpRotation;
    int baselineKills;
    float jumpTimer;

    Vector3 dockStartPosition;
    Quaternion dockStartRotation;
    float dockTimer;

    /// <summary>跃迁遮罩强度：1 全白，0 消失。</summary>
    public float JumpFlash => Current == State.Jumping && jumpDuration > 0f
        ? Mathf.Clamp01(jumpTimer / jumpDuration)
        : 0f;

    public float StationDistance => station != null && ship != null
        ? station.DistanceTo(ship.position)
        : -1f;

    /// <summary>到实体停泊口的距离。</summary>
    public float DockDistance => station != null && ship != null
        ? station.DockDistance(ship.position)
        : -1f;

    /// <summary>处于作战/待停靠状态且已靠近停泊口，可按 F 实体停靠。</summary>
    public bool DockPromptActive => (Current == State.Combat || Current == State.ToStation)
        && station != null && ship != null && DockDistance <= station.dockRadius;

    public string ObjectiveText
    {
        get
        {
            switch (Current)
            {
                case State.Jumping:
                    return "跃迁进入战区…";
                case State.Combat:
                    return $"击毁敌舰 {KillsThisMission}/{killTarget}   用时 {FormatTime(Elapsed)}";
                case State.ToStation:
                    return $"前往空间站停泊口（{DockDistance:N0} m，按 {InputBindings.KeyName(GameAction.FireOrDock)}）";
                case State.Docking:
                    return "自动对接中 · 正在进入机库泊位…";
                default:
                    return $"已停靠 · 整备中（Enter / {InputBindings.KeyName(GameAction.ResetOrLaunch)} 出击）";
            }
        }
    }

    public string LoadoutSummary => progress != null ? BuildLoadoutSummary() : "-";

    void Awake()
    {
        baselineKills = CombatStats.Kills;

        if (ship != null)
        {
            jumpPosition = ship.position;
            jumpRotation = ship.rotation;
        }
    }

    void Start()
    {
        BeginMission();
    }

    public void BeginMission()
    {
        Time.timeScale = 1f;

        if (progress != null)
        {
            progress.HangarPinned = false;
            progress.CloseLoadout();
        }

        // 实体停靠时舰船挂在空间站下，出击前先放回场景根节点
        if (ship != null && ship.parent != null) ship.SetParent(null, true);

        baselineKills = CombatStats.Kills;
        KillsThisMission = 0;
        Elapsed = 0f;
        Current = State.Jumping;
        jumpTimer = jumpDuration;

        if (controller != null) controller.ResetFlight(jumpPosition, jumpRotation);
        else if (ship != null) ship.SetPositionAndRotation(jumpPosition, jumpRotation);

        // 敌舰重新布阵到前方远处并延迟开火，形成“跃迁进入 → 接敌”的节奏
        if (wave != null) wave.ResetForMission(jumpPosition, jumpRotation);

        if (defense != null) defense.ApplyStats(defense.maxShield, defense.maxHull);

        UiFeedback.Toast("跃迁进入战区", new Color(0.55f, 0.86f, 1f), 2.2f);
    }

    /// <summary>
    /// 读档恢复任务阶段：位置/朝向、已用时间与本次击毁数按存档回填。
    /// 停靠状态会重新吸附到停泊口并打开机库；其余状态解除挂接、恢复飞行。
    /// </summary>
    public void RestoreFromSave(int state, int killsThisMission, float elapsed,
        Vector3 position, Quaternion rotation)
    {
        Time.timeScale = 1f;

        if (progress != null)
        {
            progress.HangarPinned = false;
            progress.CloseDraw();
            progress.CloseLoadout();
        }

        Current = (State)Mathf.Clamp(state, 0, (int)State.Docking);

        // 存档发生在停靠动画中途时，直接按“已停靠”恢复
        if (Current == State.Docking) Current = State.Docked;

        KillsThisMission = Mathf.Max(0, killsThisMission);
        Elapsed = Mathf.Max(0f, elapsed);
        baselineKills = CombatStats.Kills - KillsThisMission;
        jumpTimer = Current == State.Jumping ? jumpDuration : 0f;

        if (controller != null) controller.autopilot = false;
        if (ship != null && ship.parent != null) ship.SetParent(null, true);

        if (Current == State.Docked && station != null && station.dockPort != null)
        {
            if (controller != null) controller.ResetFlight(station.dockPort.position, station.dockPort.rotation);
            else if (ship != null) ship.SetPositionAndRotation(station.dockPort.position, station.dockPort.rotation);

            if (ship != null)
            {
                ship.SetParent(station.dockPort, true);
                ship.localPosition = Vector3.zero;
                ship.localRotation = Quaternion.identity;
            }

            Time.timeScale = 0f;
            if (progress != null)
            {
                progress.HangarPinned = true;
                progress.OpenLoadout();
            }
        }
        else
        {
            if (controller != null) controller.ResetFlight(position, rotation);
            else if (ship != null) ship.SetPositionAndRotation(position, rotation);
        }
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        switch (Current)
        {
            case State.Jumping:
                jumpTimer -= Time.deltaTime;
                if (jumpTimer <= 0f)
                {
                    Current = State.Combat;
                    UiFeedback.Toast($"任务目标：击毁 {killTarget} 艘敌舰", new Color(1f, 0.83f, 0.47f), 3f);
                }
                break;

            case State.Combat:
                Elapsed += Time.deltaTime;
                ContractSystem.TickHold(Time.deltaTime);
                KillsThisMission = Mathf.Max(0, CombatStats.Kills - baselineKills);
                if (KillsThisMission >= killTarget)
                {
                    Current = State.ToStation;
                    UiFeedback.Confirm($"目标完成：前往空间站停泊口停靠（按 {InputBindings.KeyName(GameAction.FireOrDock)}）");
                    break;
                }

                // 主动停靠：靠近停泊口后随时可按 F 实体停靠
                if (DockPromptActive && InputBindings.GetDown(GameAction.FireOrDock)) Dock();
                break;

            case State.ToStation:
                Elapsed += Time.deltaTime;
                ContractSystem.TickHold(Time.deltaTime);
                KillsThisMission = Mathf.Max(0, CombatStats.Kills - baselineKills);
                if (DockPromptActive && InputBindings.GetDown(GameAction.FireOrDock)) Dock();
                break;

            case State.Docking:
                TickDocking(Time.deltaTime);
                break;

            case State.Docked:
                // 改造/建造界面打开时，方向键/Enter 由界面使用，不触发出击
                if (RefitScreen.IsOpen || StationBuildScreen.IsOpen) break;

                // 决策卡开着时，Enter 是「确认选项」，不能同时被当成出击
                if (ChoiceCard.IsOpen) break;

                // 报价单开着时，Enter 是「接单」，也别把玩家送出击
                if (ContractBoard.IsOpen) break;

                // 索引开着时同理：↑/↓ 在翻页，不能被当成出击
                if (IndexScreen.IsOpen) break;

                // 抽奖界面打开时，Enter 用于抽奖而不是出击
                if (progress != null && progress.DrawOpen) break;

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || InputBindings.GetDown(GameAction.ResetOrLaunch))
                {
                    LaunchFromHangar();
                }
                break;
        }
    }

    /// <summary>机库出击：确认编成（主舰有效时）并恢复战斗时间。停靠时 Esc 也走这里退出空间站。</summary>
    public void LaunchFromHangar()
    {
        if (progress != null && progress.DrawOpen) return;

        if (progress != null && progress.SlotModel(0) < 0)
        {
            UiFeedback.Error("主舰槽位不能为空，先编入一艘战舰");
            return;
        }

        if (progress != null) progress.ConfirmLineup();
        UiFeedback.Confirm("编成确认，出击");
        StoryDirector.Launch();

        // 同盟护航的台词挂在「出击」上重复点火：靠站后才满足门禁的节点，
        // 只在声望变化那一刻点一次会永远错过。
        if (FactionEscort.Best() != null) StoryDirector.Signal("ally_escort");

        BeginMission();
    }

    /// <summary>按 F 后进入自动停靠：舰船先飞到机库入口，再沿轴线滑入泊位。</summary>
    void Dock()
    {
        if (station == null || station.dockPort == null) return;

        Current = State.Docking;
        dockTimer = 0f;
        dockStartPosition = ship != null ? ship.position : station.dockPort.position;
        dockStartRotation = ship != null ? ship.rotation : station.dockPort.rotation;

        if (controller != null) controller.autopilot = true;
        if (progress != null) progress.CloseDraw();

        UiFeedback.Confirm("已进入停泊航道 · 自动对接");
    }

    /// <summary>停靠动画：平滑位移 + 姿态对齐，完成后把舰船挂接到泊位并打开机库。</summary>
    void TickDocking(float delta)
    {
        Transform port = station.dockPort;
        Transform approach = station.dockApproach != null ? station.dockApproach : port;

        dockTimer += delta;
        float t = dockDuration > 0.01f ? Mathf.Clamp01(dockTimer / dockDuration) : 1f;
        float eased = t * t * (3f - 2f * t);

        Vector3 position;
        if (eased < 0.62f)
        {
            float k = Mathf.SmoothStep(0f, 1f, eased / 0.62f);
            position = Vector3.Lerp(dockStartPosition, approach.position, k);
        }
        else
        {
            float k = Mathf.SmoothStep(0f, 1f, (eased - 0.62f) / 0.38f);
            position = Vector3.Lerp(approach.position, port.position, k);
        }

        if (ship != null)
        {
            ship.SetPositionAndRotation(position, Quaternion.Slerp(dockStartRotation, port.rotation, eased));
        }

        if (t >= 1f) FinishDocking();
    }

    /// <summary>停靠完成：吸附挂接、冻结战斗、打开机库整备界面。</summary>
    void FinishDocking()
    {
        Current = State.Docked;

        // 实体停靠：舰船吸附并挂接到空间站停泊口
        if (ship != null && station != null && station.dockPort != null)
        {
            if (controller != null) controller.ResetFlight(station.dockPort.position, station.dockPort.rotation);
            else ship.SetPositionAndRotation(station.dockPort.position, station.dockPort.rotation);

            ship.SetParent(station.dockPort, true);
            ship.localPosition = Vector3.zero;
            ship.localRotation = Quaternion.identity;
        }

        // 冻结战斗，打开机库（编队选择），抽奖使用独立界面
        Time.timeScale = 0f;
        if (progress != null)
        {
            progress.CloseDraw();
            progress.HangarPinned = true;
            progress.OpenLoadout();
        }

        UiFeedback.Confirm($"已停靠空间站：{InputBindings.KeyName(GameAction.OpenDraw)} 抽奖 · ←/→ 编队 · {InputBindings.KeyName(GameAction.OpenContracts)} 合同 · Enter 出击 · Esc 退出");

        // 停靠即合同结算口：达标的发钱发声望，没达标的只提示、合同继续挂着
        ContractSystem.Deliver();
    }

    string BuildLoadoutSummary()
    {
        int main = progress.SlotModel(0);
        string mainName = main >= 0 && main < progress.pool.Count ? progress.pool[main].shortName : "无";

        int wings = 0;
        for (int i = 1; i < Progression.SlotCount; i++)
        {
            if (progress.SlotModel(i) >= 0) wings++;
        }

        return $"{mainName} + {wings} 艘僚舰";
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }
}
