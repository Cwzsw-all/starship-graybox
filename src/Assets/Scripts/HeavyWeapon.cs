using UnityEngine;

/// <summary>
/// 重型舰独立攻击模式：蓄力 1.6s（眼部核心膨胀发光）→ 三连齐射 → 长冷却。
/// 与无人机单发点射形成层次差异，蓄力期间给玩家留出躲避窗口。
/// </summary>
public class HeavyWeapon : MonoBehaviour
{
    public Transform target;
    public Transform muzzle;
    public GameObject projectilePrefab;

    [Header("交战")]
    public float range = 420f;
    public float aimJitter = 0.6f;

    [Header("蓄力齐射")]
    public float chargeTime = 1.6f;
    public int burstShots = 3;
    public float shotInterval = 0.12f;
    public float cooldown = 3.4f;
    public float spread = 0.022f;
    public float damage = 14f;
    public float projectileSpeed = 240f;
    public float projectileLife = 4f;

    [Header("蓄力表现")]
    public Transform chargeGlowA;
    public Transform chargeGlowB;

    enum Phase
    {
        Idle,
        Charging,
        Burst,
        Cooldown
    }

    TargetDrone drone;
    EnemyPilot pilot;
    Phase phase = Phase.Idle;
    float phaseEnd;
    int shotsLeft;
    float nextShot;
    float baseDamage;
    float damageMultiplier = 1f;
    float enrage = 1f;
    Vector3 glowScaleA;
    Vector3 glowScaleB;
    Vector3 burstAimPoint;

    void Awake()
    {
        drone = GetComponent<TargetDrone>();
        pilot = GetComponent<EnemyPilot>();
        baseDamage = damage;
        damage = baseDamage * damageMultiplier;
        if (chargeGlowA != null) glowScaleA = chargeGlowA.localScale;
        if (chargeGlowB != null) glowScaleB = chargeGlowB.localScale;
    }

    void OnDisable()
    {
        ResetChargeVisual();
        phase = Phase.Idle;
    }

    /// <summary>难度递增时由 TargetDrone 调用；未 Awake 时也安全。</summary>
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

    /// <summary>进场阶段延迟蓄力，避免刚激活就齐射。</summary>
    public void HoldFire(float seconds)
    {
        ResetChargeVisual();
        phase = Phase.Idle;
        phaseEnd = Time.time + seconds;
    }

    Transform AimTarget => pilot != null && pilot.CurrentTarget != null ? pilot.CurrentTarget : target;

    void Update()
    {
        Transform aimTarget = AimTarget;
        if (aimTarget == null || projectilePrefab == null || muzzle == null) return;
        if (drone != null && !drone.IsAlive) return;

        float distance = Vector3.Distance(muzzle.position, aimTarget.position);

        switch (phase)
        {
            case Phase.Idle:
                if (Time.time < phaseEnd) break;
                if (distance <= range) BeginCharge();
                break;

            case Phase.Charging:
                if (distance > range * 1.15f)
                {
                    ResetChargeVisual();
                    phase = Phase.Cooldown;
                    phaseEnd = Time.time + 1.2f;
                    break;
                }

                UpdateChargeVisual();
                if (Time.time >= phaseEnd)
                {
                    ResetChargeVisual();
                    burstAimPoint = PickAimPoint();
                    shotsLeft = Mathf.Max(1, burstShots);
                    nextShot = Time.time;
                    phase = Phase.Burst;
                    Debug.Log($"[HeavyWeapon] {name} 完成蓄力，{burstShots} 连齐射");
                }
                break;

            case Phase.Burst:
                if (Time.time >= nextShot)
                {
                    FireBolt(shotsLeft);
                    shotsLeft--;
                    nextShot = Time.time + shotInterval;

                    if (shotsLeft <= 0)
                    {
                        phase = Phase.Cooldown;
                        phaseEnd = Time.time + cooldown;
                    }
                }
                break;

            case Phase.Cooldown:
                if (Time.time >= phaseEnd) phase = Phase.Idle;
                break;
        }
    }

    void BeginCharge()
    {
        phase = Phase.Charging;
        phaseEnd = Time.time + chargeTime;
    }

    Vector3 PickAimPoint()
    {
        Transform aim = AimTarget;
        if (aim == null) return transform.position + transform.forward * 100f;
        return aim.position + Random.insideUnitSphere * aimJitter;
    }

    void FireBolt(int remaining)
    {
        Vector3 origin = muzzle.position;
        Vector3 direction = (burstAimPoint - origin).normalized;

        int shotIndex = Mathf.Max(1, burstShots) - remaining;
        float offset = shotIndex - (burstShots - 1) * 0.5f;
        direction += transform.right * offset * spread + transform.up * offset * spread * 0.4f;
        direction.Normalize();

        var projectile = ProjectilePool.Spawn(projectilePrefab, origin, Quaternion.LookRotation(direction));
        if (projectile != null)
        {
            projectile.Initialize(direction, projectileSpeed, damage, projectileLife);
        }
    }

    void UpdateChargeVisual()
    {
        float t = Mathf.Clamp01(1f - (phaseEnd - Time.time) / Mathf.Max(0.01f, chargeTime));
        float pulse = 1f + 1.6f * t + 0.12f * Mathf.Sin(Time.time * 24f);

        if (chargeGlowA != null) chargeGlowA.localScale = glowScaleA * pulse;
        if (chargeGlowB != null) chargeGlowB.localScale = glowScaleB * pulse;

        UpdateChargeRings(t);
    }

    void ResetChargeVisual()
    {
        if (chargeGlowA != null) chargeGlowA.localScale = glowScaleA;
        if (chargeGlowB != null) chargeGlowB.localScale = glowScaleB;
        HideChargeRings();
    }

    // ---------------------------------------------------------------- 蓄力能量环

    LineRenderer ringA;
    LineRenderer ringB;
    Material ringMat;
    float ringRadius = 6f;
    bool ringsBuilt;

    /// <summary>
    /// 两个相互垂直的能量环：蓄力时从舰体外侧向核心收束，把"它要开火了"这件事
    /// 从 HUD 数字变成看得见的画面。环挂在舰体根节点，不参与碰撞。
    /// </summary>
    void EnsureChargeRings()
    {
        if (ringsBuilt) return;
        ringsBuilt = true;

        var visual = transform.Find("Visual");
        float radius = 6f;
        if (visual != null)
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool has = false;
            foreach (var rd in visual.GetComponentsInChildren<Renderer>())
            {
                if (rd == null || !rd.enabled) continue;
                if (rd is TrailRenderer) continue;
                if (!has) { b = rd.bounds; has = true; }
                else b.Encapsulate(rd.bounds);
            }
            if (has && b.size.sqrMagnitude > 0.0001f)
                radius = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.75f;
        }
        ringRadius = Mathf.Clamp(radius, 3f, 22f);

        var source = Resources.Load<Material>("P2Glow/Core");
        Shader shader = source != null ? source.shader : Shader.Find("Unlit/Color");
        if (shader == null) return;

        ringMat = new Material(shader);
        ringMat.SetColor("_Color", new Color(1.0f, 0.42f, 0.86f));
        ringMat.SetFloat("_Intensity", 2.2f);
        ringMat.SetFloat("_Halo", 0f);
        ringMat.SetFloat("_RadialPow", 2.2f);
        ringMat.SetFloat("_TailPow", 1.6f);

        ringA = BuildRing("ChargeRingHorizontal", Quaternion.Euler(90f, 0f, 0f));
        ringB = BuildRing("ChargeRingVertical", Quaternion.identity);
    }

    LineRenderer BuildRing(string name, Quaternion rotation)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localRotation = rotation;

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 28;
        lr.material = ringMat;
        lr.widthMultiplier = 0.10f;
        lr.numCapVertices = 0;
        lr.numCornerVertices = 0;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.generateLightingData = false;
        lr.enabled = false;
        return lr;
    }

    void UpdateChargeRings(float t)
    {
        EnsureChargeRings();
        if (ringA == null || ringB == null) return;

        if (!ringA.enabled) ringA.enabled = true;
        if (!ringB.enabled) ringB.enabled = true;

        // 从 1.0R 收束到 0.22R，并且越接近发射越细，形成"被吸进去"的错觉
        float r = Mathf.Lerp(ringRadius, ringRadius * 0.22f, t * t);
        SetRingRadius(ringA, r);
        SetRingRadius(ringB, r);
        ringA.widthMultiplier = Mathf.Lerp(0.10f, 0.045f, t);
        ringB.widthMultiplier = ringA.widthMultiplier;

        if (ringMat != null) ringMat.SetFloat("_Intensity", 1.4f + 2.6f * t);
    }

    void HideChargeRings()
    {
        if (ringA != null) ringA.enabled = false;
        if (ringB != null) ringB.enabled = false;
    }

    static void SetRingRadius(LineRenderer ring, float radius)
    {
        int count = ring.positionCount;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }
}
