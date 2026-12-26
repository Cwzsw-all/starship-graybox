using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌方战舰本体：血量、受击、击毁奖励与延迟重生。
/// 移动与锁敌由 EnemyPilot 负责（不再自转、不再由父级带动绕圈）。
/// </summary>
public class TargetDrone : MonoBehaviour
{
    public float maxHealth = 100f;
    public float respawnDelay = 4f;
    public Material explosionMaterial;

    /// <summary>
    /// 声望派来的巡逻舰（方案 5.1 的敌对出口）：不注册进敌舰表、不计击杀、不掉碎片、
    /// 不推合同进度、不触发剧情，也不重生。它们只是「那家人记得你干过什么」的实体表现。
    /// </summary>
    public bool neutralized;

    public bool IsAlive => alive;
    public float Health => health;

    static int aliveCounter;
    public static int AliveCount => aliveCounter;

    // HUD / 雷达共用的存活敌舰注册表：避免每帧 FindObjectsOfType 产生 GC
    static readonly List<TargetDrone> active = new List<TargetDrone>();
    public static IReadOnlyList<TargetDrone> Active => active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCounter()
    {
        aliveCounter = 0;
        active.Clear();
    }

    public static TargetDrone FindNearest(Vector3 position, float range)
    {
        TargetDrone best = null;
        float bestDistance = range;

        for (int i = 0; i < active.Count; i++)
        {
            var drone = active[i];
            if (drone == null || !drone.IsAlive) continue;
            float distance = Vector3.Distance(position, drone.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = drone;
            }
        }

        return best;
    }

    float health;
    float baseHealth;
    bool alive;
    Vector3 spawnCenter;
    Transform visual;

    void Awake()
    {
        spawnCenter = transform.position;
        // 血量上限可能已被 EnemyProfile 按数据表改写，基准值随之确定
        baseHealth = maxHealth;
        health = maxHealth;
        alive = true;
        if (!neutralized) aliveCounter++;
        visual = transform.Find("Visual");
    }

    void OnEnable()
    {
        FloatingOrigin.Rebased += OnOriginRebased;
        if (!neutralized && !active.Contains(this)) active.Add(this);
    }

    void OnDisable()
    {
        FloatingOrigin.Rebased -= OnOriginRebased;
        active.Remove(this);
    }

    /// <summary>浮动原点重定位后同步重生中心，避免敌舰被拉回旧世界坐标。</summary>
    void OnOriginRebased(Vector3 delta)
    {
        spawnCenter -= delta;
    }

    void OnDestroy()
    {
        if (alive && !neutralized) aliveCounter--;
    }

    /// <summary>
    /// 克隆出来之后立刻转成「巡逻舰」：把 Awake 已经记进敌舰表的账收回去。
    /// 不这么做，克隆体在场景里存在的那一帧就会让 HUD 的存活数跳一下。
    /// </summary>
    public void Neutralize()
    {
        if (neutralized) return;
        neutralized = true;
        if (alive) aliveCounter--;
        active.Remove(this);
    }

    /// <summary>返回本次命中是否击毁目标，供命中反馈区分普通命中与击杀。</summary>
    public bool TakeDamage(float amount, Vector3 point, bool byPlayer = false)
    {
        if (!alive) return false;

        health -= amount;
        SpawnBurst(point, 0.6f, 3f);

        if (health <= 0f)
        {
            Die(byPlayer);
            // 巡逻舰不给「击毁」的命中反馈，它在任务账上是空气
            return !neutralized;
        }

        return false;
    }

    /// <summary>任务开场布阵：移到新位置并清空机动状态，重生点同步更新。</summary>
    public void PlaceAt(Vector3 position)
    {
        spawnCenter = position;
        transform.position = position;

        var pilot = GetComponent<EnemyPilot>();
        if (pilot != null) pilot.ResetMotion();
    }

    /// <summary>
    /// 数据表改写血量上限时用：基准值一起更新。
    /// 只写 maxHealth 会让 baseHealth 停在场景里的旧值，后续难度倍率会按旧基准放大（曾出现重巡 544 而非 884）。
    /// </summary>
    public void SetBaseHealth(float value)
    {
        if (value <= 0f) return;

        float ratio = maxHealth > 0f ? health / maxHealth : 1f;
        baseHealth = value;
        maxHealth = value;
        if (alive) health = value * Mathf.Clamp01(ratio);
    }

    /// <summary>
    /// 难度递增：按倍率调整血量与武器伤害，已受伤的目标按比例保留伤势。
    /// 可在未激活状态下调用（此时只更新 maxHealth，激活时 Awake 会按新上限补满）。
    /// </summary>
    public void SetDifficulty(float healthMultiplier, float damageMultiplier)
    {
        if (baseHealth <= 0f) baseHealth = maxHealth;

        float ratio = maxHealth > 0f ? health / maxHealth : 1f;
        maxHealth = baseHealth * Mathf.Max(0.1f, healthMultiplier);
        if (alive) health = maxHealth * Mathf.Clamp01(ratio);

        var weapon = GetComponent<EnemyWeapon>();
        if (weapon != null) weapon.SetDamageMultiplier(damageMultiplier);

        var heavyWeapon = GetComponent<HeavyWeapon>();
        if (heavyWeapon != null) heavyWeapon.SetDamageMultiplier(damageMultiplier);
    }

    void Die(bool byPlayer)
    {
        alive = false;
        health = 0f;
        if (!neutralized) aliveCounter--;

        // 三段爆破解体：白闪压住舰体 → 分件飞散 → 二次等离子云。
        // 舰体延迟 0.06 s 再隐藏，白闪那一帧还能看到舰体轮廓被照亮。
        Vector3 size = VisualSize();
        CombatFx.CoreFlash(transform.position, 1.2f);
        CombatFx.Debris(transform.position, size, 9, 2.0f);
        CombatFx.PlasmaCloud(transform.position, 1.1f, 0.20f);

        // 巡逻舰：炸完就撤场，不重生、不记账、不给慢镜
        if (neutralized)
        {
            if (visual != null) StartCoroutine(HideVisualAfter(0.06f));
            var patrolCollider = GetComponent<Collider>();
            if (patrolCollider != null) patrolCollider.enabled = false;
            Destroy(gameObject, 1.6f);
            return;
        }

        if (byPlayer) CombatFx.SlowMo(0.12f);

        if (visual != null) StartCoroutine(HideVisualAfter(0.06f));

        var collider = GetComponent<Collider>();
        if (collider != null) collider.enabled = false;

        CombatStats.Kills++;

        if (Progression.Instance != null)
        {
            Progression.Instance.AddFragments(Progression.Instance.fragmentsPerKill);
        }

        // 击杀播报：常驻列表记下每一次战果，重型单位再额外给一条居中 Toast
        if (byPlayer)
        {
            StoryDirector.Kill();
            ContractSystem.ReportCull();

            var profile = GetComponent<EnemyProfile>();
            string type = profile != null ? profile.archetype : "scout";

            if (type == "cruiser")
            {
                RunStats.AddHeavyKill();
                UiFeedback.Toast("重型巡洋舰击沉 · 编队阵线松动",
                    new Color(1f, 0.66f, 0.38f), 2.2f);
                UiFeedback.KillFeed("击毁 · 重型巡洋舰", new Color(1f, 0.72f, 0.40f));
            }
            else if (type == "corvette")
            {
                UiFeedback.Toast("护卫舰击毁", new Color(0.95f, 0.78f, 0.52f), 1.4f);
                UiFeedback.KillFeed("击毁 · 护卫舰", new Color(0.95f, 0.80f, 0.56f));
            }
            else
            {
                UiFeedback.KillFeed("击毁 · 无人机", new Color(0.62f, 0.84f, 0.95f), 8f);
            }
        }

        StartCoroutine(RespawnAfterDelay());
    }

    IEnumerator HideVisualAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (visual != null) visual.gameObject.SetActive(false);
    }

    /// <summary>舰体世界尺寸，供崩解碎片的散布范围使用；没有模型时按原型长度估。</summary>
    Vector3 VisualSize()
    {
        if (visual == null) return Vector3.one * 8f;

        bool has = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        foreach (var rd in visual.GetComponentsInChildren<Renderer>())
        {
            if (rd == null) continue;
            if (rd is TrailRenderer) continue;
            if (!has) { b = rd.bounds; has = true; }
            else b.Encapsulate(rd.bounds);
        }

        if (!has || b.size.sqrMagnitude < 0.0001f) return Vector3.one * 8f;
        return b.size;
    }

    IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        // 重生在玩家外围方向，避免直接在身边刷出后立刻贴脸开火
        Vector3 center = spawnCenter;
        var player = PlayerLoadout.Instance;
        if (player != null)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y) * 0.25f;
            direction.Normalize();
            center = player.transform.position + direction * 380f;
        }

        transform.position = center;

        health = maxHealth;
        alive = true;
        aliveCounter++;

        var pilot = GetComponent<EnemyPilot>();
        if (pilot != null) pilot.ResetMotion();

        if (visual != null) visual.gameObject.SetActive(true);
        var collider = GetComponent<Collider>();
        if (collider != null) collider.enabled = true;
    }

    void SpawnBurst(Vector3 position, float startScale, float endScale)
    {
        BurstEffect.Play(position, startScale, endScale, explosionMaterial);
    }
}
