using UnityEngine;

/// <summary>
/// 双引擎能量拖尾：左右两个引擎口各喷一条尾迹，每条分内层亮芯与外层光晕。
/// 世界空间轨迹，转向时被自然拉成两条并行的弧线；速度越高尾迹越长、越粗。
/// 锚点必须挂在舰体根节点下（Visual 下非 Model_ 子物体会被 ShipVisuals.HideGraybox 关掉）。
/// </summary>
public class ShipTrail : MonoBehaviour
{
    const float MinTime = 0.12f;
    const float MaxTime = 0.62f;
    const float FullSpeed = 70f;
    const float TeleportDistance = 150f;

    class Jet
    {
        public TrailRenderer halo;
        public TrailRenderer core;
    }

    Jet[] jets;
    float haloWidth = 0.9f;
    float coreWidth = 0.32f;
    float intensityScale = 1f;
    bool autoSpeed = true;
    float trailTime = MinTime;
    Vector3 lastPos;

    Color coreColor = new Color(0.90f, 1.00f, 1.60f, 0.90f);
    Color haloColor = new Color(0.40f, 0.80f, 1.30f, 0.52f);
    bool colorsApplied;

    /// <summary>主舰入口：按舰体包围盒自动定位左右引擎口。</summary>
    public static ShipTrail Refresh(Transform root, Transform visual)
    {
        return Attach(root, visual, 1f, true);
    }

    /// <summary>
    /// 挂载双引擎拖尾。僚机传 intensity≈0.7、driveBySpeed=false，由 Wingman 每帧喂速度。
    /// </summary>
    public static ShipTrail Attach(Transform root, Transform visual, float intensity, bool driveBySpeed)
    {
        return Attach(root, visual, intensity, driveBySpeed,
            new Color(0.90f, 1.00f, 1.60f, 0.90f),
            new Color(0.40f, 0.80f, 1.30f, 0.52f));
    }

    /// <summary>带配色的版本：敌舰用暖紫/洋红，与我方青蓝区分开。</summary>
    public static ShipTrail Attach(Transform root, Transform visual, float intensity, bool driveBySpeed, Color core, Color halo)
    {
        if (root == null) return null;

        var st = root.GetComponent<ShipTrail>();
        if (st == null) st = root.gameObject.AddComponent<ShipTrail>();

        bool recolor = !st.colorsApplied || st.coreColor != core || st.haloColor != halo;

        st.intensityScale = Mathf.Max(0.05f, intensity);
        st.autoSpeed = driveBySpeed;
        st.coreColor = core;
        st.haloColor = halo;

        // 清掉旧版单锚点结构（TrailAnchor 上挂着单条拖尾）
        var legacy = root.Find("TrailAnchor");
        if (legacy != null) Destroy(legacy.gameObject);

        if (st.jets == null || st.jets[0] == null || st.jets[0].halo == null) st.BuildJets();
        if (recolor)
        {
            st.ApplyColors();
            st.colorsApplied = true;
        }
        st.PlaceJets(visual);
        st.lastPos = root.position;
        return st;
    }

    void BuildJets()
    {
        jets = new Jet[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject(i == 0 ? "TrailEngineL" : "TrailEngineR");
            go.transform.SetParent(transform, false);

            var jet = new Jet();
            jet.halo = go.AddComponent<TrailRenderer>();

            var coreGo = new GameObject("TrailCore");
            coreGo.transform.SetParent(go.transform, false);
            jet.core = coreGo.AddComponent<TrailRenderer>();

            jets[i] = jet;
        }
        ApplyColors();
    }

    /// <summary>按当前配色重建两条拖尾的材质与渐变（换敌舰配色时也会走到这里）。</summary>
    void ApplyColors()
    {
        if (jets == null) return;
        foreach (var jet in jets)
        {
            if (jet == null || jet.halo == null) continue;
           Configure(jet.halo, TrailMaterial(haloColor, 0.52f * intensityScale), 0.92f, 1.18f, 0.58f,
                TrailGradient(haloColor * 1.6f, haloColor * 1.1f, haloColor * 0.45f));
            Configure(jet.core, TrailMaterial(coreColor, 0.90f * intensityScale), 0.96f, 1.06f, 0.48f,
                TrailGradient(coreColor * 1.35f, coreColor, coreColor * 0.55f));
        }
    }

    /// <summary>按舰体包围盒把两条尾迹钉到左右引擎口。</summary>
    void PlaceJets(Transform visual)
    {
        Vector3 l = new Vector3(-0.55f, -0.18f, -2.0f);
        Vector3 r = new Vector3(0.55f, -0.18f, -2.0f);
        float width = 0.9f;

        if (visual != null)
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool has = false;
            foreach (var rd in visual.GetComponentsInChildren<Renderer>())
            {
                if (rd == null || !rd.enabled) continue;
                // 不能把拖尾自己的 Renderer 算进包围盒，否则每次都往外长一截
                if (rd.GetComponent<TrailRenderer>() != null) continue;
                if (!has) { b = rd.bounds; has = true; }
                else b.Encapsulate(rd.bounds);
            }

            if (has && b.size.sqrMagnitude > 0.0001f)
            {
                // 舰艏是 +Z：舰尾取包围盒最小 z 再往里收一点，避免锚点悬在舰体后面
                Vector3 tail = new Vector3(
                    b.center.x,
                    b.center.y - b.size.y * 0.08f,
                    b.min.z + b.size.z * 0.05f);

                // 左右引擎口沿舰体横向（transform.right）分开，与 P2EngineGlow 的喷口间距保持同一比例
                Vector3 axis = transform.right;
                float dx = b.size.x * 0.23f;
                l = transform.InverseTransformPoint(tail - axis * dx);
                r = transform.InverseTransformPoint(tail + axis * dx);

                width = Mathf.Clamp(b.size.x * 0.090f, 0.22f, 0.95f);
            }
        }

        float s = Mathf.Max(0.01f, transform.lossyScale.x);
        haloWidth = width / s;
        coreWidth = haloWidth * 0.34f;

        jets[0].halo.transform.localPosition = l;
        jets[0].core.transform.localPosition = Vector3.zero;
        jets[1].halo.transform.localPosition = r;
        jets[1].core.transform.localPosition = Vector3.zero;

        foreach (var j in jets)
        {
            j.halo.widthMultiplier = haloWidth;
            j.core.widthMultiplier = coreWidth;
            j.halo.Clear();
            j.core.Clear();
        }
        trailTime = MinTime;
    }

    /// <summary>外观重建后（换舰型/换模型）重新定位引擎口。</summary>
    public void Refit(Transform visual)
    {
        if (jets == null) return;
        PlaceJets(visual);
    }

    static void Configure(TrailRenderer tr, Material mat, float w0, float wMid, float wEnd, Gradient gradient)
    {
        tr.material = mat;
        tr.time = MinTime;
        tr.minVertexDistance = 0.2f;
        tr.widthCurve = TrailWidthCurve(w0, wMid, wEnd);
        tr.widthMultiplier = 1f;
        // 注意：不能再写 startWidth/endWidth——它们是旧 API，赋值会用线性曲线覆盖 widthCurve
        tr.numCapVertices = 2;
        tr.numCornerVertices = 8;
        tr.alignment = LineAlignment.View;
        tr.textureMode = LineTextureMode.Stretch;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.generateLightingData = false;
        tr.colorGradient = gradient;
        tr.emitting = true;
    }

    void Update()
    {
        if (jets == null) return;

        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        Vector3 p = transform.position;
        float dist = (p - lastPos).magnitude;

        // 停靠吸附/浮动原点重定位是瞬移，不能当成高速，否则会拉出一条横贯星空的线
        if (dist > TeleportDistance)
        {
            Clear();
            lastPos = p;
            trailTime = MinTime;
            return;
        }

        lastPos = p;
        if (!autoSpeed) return;

        float norm = Mathf.Clamp01((dist / dt) / FullSpeed);
        Drive(norm, dt);
    }

    /// <summary>按 0~1 的速度归一值驱动尾迹长度与粗细（僚机由外部调用）。</summary>
    public void Drive(float norm, float dt)
    {
        if (jets == null) return;

        float targetTime = Mathf.Lerp(MinTime, MaxTime, norm);
        trailTime = Mathf.MoveTowards(trailTime, targetTime, dt * 1.1f);

        float halo = haloWidth * Mathf.Lerp(0.85f, 1.20f, norm);
        float core = coreWidth * Mathf.Lerp(0.90f, 1.10f, norm);

        foreach (var j in jets)
        {
            if (j == null || j.halo == null) continue;

            if (Mathf.Abs(j.halo.time - trailTime) > 0.02f) j.halo.time = trailTime;
            float coreTime = trailTime * 0.85f;
            if (Mathf.Abs(j.core.time - coreTime) > 0.02f) j.core.time = coreTime;

            if (Mathf.Abs(j.halo.widthMultiplier - halo) > 0.03f)
                j.halo.widthMultiplier = Mathf.MoveTowards(j.halo.widthMultiplier, halo, dt * 2.2f);
            if (Mathf.Abs(j.core.widthMultiplier - core) > 0.03f)
                j.core.widthMultiplier = Mathf.MoveTowards(j.core.widthMultiplier, core, dt * 2.2f);
        }
    }

    public void SetEmitting(bool on)
    {
        if (jets == null) return;
        foreach (var j in jets)
        {
            if (j == null) continue;
            if (j.halo != null) j.halo.emitting = on;
            if (j.core != null) j.core.emitting = on;
        }
    }

    public void Clear()
    {
        if (jets == null) return;
        foreach (var j in jets)
        {
            if (j == null) continue;
            if (j.halo != null) j.halo.Clear();
            if (j.core != null) j.core.Clear();
        }
    }

    static AnimationCurve TrailWidthCurve(float w0, float wMid, float wEnd)
    {
        return new AnimationCurve(
            new Keyframe(0f, w0),
            new Keyframe(0.18f, wMid),
            new Keyframe(0.62f, wEnd),
            new Keyframe(1f, 0f));
    }

    static Material TrailMaterial(Color color, float intensity)
    {
        var baseMat = Resources.Load<Material>("P2Glow/Plume");
        if (baseMat != null && baseMat.shader != null)
        {
            var mat = new Material(baseMat.shader);
            mat.mainTexture = null;
            mat.SetColor("_Color", color);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Halo", 0f);
            mat.SetFloat("_RadialPow", 2.2f);
            mat.SetFloat("_TailPow", 1.9f);
            return mat;
        }

        var fallback = Shader.Find("Unlit/Transparent");
        return fallback != null ? new Material(fallback) : null;
    }

    static Gradient TrailGradient(Color start, Color mid, Color end)
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(start, 0f),
                new GradientColorKey(mid, 0.55f),
                new GradientColorKey(end, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.40f, 0f),
                new GradientAlphaKey(0.13f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }
}
