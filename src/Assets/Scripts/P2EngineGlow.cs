using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 程序化推进尾焰：按舰船包围盒算出舰尾喷口，用加色公告板做出"喷射"体积感。
/// <para>主引擎随加速（Boost）明显加长加亮；副引擎只跟油门走，加速时不变。</para>
/// 薄片绕喷射轴旋转朝向摄像机，避免追尾视角下退化成一条线。
/// </summary>
[DisallowMultipleComponent]
public class P2EngineGlow : MonoBehaviour
{
    [Header("尺寸（相对舰船长度）")]
    [Range(0.02f, 0.6f)] public float mainLengthFactor = 0.28f;
    [Range(0.005f, 0.2f)] public float mainWidthFactor = 0.07f;
    [Range(0.01f, 0.3f)] public float auxLengthFactor = 0.14f;
    [Range(0.005f, 0.15f)] public float auxWidthFactor = 0.04f;

    [Header("加速响应")]
    [Range(0f, 3f)] public float boostLengthGain = 1.0f;
    [Range(0f, 2f)] public float boostWidthGain = 0.12f;
    [Range(0f, 4f)] public float boostIntensityGain = 0.85f;
    [Range(0f, 3f)] public float boostHaloGain = 1.2f;

    [Header("配色")]
    public Color mainPlume = new Color(0.18f, 1.05f, 1.70f, 1f);
    public Color mainCore = new Color(0.55f, 1.45f, 2.00f, 1f);
    public Color auxPlume = new Color(0.25f, 0.70f, 1.10f, 1f);

    class Unit
    {
        public Transform root;      // 只承载尾焰薄片，带缩放
        public Transform halo;      // 喷口辉光，独立于 root，避免被非等比缩放拉扁
        public Material plumeMat;
        public Material coreMat;
        public Material haloMat;
        public Renderer[] renderers;
        public float len;
        public float width;
        public bool isMain;
        public float seed;
    }

    readonly List<Unit> units = new List<Unit>();
    ShipController controller;
    Transform holder;
    string builtModel;
    Camera cam;
    float shipLength = 7.4f;

    static Mesh plumeQuad;
    static Mesh haloQuad;

    // ---------- 外部入口 ----------

    public static void Ensure(Transform visualRoot, ShipController ship)
    {
        if (visualRoot == null) return;
        var glow = visualRoot.GetComponent<P2EngineGlow>();
        if (glow == null) glow = visualRoot.gameObject.AddComponent<P2EngineGlow>();
        glow.controller = ship;
    }

    void Start()
    {
        if (controller == null) controller = GetComponentInParent<ShipController>();
        cam = Camera.main;
        Rebuild();
    }

    // ---------- 构建 ----------

    void Update()
    {
        if (holder == null) return;

        string nowModel = FindModelName();
        if (nowModel != builtModel)
        {
            Rebuild();
            return;
        }

        Drive();
    }

    void OnDisable()
    {
        Clear();
    }

    void OnDestroy()
    {
        Clear();
        if (holder != null) Destroy(holder.gameObject);
    }

    string PlayerShipId()
    {
        var loadout = GetComponentInParent<PlayerLoadout>();
        if (loadout != null && loadout.Current != null) return loadout.Current.id;

        // 兜底：挂载的模型名 Model_<id>
        string model = FindModelName();
        if (!string.IsNullOrEmpty(model) && model.StartsWith("Model_")) return model.Substring(6);
        return string.Empty;
    }

    string FindModelName()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            var c = transform.GetChild(i);
            if (c.name.StartsWith("Model_")) return c.name;
        }
        return string.Empty;
    }

    void Rebuild()
    {
        Clear();
        builtModel = FindModelName();

        // 对齐到舰船前向：模型可能从 Blender 的 Z-up 转过来，避免尾焰朝侧面喷
        Vector3 localForward = controller != null
            ? transform.InverseTransformDirection(controller.transform.forward)
            : transform.InverseTransformDirection(transform.forward);
        Vector3 axis = dominantAxis(localForward);
        if (axis == Vector3.zero) axis = Vector3.forward;

        var rig = new GameObject("P2EngineGlowRig");
        holder = rig.transform;
        holder.SetParent(transform, false);
        holder.localPosition = Vector3.zero;
        holder.localRotation = Quaternion.FromToRotation(Vector3.forward, axis);
        holder.localScale = Vector3.one;

        Bounds b = LocalBounds(holder);
        if (b.size.sqrMagnitude < 1e-4f)
        {
            b = new Bounds(Vector3.zero, new Vector3(7.4f, 1.4f, 7.4f));
        }

        float sizeZ = Mathf.Max(0.5f, b.size.z);
        float sizeX = Mathf.Max(0.2f, b.size.x);
        float sizeY = Mathf.Max(0.1f, b.size.y);
        float centerY = b.center.y;
        shipLength = sizeZ * Mathf.Abs(transform.lossyScale.z);

        // SOCK_Engine_* 只用来判断"模型有引擎位"，横向位置仍按包围盒取，
        // 因为挂点常落在舷侧最外缘，尾焰会跑到机翼尖上。
        bool hasSock = false;
        Vector3 sockLocal = Vector3.zero;
        var sock = FindDeep(transform, "SOCK_Engine");
        if (sock != null)
        {
            sockLocal = holder.InverseTransformPoint(sock.position);
            hasSock = true;
        }

        float mainY = hasSock ? Mathf.Clamp(sockLocal.y, b.min.y + sizeY * 0.25f, b.max.y - sizeY * 0.25f) : centerY;
        float mainZ = b.min.z - sizeZ * 0.015f;
        float dx = sizeX * 0.17f;

        // 泰坦这类暖光引擎：尾焰跟着喷口的铜橙色走，喷口本身在舰体中线，横向间距收窄
        string shipId = PlayerShipId();
        if (shipId == "titan")
        {
            mainPlume = new Color(1.00f, 0.52f, 0.20f, 1f);
            mainCore = new Color(1.00f, 0.80f, 0.44f, 1f);
            auxPlume = new Color(1.00f, 0.45f, 0.16f, 1f);
            dx = sizeX * 0.10f;
        }

        float mainLen = sizeZ * mainLengthFactor;
        float mainWid = Mathf.Max(sizeX, sizeY) * mainWidthFactor;
        float auxLen = sizeZ * auxLengthFactor;
        float auxWid = Mathf.Max(sizeX, sizeY) * auxWidthFactor;

        // 主引擎：舰尾对称双发，响应加速
        units.Add(BuildUnit(new Vector3(-dx, mainY, mainZ), mainLen, mainWid, true, mainPlume, mainCore, true));
        units.Add(BuildUnit(new Vector3(dx, mainY, mainZ), mainLen, mainWid, true, mainPlume, mainCore, true));

        // 副引擎：腰部两侧小喷口，只跟油门
        float auxZ = b.min.z + sizeZ * 0.30f;
        units.Add(BuildUnit(new Vector3(-sizeX * 0.30f, centerY + sizeY * 0.10f, auxZ), auxLen, auxWid * 0.8f, false, auxPlume, auxPlume, false));
        units.Add(BuildUnit(new Vector3(sizeX * 0.30f, centerY + sizeY * 0.10f, auxZ), auxLen, auxWid * 0.8f, false, auxPlume, auxPlume, false));

        Debug.Log(string.Format("[P2EngineGlow] 构建 {0} 个喷口 | 舰长 {1:F2} | 主引擎半径 {2:F3} 长 {3:F2}",
            units.Count, sizeZ, mainWid, mainLen));
    }

    Vector3 dominantAxis(Vector3 v)
    {
        v = v.normalized;
        if (v.sqrMagnitude < 1e-6f) return Vector3.zero;
        float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
        if (az >= ax && az >= ay) return new Vector3(0f, 0f, Mathf.Sign(v.z));
        if (ax >= ay) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
        return new Vector3(0f, Mathf.Sign(v.y), 0f);
    }

    Bounds LocalBounds(Transform space)
    {
        bool any = false;
        Bounds total = new Bounds();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (holder != null && r.transform.IsChildOf(holder)) continue;
            var wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = wb.center + new Vector3(
                    (i & 1) == 0 ? -wb.extents.x : wb.extents.x,
                    (i & 2) == 0 ? -wb.extents.y : wb.extents.y,
                    (i & 4) == 0 ? -wb.extents.z : wb.extents.z);
                Vector3 p = space.InverseTransformPoint(corner);
                if (!any) { total = new Bounds(p, Vector3.zero); any = true; }
                else total.Encapsulate(p);
            }
        }
        if (!any) return new Bounds(Vector3.zero, Vector3.zero);
        return total;
    }

    Transform FindDeep(Transform parent, string prefix)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i);
            if (c.name.StartsWith(prefix)) return c;
            var deeper = FindDeep(c, prefix);
            if (deeper != null) return deeper;
        }
        return null;
    }

    Unit BuildUnit(Vector3 pos, float len, float width, bool isMain, Color plume, Color core, bool hasCore)
    {
        var u = new Unit();
        u.isMain = isMain;
        u.len = Mathf.Max(0.05f, len);
        u.width = Mathf.Max(0.02f, width);
        u.seed = Random.value * 10f;

        var rootGo = new GameObject(isMain ? "Thrust_Main" : "Thrust_Aux");
        u.root = rootGo.transform;
        u.root.SetParent(holder, false);
        u.root.localPosition = pos;
        u.root.localRotation = Quaternion.identity;

        u.plumeMat = MakeMaterial("P2Glow/Plume", plume, false);
        if (hasCore) u.coreMat = MakeMaterial("P2Glow/Core", core, false);
        u.haloMat = MakeMaterial("P2Glow/Halo", isMain ? core : plume, true);

        var list = new List<Renderer>();

        // 尾焰主体：一张沿喷射轴指向摄像机的薄片
        list.Add(MakeLayer(u.root, GetPlumeMesh(), u.plumeMat, u.len, u.width));

        if (u.coreMat != null)
        {
            list.Add(MakeLayer(u.root, GetPlumeMesh(), u.coreMat, u.len * 0.6f, u.width * 0.5f));
        }

        // 喷口辉光：挂在 holder 上，独立朝向摄像机
        var haloGo = new GameObject("NozzleHalo");
        var hr = MakeLayer(haloGo.transform, GetHaloMesh(), u.haloMat, u.width * 3.2f, u.width * 3.2f);
        haloGo.transform.SetParent(holder, false);
        haloGo.transform.localPosition = pos;
        u.halo = haloGo.transform;
        list.Add(hr);

        u.renderers = list.ToArray();
        return u;
    }

    Renderer MakeLayer(Transform parent, Mesh mesh, Material mat, float len, float width)
    {
        var go = new GameObject("GlowLayer");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(width, 1f, len);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return mr;
    }

    Material MakeMaterial(string key, Color tint, bool halo)
    {
        // 用资源里的材质做模板：着色器只有被资源引用才会进包
        var template = Resources.Load<Material>(key);
        if (template == null)
        {
            Debug.LogError("[P2EngineGlow] 缺少材质资源 " + key + "（先执行 Starship/P2/生成尾焰材质）");
            return null;
        }

        var m = new Material(template);
        m.hideFlags = HideFlags.HideAndDontSave;
        m.SetColor("_Color", tint);
        m.SetFloat("_Halo", halo ? 1f : 0f);
        m.SetFloat("_Intensity", 0f);
        return m;
    }

    // ---------- 每帧驱动 ----------

    void Drive()
    {
        float throttle = controller != null ? Mathf.Clamp01(controller.Throttle) : 1f;
        float boost = 0f;
        if (controller != null)
        {
            float span = Mathf.Max(0.01f, controller.boostMultiplier - 1f);
            boost = Mathf.Clamp01((controller.BoostFactor - 1f) / span);
        }

        if (cam == null) cam = Camera.main;
        Vector3 camWorld = cam != null ? cam.transform.position : transform.position + transform.forward * 8f;
        Vector3 camLocal = holder.InverseTransformPoint(camWorld);

        float t = Time.time;

        // 大舰（泰坦 26 m 级）程序化辉光会盖过模型自带的环形喷口发光，按舰长收敛
        float haloDamp = Mathf.Clamp(7.4f / Mathf.Max(1f, shipLength), 0.42f, 1f);

        foreach (var u in units)
        {
            if (u.root == null) continue;

            float flicker = 1f + 0.06f * Mathf.Sin(t * 31f + u.seed) + 0.03f * Mathf.Sin(t * 57f + u.seed * 2f);

            float lenScale, widScale, intensity, haloScale;
            if (u.isMain)
            {
                lenScale = 0.45f + throttle * 0.55f + boost * boostLengthGain;
                widScale = 0.80f + throttle * 0.20f + boost * boostWidthGain;
                intensity = (0.35f + throttle * 0.55f + boost * boostIntensityGain) * flicker;
                haloScale = u.width * (2.6f + boost * 1.6f * boostHaloGain) * (0.85f + throttle * 0.15f);
            }
            else
            {
                // 副引擎：只跟油门，加速时不放大
                lenScale = 0.55f + throttle * 0.45f;
                widScale = 0.85f + throttle * 0.15f;
                intensity = (0.30f + throttle * 0.30f) * flicker;
                haloScale = u.width * 2.0f * (0.85f + throttle * 0.15f);
            }

            haloScale *= haloDamp;

            u.root.localScale = new Vector3(widScale, 1f, lenScale);

            // 薄片绕喷射轴（本地 Z）转到正对摄像机方向
            Vector3 d = camLocal - u.root.localPosition;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            u.root.localRotation = Quaternion.Euler(0f, 0f, ang);

            if (u.halo != null)
            {
                u.halo.rotation = Quaternion.LookRotation(u.halo.position - camWorld);
                u.halo.localScale = new Vector3(haloScale, haloScale, 1f);
            }

            if (u.plumeMat != null) u.plumeMat.SetFloat("_Intensity", intensity * (u.isMain ? 1f : 0.7f));
            if (u.coreMat != null) u.coreMat.SetFloat("_Intensity", intensity * 1.15f);
            if (u.haloMat != null) u.haloMat.SetFloat("_Intensity", intensity * (u.isMain ? 1.2f : 0.75f));

            bool visible = intensity > 0.02f;
            for (int i = 0; i < u.renderers.Length; i++)
            {
                if (u.renderers[i] != null) u.renderers[i].enabled = visible;
            }
        }
    }

    void Clear()
    {
        foreach (var u in units)
        {
            if (u == null) continue;
            if (u.plumeMat != null) DestroyImmediate(u.plumeMat);
            if (u.coreMat != null) DestroyImmediate(u.coreMat);
            if (u.haloMat != null) DestroyImmediate(u.haloMat);
        }
        units.Clear();

        if (holder != null)
        {
            holder.gameObject.SetActive(false);
            Destroy(holder.gameObject);
            holder = null;
        }
    }

    static Mesh GetPlumeMesh()
    {
        if (plumeQuad != null) return plumeQuad;
        var m = new Mesh();
        m.name = "P2PlumeQuad";
        // 喷口窄、尾端略宽，配合径向衰减像一团扩散的焰
        m.vertices = new[]
        {
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(0.5f, 0f, 0f),
            new Vector3(0.86f, 0f, -1f),
            new Vector3(-0.86f, 0f, -1f)
        };
        m.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        plumeQuad = m;
        return m;
    }

    static Mesh GetHaloMesh()
    {
        if (haloQuad != null) return haloQuad;
        var m = new Mesh();
        m.name = "P2HaloQuad";
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };
        m.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        haloQuad = m;
        return m;
    }
}
