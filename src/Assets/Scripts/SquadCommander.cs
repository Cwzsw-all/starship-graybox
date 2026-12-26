using System.Collections.Generic;
using UnityEngine;

public enum FormationType
{
    Wedge,
    LineAbreast,
    LineAstern
}

public enum SquadOrder
{
    Follow,
    Attack
}

/// <summary>
/// 编队指挥：负责计算队形槽位、下发指令。
/// 1/2/3 切换队形，G 攻击，H 跟随，Tab 切换优先目标（自动转为攻击指令）。
/// 僚舰上限 10 艘，默认「护卫阵」：6 艘压在视线前方，4 艘在后方，随主舰整体移动。
/// </summary>
public class SquadCommander : MonoBehaviour
{
    public const int MaxWingmen = 10;

    public Transform leader;
    public List<Wingman> wingmen = new List<Wingman>();
    public FormationType formation = FormationType.Wedge;
    public SquadOrder order = SquadOrder.Follow;
    public float spacing = 16f;

    public TargetDrone priorityTarget;

    /// <summary>同盟派来的护航舰（声望的第二个出口）：不占 10 个编成槽位，也不进编队卡片。</summary>
    public List<Wingman> allies = new List<Wingman>();

    /// <summary>护航槽位：舰艏前方偏下的两翼——相机在屁股后面，「后方」的船根本看不见。</summary>
    static readonly Vector3[] AllySlots =
    {
        new Vector3(-20f, -6f, 52f),
        new Vector3( 20f, -6f, 52f)
    };

    /// <summary>护卫阵 10 个槽位（主舰本地坐标，+Z 为舰艏方向）。</summary>
    /// <remarks>
    /// 前 6 位：0/1（近翼，z+18）、4/5（中翼，z+26）、8/9（远翼，z+34）；
    /// 后 4 位：2/3（近尾，z-16）、6/7（远尾，z-24）。
    /// 按此顺序填充，编入不足 10 艘时前后数量自然均衡。
    /// </remarks>
    static readonly Vector3[] EscortSlots =
    {
        new Vector3(-9f,   2f,  17f),   // 1 近翼·前
        new Vector3( 9f,   2f,  17f),
        new Vector3(-12f,  0f, -14f),   // 2 近尾·后
        new Vector3( 12f,  0f, -14f),
        new Vector3(-17f, -1f,  24f),   // 3 中翼·前
        new Vector3( 17f, -1f,  24f),
        new Vector3(-16f, -1f, -20f),   // 4 远尾·后（后四艘紧凑跟随）
        new Vector3( 16f, -1f, -20f),
        new Vector3(-24f,  3f,  30f),   // 5 远翼·前（前方扇形展开）
        new Vector3( 24f,  3f,  30f)
    };

    void Awake()
    {
        EnsureWingmen();
        EnsureAllies();
        SyncAllies();
    }

    /// <summary>场景里只摆了 3 个僚舰预制体，这里按上限补齐到 10 个。</summary>
    void EnsureWingmen()
    {
        if (wingmen.Count == 0) return;

        Wingman template = null;
        for (int i = 0; i < wingmen.Count; i++)
        {
            if (wingmen[i] != null) { template = wingmen[i]; break; }
        }
        if (template == null) return;

        // 清掉列表里的空引用，保证顺序连续
        wingmen.RemoveAll(w => w == null);

        while (wingmen.Count < MaxWingmen)
        {
            var clone = Instantiate(template.gameObject, template.transform.parent);
            clone.name = "Wingman" + (wingmen.Count + 1);
            clone.transform.position = template.transform.position;
            clone.transform.rotation = template.transform.rotation;
            clone.SetActive(false);
            var wing = clone.GetComponent<Wingman>();
            if (wing == null) { Destroy(clone); break; }
            // 攻击指令时各舰绕敌分散站位，避免 10 艘叠在同一个点
            wing.attackAngle = wingmen.Count * 36f;
            wingmen.Add(wing);
        }
    }

    public int WingmanCount => wingmen.Count;

    /// <summary>照着自己第一艘僚舰克隆两艘空壳，等声望到同盟再点亮（不上场时保持 inactive）。</summary>
    void EnsureAllies()
    {
        if (wingmen.Count == 0) return;
        var template = wingmen[0];
        if (template == null) return;

        while (allies.Count < FactionEscort.Ships)
        {
            var clone = Instantiate(template.gameObject, template.transform.parent);
            clone.name = "Ally" + (allies.Count + 1);
            clone.transform.position = template.transform.position;
            clone.transform.rotation = template.transform.rotation;
            clone.SetActive(false);

            var wing = clone.GetComponent<Wingman>();
            if (wing == null) { Destroy(clone); break; }

            wing.attackAngle = 200f + allies.Count * 24f;
            wing.SetShip(null);
            allies.Add(wing);
        }
    }

    string allyFactionId = "";
    float allySyncAt;

    /// <summary>
    /// 按当前声望决定护航在不在：同盟就点亮两艘，跌破同盟就撤走。
    /// 只在状态切换的那一帧发提示，不每 0.5 秒刷一次 Toast。
    /// </summary>
    void SyncAllies()
    {
        var faction = FactionEscort.Best();
        string id = faction != null ? faction.id : "";
        if (id == allyFactionId) return;
        allyFactionId = id;

        var definition = faction != null ? FactionEscort.Ship : null;
        if (faction != null && definition == null)
        {
            allyFactionId = "";
            return;
        }

        int lit = 0;
        for (int i = 0; i < allies.Count; i++)
        {
            var wing = allies[i];
            if (wing == null) continue;

            if (faction != null)
            {
                wing.name = faction.shortName + "护航" + (i + 1);
                wing.SetShip(definition, DesignRegistry.ForShip(definition.id));
                lit++;
            }
            else
            {
                wing.SetShip(null);
            }
        }

        if (faction != null && lit > 0)
        {
            Debug.Log($"[Escort] 同盟护航进场：{faction.id}（{faction.shortName}） {FactionSystem.Value(faction.id)} 点，{lit} 艘");
            // Awake 那一帧 UI / 剧情还没起来，先把播报欠着，等第一帧 Update 再补
            if (Time.frameCount > 2) Announce(faction, lit);
            else pendingAnnounce = true;
        }
        else if (faction == null)
        {
            Debug.Log("[Escort] 同盟关系中断，护航撤离");
        }
    }

    bool pendingAnnounce;

    void Announce(FactionSystem.Faction faction, int count)
    {
        if (faction == null || count <= 0) return;
        UiFeedback.Toast($"{faction.shortName}派来 {count} 艘护航舰", faction.color, 3.4f);
        StoryDirector.Signal("ally_escort");
    }

    public int AllyCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < allies.Count; i++)
            {
                if (allies[i] != null && allies[i].HasShip) count++;
            }
            return count;
        }
    }

    /// <summary>已编入战舰的槽位数量（空槽不计）。</summary>
    public int ConfiguredCount
    {
        get
        {
            int count = 0;
            foreach (var wing in wingmen)
            {
                if (wing != null && wing.HasShip) count++;
            }
            return count;
        }
    }

    /// <summary>已编入且存活的数量（空槽、阵亡都不计）。</summary>
    public int AliveCount
    {
        get
        {
            int count = 0;
            foreach (var wing in wingmen)
            {
                if (wing != null && wing.HasShip && wing.IsAlive) count++;
            }
            return count;
        }
    }

    public string FormationName
    {
        get
        {
            switch (formation)
            {
                case FormationType.LineAbreast: return "横队";
                case FormationType.LineAstern: return "纵队";
                default: return "护卫阵";
            }
        }
    }

    public string OrderName => order == SquadOrder.Attack ? "攻击" : "跟随";

    public string PriorityName => priorityTarget != null ? priorityTarget.name : "无";

    public float PriorityDistance
    {
        get
        {
            if (priorityTarget == null || leader == null) return -1f;
            return Vector3.Distance(leader.position, priorityTarget.transform.position);
        }
    }

    public Wingman GetWingman(int index)
    {
        return index >= 0 && index < wingmen.Count ? wingmen[index] : null;
    }

    public Vector3 GetSlotWorld(int index)
    {
        if (leader == null) return transform.position;
        return leader.position + leader.rotation * GetOffset(index);
    }

    Vector3 lastLeaderPos;
    bool leaderPosReady;

    void Update()
    {
        if (!PauseMenu.IsOpen && !RefitScreen.IsOpen && !StationBuildScreen.IsOpen)
        {
            if (GameInput.ActionDown(GameAction.FormationWedge)) formation = FormationType.Wedge;
            if (GameInput.ActionDown(GameAction.FormationLineAbreast)) formation = FormationType.LineAbreast;
            if (GameInput.ActionDown(GameAction.FormationLineAstern)) formation = FormationType.LineAstern;
            if (GameInput.ActionDown(GameAction.Attack)) order = SquadOrder.Attack;
            if (GameInput.ActionDown(GameAction.Follow)) order = SquadOrder.Follow;
            if (GameInput.ActionDown(GameAction.CycleTarget)) CyclePriorityTarget();
        }

        if (priorityTarget != null && !priorityTarget.IsAlive) priorityTarget = null;

        if (leader == null) return;

        // 主舰速度：僚机跟随它前进，只修正编队偏差。若只按槽位差值推算速度，
        // 主舰一转向僚机就得横着抢位，舰头会跟着甩成侧向，看起来和主舰不同向。
        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        Vector3 leaderVelocity = leaderPosReady ? (leader.position - lastLeaderPos) / dt : Vector3.zero;
        // 浮动原点重定位/停靠吸附会让主舰位置瞬移，别把这一帧当成超高速度喂给僚机
        if (leaderVelocity.magnitude > 200f) leaderVelocity = Vector3.zero;
        lastLeaderPos = leader.position;
        leaderPosReady = true;

        for (int i = 0; i < wingmen.Count; i++)
        {
            if (wingmen[i] == null) continue;

            Vector3 slot = leader.position + leader.rotation * GetOffset(i);
            wingmen[i].SetSlot(slot, order, leader.rotation, leaderVelocity);
            wingmen[i].SetPriorityTarget(order == SquadOrder.Attack ? priorityTarget : null);
        }

        // 声望可能被合同结算改掉：半秒看一眼，有变化才有人上场/撤走
        if (Time.time >= allySyncAt)
        {
            allySyncAt = Time.time + 0.5f;
            SyncAllies();
        }
        if (pendingAnnounce)
        {
            pendingAnnounce = false;
            Announce(FactionSystem.Get(allyFactionId), AllyCount);
        }

        for (int i = 0; i < allies.Count; i++)
        {
            var wing = allies[i];
            if (wing == null || !wing.HasShip) continue;

            Vector3 slot = leader.position + leader.rotation * AllyOffset(i);
            wing.SetSlot(slot, order, leader.rotation, leaderVelocity);
            wing.SetPriorityTarget(order == SquadOrder.Attack ? priorityTarget : null);
        }
    }

    /// <summary>护航槽位：横队时并到编队两端，纵队时跟到最后，其它队形固定在前下方两翼。</summary>
    Vector3 AllyOffset(int index)
    {
        int i = Mathf.Clamp(index, 0, AllySlots.Length - 1);
        switch (formation)
        {
            case FormationType.LineAbreast:
                float side = (wingmen.Count * spacing * 0.5f + spacing) * (i == 0 ? -1f : 1f);
                return new Vector3(side, 0f, 0f);

            case FormationType.LineAstern:
                return new Vector3(0f, 0f, -(wingmen.Count + i + 1) * spacing);

            default:
                return AllySlots[i];
        }
    }

    /// <summary>导航「出发」时把护航也一起带走。</summary>
    public void NavBeginAllies(Vector3 target, float delay)
    {
        if (leader == null) return;

        int count = 0;
        for (int i = 0; i < allies.Count; i++)
        {
            var wing = allies[i];
            if (wing == null || !wing.HasShip || !wing.IsAlive) continue;

            Vector3 offset = leader.rotation * AllyOffset(i);
            if (offset.sqrMagnitude > 120f * 120f) offset = Vector3.zero;
            wing.BeginNav(target + offset, delay);
            count++;
        }

        if (count > 0) Debug.Log($"[NAV] escort begin allies={count} delay={delay:F1}s");
    }

    /// <summary>导航结束：护航跟着回位。</summary>
    public void NavEndAllies()
    {
        for (int i = 0; i < allies.Count; i++)
        {
            var wing = allies[i];
            if (wing == null || !wing.InNav) continue;
            wing.RejoinLeader();
        }
    }

    void CyclePriorityTarget()
    {
        var alive = new List<TargetDrone>();
        foreach (var drone in FindObjectsOfType<TargetDrone>())
        {
            if (drone != null && drone.IsAlive) alive.Add(drone);
        }

        if (alive.Count == 0)
        {
            priorityTarget = null;
            return;
        }

        Vector3 origin = leader != null ? leader.position : transform.position;
        alive.Sort((a, b) =>
            Vector3.Distance(origin, a.transform.position).CompareTo(Vector3.Distance(origin, b.transform.position)));

        int index = alive.IndexOf(priorityTarget);
        priorityTarget = alive[(index + 1) % alive.Count];
        order = SquadOrder.Attack;

        Debug.Log($"[SquadCommander] 优先目标：{priorityTarget.name}（{PriorityDistance:F0} m）");
    }

    Vector3 GetOffset(int index)
    {
        int count = Mathf.Max(1, wingmen.Count);

        switch (formation)
        {
            case FormationType.LineAbreast:
                return new Vector3((index - (count - 1) * 0.5f) * spacing, 0f, -spacing * 0.6f);

            case FormationType.LineAstern:
                return new Vector3(0f, 0f, -(index + 1) * spacing);

            default:
                // 护卫阵：固定 10 槽位表，编入几艘就用前几个（前后自动均衡）
                if (index >= 0 && index < EscortSlots.Length) return EscortSlots[index];
                return EscortSlots[EscortSlots.Length - 1];
        }
    }
}
