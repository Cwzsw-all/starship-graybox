using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 世界分块流式加载：玩家附近的区块保持激活，远离后休眠，避免远处物体常驻内存与渲染开销。
/// 距离按局部坐标计算，浮动原点重定位不影响判定；停靠/暂停时不切换。
/// </summary>
public class WorldStreamer : MonoBehaviour
{
    [Serializable]
    public class Chunk
    {
        public string id;
        public GameObject root;
        /// <summary>激活半径（米）：玩家进入该范围时唤醒。</summary>
        public float radius = 3000f;
        [NonSerialized] public bool awake;
    }

    /// <summary>判定中心，通常是玩家舰船。</summary>
    public Transform target;

    /// <summary>休眠滞后比例，避免在半径边界反复切换。</summary>
    public float hysteresis = 0.15f;

    public List<Chunk> chunks = new List<Chunk>();

    public int ChunkCount => chunks.Count;
    public int ActiveCount { get; private set; }

    void Start()
    {
        Refresh(true);
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        Refresh(false);
    }

    void Refresh(bool force)
    {
        if (target == null) return;

        int active = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            var chunk = chunks[i];
            if (chunk == null || chunk.root == null) continue;

            float distance = Vector3.Distance(target.position, chunk.root.transform.position);
            float limit = chunk.awake ? chunk.radius * (1f + hysteresis) : chunk.radius;
            bool shouldAwake = distance <= limit;

            if (force || shouldAwake != chunk.awake)
            {
                bool changed = shouldAwake != chunk.awake;
                chunk.awake = shouldAwake;
                chunk.root.SetActive(shouldAwake);

                if (changed && !force)
                {
                    Debug.Log($"[WorldStreamer] 区块「{chunk.id}」{(shouldAwake ? "激活" : "休眠")}（距玩家 {distance:N0} m，半径 {chunk.radius:N0} m）");
                }
            }

            if (shouldAwake) active++;
        }

        ActiveCount = active;
    }
}
