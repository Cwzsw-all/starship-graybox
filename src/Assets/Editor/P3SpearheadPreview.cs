using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 在 Unity 里直接渲染 PF_Ship_spearhead 预制体（不走 Play 模式），核对材质/贴图/朝向。
/// 用法：Unity.exe -batchmode -projectPath <工程> -executeMethod P3SpearheadPreview.Render -logFile <日志>
/// </summary>
public static class P3SpearheadPreview
{
    const string PrefabPath = "Assets/Art/Ships/PF_Ship_spearhead.prefab";
    const string OutDir = "Reports/p3_spearhead_ingame";

    public static void Render()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("[P3Preview] 预制体缺失"); EditorApplication.Exit(1); return; }

        var inst = Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;

        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool inited = false;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (!inited) { bounds = r.bounds; inited = true; }
            else bounds.Encapsulate(r.bounds);
        }
        Debug.Log(string.Format("[P3Preview] 包围盒 center={0} size={1}", bounds.center, bounds.size));

        var keyGo = new GameObject("Key");
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 0.85f; key.color = new Color(1f, 0.97f, 0.92f);

        var fillGo = new GameObject("Fill");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.30f; fill.color = new Color(0.72f, 0.80f, 0.95f);

        var rimGo = new GameObject("Rim");
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Directional; rim.intensity = 0.35f; rim.color = new Color(0.45f, 0.85f, 1f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.14f, 0.16f, 0.19f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.055f, 0.07f, 0.09f);
        cam.fieldOfView = 40f;

        Vector3 center = bounds.center;
        float radius = bounds.extents.magnitude;
        Vector3 viewDir = (center - (center + new Vector3(0.60f, -0.30f, 0.52f).normalized * radius)).normalized;
        keyGo.transform.rotation = Quaternion.LookRotation(viewDir + new Vector3(0.35f, 0.25f, 0f));
        fillGo.transform.rotation = Quaternion.LookRotation(viewDir + new Vector3(-0.6f, 0.1f, -0.2f));
        rimGo.transform.rotation = Quaternion.LookRotation(-viewDir + new Vector3(0f, -0.5f, 0.4f));

        string[] names = { "34", "side", "top", "rear" };
        Vector3[] dirs = {
            new Vector3(0.60f, -0.30f, 0.52f).normalized,
            new Vector3(0.06f, -0.10f, 1.0f).normalized,
            new Vector3(0.02f, -1.0f, 0.18f).normalized,
            new Vector3(0.10f, -0.06f, -1.0f).normalized
        };

        Directory.CreateDirectory(OutDir);
        for (int i = 0; i < names.Length; i++)
        {
            camGo.transform.position = center + dirs[i] * radius * 2.4f;
            camGo.transform.LookAt(center);
            var rt = new RenderTexture(1200, 900, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1200, 900, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(OutDir, "p3_spearhead_" + names[i] + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            rt.Release();
            Debug.Log("[P3Preview] 写出 " + names[i]);
        }

        Debug.Log("[P3Preview] done");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}





