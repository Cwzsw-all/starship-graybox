using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P3 晨星接入：存在 Temp/p3_spearhead_setup.txt 时自动执行一次——
/// 设贴图导入参数、建材质（Albedo+AO+Emission）、把 PF_Ship_spearhead 的 LOD 网格换成混元模型。
/// 结果写到 Temp/p3_spearhead_setup.log。
/// </summary>
[InitializeOnLoad]
public static class P3SpearheadSetup
{
    const string Dir = "Assets/Art/Ships/_p3_spearhead";
    const string PrefabPath = "Assets/Art/Ships/PF_Ship_spearhead.prefab";
    const string MatPath = "Assets/Materials/M_P3_Spearhead.mat";
    const string FlagPath = "Temp/p3_spearhead_setup.txt";
    const string LogPath = "Temp/p3_spearhead_setup.log";

    static StreamWriter writer;

    static P3SpearheadSetup() { EditorApplication.delayCall += TryRun; }

    static void TryRun()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        try { Run(); }
        catch (Exception e) { Log("FAILED " + e); if (writer != null) writer.Close(); writer = null; }
    }

    static void Log(string msg)
    {
        if (writer == null) writer = new StreamWriter(LogPath, false);
        writer.WriteLine(msg);
        writer.Flush();
        Debug.Log("[P3Spearhead] " + msg);
    }

    public static void Run()
    {
        if (File.Exists(LogPath)) File.Delete(LogPath);
        Log("start");
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

        ConfigureTex(Dir + "/T_P3_Spearhead_Albedo.png", false, true);
        ConfigureTex(Dir + "/T_P3_Spearhead_AO.png", false, false);
        ConfigureTex(Dir + "/T_P3_Spearhead_Emission.png", false, true);

        var mat = CreateMaterial();
        PatchPrefab(mat);

        Log("done");
        writer.Close(); writer = null;
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void ConfigureTex(string path, bool normal, bool srgb)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Log("贴图未导入：" + path); return; }
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = srgb;
        imp.maxTextureSize = 2048;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
        Log("贴图设置 " + path);
    }

    static Material CreateMaterial()
    {
        var mat = new Material(Shader.Find("Standard")) { name = "M_P3_Spearhead" };
        mat.SetColor("_Color", new Color(0.82f, 0.84f, 0.86f));
        mat.SetFloat("_Metallic", 0.28f);
        mat.SetFloat("_Glossiness", 0.34f);
        mat.SetFloat("_OcclusionStrength", 0.8f);

        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_P3_Spearhead_Albedo.png");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_P3_Spearhead_AO.png");
        var em = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_P3_Spearhead_Emission.png");

        if (alb != null) mat.SetTexture("_MainTex", alb);
        if (ao != null) mat.SetTexture("_OcclusionMap", ao);
        if (em != null)
        {
            mat.SetTexture("_EmissionMap", em);
            mat.SetColor("_EmissionColor", new Color(1.00f, 0.60f, 0.24f) * 1.9f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        AssetDatabase.DeleteAsset(MatPath);
        AssetDatabase.CreateAsset(mat, MatPath);
        AssetDatabase.SaveAssets();
        Log("材质 " + MatPath + " albedo=" + (alb != null) + " ao=" + (ao != null) + " em=" + (em != null));
        return AssetDatabase.LoadAssetAtPath<Material>(MatPath);
    }

    static void PatchPrefab(Material mat)
    {
        var fbx = Dir + "/SM_P3_Spearhead.fbx";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (src == null) throw new Exception("模型未导入：" + fbx);
        var mesh = src.GetComponentInChildren<MeshFilter>().sharedMesh;
        if (mesh == null) throw new Exception("网格为空：" + fbx);
        Log(string.Format("新网格 {0} 三角 {1} 顶点 {2} 子网格 {3} 包围盒 {4}",
            mesh.name, mesh.triangles.Length / 3, mesh.vertexCount, mesh.subMeshCount, mesh.bounds.size));

        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        int replaced = 0, sockets = 0;
        foreach (var mf in contents.GetComponentsInChildren<MeshFilter>(true))
        {
            mf.sharedMesh = mesh;
            // 混元网格已按 X 居中、Z 落地导出，旧预制体自带的位置偏移必须归零
            mf.transform.localPosition = Vector3.zero;
            mf.transform.localScale = Vector3.one;
            // 混元网格导入后 X/Y/Z 与 Unity 同向：长度在 Y 轴、高度在 Z 轴，
            // 需要一次刚体旋转把 +Y(舰首) 转到 +Z(Unity 前方)、+Z(上) 转到 +Y。
            mf.transform.localRotation = Quaternion.AngleAxis(180f, new Vector3(0f, 1f, 1f).normalized);
            replaced++;
        }
        foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = new Material[] { mat, mat };
        }
        Log("层级：");
        foreach (var t in contents.GetComponentsInChildren<Transform>(true))
        {
            Log(string.Format("  {0} lp={1} ls={2} lr={3}", t.name, t.localPosition, t.localScale, t.localEulerAngles));
            if (t.name.StartsWith("SOCK_")) sockets++;
        }
        var root = contents.transform;
        var b = mesh.bounds;
        var sizeWorld = root.TransformVector(new Vector3(b.size.x, b.size.z, b.size.y));
        Log("校正后包围盒(根空间) " + sizeWorld);

        // 按新模型包围盒重摆挂点（引擎在尾部、武器在舰首）
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var mf in contents.GetComponentsInChildren<MeshFilter>(true))
        {
            var t = mf.transform;
            var bb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? bb.min.x : bb.max.x,
                    (i & 2) == 0 ? bb.min.y : bb.max.y,
                    (i & 4) == 0 ? bb.min.z : bb.max.z);
                var world = t.TransformPoint(corner) + (root.position - root.position);
                min = Vector3.Min(min, world);
                max = Vector3.Max(max, world);
            }
        }
        float w = max.x - min.x, h = max.y - min.y, l = max.z - min.z;
        Log(string.Format("模型根空间范围 min={0} max={1}", min, max));

        Vector3 engineL = new Vector3(min.x + w * 0.30f, min.y + h * 0.45f, min.z + l * 0.02f);
        Vector3 engineR = new Vector3(max.x - w * 0.30f, min.y + h * 0.45f, min.z + l * 0.02f);
        Vector3 weaponL = new Vector3(min.x + w * 0.22f, min.y + h * 0.55f, max.z - l * 0.05f);
        Vector3 weaponR = new Vector3(max.x - w * 0.22f, min.y + h * 0.55f, max.z - l * 0.05f);
        foreach (var t in contents.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "SOCK_Engine_01") t.localPosition = engineL;
            else if (t.name == "SOCK_Engine_02") t.localPosition = engineR;
            else if (t.name == "SOCK_Weapon_01") t.localPosition = weaponL;
            else if (t.name == "SOCK_Weapon_02") t.localPosition = weaponR;
        }
        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
        AssetDatabase.SaveAssets();
        Log("预制体网格已替换 " + replaced + " 处，挂点 " + sockets + " 个");
    }
}



