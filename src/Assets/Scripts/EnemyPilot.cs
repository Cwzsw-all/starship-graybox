using UnityEngine;

/// <summary>
/// 敌方锁敌：定期选择最近的我方单位（玩家主舰或僚舰），转向并逼近到攻击距离，
/// 取代原先的绕圈与自转。重型舰使用更大间距与更低速度。
/// </summary>
public class EnemyPilot : MonoBehaviour
{
    public float speed = 60f;
    public float acceleration = 34f;
    public float standoff = 160f;
    public float heightOffset = 10f;
    public float horizontalAngle;
    public float retargetInterval = 1.2f;
    /// <summary>交战范围：玩家战舰进入该距离后才作为优先目标。</summary>
    public float engageRange = 400f;

    /// <summary>慌乱截止时间（`Time.time`）：在此之前不守站位、小半径乱飞，由编队队长阵亡触发。</summary>
    [System.NonSerialized] public float panicUntil;

    public bool IsPanicking => Time.time < panicUntil;

    /// <summary>让本舰慌乱若干秒：缩到近距绕飞、丢掉编队站位。</summary>
    public void Panic(float seconds)
    {
        panicUntil = Mathf.Max(panicUntil, Time.time + Mathf.Max(0f, seconds));
        velocity *= 0.5f;
    }

    public void ClearPanic()
    {
        panicUntil = 0f;
    }

    public Transform CurrentTarget { get; private set; }

    /// <summary>当前速度，供玩家炮火做提前量预测。</summary>
    public Vector3 Velocity => velocity;

    TargetDrone drone;
    Vector3 velocity;
    float retargetTimer;

    void Awake()
    {
        drone = GetComponent<TargetDrone>();
    }

    void OnEnable()
    {
        retargetTimer = 0f;
        velocity = Vector3.zero;
    }

    void Update()
    {
        if (drone != null && !drone.IsAlive) return;

        retargetTimer -= Time.deltaTime;
        if (retargetTimer <= 0f || CurrentTarget == null || !IsTargetValid(CurrentTarget))
        {
            retargetTimer = retargetInterval;
            AcquireTarget();
        }

        if (CurrentTarget == null) return;

        Vector3 toTarget = CurrentTarget.position - transform.position;

        Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
        float flatDistance = flat.magnitude;

        // 站位方向取“目标指向本舰”的外侧方向：敌舰始终在外围绕飞保持距离，
        // 不会为了到达目标背面的站位而直接穿过目标（旧写法导致的贴脸问题）。
        Vector3 outward = flatDistance > 1f ? -flat / flatDistance : Vector3.forward;

        // 侧向展开角限制在 ±75°：即使配置了 124°/186° 这类大角度，也只会绕到侧后方，
        // 不会把站位算到目标另一侧而再次穿越。
        // 队长阵亡后的慌乱期放弃扇角，改成左右大幅摆动地贴近乱飞。
        bool panicking = IsPanicking;
        float flankAngle = panicking
            ? Mathf.Sin(Time.time * 2.6f + transform.position.x * 0.05f) * 55f
            : Mathf.Clamp(horizontalAngle, -75f, 75f);
        Vector3 approach = Quaternion.AngleAxis(flankAngle, Vector3.up) * outward;

        // 攻击空间站时站位要在站体碰撞半径之外，避免一直贴着球面反弹
        float effectiveStandoff = panicking ? Mathf.Max(95f, standoff * 0.6f) : standoff;
        var stationTarget = CurrentTarget.GetComponentInParent<SpaceStation>();
        if (stationTarget != null)
        {
            effectiveStandoff = stationTarget.WorldRadius + Mathf.Max(60f, standoff * 0.35f);
        }

        Vector3 desired;
        if (flatDistance < effectiveStandoff * 0.9f)
        {
            // 已被贴身：放弃站位，直线后撤优先恢复安全距离
            desired = transform.position + outward * (effectiveStandoff - flatDistance + 60f) + Vector3.up * heightOffset;
        }
        else
        {
            desired = CurrentTarget.position + approach * effectiveStandoff + Vector3.up * heightOffset;
        }
        Vector3 toDesired = desired - transform.position;
        Vector3 desiredVelocity = Vector3.ClampMagnitude(
            toDesired * (panicking ? 1.7f : 1.2f),
            panicking ? speed * 1.35f : speed);
        velocity = Vector3.MoveTowards(velocity, desiredVelocity, acceleration * Time.deltaTime);
        Vector3 previousPosition = transform.position;
        transform.position += velocity * Time.deltaTime;

        SpaceStation.ResolveBounce(transform, previousPosition, ref velocity, 8f);
        PlanetSurface.Resolve(transform, previousPosition, ref velocity, 8f);

        if (toTarget.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }
    }

    /// <summary>任务开场重新布阵：清空速度与锁定，避免带着上一场的惯性冲刺。</summary>
    public void ResetMotion()
    {
        velocity = Vector3.zero;
        retargetTimer = 0f;
        CurrentTarget = null;
    }

    void AcquireTarget()
    {
        Transform best = null;
        float bestDistance = float.MaxValue;

        var player = PlayerLoadout.Instance;
        if (player != null)
        {
            best = player.transform;
            bestDistance = Vector3.Distance(transform.position, best.position);
        }

        var wing = Wingman.FindNearest(transform.position, float.MaxValue);
        if (wing != null)
        {
            float distance = Vector3.Distance(transform.position, wing.transform.position);
            if (distance < bestDistance)
            {
                best = wing.transform;
                bestDistance = distance;
            }
        }

        // 玩家战舰全部在交战范围外时，转去攻击空间站
        if (best == null || bestDistance > engageRange)
        {
            var station = SpaceStation.FindNearest(transform.position, float.MaxValue);
            if (station != null && station.Health != null && station.Health.IsAlive)
            {
                best = station.transform;
                bestDistance = Vector3.Distance(transform.position, best.position);
            }
        }

        if (best != null && best != CurrentTarget)
        {
            Debug.Log($"[EnemyPilot] {name} 锁定 {best.name}（{bestDistance:F0} m）");
        }

        CurrentTarget = best;
    }

    bool IsTargetValid(Transform target)
    {
        if (target == null) return false;

        var wing = target.GetComponentInParent<Wingman>();
        if (wing != null && !wing.IsAlive) return false;

        var station = target.GetComponentInParent<StationHealth>();
        return station == null || station.IsAlive;
    }
}

