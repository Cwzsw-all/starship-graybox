using UnityEngine;

/// <summary>
/// 玩家武器：按住鼠标左键或 F 连续发射，方向取瞄准源（相机）正前方。
/// </summary>
public class WeaponSystem : MonoBehaviour
{
    public Transform muzzle;
    public Transform aimSource;
    public GameObject projectilePrefab;
    public float fireInterval = 0.12f;
    public float projectileSpeed = 450f;
    public float damage = 12f;
    public float projectileLife = 5f;
    public float spread = 0.0018f;

    /// <summary>弹丸与准星射线的汇聚距离：让枪口偏移不再造成近距离弹道偏移。</summary>
    public float convergence = 350f;

    /// <summary>辅助瞄准：准星附近这个半径内的敌舰会被吸附，并按速度做提前量。
    /// 灰盒阶段弹速 900 m/s 时，150 m 外环绕的敌机需要约 12 m 提前量，手动很难打中。</summary>
    public float aimAssistRadius = 7f;
    public float aimAssistRange = 600f;

    float nextFireTime;
    Camera aimCamera;
    bool warnedMuzzle;
    bool loggedFirstShot;

    void Update()
    {
        // 停靠整备（timeScale = 0）时不响应开火
        if (Time.timeScale <= 0f) return;

        bool firing = !PauseMenu.FireBlocked && GameInput.FireHeld();

        if (!firing || Time.time < nextFireTime) return;

        nextFireTime = Time.time + fireInterval;
        Fire();
    }

    /// <summary>应用改造后的武器参数（含武器模块覆盖与伤害/射速倍率）。</summary>
    public void Apply(RefitStats stats)
    {
        if (stats == null) return;

        damage = stats.damage;
        fireInterval = stats.fireInterval;
        projectileSpeed = stats.projectileSpeed;
        projectileLife = stats.projectileLife;
        spread = stats.spread;
        convergence = stats.convergence;
        aimAssistRadius = stats.aimAssistRadius;
        aimAssistRange = stats.aimAssistRange;
    }

    void Fire()
    {
        if (projectilePrefab == null) return;

        // 枪口引用丢了（换模型、场景被改）不等于不能开火：退化到舰艏前方一点，别静默失败
        Vector3 muzzlePos = muzzle != null ? muzzle.position : transform.position + transform.forward * 6f;
        if (muzzle == null && !warnedMuzzle)
        {
            warnedMuzzle = true;
            Debug.LogWarning("[WeaponSystem] muzzle 引用为空，改用舰艏位置开火");
        }

        Transform basis = aimSource != null ? aimSource : transform;

        // 以准星射线上 350m 处的点作为汇聚点：弹丸从枪口飞向该点，
        // 修正枪口与相机的垂直视差（旧写法平行发射，150m 处会比准星低 6~8m）。
        Vector3 direction;
        if (aimSource != null)
        {
            if (aimCamera == null) aimCamera = aimSource.GetComponent<Camera>();
            if (aimCamera != null)
            {
                Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Vector3 aimPoint = ray.origin + ray.direction * convergence;

                // 准星附近有敌舰时改用预测拦截点，抵消环绕速度带来的提前量。
                if (TryGetAssistPoint(ray, muzzlePos, out Vector3 intercept)) aimPoint = intercept;

                direction = (aimPoint - muzzlePos).normalized;
            }
            else
            {
                direction = basis.forward;
            }
        }
        else
        {
            direction = basis.forward;
        }

        direction += basis.right * Random.Range(-spread, spread)
                   + basis.up * Random.Range(-spread, spread);
        direction.Normalize();

        var projectile = ProjectilePool.Spawn(projectilePrefab, muzzlePos, Quaternion.LookRotation(direction));
        if (projectile != null)
        {
            projectile.Initialize(direction, projectileSpeed, damage, projectileLife, true);
        }

        CombatStats.Shots++;

        // 只打一行：验收时能确认"开火链路真的通了"，不用开常驻日志刷屏
        if (!loggedFirstShot)
        {
            loggedFirstShot = true;
            Debug.Log($"[Weapon] 首发射击 · muzzle={(muzzle != null ? "有" : "空")} · " +
                      $"touch={GameInput.TouchPrimary} · synthetic={GameInput.HasSyntheticFire} · event={GameInput.HasEventFire}");
        }
    }

    /// <summary>
    /// 辅助瞄准：在准星射线的细锥体内找最近的敌舰，返回按弹速与目标速度推算的拦截点。
    /// 只做提前量预测，不改变“玩家必须大致对准”的前提。
    /// </summary>
    bool TryGetAssistPoint(Ray ray, Vector3 muzzlePos, out Vector3 point)
    {
        point = Vector3.zero;

        var hits = Physics.SphereCastAll(ray.origin, aimAssistRadius, ray.direction,
            aimAssistRange, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return false;

        TargetDrone best = null;
        float bestDistance = float.MaxValue;
        foreach (var hit in hits)
        {
            var drone = hit.collider.GetComponentInParent<TargetDrone>();
            if (drone == null || !drone.IsAlive) continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = drone;
            }
        }

        if (best == null) return false;

        var pilot = best.GetComponent<EnemyPilot>();
        Vector3 velocity = pilot != null ? pilot.Velocity : Vector3.zero;
        Vector3 predicted = best.transform.position;
        for (int i = 0; i < 2; i++)
        {
            float travel = Vector3.Distance(muzzlePos, predicted) / Mathf.Max(1f, projectileSpeed);
            predicted = best.transform.position + velocity * travel;
        }

        point = predicted;
        return true;
    }
}
