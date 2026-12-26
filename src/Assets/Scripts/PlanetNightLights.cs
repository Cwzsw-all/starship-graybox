using UnityEngine;

/// <summary>
/// 行星夜侧城市灯带：在行星表面外贴一层加色球壳，只在背光面亮起暖色城市点阵。
/// 零交互、零碰撞，纯粹用来把"有城市的星球"和"死石头"区分开。
/// 灯点用对象空间坐标计算，所以会跟着行星自转一起转，不会像贴片一样钉在屏幕上。
/// </summary>
public class PlanetNightLights : MonoBehaviour
{
    PlanetVisual planet;
    MeshRenderer shell;
    Material material;
    float radius;
    float cullDistance;

    const string ShellName = "PlanetNightLights";

    static Shader cachedShader;

    public static void AttachAll()
    {
        var shader = Resources.Load<Shader>("Shaders/PlanetNightLights");
        if (shader == null) shader = Shader.Find("STARBOX/PlanetNightLights");
        if (shader == null)
        {
            Debug.LogWarning("[PlanetNightLights] 找不到夜灯着色器，跳过");
            return;
        }
        cachedShader = shader;

        // WorldStreamer 会关掉远处行星根节点，必须连未激活的一起找
        var all = Resources.FindObjectsOfTypeAll<PlanetVisual>();
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            var visual = all[i];
            if (visual == null || !visual.gameObject.scene.IsValid()) continue;
            if (visual.GetComponent<PlanetNightLights>() != null) continue;

            visual.gameObject.AddComponent<PlanetNightLights>();
            count++;
        }

        Debug.Log($"[PlanetNightLights] 已为 {count} 颗行星挂载夜侧城市灯");
    }

    void Awake()
    {
        if (cachedShader == null)
        {
            cachedShader = Resources.Load<Shader>("Shaders/PlanetNightLights");
            if (cachedShader == null) cachedShader = Shader.Find("STARBOX/PlanetNightLights");
        }
        if (cachedShader == null) return;

        planet = GetComponent<PlanetVisual>();
        radius = planet != null ? planet.planetRadius : 1500f;

        var body = planet != null && planet.body != null ? planet.body : transform.Find("Body");
        if (body == null) body = transform;

        var go = FxMesh.Create(ShellName, FxMesh.Sphere());
        go.transform.SetParent(body, false);
        // FxMesh.Sphere() 是半径 1 的球；body 自己带缩放（球半径 0.5 撑到 planetRadius），
        // 所以壳的局部缩放要按父级真实缩放折算，否则壳会大出好几倍、相机直接跑进壳里
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(body.lossyScale.x));
        // 行星外壳（大气/云层）是半透明却写了深度，会把整层夜灯挡掉；它们不写深度也不会掉画面
        foreach (var r in planet.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r.transform == go.transform) continue;
            var mat = r.sharedMaterial;
            float ext = r.bounds.extents.magnitude / Mathf.Max(1f, radius);
            Debug.Log($"[PlanetNightLights] {name} 子物体 {r.name} queue={(mat != null ? mat.renderQueue : -1)} 半径比={ext:F2} zwrite={(mat != null && mat.HasProperty("_ZWrite") ? mat.GetFloat("_ZWrite").ToString("F0") : "无")}");
            if (mat == null) continue;
            bool transparent = mat.renderQueue >= 3000 || mat.shader.name.Contains("Atmo") || r.name.ToLower().Contains("atmo");
            if (!transparent) continue;
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        }
        // 大气球壳实测约 1.09R 且写深度（材质没有 _ZWrite 属性，改不动），灯壳必须放在它外面
        go.transform.localScale = Vector3.one * (radius * 1.12f / parentScale);

        shell = go.GetComponent<MeshRenderer>();
        shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shell.receiveShadows = false;

        material = new Material(cachedShader);
        material.SetColor("_CityColor", new Color(1f, 0.68f, 0.34f));
        // 一个格子要占屏幕上 4~6 px 才读得出"城市点"：半径 1500 m 的行星约 800 px 宽，1 px ≈ 4 m
        float density = Mathf.Clamp(Mathf.Round(1500f / (radius * 0.03f)), 28f, 60f);
        material.SetFloat("_DotDensity", density);
        material.SetFloat("_Intensity", 2.8f);
        material.SetFloat("_FadeNear", radius * 1.55f);
        // 全局量在某些平台/变体上没绑到片元，改走材质属性更稳
        material.SetVector("_SunDir", Shader.GetGlobalVector("_StarboxSunDir"));

        // 把行星表面着色器的地形参数抄过来：灯必须落在表面"看得见的陆地"上，
        // 否则会变成"海上漂灯"，一眼假。参数不同就直接退化成默认值。
        var bodyMat = body.GetComponent<Renderer>() != null ? body.GetComponent<Renderer>().sharedMaterial : null;
        if (bodyMat != null)
        {
            if (bodyMat.HasProperty("_NoiseScale")) material.SetFloat("_NoiseScale", bodyMat.GetFloat("_NoiseScale"));
            if (bodyMat.HasProperty("_Seed")) material.SetFloat("_Seed", bodyMat.GetFloat("_Seed"));
            if (bodyMat.HasProperty("_SeaLevel")) material.SetFloat("_SeaLevel", bodyMat.GetFloat("_SeaLevel"));
            if (bodyMat.HasProperty("_BandCount")) material.SetFloat("_BandCount", bodyMat.GetFloat("_BandCount"));
        }
        shell.sharedMaterial = material;

        cullDistance = radius * 30f;
        Debug.Log($"[PlanetNightLights] {name} 夜灯壳：行星半径 {radius:F0} m，父级缩放 {parentScale:F2}，壳半径 1.12R");
    }

    /// <summary>把恒星方向写进全局变量：夜面判定靠它。太阳不走位，设一次就够，但重进场景要重设。</summary>
    public static void PushSunDirection()
    {
        var sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (var light in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (light == null || light.type != LightType.Directional) continue;
                sun = light;
                break;
            }
        }

        Vector3 dir = sun != null ? -sun.transform.forward : new Vector3(-0.42f, -0.36f, -0.83f);
        Shader.SetGlobalVector("_StarboxSunDir", dir.normalized);
    }

    void LateUpdate()
    {
        if (shell == null) return;

        var cam = Camera.main;
        if (cam == null) return;

        // 太阳方向每帧可能被 WorldDressing 重推，跟着刷新一次（6 颗行星，开销可忽略）
        if (material != null) material.SetVector("_SunDir", Shader.GetGlobalVector("_StarboxSunDir"));

        bool want = (cam.transform.position - transform.position).sqrMagnitude < cullDistance * cullDistance;
        if (shell.enabled != want) shell.enabled = want;
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
