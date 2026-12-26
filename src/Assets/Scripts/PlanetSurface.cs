using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 行星实体表面：行星网格只是外观，本身没有物理碰撞体，战舰会直接穿进去。
/// 这里按解析球体做"靠近即弹开"：先用帧位移线段求最近点，抓高速穿行，
/// 再把舰船沿法线推回球面外并反射速度。呼出方式与空间站 <see cref="SpaceStation.ResolveBounce"/> 一致。
/// </summary>
public static class PlanetSurface
{
    /// <summary>反弹系数：行星质量大，留一点动能即可，别把船弹飞。</summary>
    public const float Bounce = 0.55f;

    /// <summary>表面安全间隙（米）：按球面判定，留一点余量，翼尖不会切进地表。</summary>
    public const float Clearance = 25f;

    static readonly List<PlanetVisual> planets = new List<PlanetVisual>();
    static float refreshTimer = -1f;

    static void Refresh()
    {
        planets.Clear();
        // 远处行星根节点会被 WorldStreamer 关掉，必须带未激活对象
        foreach (var visual in Resources.FindObjectsOfTypeAll<PlanetVisual>())
        {
            if (visual == null || !visual.gameObject.scene.IsValid()) continue;
            planets.Add(visual);
        }
    }

    /// <summary>
    /// 把舰船推离行星表面并反弹。previousPosition 用于连续检测，避免一帧跨过整段球面。
    /// </summary>
    public static void Resolve(Transform ship, Vector3 previousPosition, ref Vector3 velocity, float hullRadius)
    {
        refreshTimer -= Time.deltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 2f;
            Refresh();
        }

        Vector3 position = ship.position;
        Vector3 motion = position - previousPosition;
        float motionLength = motion.magnitude;

        for (int i = 0; i < planets.Count; i++)
        {
            var planet = planets[i];
            if (planet == null || !planet.isActiveAndEnabled) continue;

            Vector3 center = planet.transform.position;
            float radius = planet.Radius + hullRadius + Clearance;

            // 帧位移线段上离球心最近的点：高速掠过时也能判定接触
            Vector3 closest = position;
            if (motionLength > 0.0001f)
            {
                float t = Mathf.Clamp01(Vector3.Dot(center - previousPosition, motion) / (motionLength * motionLength));
                closest = previousPosition + motion * t;
            }

            Vector3 offset = closest - center;
            float distance = offset.magnitude;
            if (distance >= radius - 0.05f) continue;

            Vector3 normal = distance > 0.0001f ? offset / distance : Vector3.up;
            float intrusion = radius - distance;

            ship.position = center + normal * radius;

            // 顶住球面：正面撞击反射弹开，擦着表面则只抹掉朝内的分量，留一点外推防止贴住
            float inward = -Vector3.Dot(velocity, normal);
            if (inward > 1f)
            {
                // 反射之外再给一定外推量：贴着球面推油门也能被明显弹开，不是钉在表面
                velocity = Vector3.Reflect(velocity, normal) * Bounce + normal * 8f;
            }
            else if (inward > 0f)
            {
                velocity = Vector3.ProjectOnPlane(velocity, normal) + normal * 3f;
            }

            if (intrusion > 1f)
            {
                Debug.Log($"[PlanetSurface] {planet.planetId} 表面弹开：侵入 {intrusion:F0} m，球心距 {distance:F0} m，安全半径 {radius:F0} m");
            }
        }
    }
}
