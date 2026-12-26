using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 离屏渲染六颗行星特写，用于验收外观。
/// 用法：Unity.exe -batchmode -projectPath &lt;工程&gt; -executeMethod PlanetPreview.Render -logFile &lt;日志&gt;
/// 输出：Reports/planets/&lt;id&gt;.png
/// </summary>
public static class PlanetPreview
{
    const string OutDir = "Reports/planets";

    public static void Render()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.0f;
        sun.color = new Color(1f, 0.96f, 0.90f);
        sun.shadows = LightShadows.None;
        sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.60f, -0.30f, -0.74f) + new Vector3(0.14f, 0.06f, 0f));

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.045f, 0.06f);
        RenderSettings.skybox = null;

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.02f, 0.03f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 80000f;

        Directory.CreateDirectory(OutDir);

        var all = PlanetCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            var def = all[i];
            var built = PlanetSetup.Build(def, null);
            built.rig.transform.position = Vector3.zero;

            float distance = def.radius * (def.hasRing ? 5.4f : 3.5f);
            var dir = new Vector3(0.58f, 0.22f, 0.78f).normalized;
            camGo.transform.position = dir * distance + new Vector3(0f, def.radius * 0.05f, 0f);
            camGo.transform.LookAt(Vector3.zero);

            var rt = new RenderTexture(1400, 980, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1400, 980, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1400, 980), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(OutDir, def.id + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            rt.Release();

            Object.DestroyImmediate(built.rig);
            Debug.Log($"[PlanetPreview] 写出 {def.id}.png");
        }

        Debug.Log("[PlanetPreview] done");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
