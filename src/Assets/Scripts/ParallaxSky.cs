using UnityEngine;

/// <summary>
/// 深空视差层：在星空球内侧铺两层程序化银河/星云。
/// 球壳始终以相机为中心（不会穿出、不会露边缘），视差靠贴图偏移实现：
/// 相机在世界中的平移量按不同比例滚动两层的 UV，近层滚得比远层快，形成纵深。
/// 纯运行时构建，不改场景；两层各一个球 + 一张程序化贴图，共 2 个 draw call。
/// </summary>
[DisallowMultipleComponent]
public class ParallaxSky : MonoBehaviour
{
    class Layer
    {
        public Transform tr;
        public Material mat;
        public Color bias;          // 该层固有色调（远层偏青蓝、近层偏紫）
        public float parallax;      // 每米位移滚动的 UV 比例
        public float maxOffset;     // 偏移上限，避免贴图滑到极点
        public float alpha;         // 层的基础浓度
        public Vector2 offset;
    }

    public static ParallaxSky Instance { get; private set; }

    Layer[] layers = new Layer[0];
    Transform cam;
    Vector3 lastCam;
    bool built;

    Color sectorTint = Color.white;
    float sectorStrength = 1f;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("~ParallaxSky");
        go.AddComponent<ParallaxSky>();
    }

    void Start()
    {
        Build();
    }

    void Build()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null)
        {
            Debug.LogWarning("[ParallaxSky] 找不到主相机，视差层未构建");
            return;
        }

        var shader = Shader.Find("Graybox/NebulaAdditive");
        if (shader == null)
        {
            Debug.LogWarning("[ParallaxSky] 缺少 Graybox/NebulaAdditive，视差层未构建");
            return;
        }

        var wide = StarTextureUtility.CreateStarBand(384, 20261130,
            new Color(0.55f, 0.72f, 1.00f), new Color(0.34f, 0.44f, 0.86f), 0.52f);
        var near = StarTextureUtility.CreateStarBand(384, 771213,
            new Color(0.62f, 0.58f, 1.00f), new Color(0.42f, 0.30f, 0.78f), 0.44f);

        layers = new Layer[2];
        layers[0] = MakeLayer("Galaxy", 3400f, wide, new Color(0.46f, 0.58f, 0.95f), 0.00011f, 0.16f, 0.080f);
        layers[1] = MakeLayer("Nebula", 2200f, near, new Color(0.58f, 0.44f, 0.92f), 0.00021f, 0.22f, 0.060f);

        lastCam = cam.position;
        for (int i = 0; i < layers.Length; i++) ApplyLayerTint(layers[i]);
        built = true;
        Debug.Log($"[ParallaxSky] 视差层构建完成：{layers.Length} 层");
    }

    Layer MakeLayer(string name, float radius, Texture2D tex, Color bias,
                    float parallax, float maxOffset, float alpha)
    {
        var go = FxMesh.Create("SkyLayer_" + name, FxMesh.SphereDome());
        go.transform.SetParent(transform, false);
        go.transform.position = cam.position;
        go.transform.localScale = Vector3.one * (radius * 2f);

        var mat = new Material(Shader.Find("Graybox/NebulaAdditive"));
        mat.mainTexture = tex;
        mat.mainTextureScale = Vector2.one;
        mat.mainTextureOffset = Vector2.zero;
        mat.SetFloat("_Cull", 1f);      // Cull Front：相机在球内，看球背面
        mat.SetColor("_TintColor", Color.black);

        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        return new Layer
        {
            tr = go.transform,
            mat = mat,
            bias = bias,
            parallax = parallax,
            maxOffset = maxOffset,
            alpha = alpha
        };
    }

    void ApplyLayerTint(Layer layer)
    {
        if (layer == null || layer.mat == null) return;
        Color c = layer.bias * sectorTint;
        // NebulaAdditive 会把顶点色与 tint 再乘 2，alpha 直接当整体强度
        layer.mat.SetColor("_TintColor", new Color(c.r, c.g, c.b, layer.alpha * sectorStrength));
    }

    /// <summary>星域切换时调用：整体色相 + 浓度。</summary>
    public void SetSector(Color tint, float strength)
    {
        sectorTint = tint;
        sectorStrength = Mathf.Clamp(strength, 0.2f, 1.8f);
        if (!built) return;

        for (int i = 0; i < layers.Length; i++) ApplyLayerTint(layers[i]);
    }

    void LateUpdate()
    {
        if (!built || cam == null) return;

        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        Vector3 delta = cam.position - lastCam;
        lastCam = cam.position;

        // 浮动原点重定位是整场景瞬移，不算飞行位移
        if (delta.sqrMagnitude > 2000f * 2000f) delta = Vector3.zero;

        for (int i = 0; i < layers.Length; i++)
        {
            var l = layers[i];
            if (l == null || l.tr == null) continue;

            // 球壳永远包住相机：不会出现"飞出球外看到边缘"的破绽
            l.tr.position = cam.position;

            // 视差：把世界水平/垂直位移换成贴图滚动（转向、滚转不产生错位）
            Vector2 scroll = new Vector2(delta.x, delta.y) * l.parallax;
            l.offset += scroll;

            // 缓慢回中，避免贴图滑到极点后拉伸
            l.offset = Vector2.Lerp(l.offset, Vector2.zero, 1f - Mathf.Exp(-0.16f * dt));
            if (l.offset.magnitude > l.maxOffset)
                l.offset = l.offset.normalized * l.maxOffset;

            l.mat.mainTextureOffset = l.offset;
        }
    }
}
