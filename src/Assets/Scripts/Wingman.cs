using UnityEngine;

/// <summary>
/// 僚舰：按舰队编成使用卡池战舰的属性与外观，保持编队槽位并锁定敌舰开火。
/// 拥有独立血量，被击落后隐藏数秒再回到槽位重生；空槽时整舰隐藏。
/// </summary>
public class Wingman : MonoBehaviour
{
    public float maxSpeed = 110f;
    public float acceleration = 45f;
    public float fireInterval = 0.45f;
    public float range = 420f;
    public float damage = 12f;
    public float projectileSpeed = 380f;
    public float maxHealth = 55f;
    /// <summary>僚舰护盾：先于船体吸收伤害，受击瞬间在攻击方向显示护盾弧。</summary>
    public float maxShield = 26f;
    public float shieldRegenDelay = 4f;
    public float shieldRegenRate = 8f;
    public float respawnDelay = 6f;
    public Material explosionMaterial;
    public GameObject projectilePrefab;
    public Transform muzzle;

    /// <summary>绕目标的攻击方位偏移（度），由编队分配，避免僚机挤在同一点。</summary>
    public float attackAngle;

    // ---------------------------------------------------------------- 跟着主舰吃导航

    /// <summary>僚机在导航里的阶段：待命（主舰已出发、自己还没到点）、巡航、回位（主舰停了，飞回主舰身边）。</summary>
    public enum NavPhase
    {
        None,
        Hold,
        Cruise,
        Rejoin
    }

    /// <summary>回位判定半径：进到这个距离以内就交回编队跟随，槽位逻辑会自己收敛到位。</summary>
    public const float RejoinRadius = 80f;

    [System.NonSerialized] public NavPhase navPhase;

    Vector3 navTarget;
    float navStartAt;
    float navStuck;

    /// <summary>本舰是否正在执行导航（含待命与回位）。</summary>
    public bool InNav => navPhase != NavPhase.None;

    /// <summary>主舰点「出发」时下发：delay 秒后开始直飞 target。</summary>
    public void BeginNav(Vector3 target, float delay)
    {
        if (!HasShip || !alive) return;

        navTarget = target;
        navStartAt = Time.time + Mathf.Max(0f, delay);
        navStuck = 0f;
        navPhase = delay > 0.01f ? NavPhase.Hold : NavPhase.Cruise;
    }

    /// <summary>主舰导航结束（抵达 / 被打断）：不再飞原目标，改飞主舰当前所在位置。</summary>
    public void RejoinLeader()
    {
        if (navPhase == NavPhase.None) return;
        navPhase = NavPhase.Rejoin;
        navStuck = 0f;
    }

    public void AbortNav()
    {
        navPhase = NavPhase.None;
        navStuck = 0f;
    }

    /// <summary>浮动原点重定位后，正在飞的目标坐标要同步减掉，否则会飞向旧世界。</summary>
    public void ShiftNavTarget(Vector3 delta)
    {
        if (navPhase == NavPhase.None) return;
        navTarget -= delta;
    }

    /// <summary>巡航：主舰同速（480 m/s）直飞目标点，接近时按同一套收油曲线减速。</summary>
    void DriveNav()
    {
        if (Time.timeScale <= 0f)
        {
            navPhase = NavPhase.None;
            return;
        }

        // 待命：主舰已经冲出去，僚机原地等 0.5 秒再点火（不是"跟着主舰速度一起走"）
        if (navPhase == NavPhase.Hold)
        {
            velocity = Vector3.MoveTowards(velocity, Vector3.zero, acceleration * Time.deltaTime);

            Vector3 holdPrevious = transform.position;
            transform.position += velocity * Time.deltaTime;
            SpaceStation.ResolveBounce(transform, holdPrevious, ref velocity, 6f);
            PlanetSurface.Resolve(transform, holdPrevious, ref velocity, 6f);

            // 原地待命也保持舰头与主舰同向，起飞那一刻不会先转半圈
            transform.rotation = Quaternion.Slerp(transform.rotation, slotRotation,
                1f - Mathf.Exp(-9f * Time.deltaTime));

            if (Time.time >= navStartAt) navPhase = NavPhase.Cruise;
            return;
        }

        // 回位的目标取编队槽位（每帧由 SquadCommander 刷新），等价于"主舰身边"
        Vector3 target = navPhase == NavPhase.Rejoin ? slot : navTarget;
        float arrive = navPhase == NavPhase.Rejoin ? RejoinRadius : NavDrive.ArriveRadius;
        float distance = Vector3.Distance(transform.position, target);

        if (distance <= arrive)
        {
            navPhase = NavPhase.None;
            navStuck = 0f;
            return;
        }

        Vector3 dir = (target - transform.position) / Mathf.Max(0.001f, distance);
        if (dir.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-2.4f * Time.deltaTime));
        }

        float cruise = NavDrive.CruiseSpeed * Mathf.Clamp01(distance / NavDrive.SlowRadius);
        cruise = Mathf.Max(cruise, 100f);

        Vector3 wanted = transform.forward * cruise;
        velocity = Vector3.Lerp(velocity, wanted, 1f - Mathf.Exp(-6f * Time.deltaTime));

        Vector3 previous = transform.position;
        transform.position += velocity * Time.deltaTime;
        SpaceStation.ResolveBounce(transform, previous, ref velocity, 6f);
        PlanetSurface.Resolve(transform, previous, ref velocity, 6f);

        // 卡死保护：被几何挡住、连续 0.8 秒推不动就交回编队跟随
        if ((transform.position - previous).sqrMagnitude > 0.25f) navStuck = 0f;
        else navStuck += Time.deltaTime;
        if (navStuck > 0.8f)
        {
            navPhase = NavPhase.None;
            navStuck = 0f;
        }
    }

    public bool IsAlive => alive;
    public bool HasShip { get; private set; }
    public string ShipName => ship != null ? ship.shortName : "空槽";
    public float Health => health;
    public float HealthRatio => maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;

    /// <summary>阵亡后剩余重生时间（存活时为 0）。</summary>
    public float RespawnRemaining => alive ? 0f : Mathf.Max(0f, respawnAt - Time.time);

    ShipDefinition ship;
    Vector3 slot;
    Quaternion slotRotation = Quaternion.identity;
    Vector3 leaderVel;
    Vector3 velocity;
    SquadOrder order;
    float nextFire;
    float scanTimer;
    TargetDrone currentEnemy;
    TargetDrone priorityTarget;

    float health;
    float shield;
    float lastShieldHit;
    bool alive = true;
    float respawnAt;
    Transform visual;
    Collider bodyCollider;
    ShipTrail trail;
    ShieldArc shieldArc;
    Vector3 lastTrailPos;

    /// <summary>
    /// 发动机拖尾：交给 ShipTrail 统一实现（左右双引擎各一条，外层光晕 + 内层亮芯）。
    /// 挂在根节点下：Visual 的子物体会被 ShipVisuals.HideGraybox 隐藏，放进去会一起被关掉。
    /// </summary>
    void BuildTrail()
    {
        trail = ShipTrail.Attach(transform, visual, 0.72f, false);
        lastTrailPos = transform.position;
    }


    public static Wingman FindNearest(Vector3 position, float range)
    {
        Wingman best = null;
        float bestDistance = range;

        foreach (var wing in Object.FindObjectsOfType<Wingman>())
        {
            if (wing == null || !wing.HasShip || !wing.IsAlive) continue;
            float distance = Vector3.Distance(position, wing.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = wing;
            }
        }

        return best;
    }

    void Awake()
    {
        health = maxHealth;
        visual = transform.Find("Visual");
        bodyCollider = GetComponent<Collider>();
        shieldArc = ShieldArc.Ensure(transform, visual);
        BuildTrail();
    }

    /// <summary>编制战舰：应用型号属性、改造设计与外观；传入 null 表示该槽位不上场。</summary>
    public void SetShip(ShipDefinition definition, ShipDesign design = null)
    {
        ship = definition;
        HasShip = definition != null;

        if (!HasShip)
        {
            alive = false;
            if (trail != null) { trail.SetEmitting(false); trail.Clear(); }
            gameObject.SetActive(false);
            return;
        }

        var stats = ModuleCatalog.Evaluate(definition, design);

        maxHealth = Mathf.Max(20f, stats.maxHull * 0.6f);
        maxShield = Mathf.Max(10f, stats.maxShield * 0.35f);
        health = maxHealth;
        shield = maxShield;
        lastShieldHit = -999f;
        alive = true;
        respawnAt = 0f;
        maxSpeed = Mathf.Clamp(110f * stats.speedMultiplier, 60f, 180f);
        damage = Mathf.Max(4f, stats.damage * 0.7f);
        fireInterval = Mathf.Max(0.22f, stats.fireInterval * 1.5f);

        if (visual != null)
        {
            visual.gameObject.SetActive(true);
            float scale = Mathf.Clamp(definition.visualScale, 0.7f, 1.4f);
            visual.localScale = Vector3.one * scale;

            // 僚机同样使用 M4 导出的模型，缺模型时回退灰盒
            if (!ShipVisuals.Mount(definition.id, visual)) ShipVisuals.Unmount(visual);

            // 模型换好后再贴合护盾球壳半径，否则护盾会按灰盒尺寸罩在小船外面
            shieldArc = ShieldArc.Ensure(transform, visual);

            // 模型换好后再按包围盒定位左右引擎口，拖尾才会从喷口喷出来
            if (trail != null)
            {
                trail.Refit(visual);
                trail.SetEmitting(false);
                trail.Clear();
            }
        }
        if (bodyCollider != null) bodyCollider.enabled = true;

        gameObject.SetActive(true);
    }

    public void SetSlot(Vector3 target, SquadOrder squadOrder, Quaternion leaderRotation, Vector3 leaderVelocity)
    {
        slot = target;
        slotRotation = leaderRotation;
        leaderVel = leaderVelocity;
        order = squadOrder;
    }

    public void SetPriorityTarget(TargetDrone target)
    {
        priorityTarget = target;
    }

    void Update()
    {
        if (!HasShip) return;

        if (!alive)
        {
            if (Time.time >= respawnAt) Respawn();
            return;
        }

        if (navPhase != NavPhase.None)
        {
            // 编队跟随导航：主舰出发后按延迟起飞，主舰停下后飞回主舰身边再交回编队
            DriveNav();
        }
        else
        {
            if (order == SquadOrder.Attack) Engage();

            bool hasEnemy = order == SquadOrder.Attack && currentEnemy != null && currentEnemy.IsAlive;
            if (hasEnemy)
            {
                // 攻击指令：脱离队形，按各自的方位角抵近敌舰约 90m 处开火
                Vector3 dir = currentEnemy.transform.position - transform.position;
                if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
                dir.Normalize();

                Vector3 approach = Quaternion.AngleAxis(attackAngle, Vector3.up) * dir;
                Vector3 attackSlot = currentEnemy.transform.position - approach * 90f;
                Move(attackSlot);
            }
            else
            {
                Move(slot);
            }
        }

        // 护盾脱离交火后回充，让"挨打不致命"的舰队感成立
        if (shield < maxShield && Time.time - lastShieldHit >= shieldRegenDelay)
        {
            shield = Mathf.Min(maxShield, shield + shieldRegenRate * Time.deltaTime);
        }

        // 引擎尾焰常开：TrailRenderer 只在有位移时新增顶点，静止时尾迹自然收短。
        // 这里再按速度把尾迹时长从 0.12s 拉到 0.6s：加速/转向时弧线更舒展，刹停后自动收回一截。
        if (trail != null)
        {
            trail.SetEmitting(alive);
            if (alive)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                float speed = (transform.position - lastTrailPos).magnitude / dt;
                lastTrailPos = transform.position;
                trail.Drive(Mathf.Clamp01(speed / 65f), dt);
            }
        }
    }

    public void TakeDamage(float amount, Vector3 point)
    {
        if (!HasShip || !alive) return;

        lastShieldHit = Time.time;
        float absorbed = Mathf.Min(shield, amount);
        shield -= absorbed;

        // 护盾还有料时只显现护盾弧，不冒装甲火花：玩家能一眼看出"这一发被盾吃了"
        if (absorbed > 0.01f && shieldArc != null) shieldArc.Hit(point, amount);

        float rest = amount - absorbed;
        if (rest > 0.01f)
        {
            health -= rest;
            SpawnBurst(point, 0.5f, 2.5f);
        }

        if (health <= 0f) Die();
    }

    void Die()
    {
        alive = false;
        health = 0f;
        velocity = Vector3.zero;
        respawnAt = Time.time + respawnDelay;
        AbortNav();

        if (visual != null) visual.gameObject.SetActive(false);
        if (bodyCollider != null) bodyCollider.enabled = false;
        if (trail != null) trail.SetEmitting(false);
        if (shieldArc != null) shieldArc.Hide();

        CombatFx.CoreFlash(transform.position, 0.9f);
        CombatFx.Debris(transform.position, Vector3.one * 9f, 6, 1.6f);
        SpawnBurst(transform.position, 1f, 9f);
        Debug.Log($"[Wingman] {name}（{ShipName}）被击落，{respawnDelay:F0}s 后重生");
    }

    void Respawn()
    {
        transform.position = slot;
        transform.rotation = slotRotation;
        velocity = Vector3.zero;
        currentEnemy = null;
        health = maxHealth;
        shield = maxShield;
        lastShieldHit = -999f;
        alive = true;

        if (visual != null) visual.gameObject.SetActive(true);
        if (bodyCollider != null) bodyCollider.enabled = true;
        if (trail != null) { trail.Clear(); trail.SetEmitting(true); }

        // 重生是瞬移，不能把它当成高速，否则拖尾会突然被拉满
        lastTrailPos = transform.position;
    }

    void Move(Vector3 target)
    {
        Vector3 toSlot = target - transform.position;

        // 跟随编队以主舰速度为基准，槽位偏差只做微调：主舰转向时不会逼着僚机横着抢位。
        Vector3 desiredVelocity = leaderVel + toSlot * 1.8f;
        // 主舰比僚机快时不能把僚机钳死在 maxSpeed，否则整队越追越远
        float cap = Mathf.Max(maxSpeed, leaderVel.magnitude * 1.12f);
        desiredVelocity = Vector3.ClampMagnitude(desiredVelocity, cap);
        velocity = Vector3.MoveTowards(velocity, desiredVelocity, acceleration * Time.deltaTime);

        Vector3 previousPosition = transform.position;
        transform.position += velocity * Time.deltaTime;

        SpaceStation.ResolveBounce(transform, previousPosition, ref velocity, 6f);
        PlanetSurface.Resolve(transform, previousPosition, ref velocity, 6f);

        // 跟随指令：舰头对齐主舰，整队同向；攻击指令：朝实际运动方向/目标。
        // 以前一律按 velocity 取朝向，主舰一转向僚机就被甩成侧身。
        Quaternion want;
        if (order == SquadOrder.Follow)
        {
            // 在主舰朝向的基础上叠一层极小幅度、按舰错相的浮沉/摆动，
            // 编队不会像一排克隆体钉在空间里；幅度控制在 1~2°，仍看得出来是同向编队。
            float phase = attackAngle * Mathf.Deg2Rad;
            float swayX = Mathf.Sin(Time.time * 1.15f + phase) * 1.6f;
            float swayY = Mathf.Sin(Time.time * 0.72f + phase * 1.7f) * 1.2f;
            float swayZ = Mathf.Sin(Time.time * 0.95f + phase * 2.4f) * 1.0f;
            want = slotRotation * Quaternion.Euler(swayX, swayY, swayZ);
        }
        else if (velocity.sqrMagnitude > 1f)
        {
            want = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }
        else
        {
            return;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-9f * Time.deltaTime));
    }

    /// <summary>锁敌：优先指挥系统指定目标，否则锁定最近敌舰。</summary>
    void Engage()
    {
        scanTimer -= Time.deltaTime;

        bool priorityValid = priorityTarget != null && priorityTarget.IsAlive &&
                             Vector3.Distance(transform.position, priorityTarget.transform.position) <= range;

        if (priorityValid)
        {
            currentEnemy = priorityTarget;
        }
        else if (scanTimer <= 0f || currentEnemy == null || !currentEnemy.IsAlive)
        {
            scanTimer = 0.5f;
            currentEnemy = TargetDrone.FindNearest(transform.position, range);
        }

        if (currentEnemy == null || !currentEnemy.IsAlive) return;
        if (Time.time < nextFire) return;

        Vector3 origin = muzzle != null ? muzzle.position : transform.position;
        Vector3 direction = (currentEnemy.transform.position - origin).normalized;

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-6f * Time.deltaTime));

        var projectile = ProjectilePool.Spawn(projectilePrefab, origin, Quaternion.LookRotation(direction));
        if (projectile != null)
        {
            projectile.Initialize(direction, projectileSpeed, damage, 4f);
        }

        nextFire = Time.time + fireInterval;
    }

    void SpawnBurst(Vector3 position, float startScale, float endScale)
    {
        BurstEffect.Play(position, startScale, endScale, explosionMaterial);
    }
}
