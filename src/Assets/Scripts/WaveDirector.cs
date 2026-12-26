using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DifficultyStage
{
    public string label = "T1";
    public int killsRequired;
    public int droneCount = 4;
    public int corvetteCount;
    public int heavyCount;
    public float healthMultiplier = 1f;
    public float damageMultiplier = 1f;
}

/// <summary>
/// 难度递增：按累计击毁数推进阶段。
/// 前期增加敌机数量与血量，后期投入更大更强的重型战舰。
/// 阶段数据在场景中序列化，新增阶段只需往列表里加一条。
/// </summary>
public class WaveDirector : MonoBehaviour
{
    public List<TargetDrone> drones = new List<TargetDrone>();
    public List<TargetDrone> corvettes = new List<TargetDrone>();
    public List<TargetDrone> heavies = new List<TargetDrone>();
    public List<DifficultyStage> stages = new List<DifficultyStage>();

    public int StageIndex { get; private set; } = -1;

    /// <summary>本次任务内的击毁数（任务开场清零，难度不再跨任务无限累加）。</summary>
    public int MissionKills => Mathf.Max(0, CombatStats.Kills - baselineKills);

    int baselineKills;

    public DifficultyStage Current =>
        StageIndex >= 0 && StageIndex < stages.Count ? stages[StageIndex] : null;

    public string StageLabel => Current != null ? Current.label : "-";
    public int DroneCount => Current != null ? Current.droneCount : 0;
    public int HeavyCount => Current != null ? Current.heavyCount : 0;
    public float HealthMultiplier => Current != null ? Current.healthMultiplier : 1f;

    void Awake()
    {
        // 难度阶段优先读数据表；场景里显式配置了阶段时仍以场景为准
        if (stages.Count == 0)
        {
            GameData.EnsureLoaded();
            stages = GameData.Stages;
        }
    }

    void Update()
    {
        int index = 0;
        for (int i = 0; i < stages.Count; i++)
        {
            if (MissionKills >= stages[i].killsRequired) index = i;
        }

        if (index != StageIndex) Apply(index);
    }

    /// <summary>
    /// 任务开场布阵：敌舰统一放到玩家前方 700~900 m，清空机动状态并延迟开火，
    /// 让玩家有接敌时间，而不是一进战区就被贴脸围攻。
    /// </summary>
    public void ResetForMission(Vector3 origin, Quaternion rotation)
    {
        baselineKills = CombatStats.Kills;
        StageIndex = -1;

        Vector3 forward = rotation * Vector3.forward;
        Vector3 right = rotation * Vector3.right;
        Vector3 up = rotation * Vector3.up;

        for (int i = 0; i < drones.Count; i++)
        {
            if (drones[i] == null) continue;

            Vector3 offset = right * ((i % 2 == 0 ? -1f : 1f) * (70f + (i / 2) * 55f))
                           + up * (30f - (i % 4) * 18f)
                           + forward * (700f + (i % 3) * 70f);
            drones[i].PlaceAt(origin + offset);

            var weapon = drones[i].GetComponent<EnemyWeapon>();
            if (weapon != null) weapon.HoldFire(4f + i * 0.5f);
        }

        for (int i = 0; i < corvettes.Count; i++)
        {
            if (corvettes[i] == null) continue;

            Vector3 offset = right * ((i == 0 ? -1f : 1f) * 150f)
                           + up * 6f
                           + forward * 640f;
            corvettes[i].PlaceAt(origin + offset);

            var weapon = corvettes[i].GetComponent<EnemyWeapon>();
            if (weapon != null) weapon.HoldFire(5f + i * 0.5f);
        }

        for (int i = 0; i < heavies.Count; i++)
        {
            if (heavies[i] == null) continue;

            Vector3 offset = right * ((i == 0 ? -1f : 1f) * 110f)
                           + up * 10f
                           + forward * 620f;
            heavies[i].PlaceAt(origin + offset);

            var weapon = heavies[i].GetComponent<HeavyWeapon>();
            if (weapon != null) weapon.HoldFire(6f);
        }

        // 编队与跃迁演出：把上述零散摆位收敛成三支战舰编队（右翼 / 左翼 / 正面），
        // 并错峰做一次跃迁入场闪光
        var armada = EnemyArmada.Ensure();
        if (armada != null) armada.Deploy(origin, rotation);
    }

    /// <summary>读档恢复：按本次任务的击毁数重建难度基线，并直接套用指定阶段。</summary>
    public void Restore(int missionKills, int stageIndex)
    {
        baselineKills = CombatStats.Kills - Mathf.Max(0, missionKills);

        if (stages.Count == 0) return;

        StageIndex = -1;
        Apply(Mathf.Clamp(stageIndex, 0, stages.Count - 1));
    }

    void Apply(int index)
    {
        StageIndex = index;
        var stage = stages[index];

        for (int i = 0; i < drones.Count; i++)
        {
            if (drones[i] == null) continue;

            // 只增不减：增援到位后不再撤编
            if (i < stage.droneCount && !drones[i].gameObject.activeSelf)
            {
                drones[i].gameObject.SetActive(true);
            }

            drones[i].SetDifficulty(stage.healthMultiplier, stage.damageMultiplier);
        }

        for (int i = 0; i < corvettes.Count; i++)
        {
            if (corvettes[i] == null) continue;

            if (i < stage.corvetteCount && !corvettes[i].gameObject.activeSelf)
            {
                corvettes[i].gameObject.SetActive(true);
            }

            corvettes[i].SetDifficulty(stage.healthMultiplier, stage.damageMultiplier);
        }

        for (int i = 0; i < heavies.Count; i++)
        {
            if (heavies[i] == null) continue;

            if (i < stage.heavyCount && !heavies[i].gameObject.activeSelf)
            {
                heavies[i].gameObject.SetActive(true);
            }

            heavies[i].SetDifficulty(stage.healthMultiplier, stage.damageMultiplier);
        }

        Debug.Log($"[WaveDirector] 阶段 {stage.label}：无人机 {stage.droneCount}，护卫舰 {stage.corvetteCount}，重型 {stage.heavyCount}，HP×{stage.healthMultiplier}");
    }
}

