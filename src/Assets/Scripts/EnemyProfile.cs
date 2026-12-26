using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌方单位配置绑定：从 enemies.json 读取该原型的血量、速度、站位与火力，
/// 写入同物体上的 AI / 武器组件。执行顺序提前，保证这些组件 Awake 时读到的已是表内数值。
/// </summary>
[DefaultExecutionOrder(-100)]
public class EnemyProfile : MonoBehaviour
{
    /// <summary>enemies.json 中的敌舰原型 id。</summary>
    public string archetype = "scout";

    /// <summary>编队展开角（度），只影响站位，属于场景编队布置而非 AI 参数。</summary>
    public float angle;

    static readonly HashSet<string> Logged = new HashSet<string>();

    void Awake()
    {
        Apply();
    }

    public void Apply()
    {
        GameData.EnsureLoaded();
        var record = GameData.FindEnemy(archetype);
        if (record == null)
        {
            Debug.LogWarning($"[EnemyProfile] {name} 引用了未知敌舰原型「{archetype}」，保留场景参数");
            return;
        }

        var drone = GetComponent<TargetDrone>();
        if (drone != null) drone.SetBaseHealth(record.maxHealth);

        var pilot = GetComponent<EnemyPilot>();
        if (pilot != null)
        {
            pilot.speed = record.speed;
            pilot.acceleration = record.acceleration;
            pilot.standoff = record.standoff;
            pilot.heightOffset = record.heightOffset;
            pilot.retargetInterval = record.retargetInterval;
            pilot.horizontalAngle = angle;
        }

        var burst = GetComponent<EnemyWeapon>();
        if (burst != null)
        {
            burst.range = record.range;
            burst.fireInterval = record.fireInterval;
            burst.damage = record.damage;
            burst.projectileSpeed = record.projectileSpeed;
            burst.projectileLife = record.projectileLife;
            burst.aimJitter = record.aimJitter;
        }

        var heavy = GetComponent<HeavyWeapon>();
        if (heavy != null)
        {
            heavy.range = record.range;
            heavy.chargeTime = record.chargeTime;
            heavy.burstShots = record.burstShots;
            heavy.shotInterval = record.shotInterval;
            heavy.cooldown = record.cooldown;
            heavy.spread = record.spread;
            heavy.damage = record.damage;
            heavy.projectileSpeed = record.projectileSpeed;
            heavy.projectileLife = record.projectileLife;
            heavy.aimJitter = record.aimJitter;
        }

        // 精细模型：数据表给了 modelId 才挂，缺项保留灰盒外观
        var visual = transform.Find("Visual");
        if (visual != null && !string.IsNullOrEmpty(record.modelId))
        {
            EnemyVisuals.Mount(record.modelId, record.length, visual);

            // 敌舰尾焰：与玩家舰同款双引擎拖尾，配色换成暖紫/洋红，
            // 交战一眼能分出"谁在冲我开火"。重挂模型会重复调用，ShipTrail 内部幂等。
            float intensity = record.length >= 12f ? 0.9f : 0.65f;
            ShipTrail.Attach(transform, visual, intensity, true,
                new Color(1.00f, 0.58f, 0.94f, 0.90f),
                new Color(0.72f, 0.18f, 0.60f, 0.55f));
        }

        if (Logged.Add(record.id))
        {
            Debug.Log($"[EnemyProfile] {record.id}：HP {record.maxHealth}，速度 {record.speed}，站位 {record.standoff}，" +
                      $"射程 {record.range}，伤害 {record.damage}，点射间隔 {record.fireInterval}，" +
                      $"蓄力 {record.chargeTime}s × {record.burstShots}");
        }
    }
}
