using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌方舰队总编：把场景里零散摆着的敌舰编成 3 支战舰编队（各带队长），
/// 负责三支编队的分组、站位与开场的跃迁入场演出。
/// </summary>
public class EnemyArmada : MonoBehaviour
{
    public static EnemyArmada Instance { get; private set; }

    readonly List<EnemySquad> squads = new List<EnemySquad>();

    float[] distances = { 830f, 830f, 760f };

    /// <summary>在 EnemyFormation 节点上按需挂一份总编（幂等）。</summary>
    public static EnemyArmada Ensure()
    {
        if (Instance != null) return Instance;

        var root = GameObject.Find("EnemyFormation");
        if (root == null)
        {
            var any = Object.FindObjectOfType<TargetDrone>();
            if (any != null) root = any.transform.parent != null ? any.transform.parent.gameObject : any.gameObject;
        }
        if (root == null) return null;

        var armada = root.GetComponent<EnemyArmada>();
        if (armada == null) armada = root.AddComponent<EnemyArmada>();
        return armada;
    }

    void Awake()
    {
        Instance = this;
        Build();

        // 背景旗舰已按需求移除（档案见 Archive/BackdropFlagship.cs.disabled），此处不再创建
    }

    /// <summary>按原型把场景敌舰分到三支编队：Alpha 右翼、Beta 左翼、Gamma 正面。</summary>
    void Build()
    {
        var drones = new List<TargetDrone>();
        var corvettes = new List<TargetDrone>();
        var heavies = new List<TargetDrone>();

        foreach (var d in GetComponentsInChildren<TargetDrone>(true))
        {
            string archetype = d.GetComponent<EnemyProfile>() != null
                ? d.GetComponent<EnemyProfile>().archetype
                : "scout";

            if (archetype == "corvette") corvettes.Add(d);
            else if (archetype == "cruiser") heavies.Add(d);
            else drones.Add(d);
        }

        // 重巡是 P2 的主角：挂三段式 Boss（分段血条 + 阶段切换演出）
        for (int i = 0; i < heavies.Count; i++)
        {
            if (heavies[i] != null && heavies[i].GetComponent<CruiserBoss>() == null)
                heavies[i].gameObject.AddComponent<CruiserBoss>();
        }

        squads.Clear();

        // 三支编队的骨架：能当队长的是护卫舰/重巡，无人机按顺序补齐
        var leaderPool = new List<TargetDrone>(corvettes);
        leaderPool.AddRange(heavies);

        string[] names = { "Alpha", "Beta", "Gamma" };
        float[] angles = { 38f, -38f, 0f };

        int droneCursor = 0;
        for (int s = 0; s < 3; s++)
        {
            var squadGo = new GameObject($"Squad_{names[s]}");
            squadGo.transform.SetParent(transform, false);
            var squad = squadGo.AddComponent<EnemySquad>();
            squad.squadName = names[s];
            squad.baseAngle = angles[s];

            // 队长：前两支用护卫舰，第三支用重巡（重巡是 45~60 m 主角，站正面）
            TargetDrone leader = null;
            if (s < 2 && s < corvettes.Count) leader = corvettes[s];
            else if (heavies.Count > 0) leader = heavies[Mathf.Min(s - 2, heavies.Count - 1)];
            else if (corvettes.Count > 0) leader = corvettes[Mathf.Min(s, corvettes.Count - 1)];

            if (leader != null)
            {
                squad.leader = leader;
                squad.members.Add(leader);
            }

            // 每队 2 架无人机（无人机不够时允许为空）
            for (int i = 0; i < 2 && droneCursor < drones.Count; i++)
            {
                squad.members.Add(drones[droneCursor++]);
            }

            squads.Add(squad);
            squad.enabled = true;

            Debug.Log($"[EnemyArmada] {names[s]}：队长 {(leader != null ? leader.name : "无")}，" +
                      $"成员 {squad.members.Count} 艘，方位 {angles[s]:F0}°");
        }

        // 剩余的重巡/无人机塞进 Gamma，避免有舰不参战
        if (squads.Count > 2)
        {
            for (int i = 2; i < heavies.Count; i++) squads[2].members.Add(heavies[i]);
            while (droneCursor < drones.Count) squads[2].members.Add(drones[droneCursor++]);
        }
    }

    /// <summary>任务开场：三支编队按方位铺到玩家前方，并错峰跃迁入场。</summary>
    public void Deploy(Vector3 origin, Quaternion rotation)
    {
        if (squads.Count == 0) Build();

        for (int i = 0; i < squads.Count; i++)
        {
            squads[i].Place(origin, rotation, distances[Mathf.Min(i, distances.Length - 1)]);
        }

        StartCoroutine(WarpShow());
    }

    /// <summary>跃迁入场：每队错峰 0.55 s，先白闪再拉一圈冲击环，读作"跳出来了"。</summary>
    IEnumerator WarpShow()
    {
        yield return null;

        for (int i = 0; i < squads.Count; i++)
        {
            var squad = squads[i];
            if (squad == null || squad.leader == null) continue;

            Vector3 at = squad.leader.transform.position;

            CombatFx.CoreFlash(at, 8f);
            BurstEffect.Play(at, 6f, 44f, CombatFx.FlashMaterial, 0.52f);
            CombatFx.Spark(at, Vector3.up, 8, 2.4f);

            Debug.Log($"[EnemyArmada] {squad.squadName} 跃迁入场 · {at}");
            yield return new WaitForSeconds(0.55f);
        }

        UiFeedback.Toast("敌方三支编队跃迁入场", new Color(1f, 0.55f, 0.78f), 2.2f);
    }
}
