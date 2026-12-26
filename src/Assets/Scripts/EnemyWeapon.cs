using UnityEngine;

/// <summary>
/// 靶机武器：在射程内按固定间隔朝玩家发射弹丸。
/// </summary>
public class EnemyWeapon : MonoBehaviour
{
    public Transform target;
    public Transform muzzle;
    public GameObject projectilePrefab;
    public float range = 320f;
    public float fireInterval = 1.6f;
    public float damage = 12f;
    public float projectileSpeed = 220f;
    public float projectileLife = 4f;
    public float aimJitter = 1.2f;
    /// <summary>交战范围：玩家战舰进入该距离后才会被攻击。</summary>
    public float engageRange = 400f;

    TargetDrone drone;
    EnemyPilot pilot;
    float nextFireTime;
    float baseDamage;
    float damageMultiplier = 1f;
    float enrage = 1f;

    void Awake()
    {
        drone = GetComponent<TargetDrone>();
        pilot = GetComponent<EnemyPilot>();
        baseDamage = damage;
        damage = baseDamage * damageMultiplier;
    }

    public void SetDamageMultiplier(float multiplier)
    {
        damageMultiplier = Mathf.Max(0.1f, multiplier);
        if (baseDamage > 0f) damage = baseDamage * damageMultiplier * enrage;
    }

    /// <summary>Boss 阶段切换时的额外狂暴倍率，乘在难度倍率之上。</summary>
    public void SetEnrage(float multiplier)
    {
        enrage = Mathf.Max(0.5f, multiplier);
        if (baseDamage > 0f) damage = baseDamage * damageMultiplier * enrage;
    }

    /// <summary>任务开场进场阶段延迟开火，给玩家留出接敌时间。</summary>
    public void HoldFire(float seconds)
    {
        nextFireTime = Mathf.Max(nextFireTime, Time.time + seconds);
    }

    void Update()
    {
        if (projectilePrefab == null) return;
        if (drone != null && !drone.IsAlive) return;
        if (Time.time < nextFireTime) return;

        Transform aimTarget = ResolveTarget();
        if (aimTarget == null) return;

        Vector3 origin = muzzle != null ? muzzle.position : transform.position;
        Vector3 aimPoint = aimTarget.position + Random.insideUnitSphere * aimJitter;
        Vector3 direction = (aimPoint - origin).normalized;

        var projectile = ProjectilePool.Spawn(projectilePrefab, origin, Quaternion.LookRotation(direction));
        if (projectile != null)
        {
            projectile.Initialize(direction, projectileSpeed, damage, projectileLife);
        }

        nextFireTime = Time.time + fireInterval;
    }

    /// <summary>
    /// 目标优先级：400m 内的玩家战舰队列优先；玩家不在交战范围时，改为攻击射程内有战斗力的空间站。
    /// </summary>
    Transform ResolveTarget()
    {
        Vector3 origin = muzzle != null ? muzzle.position : transform.position;

        Transform pilotTarget = pilot != null ? pilot.CurrentTarget : null;
        if (IsPlayerUnit(pilotTarget) && Vector3.Distance(origin, pilotTarget.position) <= engageRange)
        {
            return Vector3.Distance(origin, pilotTarget.position) <= range ? pilotTarget : null;
        }

        if (IsPlayerUnit(target) && Vector3.Distance(origin, target.position) <= engageRange)
        {
            return Vector3.Distance(origin, target.position) <= range ? target : null;
        }

        // 玩家战舰已脱离交战范围：转火空间站
        if (pilotTarget != null && pilotTarget.GetComponentInParent<StationHealth>() != null)
        {
            var stationHealth = pilotTarget.GetComponentInParent<StationHealth>();
            if (stationHealth != null && stationHealth.IsAlive && Vector3.Distance(origin, pilotTarget.position) <= range)
                return pilotTarget;
        }

        var station = SpaceStation.FindNearest(origin, range);
        if (station != null && station.Health != null && station.Health.IsAlive) return station.transform;

        return null;
    }

    static bool IsPlayerUnit(Transform unit)
    {
        if (unit == null) return false;

        return unit.GetComponentInParent<PlayerLoadout>() != null
            || unit.GetComponentInParent<PlayerDefense>() != null
            || unit.GetComponentInParent<Wingman>() != null;
    }
}
