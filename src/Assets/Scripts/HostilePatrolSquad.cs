using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 声望的敌对出口（方案 5.1）：跟你处成「敌对」的那一家，会派巡逻队来你自己的星域转。
///
/// 和同盟护航是镜像关系：
/// - 护航是正面反馈，派船替你打架；巡逻队是负面反馈，派船来找你打架。
/// - 巡逻队不计入任务击毁数、不掉碎片、不推合同进度、不进敌舰表（HUD 的「存活」永远是任务敌舰的数）。
///   它的意义只有一条：让「敌对」这两个字在你身边出现一次。
///
/// 做法是克隆场景里现成的无人机（模型 / 碰撞 / 武器 / 涂装全都接好了），
/// 克隆完立刻 Neutralize()，把 TargetDrone 记进敌舰表的那笔账收回去。
/// </summary>
public class HostilePatrolSquad : MonoBehaviour
{
    public const int Ships = 2;
    public const float SpawnDistance = 720f;
    const float CooldownSeconds = 75f;
    const float CheckInterval = 2f;

    static readonly string[] Candidates = { "iron", "guild", "pact" };

    static HostilePatrolSquad instance;

    public static int ActiveCount
    {
        get
        {
            if (instance == null) return 0;
            int count = 0;
            for (int i = 0; i < instance.ships.Count; i++)
            {
                var ship = instance.ships[i];
                if (ship != null && ship.IsAlive) count++;
            }
            return count;
        }
    }

    public static string FactionName => instance != null ? instance.factionName : "";

    /// <summary>
    /// 巡逻舰的位置。它们刻意不进 TargetDrone.Active（那会让 HUD 的存活数、雷达的敌舰点一起乱掉），
    /// 所以雷达要靠这个接口单独取，画成另一套符号。
    /// </summary>
    public static int CollectShips(List<Vector3> output)
    {
        output.Clear();
        if (instance == null) return 0;
        for (int i = 0; i < instance.ships.Count; i++)
        {
            var ship = instance.ships[i];
            if (ship != null && ship.IsAlive) output.Add(ship.transform.position);
        }
        return output.Count;
    }

    readonly List<TargetDrone> ships = new List<TargetDrone>();
    string factionName = "";
    float nextSpawnAt;
    float nextCheckAt;
    bool announcedClear;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (instance != null) return;
        var go = new GameObject("HostilePatrolSquad");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HostilePatrolSquad>();
        instance.nextSpawnAt = Time.unscaledTime + 25f;
    }

    /// <summary>谁跟你最僵：取三家常驻势力里数值最低且已到「敌对」的那家。</summary>
    static FactionSystem.Faction WorstEnemy()
    {
        FactionSystem.Faction worst = null;
        int worstValue = -59;

        for (int i = 0; i < Candidates.Length; i++)
        {
            int value = FactionSystem.Value(Candidates[i]);
            if (value > -60 || value >= worstValue) continue;
            worstValue = value;
            worst = FactionSystem.Get(Candidates[i]);
        }
        return worst;
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheckAt) return;
        nextCheckAt = Time.unscaledTime + CheckInterval;

        // 编队被打光：收队、进冷却、留一句播报
        ships.RemoveAll(ship => ship == null || !ship.IsAlive);
        if (ships.Count == 0 && !string.IsNullOrEmpty(factionName) && !announcedClear)
        {
            announcedClear = true;
            factionName = "";
            nextSpawnAt = Time.unscaledTime + CooldownSeconds;
            RunStats.AddPatrolClear();
            UiFeedback.Toast("巡逻队撤离 · 本星域暂时安静", UiTheme.TextMuted, 2.6f);
            Debug.Log("[Patrol] 巡逻队已清除，进入冷却");
        }

        if (ships.Count > 0) return;
        if (Time.unscaledTime < nextSpawnAt) return;

        var mission = FindObjectOfType<MissionDirector>();
        if (mission != null && mission.Current != MissionDirector.State.Combat) return;

        var player = PlayerLoadout.Instance;
        if (player == null) return;

        var enemy = WorstEnemy();
        if (enemy == null) return;

        Spawn(enemy, player.transform, false);
    }

    /// <summary>取证用：无视冷却，直接把一支巡逻队摆到玩家正前方（不参与任何任务计数）。</summary>
    public static string DebugSpawnInFront()
    {
        if (instance == null) AutoStart();
        var player = PlayerLoadout.Instance;
        if (instance == null || player == null) return null;

        var enemy = WorstEnemy() ?? FactionSystem.Get("iron");
        instance.ships.Clear();
        instance.announcedClear = false;
        instance.Spawn(enemy, player.transform, true);
        return instance.factionName;
    }

    void Spawn(FactionSystem.Faction enemy, Transform player, bool inFront)
    {
        var template = FindScoutTemplate();
        if (template == null)
        {
            Debug.LogWarning("[Patrol] 场景里找不到可克隆的无人机，巡逻队跳过");
            nextSpawnAt = Time.unscaledTime + 30f;
            return;
        }

        factionName = enemy.shortName;
        announcedClear = false;

        var templateProfile = template.GetComponent<EnemyProfile>();
        bool tiny = templateProfile == null || templateProfile.archetype == "scout";

        // 默认从玩家侧后方压过来：不打正面，让玩家先听到「有东西在靠近」；
        // 取证时要看得见，就摆到正前方。
        float baseAngle = inFront ? 0f : Random.Range(120f, 240f);
        float distance = inFront ? 95f : SpawnDistance;
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;

        for (int i = 0; i < Ships; i++)
        {
            // 取证时不用正前方：追尾相机永远在舰尾后方，正前方一定被自己的舰体挡住
            float angle = baseAngle + (inFront ? (i == 0 ? -26f : 26f) : (i == 0 ? -9f : 9f));
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 position = player.position + direction * distance + Vector3.up * (inFront ? (i == 0 ? 2f : -2f) : (16f + i * 6f));

            var clone = Instantiate(template.gameObject, position, Quaternion.LookRotation(-direction, Vector3.up));
            clone.name = enemy.shortName + "巡逻" + (i + 1);

            var drone = clone.GetComponent<TargetDrone>();
            if (drone == null) { Destroy(clone); continue; }

            // 先把账收回，再谈别的：克隆体的 Awake 已经跑过一遍
            drone.Neutralize();
            drone.respawnDelay = 99999f;
            drone.PlaceAt(position);
            // 侦察机本体只有 3~4 m，上百米外等于看不见；克隆到护卫舰就保持原尺寸
            if (tiny) clone.transform.localScale = template.transform.localScale * 4f;

            var pilot = clone.GetComponent<EnemyPilot>();
            if (pilot != null)
            {
                pilot.horizontalAngle = i == 0 ? -22f : 22f;
                pilot.standoff = 150f;
                pilot.engageRange = 1200f;
                // 取证模式：两架悬停不动，方便把舰体和敌情条拍进同一张图
                if (inFront) { pilot.speed = 0f; pilot.standoff = 900f; }
                pilot.ResetMotion();
            }

            var weapon = clone.GetComponent<EnemyWeapon>();
            if (weapon != null)
            {
                weapon.engageRange = 1200f;
                weapon.HoldFire(inFront ? 30f : 3.5f);
            }

            ships.Add(drone);
        }

        if (ships.Count == 0) return;

        UiFeedback.Toast($"{enemy.shortName}巡逻队进入本星域 · {ships.Count} 艘", enemy.color, 3.4f);
        Debug.Log($"[Patrol] {enemy.id}（{enemy.shortName}）声望 {FactionSystem.Value(enemy.id)}，派出巡逻舰 {ships.Count} 艘");
        StoryDirector.Signal("hostile_patrol");
    }

    /// <summary>克隆源：优先护卫舰（corvette，形体够大、看得见），没有就退回侦察机，再不行随便一架。</summary>
    TargetDrone FindScoutTemplate()
    {
        TargetDrone fallback = null;
        TargetDrone scout = null;
        foreach (var drone in FindObjectsOfType<TargetDrone>(true))
        {
            if (drone == null || drone.neutralized || !drone.IsAlive) continue;
            if (fallback == null) fallback = drone;

            var profile = drone.GetComponent<EnemyProfile>();
            if (profile == null) continue;
            if (profile.archetype == "corvette") return drone;
            if (scout == null && profile.archetype == "scout") scout = drone;
        }
        return scout != null ? scout : fallback;
    }
}
