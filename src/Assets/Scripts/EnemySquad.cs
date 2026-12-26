using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一支敌方战舰编队：一艘队长（护卫舰或重巡）带若干无人机僚舰。
/// 队内有固定扇角与站位差，整队从同一个方位包夹过来；队长被打掉后全队慌乱 3 秒。
/// </summary>
public class EnemySquad : MonoBehaviour
{
    public static readonly List<EnemySquad> All = new List<EnemySquad>();

    public string squadName = "Alpha";

    /// <summary>队长：编队的锚点，被击毁即触发全队慌乱。</summary>
    public TargetDrone leader;

    /// <summary>全体成员（含队长）。</summary>
    public readonly List<TargetDrone> members = new List<TargetDrone>();

    /// <summary>本队的包夹方位角（度），正为右翼、负为左翼、0 为正面。</summary>
    public float baseAngle = 40f;

    public float disruptSeconds = 3f;

    const float SlotSpread = 9f;   // 队内每人角度差
    const float SlotRadius = 26f;  // 队内横向间距
    const float SlotDepth = 34f;   // 队内前后错开

    bool leaderWasAlive;
    float leaderCheckTimer;

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        leaderWasAlive = leader != null && leader.IsAlive;
    }

    void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>把整队布置到玩家前方指定方位、距离上；队内按扇角散开成楔形。</summary>
    public void Place(Vector3 origin, Quaternion rotation, float distance)
    {
        if (leader == null) return;

        Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        Vector3 anchor = origin + (Quaternion.AngleAxis(baseAngle, Vector3.up) * forward) * distance + Vector3.up * 18f;

        leader.PlaceAt(anchor);
        var leaderPilot = leader.GetComponent<EnemyPilot>();
        if (leaderPilot != null)
        {
            leaderPilot.horizontalAngle = baseAngle;
            leaderPilot.ClearPanic();
        }

        int wingIndex = 0;
        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            if (member == null || member == leader) continue;

            int side = wingIndex % 2 == 0 ? 1 : -1;
            int rank = wingIndex / 2;
            Vector3 slot = anchor
                         + right * (side * SlotRadius * (rank + 1))
                         + Vector3.up * ((wingIndex % 4 < 2 ? 1f : -1f) * 9f)
                         - forward * (SlotDepth * (rank + 1));

            member.PlaceAt(slot);

            var pilot = member.GetComponent<EnemyPilot>();
            if (pilot != null)
            {
                pilot.horizontalAngle = baseAngle + side * SlotSpread * (rank + 1);
                pilot.standoff = Mathf.Max(110f, pilot.standoff - rank * 12f);
                pilot.ClearPanic();
            }

            wingIndex++;
        }
    }

    /// <summary>队长阵亡 → 全队失去秩序：小半径乱飞、火力停 3 秒。</summary>
    public void Disrupt()
    {
        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            if (member == null || !member.IsAlive) continue;

            var pilot = member.GetComponent<EnemyPilot>();
            if (pilot != null) pilot.Panic(disruptSeconds);

            var burst = member.GetComponent<EnemyWeapon>();
            if (burst != null) burst.HoldFire(disruptSeconds);

            var heavy = member.GetComponent<HeavyWeapon>();
            if (heavy != null) heavy.HoldFire(disruptSeconds);
        }

        Debug.Log($"[EnemySquad] {squadName} 队长被击毁，全队慌乱 {disruptSeconds:F1} s");
        UiFeedback.Toast($"{squadName} 编队失去指挥", new Color(1f, 0.62f, 0.42f), 1.6f);
    }

    void Update()
    {
        if (leader == null) return;

        leaderCheckTimer -= Time.deltaTime;
        if (leaderCheckTimer > 0f) return;
        leaderCheckTimer = 0.25f;

        bool aliveNow = leader.IsAlive;
        if (leaderWasAlive && !aliveNow) Disrupt();
        leaderWasAlive = aliveNow;
    }

    /// <summary>队里还有几个活着（HUD / 播报用）。</summary>
    public int AliveMembers()
    {
        int count = 0;
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i] != null && members[i].IsAlive) count++;
        }
        return count;
    }
}

