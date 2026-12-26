using UnityEngine;

/// <summary>
/// 空间站血量与护盾：敌舰弹丸会削减护盾，再削减结构。
/// 护盾模块提供护盾上限，脱战数秒后自动回复；结构归零后空间站失去战斗能力。
/// </summary>
public class StationHealth : MonoBehaviour
{
    public float baseHull = 1200f;
    public float shieldRegenRate = 25f;
    public float shieldRegenDelay = 6f;

    public float BaseHull => baseHull;
    public float MaxHull => Mathf.Max(1f, baseHull + hullBonus);
    public float Hull { get; private set; }
    public float MaxShield { get; private set; }
    public float Shield { get; private set; }
    public bool IsAlive => Hull > 0f;

    float hullBonus;
    float lastHitTime = -999f;
    bool warned;

    void Awake()
    {
        Hull = MaxHull;
    }

    /// <summary>按已建设施重算上限：结构按原比例保留伤势，护盾补满。</summary>
    public void ApplyModules(float bonusHull, float maxShield)
    {
        float ratio = MaxHull > 0f ? Mathf.Clamp01(Hull / MaxHull) : 1f;

        hullBonus = Mathf.Max(0f, bonusHull);
        MaxShield = Mathf.Max(0f, maxShield);
        Hull = Mathf.Max(1f, MaxHull * ratio);
        Shield = MaxShield;
    }

    public void TakeDamage(float amount, Vector3 point)
    {
        if (amount <= 0f || !IsAlive) return;

        lastHitTime = Time.time;

        if (Shield > 0f)
        {
            float absorbed = Mathf.Min(Shield, amount);
            Shield -= absorbed;
            amount -= absorbed;
        }

        if (amount > 0f) Hull = Mathf.Max(0f, Hull - amount);

        BurstEffect.Play(point, 0.8f, 4f, null);

        if (Hull <= 0f && !warned)
        {
            warned = true;
            Debug.LogWarning($"[StationHealth] {name} 结构归零，已失去战斗能力");
            UiFeedback.Toast("空间站失去战斗能力", new Color(1f, 0.45f, 0.4f), 3f);
        }
    }

    void Update()
    {
        if (MaxShield <= 0f || Shield >= MaxShield) return;
        if (Time.time - lastHitTime < shieldRegenDelay) return;

        Shield = Mathf.Min(MaxShield, Shield + shieldRegenRate * Time.deltaTime);
    }
}
