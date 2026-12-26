using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 在 Unity 里直接渲染 P2 蜂群预制体（不依赖 Play 模式），用来核对材质/贴图在引擎内的实际表现。
/// 用法：Unity.exe -batchmode -projectPath <工程> -executeMethod P2SwarmPreview.Render -logFile <日志>
/// </summary>
public static class P2SwarmPreview
{
    const string PrefabPath = "Assets/Art/Ships/_p2_probe/PF_P2_Swarm.prefab";
    const string OutPath = "Reports/p2_swarm_ingame.png";

    public static void Render()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[Preview] 预制体缺失 " + PrefabPath);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        var inst = Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;

        var bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool inited = false;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (!inited) { bounds = r.bounds; inited = true; }
            else bounds.Encapsulate(r.bounds);
        }
        Debug.Log(string.Format("[Preview] 包围盒 size={0:F2},{1:F2},{2:F2}", bounds.size.x, bounds.size.y, bounds.size.z));

        var keyGo = new GameObject("Key");
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.7f;
        key.color = new Color(1f, 0.97f, 0.92f);

        var fillGo = new GameObject("Fill");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.6f;
        fill.color = new Color(0.72f, 0.80f, 0.95f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.37f, 0.42f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.18f, 0.21f);
        cam.fieldOfView = 40f;

        Vector3 center = bounds.center;
        float radius = bounds.extents.magnitude;
        Vector3 dir = new Vector3(0.55f, -0.68f, 0.48f).normalized;
        Vector3 camPos = center + dir * radius * 2.3f;
        camGo.transform.position = camPos;
        camGo.transform.LookAt(center);

        // 主光顺着相机方向打，避免只看到轮廓光
        Vector3 viewDir = (center - camPos).normalized;
        keyGo.transform.rotation = Quaternion.LookRotation(viewDir + new Vector3(0.35f, 0.25f, 0f));
        fillGo.transform.rotation = Quaternion.LookRotation(viewDir + new Vector3(-0.6f, 0.1f, -0.2f));

        var rt = new RenderTexture(960, 960, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(960, 960, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 960, 960), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        Directory.CreateDirectory("Reports");
        File.WriteAllBytes(OutPath, tex.EncodeToPNG());
        Debug.Log("[Preview] 已写出 " + OutPath);

        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
