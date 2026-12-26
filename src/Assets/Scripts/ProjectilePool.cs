using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 弹丸对象池：按预制体分别缓存，避免高射速交火时反复 Instantiate/Destroy 产生 GC 与分配抖动。
/// 只负责复用与回收，弹道初始化仍由 Projectile.Initialize 完成。
/// </summary>
public static class ProjectilePool
{
    static readonly Dictionary<GameObject, Stack<Projectile>> Pools = new Dictionary<GameObject, Stack<Projectile>>();

    public static Projectile Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return null;

        if (!Pools.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<Projectile>();
            Pools.Add(prefab, pool);
        }

        while (pool.Count > 0)
        {
            var reused = pool.Pop();
            if (reused == null) continue;

            reused.transform.SetPositionAndRotation(position, rotation);
            reused.gameObject.SetActive(true);
            return reused;
        }

        var instance = Object.Instantiate(prefab, position, rotation);
        var projectile = instance.GetComponent<Projectile>();
        if (projectile == null)
        {
            Object.Destroy(instance);
            return null;
        }

        projectile.Prefab = prefab;
        return projectile;
    }

    public static void Despawn(Projectile projectile)
    {
        if (projectile == null) return;

        var prefab = projectile.Prefab;
        if (prefab == null)
        {
            Object.Destroy(projectile.gameObject);
            return;
        }

        if (!Pools.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<Projectile>();
            Pools.Add(prefab, pool);
        }

        projectile.ClearTracer();
        projectile.gameObject.SetActive(false);
        pool.Push(projectile);
    }
}
