using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 空间站：任务终点与补给点。缓慢自转，玩家进入停泊口半径后可按 F 实体停靠。
/// 碰撞体积由轮毂/支撑臂/外环/设施各自的碰撞体组成：舰船可穿过结构缝隙，撞到构件会被挡住并反弹。
/// </summary>
public class SpaceStation : MonoBehaviour
{
    public float promptRadius = 300f;
    public float dockRadius = 150f;
    public float spinSpeed = 4f;
    /// <summary>实体停泊口：停靠时玩家舰船会被吸附并挂接在这里。</summary>
    public Transform dockPort;
    /// <summary>机库入口引导点：停靠动画先对齐这里，再沿泊位轴线滑入。</summary>
    public Transform dockApproach;

    /// <summary>站体近似半径（世界单位），用于敌机站位与炮塔出射点计算；实际碰撞由各建筑构件决定。</summary>
    public float bodyRadius = 175f;
    /// <summary>撞击恢复系数：0 不反弹，1 完全反弹。</summary>
    public float bounce = 0.45f;

    public StationHealth Health { get; private set; }

    static readonly List<SpaceStation> all = new List<SpaceStation>();

    Transform visual;

    public float WorldRadius => bodyRadius * Mathf.Max(transform.lossyScale.x, 0.01f);

    void Awake()
    {
        visual = transform.Find("Visual");
        Health = GetComponent<StationHealth>();
    }

    void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    void OnDisable()
    {
        all.Remove(this);
    }

    void Update()
    {
        if (visual != null) visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
    }

    public float DistanceTo(Vector3 position)
    {
        return Vector3.Distance(position, transform.position);
    }

    /// <summary>到机库入口的距离（没有引导点时退回停泊口，再退回站体中心）。</summary>
    public float DockDistance(Vector3 position)
    {
        Transform target = dockApproach != null ? dockApproach : dockPort;
        return Vector3.Distance(position, target != null ? target.position : transform.position);
    }

    static readonly Collider[] overlaps = new Collider[64];

    /// <summary>
    /// 舰船与站体结构的碰撞处理：只对真实建筑物（轮毂/支撑臂/外环/设施）生效，
    /// 舰船可以从结构之间的空隙穿过；撞到建筑表面时会被挡住并沿法线反弹。
    /// 由 ShipController / Wingman / EnemyPilot 在移动后调用。
    /// </summary>
    public static void ResolveBounce(Transform ship, Vector3 previousPosition, ref Vector3 velocity, float shipRadius)
    {
        Vector3 position = ship.position;
        Vector3 motion = position - previousPosition;

        // 连续检测：高速穿行时先找出被挡住的接触面，避免穿模
        if (motion.sqrMagnitude > 0.000001f)
        {
            float distance = motion.magnitude;
            if (Physics.SphereCast(previousPosition, shipRadius, motion / distance, out RaycastHit hit, distance,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                var station = hit.collider.GetComponentInParent<SpaceStation>();
                if (station != null)
                {
                    position = hit.point + hit.normal * shipRadius;
                    ship.position = position;

                    if (Vector3.Dot(velocity, hit.normal) < 0f)
                    {
                        velocity = Vector3.Reflect(velocity, hit.normal) * station.bounce;
                    }
                }
            }
        }

        // 静接触与残余穿透：把舰船推离最近的建筑表面
        int count = Physics.OverlapSphereNonAlloc(position, shipRadius, overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var contact = overlaps[i];
            if (contact == null) continue;

            var station = contact.GetComponentInParent<SpaceStation>();
            if (station == null) continue;

            Vector3 closest = contact.ClosestPoint(position);
            Vector3 normal = position - closest;
            float squared = normal.sqrMagnitude;

            if (squared <= 0.000001f)
            {
                // 已经陷入建筑内部：沿包围盒中心方向退出
                normal = position - contact.bounds.center;
                squared = normal.sqrMagnitude;
                if (squared <= 0.000001f) continue;

                float length = Mathf.Sqrt(squared);
                normal /= length;
                position += normal * shipRadius;
            }
            else
            {
                float length = Mathf.Sqrt(squared);
                if (length >= shipRadius) continue;

                normal /= length;
                position += normal * (shipRadius - length);
            }

            ship.position = position;

            if (Vector3.Dot(velocity, normal) < 0f)
            {
                velocity = Vector3.Reflect(velocity, normal) * station.bounce;
            }
        }
    }

    public static SpaceStation FindNearest(Vector3 position, float maxDistance)
    {
        SpaceStation best = null;
        float bestSqr = maxDistance * maxDistance;

        for (int i = 0; i < all.Count; i++)
        {
            var station = all[i];
            if (station == null) continue;

            float sqr = (station.transform.position - position).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = station;
            }
        }

        return best;
    }
}
