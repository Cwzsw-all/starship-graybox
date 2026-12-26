using UnityEngine;

/// <summary>
/// 舰体定向护盾：平时完全不显示，被命中的瞬间在受击方向撑起一小片带网格与涟漪的弧面，0.7 s 内淡出。
/// 挂在舰体根节点上（不能挂 Visual 下，隐藏灰盒时会被一起关掉），球壳半径按舰体包围盒自动贴合。
/// </summary>
[DisallowMultipleComponent]
public class ShieldArc : MonoBehaviour
{
    /// <summary>一次受击显现的总时长（秒）。</summary>
    public const float Life = 0.70f;

    MeshRenderer shell;
    Transform shellT;
    Material mat;
    float age = Life + 1f;
    float strength = 1f;

    Shader cachedShader;

    /// <summary>
    /// 在舰体根节点上准备一个护盾球壳（幂等）：主舰、每架僚机各一份，半径按 visual 包围盒重算。
    /// </summary>
    public static ShieldArc Ensure(Transform root, Transform visual)
    {
        if (root == null) return null;

        var arc = root.GetComponent<ShieldArc>();
        if (arc == null) arc = root.gameObject.AddComponent<ShieldArc>();

        arc.Build();
        arc.Fit(visual);
        return arc;
    }

    void Build()
    {
        if (shell != null) return;

        if (cachedShader == null)
        {
            cachedShader = Resources.Load<Shader>("Shaders/ShieldArc");
            if (cachedShader == null) cachedShader = Shader.Find("Starbox/ShieldArc");
        }
        if (cachedShader == null)
        {
            Debug.LogWarning("[ShieldArc] 找不到 Starbox/ShieldArc 着色器，护盾视觉关闭");
            return;
        }

        // 用程序化球网格：内置球的 SphereCollider 会参与命中判定，而且小游戏包把
        // SphereCollider 剥离后 CreatePrimitive 直接失败（护盾就再也不显示）
        Mesh mesh = FxMesh.Sphere();

        var go = FxMesh.Create("ShieldShell", mesh);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;

        shell = go.GetComponent<MeshRenderer>();
        shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shell.receiveShadows = false;

        mat = new Material(cachedShader);
        mat.SetColor("_RippleColor", new Color(0.32f, 0.82f, 1.0f, 1f));
        mat.SetColor("_EdgeColor", new Color(0.70f, 0.95f, 1.0f, 1f));
        mat.SetFloat("_Cone", 0.55f);
        mat.SetFloat("_GridScale", 1f);
        mat.SetFloat("_Opacity", 0f);
        shell.sharedMaterial = mat;
        shell.enabled = false;

        shellT = go.transform;
    }

    /// <summary>按舰体包围盒重算球壳半径（换舰型 / 换模型后调用）。</summary>
    public void Fit(Transform visual)
    {
        if (shellT == null) return;

        float radius = 4f;
        if (visual != null)
        {
            bool has = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var rd in visual.GetComponentsInChildren<Renderer>())
            {
                if (rd == null || !rd.enabled) continue;
                if (rd is TrailRenderer) continue;
                if (!has) { b = rd.bounds; has = true; }
                else b.Encapsulate(rd.bounds);
            }
            if (has && b.size.sqrMagnitude > 0.0001f)
            {
                radius = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.5f;
            }
        }

        radius *= 1.18f;
        float parentScale = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
        shellT.localScale = Vector3.one * (radius * 2f / parentScale);
    }

    /// <summary>受击：把护盾撑到 worldPoint 方向，并按伤害强度决定亮度。</summary>
    public void Hit(Vector3 worldPoint, float amount)
    {
        if (shellT == null) return;

        Vector3 dir = worldPoint - shellT.position;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;

        // 球壳不带旋转，世界方向直接转局部即可（父级有缩放时归一化抵消）
        Vector3 local = shellT.InverseTransformDirection(dir.normalized);

        mat.SetVector("_HitDir", new Vector4(local.x, local.y, local.z, 0f));
        mat.SetFloat("_Cone", 0.55f);
        age = 0f;
        strength = Mathf.Clamp01(0.62f + amount / 50f);
        shell.enabled = true;
    }

    /// <summary>被击落 / 撤下编成时清掉正在显示的护盾，避免残影留在场上。</summary>
    public void Hide()
    {
        age = Life + 1f;
        if (shell != null) shell.enabled = false;
    }

    void Update()
    {
        if (shell == null || !shell.enabled) return;

        age += Time.deltaTime;
        if (age >= Life)
        {
            shell.enabled = false;
            mat.SetFloat("_Opacity", 0f);
            return;
        }

        float t = age / Life;
        mat.SetFloat("_Opacity", Mathf.Pow(1f - t, 0.85f) * strength);
        mat.SetFloat("_Ripple", t);
    }
}

