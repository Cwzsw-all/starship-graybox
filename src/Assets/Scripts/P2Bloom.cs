using UnityEngine;

/// <summary>
/// 轻量泛光：4 倍降采样 → 阈值提亮 → 可分离高斯 → 叠加回原图。
/// 不依赖后处理栈，Built-in 管线直接用；场景加载后自动挂到主相机。
/// 想关掉：命令行加 -nobloom。
/// </summary>
[DisallowMultipleComponent]
public class P2Bloom : MonoBehaviour
{
    [Range(0.1f, 2.0f)] public float threshold = 0.75f;
    [Range(0.0f, 1.0f)] public float softKnee = 0.5f;
    [Range(0.0f, 4.0f)] public float intensity = 1.15f;
    [Range(1, 8)] public int downscale = 4;

    Material mat;
    bool broken;

    void Awake()
    {
        var sh = Shader.Find("Hidden/P2Bloom");
        if (sh == null || !sh.isSupported)
        {
            broken = true;
            Debug.LogWarning("[P2Bloom] 着色器不可用，跳过泛光");
            return;
        }
        mat = new Material(sh);
        mat.hideFlags = HideFlags.HideAndDontSave;

        var cam = GetComponent<Camera>();
        if (cam != null) cam.allowHDR = true;
    }

    void OnDestroy()
    {
        if (mat != null) DestroyImmediate(mat);
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (broken || mat == null || src == null)
        {
            Graphics.Blit(src, dst);
            return;
        }

        int w = Mathf.Max(1, src.width / downscale);
        int h = Mathf.Max(1, src.height / downscale);
        var a = RenderTexture.GetTemporary(w, h, 0, src.format);
        var b = RenderTexture.GetTemporary(w, h, 0, src.format);
        a.filterMode = FilterMode.Bilinear;
        b.filterMode = FilterMode.Bilinear;

        mat.SetFloat("_Threshold", threshold);
        mat.SetFloat("_SoftKnee", softKnee);
        mat.SetFloat("_Intensity", intensity);

        Graphics.Blit(src, a, mat, 0);

        mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
        Graphics.Blit(a, b, mat, 1);
        mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
        Graphics.Blit(b, a, mat, 1);

        mat.SetTexture("_BloomTex", a);
        Graphics.Blit(src, dst, mat, 2);

        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAttach()
    {
        if (Application.isEditor) return;

        foreach (var arg in System.Environment.GetCommandLineArgs())
        {
            if (arg == "-nobloom") return;
        }

        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[P2Bloom] 找不到主相机，未挂载");
            return;
        }
        if (cam.GetComponent<P2Bloom>() == null) cam.gameObject.AddComponent<P2Bloom>();
        Debug.Log("[P2Bloom] 已挂到主相机 " + cam.name);
    }
}
