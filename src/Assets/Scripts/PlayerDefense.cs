using System.Collections;
using UnityEngine;

/// <summary>
/// 玩家防护：护盾先吸收伤害，脱离交火后自动回复；护盾破后伤及船体，船体归零则重生。
/// </summary>
public class PlayerDefense : MonoBehaviour
{
    public float maxShield = 100f;
    public float maxHull = 100f;
    public float shieldRegenDelay = 4f;
    public float shieldRegenRate = 12f;
    public float respawnDelay = 2f;
    public Material shieldHitMaterial;
    public Transform spawnPoint;

    public float Shield { get; private set; }
    public float Hull { get; private set; }
    public bool IsAlive => Hull > 0f;

    float lastHitTime;
    ShipController controller;
    ShieldArc shieldArc;
    bool respawning;

    void Awake()
    {
        controller = GetComponent<ShipController>();
        Shield = maxShield;
        Hull = maxHull;
        shieldArc = ShieldArc.Ensure(transform, transform.Find("Visual"));
    }

    void Update()
    {
        if (respawning || Shield >= maxShield) return;
        if (Time.time - lastHitTime >= shieldRegenDelay)
        {
            Shield = Mathf.Min(maxShield, Shield + shieldRegenRate * Time.deltaTime);
        }
    }

    /// <summary>出战战舰切换：更新上限并补满护盾/船体。</summary>
    public void ApplyStats(float shield, float hull)
    {
        maxShield = Mathf.Max(1f, shield);
        maxHull = Mathf.Max(1f, hull);
        Shield = maxShield;
        Hull = maxHull;
        lastHitTime = -999f;
    }

    /// <summary>读档恢复护盾/船体，数值按当前上限裁剪。</summary>
    public void Restore(float shield, float hull)
    {
        Shield = Mathf.Clamp(shield, 0f, maxShield);
        Hull = Mathf.Clamp(hull, 0f, maxHull);
        lastHitTime = -999f;
    }

    public void TakeDamage(float amount, Vector3 point)
    {
        if (respawning || !IsAlive) return;

        lastHitTime = Time.time;
        CombatStats.HitsTaken++;
        SpawnFlash(point, 1.8f, 8f);

        // 受击手感：镜头抖动 + 屏幕边缘红闪 + 低频受击音
        ChaseCamera.Shake(0.22f + Mathf.Min(0.22f, amount * 0.008f));
        UiFeedback.Damage(amount);

        float absorbed = Mathf.Min(Shield, amount);
        Shield -= absorbed;
        float remaining = amount - absorbed;

        // 只有护盾真吃掉伤害时才撑起弧面：盾破之后打的就是船壳，反馈也要跟着换
        if (absorbed > 0.01f)
        {
            if (shieldArc == null) shieldArc = ShieldArc.Ensure(transform, transform.Find("Visual"));
            if (shieldArc != null) shieldArc.Hit(point, amount);
        }
        else if (remaining > 0.01f)
        {
            CombatFx.Spark(point, (transform.position - point).normalized, 4, 1f);
        }

        if (remaining > 0f) Hull = Mathf.Max(0f, Hull - remaining);

        if (Hull <= 0f) StartCoroutine(RespawnRoutine());
    }

    IEnumerator RespawnRoutine()
    {
        respawning = true;
        yield return new WaitForSeconds(respawnDelay);

        Vector3 position = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

        if (controller != null) controller.ResetFlight(position, rotation);
        else transform.SetPositionAndRotation(position, rotation);

        Shield = maxShield;
        Hull = maxHull;
        respawning = false;
    }

    void SpawnFlash(Vector3 position, float startScale, float endScale)
    {
        BurstEffect.Play(position, startScale, endScale, shieldHitMaterial, 0.2f);
    }
}
