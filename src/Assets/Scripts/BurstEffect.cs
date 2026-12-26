using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 膨胀后复用回收的短暂光球，用作命中与爆炸反馈。
/// 通过静态对象池复用，避免交火时频繁创建/销毁 GameObject。
/// </summary>
public class BurstEffect : MonoBehaviour
{
    public float duration = 0.28f;
    public float endScale = 6f;

    static readonly Stack<BurstEffect> Pool = new Stack<BurstEffect>();
    static Material fallbackMaterial;

    float startScale;
    float age;
    MeshRenderer cachedRenderer;

    /// <summary>播放一次光球；没有空闲实例时才创建新球体。</summary>
    public static void Play(Vector3 position, float startScale, float endScale, Material material, float duration = 0.28f)
    {
        BurstEffect effect = null;
        while (Pool.Count > 0)
        {
            effect = Pool.Pop();
            if (effect != null) break;
        }

        if (effect == null)
        {
            // 不用 CreatePrimitive：小游戏包缺 SphereCollider 时会返回空对象，
            // 爆炸光球整条链路就废了（见 FxMesh 注释）
            var burst = FxMesh.Create("Burst", FxMesh.Sphere());
            effect = burst.AddComponent<BurstEffect>();
        }

        var renderer = effect.Renderer;
        if (fallbackMaterial == null) fallbackMaterial = renderer.sharedMaterial;

        if (material != null) renderer.sharedMaterial = material;
        else if (fallbackMaterial != null) renderer.sharedMaterial = fallbackMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        effect.transform.position = position;
        effect.transform.localScale = Vector3.one * startScale;
        effect.startScale = startScale;
        effect.endScale = endScale;
        effect.duration = duration;
        effect.age = 0f;
        effect.gameObject.SetActive(true);
    }

    MeshRenderer Renderer
    {
        get
        {
            if (cachedRenderer == null) cachedRenderer = GetComponent<MeshRenderer>();
            return cachedRenderer;
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / duration);
        transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t);

        if (t >= 1f)
        {
            gameObject.SetActive(false);
            Pool.Push(this);
        }
    }
}
