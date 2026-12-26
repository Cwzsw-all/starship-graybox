using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P2 蜂群接入：存在 Temp/p2_swarm_setup.txt 时自动执行一次——
/// 设贴图导入参数、建材质、生成预制体、把舰船目录里的 swarm 指向新预制体（先备份目录）。
/// 结果写到 Temp/p2_swarm_setup.log。
/// </summary>
[InitializeOnLoad]
public static class P2SwarmSetup
{
    const string ProbeDir = "Assets/Art/Ships/_p2_probe";
    const string FlagPath = "Temp/p2_swarm_setup.txt";
    const string LogPath = "Temp/p2_swarm_setup.log";
    const string CatalogPath = "Assets/Resources/ShipModelCatalog.asset";
    const string MatPath = "Assets/Materials/M_P2_Swarm.mat";
    const string PrefabPath = ProbeDir + "/PF_P2_Swarm.prefab";

    static P2SwarmSetup()
    {
        EditorApplication.delayCall += TryRun;
    }

    static void TryRun()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        try { Run(); }
        catch (Exception e) { Log("FAILED " + e); }
    }

    static StreamWriter writer;

    static void Log(string msg)
    {
        if (writer == null)
            writer = new StreamWriter(LogPath, false);
        writer.WriteLine(msg);
        writer.Flush();
        Debug.Log("[P2Swarm] " + msg);
    }

    public static void Run()
    {
        if (File.Exists(LogPath)) File.Delete(LogPath);
        Log("start");

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

        ConfigureTexture(ProbeDir + "/T_P2_Swarm_Split_Normal.png", true);
        ConfigureTexture(ProbeDir + "/T_P2_Swarm_Albedo.png", false);
        ConfigureTexture(ProbeDir + "/T_P2_Swarm_AO.png", false, false);

        var mat = CreateMaterial();
        var prefab = BuildPrefab(mat);
        PatchCatalog(prefab);

        Log("done");
        writer.Close();
        writer = null;
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void ConfigureTexture(string path, bool normal, bool srgb = true)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Log("贴图未导入：" + path); return; }
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = srgb;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        Log("贴图设置 " + path);
    }

    static Material CreateMaterial()
    {
        var shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = "M_P2_Swarm" };
        mat.SetColor("_Color", new Color(0.30f, 0.32f, 0.35f, 1f));
        mat.SetFloat("_Metallic", 0.25f);
        mat.SetFloat("_Glossiness", 0.45f);
        mat.SetFloat("_BumpScale", 0.85f);
        mat.SetFloat("_OcclusionStrength", 0.6f);

        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeDir + "/T_P2_Swarm_Albedo.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeDir + "/T_P2_Swarm_Split_Normal.png");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeDir + "/T_P2_Swarm_AO.png");

        if (albedo != null) mat.SetTexture("_MainTex", albedo);
        if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
        if (ao != null) mat.SetTexture("_OcclusionMap", ao);

        AssetDatabase.DeleteAsset(MatPath);
        AssetDatabase.CreateAsset(mat, MatPath);
        AssetDatabase.SaveAssets();
        Log("材质 " + MatPath + " | 贴图 albedo=" + (albedo != null) + " normal=" + (normal != null) + " ao=" + (ao != null));
        return AssetDatabase.LoadAssetAtPath<Material>(MatPath);
    }

    static GameObject BuildPrefab(Material mat)
    {
        string fbx = ProbeDir + "/SM_P2_Swarm_Split.fbx";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (src == null) throw new Exception("模型未导入：" + fbx);

        var inst = UnityEngine.Object.Instantiate(src);
        inst.name = "PF_P2_Swarm";

        int tris = 0, slots = 0, sockets = 0;
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                tris += mf.sharedMesh.GetTriangles(i).Length / 3;
        }
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var list = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < list.Length; i++) list[i] = mat;
            r.sharedMaterials = list;
            slots += list.Length;
        }
        foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("SOCK_")) sockets++;

        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
        UnityEngine.Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();

        Log(string.Format("预制体 {0} | 三角 {1} | 材质槽 {2} | 挂点 {3}", PrefabPath, tris, slots, sockets));
        return prefab;
    }

    static void PatchCatalog(GameObject prefab)
    {
        // 先备份，便于回滚
        string backup = "Reports/ShipModelCatalog_backup.asset";
        if (File.Exists(CatalogPath) && !File.Exists(backup))
        {
            File.Copy(CatalogPath, backup, true);
            Log("目录已备份到 " + backup);
        }

        var cat = AssetDatabase.LoadAssetAtPath<ShipModelCatalog>(CatalogPath);
        if (cat == null) throw new Exception("目录资产缺失：" + CatalogPath);

        bool patched = false;
        foreach (var e in cat.ships)
        {
            if (e.id == "swarm") { e.prefab = prefab; patched = true; }
        }
        if (!patched) cat.ships.Add(new ShipModelEntry { id = "swarm", prefab = prefab });

        EditorUtility.SetDirty(cat);
        AssetDatabase.SaveAssets();
        Log("目录 swarm → " + prefab.name);
    }
}
