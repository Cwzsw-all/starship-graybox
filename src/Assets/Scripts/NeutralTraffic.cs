using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 中立商船航线：两支货船队沿固定航线掠过母站外侧，不参战、不可锁定、无碰撞。
/// 模型全部复用现有敌舰资产（titan / scout），只换材质配色与航迹，用来把"战场之外还有人"补上。
/// 航线写在空间站局部坐标下，浮动原点重定位时随站体一起搬。
/// </summary>
public class NeutralTraffic : MonoBehaviour
{
    class Convoy
    {
        public Transform root;
        public readonly List<Renderer> renderers = new List<Renderer>();
        public Vector3 from;
        public Vector3 to;
        public float speed;
        public float wait;
        public float travel;
        public Transform[] hulls;

        public float distance;
        public float waitTimer;
        public bool cruising;
        public bool spawned;
    }

    static Shader cachedShader;
    static Texture2D glowTexture;

    readonly List<Convoy> convoys = new List<Convoy>();
    Transform stationRoot;
    float scale = 1f;

    public static NeutralTraffic Instance;
    public int ConvoyCount => convoys.Count;
    public Transform ConvoyRoot(int i) => (i >= 0 && i < convoys.Count) ? convoys[i].root : null;

    /// <summary>给验收脚本用：取某支船队当前航向与速度，便于提前摆机位等它飞过来。</summary>
    public bool ConvoyFrame(int i, out Vector3 position, out Vector3 heading, out float speed)
    {
        position = Vector3.zero;
        heading = Vector3.forward;
        speed = 0f;
        if (i < 0 || i >= convoys.Count || convoys[i].root == null) return false;
        position = convoys[i].root.position;
        heading = convoys[i].root.forward;
        speed = convoys[i].speed;
        return true;
    }

    /// <summary>
    /// 给验收脚本用：按"真正在渲染的船体"取包围盒中心，而不是航线 root 的位置。
    /// 航线 root 只是个逻辑锚点，船体可能带局部偏移；相机对着 root 也可能拍到空气。
    /// </summary>
    public bool ConvoyBounds(int i, out Vector3 center, out float radius, out int visible)
    {
        center = Vector3.zero;
        radius = 0f;
        visible = 0;
        if (i < 0 || i >= convoys.Count) return false;

        Bounds bounds = default;
        bool has = false;
        var list = convoys[i].renderers;
        for (int k = 0; k < list.Count; k++)
        {
            var r = list[k];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
            visible++;
        }

        if (!has) return false;
        center = bounds.center;
        radius = bounds.extents.magnitude;
        return true;
    }

    /// <summary>给验收脚本用：领队货驳的 transform，取景对它就一定拍到船。</summary>
    public Transform ConvoyLeadHull(int i)
    {
        if (i < 0 || i >= convoys.Count) return null;
        var hulls = convoys[i].hulls;
        return (hulls != null && hulls.Length > 0) ? hulls[0] : null;
    }

    /// <summary>
    /// 给验收脚本用：把某支船队钉在原地，便于稳定取景。
    /// 只把速度清零，巡航状态保持不变，因此不会触发换航线/藏船。
    /// </summary>
    public void HoldStill(int i)
    {
        if (i < 0 || i >= convoys.Count) return;
        convoys[i].speed = 0f;
        Debug.Log($"[NeutralTraffic] 第 {i} 队已定住用于取景");
    }

    public static NeutralTraffic Create()
    {
        var station = Object.FindObjectOfType<SpaceStation>();
        if (station == null)
        {
            Debug.LogWarning("[NeutralTraffic] 找不到空间站，跳过商船航线");
            return null;
        }

        var shader = Resources.Load<Shader>("Shaders/StationScreen");
        if (shader == null) shader = Shader.Find("STARBOX/StationScreen");
        cachedShader = shader;

        var host = new GameObject("NeutralTraffic");
        host.transform.SetParent(station.transform, false);

        var traffic = host.AddComponent<NeutralTraffic>();
        Instance = traffic;        traffic.stationRoot = station.transform;
        traffic.scale = Mathf.Max(0.01f, Mathf.Abs(station.transform.lossyScale.x));
        traffic.Build();
        return traffic;
    }

    void Build()
    {
        if (EnemyVisuals.Catalog == null)
        {
            Debug.LogWarning("[NeutralTraffic] 没有敌舰模型目录，商船沿用空节点");
            return;
        }

        AddConvoy(0, 62f, 620f);
        AddConvoy(1, 132f, -760f);

        Debug.Log($"[NeutralTraffic] 商船航线就位：{convoys.Count} 支船队");
        var probe = ConvoyRoot(0);
        if (probe != null)
        {
            var rends = probe.GetComponentsInChildren<Renderer>(true);
            int visible = 0;
            foreach (var r in rends) if (r.enabled && r.isVisible) visible++;
            Debug.Log($"[NeutralTraffic] 第 0 队渲染体检视：{rends.Length} 个，可见 {visible} 个");
        }
    }

    void AddConvoy(int index, float headingDeg, float lateralOffset)
    {
        var root = new GameObject("NeutralConvoy_" + index).transform;
        root.SetParent(transform, false);

        var convoy = new Convoy { root = root };

        // 两艘货驳 + 一艘护航艇，货驳用 titan（军舰改造为货运），护航用 scout
        var layout = new[]
        {
            new { model = "titan", length = 58f, offset = new Vector3(0f, 0f, 0f), cargo = true },
            new { model = "titan", length = 52f, offset = new Vector3(96f, -10f, -165f), cargo = true },
            new { model = "scout", length = 24f, offset = new Vector3(-128f, 28f, 64f), cargo = false },
        };

        var hulls = new List<Transform>();
        foreach (var item in layout)
        {
            var holder = new GameObject("Hull").transform;
            holder.SetParent(root, false);
            holder.localPosition = item.offset / scale;

            if (!EnemyVisuals.Mount(item.model, item.length, holder)) continue;

            // 复用敌舰模型：LODGroup 在部分构建里会把整舰裁掉（背景旗舰踩过这个坑），
            // 这里直接关掉 LOD，只留最高精度那层，商船不需要 LOD
            foreach (var lod in holder.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
            foreach (var lodRenderer in holder.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = lodRenderer.name;
                if (n.EndsWith("_LOD1") || n.EndsWith("_LOD2") || n.EndsWith("_LOD3")) lodRenderer.enabled = false;
            }

            TintHull(holder, item.cargo);
            AddEngineGlow(holder, item.length, item.cargo);
            hulls.Add(holder);

            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.EndsWith("_LOD1") || n.EndsWith("_LOD2") || n.EndsWith("_LOD3")) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                convoy.renderers.Add(r);
            }
        }

        convoy.hulls = hulls.ToArray();
        convoys.Add(convoy);

        Route(convoy, headingDeg, lateralOffset);
    }

    /// <summary>重新给一支船队分配航线：从远端飞向站体另一侧，全程不穿过站体。</summary>
    void Route(Convoy convoy, float headingDeg, float lateralOffset)
    {
        float rad = headingDeg * Mathf.Deg2Rad;
        Vector3 forward = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        Vector3 side = Vector3.Cross(Vector3.up, forward);

        float altitude = 180f + Mathf.Repeat(Mathf.Abs(lateralOffset) * 0.17f, 260f);
        Vector3 lane = side * lateralOffset + Vector3.up * altitude;

        convoy.from = (-forward * 3600f + lane) / scale;
        convoy.to = (forward * 3600f + lane) / scale;
        convoy.speed = 62f + Mathf.Repeat(Mathf.Abs(lateralOffset) * 0.011f, 24f);
        convoy.travel = (convoy.to - convoy.from).magnitude;
        // 首航让船队已经走到半程，玩家一落地就能看见站外有船
        convoy.distance = convoy.spawned ? 0f : convoy.travel * Random.Range(0.40f, 0.58f);
        convoy.spawned = true;
        convoy.waitTimer = 0f;
        convoy.cruising = true;

        convoy.root.localPosition = convoy.from;
        convoy.root.localRotation = Quaternion.LookRotation(forward, Vector3.up);
        SetVisible(convoy, true);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var cam = Camera.main;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

        for (int i = 0; i < convoys.Count; i++)
        {
            var convoy = convoys[i];
            if (convoy.root == null) continue;

            if (!convoy.cruising)
            {
                convoy.waitTimer -= dt;
                if (convoy.waitTimer <= 0f)
                {
                    // 换一条航线再来一班，方位与高度都变，避免看到重复
                    Route(convoy, Random.Range(0f, 360f), Random.Range(120f, 620f) * (Random.value > 0.5f ? 1f : -1f));
                }
                continue;
            }

            convoy.distance += convoy.speed * dt / scale;
            float t = Mathf.Clamp01(convoy.distance / Mathf.Max(1f, convoy.travel));

            Vector3 pos = Vector3.Lerp(convoy.from, convoy.to, t);
            // 轻微起伏，读起来像在机动而不是纯直线
            pos += Vector3.up * (Mathf.Sin(t * 6.2f + i) * 12f / scale);
            convoy.root.localPosition = pos;

            Vector3 dir = (convoy.to - convoy.from).normalized;
            convoy.root.localRotation = Quaternion.Slerp(convoy.root.localRotation, Quaternion.LookRotation(dir, Vector3.up), dt * 0.6f);

            // 远处整队关掉，省 draw call
            float distanceToCam = Vector3.Distance(convoy.root.position, camPos);
            bool want = distanceToCam < 4200f;
            if (convoy.root.gameObject.activeSelf != want) convoy.root.gameObject.SetActive(want);

            if (t >= 1f)
            {
                convoy.cruising = false;
                convoy.waitTimer = 16f + Random.Range(0f, 18f);
                SetVisible(convoy, false);
            }
        }
    }

    void SetVisible(Convoy convoy, bool visible)
    {
        for (int i = 0; i < convoy.renderers.Count; i++)
        {
            if (convoy.renderers[i] != null) convoy.renderers[i].enabled = visible;
        }
    }

    // ---------------- 材质与尾焰 ----------------

    /// <summary>把军舰涂装改成民用配色：货驳偏暖白＋橙色舷灯，护航艇偏冷灰。</summary>
    static void TintHull(Transform holder, bool cargo)
    {
        Color body = cargo ? new Color(0.88f, 0.84f, 0.76f) : new Color(0.70f, 0.78f, 0.90f);
        Color glow = cargo ? new Color(1f, 0.62f, 0.28f) : new Color(0.55f, 0.86f, 1f);

        foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null) continue;

                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.Lerp(m.GetColor("_Color"), body, 0.55f));
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), body, 0.55f));
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glow * 0.18f);
                }
            }
        }
    }

    static void AddEngineGlow(Transform holder, float length, bool cargo)
    {
        if (cachedShader == null) return;

        if (glowTexture == null) glowTexture = BuildGlowTexture();

        var tint = cargo ? new Color(1f, 0.74f, 0.42f) : new Color(0.62f, 0.88f, 1f);
        float size = Mathf.Max(6f, length * 0.16f);

        for (int i = 0; i < 2; i++)
        {
            var quad = FxMesh.Create("NeutralGlow", FxMesh.Quad());
            quad.transform.SetParent(holder, false);
            quad.transform.localPosition = new Vector3(i == 0 ? -length * 0.10f : length * 0.10f, 0f, -length * 0.52f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(size, size, 1f);

            var renderer = quad.GetComponent<MeshRenderer>();
            var material = new Material(cachedShader);
            material.mainTexture = glowTexture;
            material.SetVector("_Tile", new Vector4(0f, 0f, 1f, 1f));
            material.SetColor("_Color", tint);
            material.SetFloat("_ScanSpeed", 0.9f);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static Texture2D BuildGlowTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a *= a;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}
