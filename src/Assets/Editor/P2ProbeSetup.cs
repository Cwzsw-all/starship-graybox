using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P2 探针资产的工程接入：把法线贴图设成 NormalMap、按灰盒口径建 Standard 材质，
/// 并打印网格/挂点/贴图的实际导入结果，用来证明"服务端低模 → 本地重拓扑 → 烘焙 → 挂点 → 进工程"这条链路走得通。
/// 用法：Unity.exe -batchmode -quit -projectPath <工程> -executeMethod P2ProbeSetup.Run -logFile <日志>
/// </summary>
public static class P2ProbeSetup
{
    const string ProbeDir = "Assets/Art/Ships/_p2_probe";
    const string MaterialPath = "Assets/Materials/M_P2_Turret.mat";

    [MenuItem("Starship Graybox/资产管线/P2 探针：建材质并汇报")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureTextures();
            CreateMaterial();
            Report();
        }
        catch (Exception e)
        {
            Debug.LogError("[P2Probe] FAILED " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    static void ConfigureTextures()
    {
        string[] pngs = Directory.GetFiles(ProbeDir, "*.png", SearchOption.TopDirectoryOnly);
        foreach (string path in pngs)
        {
            string assetPath = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[P2Probe] 无导入器：" + assetPath);
                continue;
            }
            importer.textureType = assetPath.Contains("_Normal")
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            importer.sRGBTexture = !assetPath.Contains("_Normal");
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            Debug.Log("[P2Probe] 贴图设置完成 " + assetPath);
        }
    }

    static void CreateMaterial()
    {
        var shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("[P2Probe] 找不到 Standard shader");
            return;
        }

        var mat = new Material(shader) { name = "M_P2_Turret" };
        mat.SetColor("_Color", new Color(0.30f, 0.32f, 0.35f, 1f));
        mat.SetFloat("_Metallic", 0.25f);
        mat.SetFloat("_Glossiness", 0.45f);

        string normalPath = ProbeDir + "/T_P2_Turret_Split_Normal.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        if (tex != null)
        {
            mat.SetTexture("_BumpMap", tex);
            mat.SetFloat("_BumpScale", 0.8f);
            mat.EnableKeyword("_NORMALMAP");
            Debug.Log("[P2Probe] 法线已接入 " + normalPath);
        }
        else
        {
            Debug.LogWarning("[P2Probe] 法线贴图缺失 " + normalPath);
        }

        string dir = Path.GetDirectoryName(MaterialPath);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        Debug.Log("[P2Probe] 材质写入 " + MaterialPath);
    }

    static void Report()
    {
        string[] models = Directory.GetFiles(ProbeDir, "*.fbx", SearchOption.TopDirectoryOnly);
        foreach (string path in models)
        {
            string assetPath = path.Replace('\\', '/');
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (go == null)
            {
                Debug.LogWarning("[P2Probe] 模型导入失败：" + assetPath);
                continue;
            }

            var meshes = go.GetComponentsInChildren<MeshFilter>(true);
            int tris = 0;
            foreach (var mf in meshes)
            {
                if (mf.sharedMesh == null) continue;
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                    tris += mf.sharedMesh.GetTriangles(i).Length / 3;
            }

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            int matSlots = 0;
            foreach (var r in renderers) matSlots += r.sharedMaterials.Length;

            var sockets = 0;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("SOCK_")) sockets++;

            string uvInfo = "-";
            foreach (var mf in meshes)
            {
                if (mf.sharedMesh == null) continue;
                uvInfo = mf.sharedMesh.uv != null && mf.sharedMesh.uv.Length > 0
                    ? (mf.sharedMesh.uv.Length + " uv")
                    : "无 uv";
                break;
            }

            Debug.Log(string.Format("[P2Probe] {0} | 三角 {1} | 渲染器 {2} 材质槽 {3} | 挂点 {4} | {5} | 尺寸 {6}",
                assetPath, tris, renderers.Length, matSlots, sockets, uvInfo,
                go.transform.childCount));
        }

        Debug.Log("[P2Probe] DONE");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
