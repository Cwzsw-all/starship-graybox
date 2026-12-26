using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 行星搭建器：按 PlanetCatalog 生成六颗行星（地表 + 云 + 大气 + 环 + LOD），材质与网格落盘复用。
/// 场景构建（GrayboxSceneBuilder）与离屏预览（PlanetPreview）共用这套逻辑。
/// </summary>
public static class PlanetSetup
{
    const string MatDir = "Assets/Materials/Planets";
    const string MeshDir = "Assets/Meshes/Planets";

    public class Built
    {
        public PlanetDefinition def;
        public GameObject rig;
        public PlanetVisual visual;
    }

    static Mesh[] lodMeshes;
    static Mesh ringMesh;

    public static Built[] BuildAll(Transform parent)
    {
        EnsureFolders();
        lodMeshes = EnsureLodMeshes();
        ringMesh = EnsureRingMesh();

        var list = new List<Built>();
        foreach (var def in PlanetCatalog.All)
        {
            list.Add(Build(def, parent));
        }
        return list.ToArray();
    }

    public static Built Build(PlanetDefinition def, Transform parent)
    {
        if (lodMeshes == null) { EnsureFolders(); lodMeshes = EnsureLodMeshes(); ringMesh = EnsureRingMesh(); }

        var surfaceMat = SurfaceMaterial(def);
        var cloudMat = CloudMaterial(def);
        var atmoMat = AtmosphereMaterial(def);
        var ringMat = def.hasRing ? RingMaterial(def) : null;

        var rig = new GameObject("Planet_" + def.id);
        rig.transform.position = def.position;
        if (parent != null) rig.transform.SetParent(parent, true);

        // 地表
        var body = new GameObject("Body");
        body.transform.SetParent(rig.transform, false);
        body.transform.localScale = Vector3.one * def.radius;
        var bodyFilter = body.AddComponent<MeshFilter>();
        bodyFilter.sharedMesh = lodMeshes[0];
        var bodyRenderer = body.AddComponent<MeshRenderer>();
        bodyRenderer.sharedMaterial = surfaceMat;
        bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bodyRenderer.receiveShadows = false;

        // 云层
        var cloud = new GameObject("Clouds");
        cloud.transform.SetParent(rig.transform, false);
        cloud.transform.localScale = Vector3.one * (def.radius * 1.035f);
        var cloudFilter = cloud.AddComponent<MeshFilter>();
        cloudFilter.sharedMesh = lodMeshes[1];
        var cloudRenderer = cloud.AddComponent<MeshRenderer>();
        cloudRenderer.sharedMaterial = cloudMat;
        cloudRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cloudRenderer.receiveShadows = false;

        // 大气壳
        var atmo = new GameObject("Atmosphere");
        atmo.transform.SetParent(rig.transform, false);
        atmo.transform.localScale = Vector3.one * (def.radius * 1.09f);
        var atmoFilter = atmo.AddComponent<MeshFilter>();
        atmoFilter.sharedMesh = lodMeshes[1];
        var atmoRenderer = atmo.AddComponent<MeshRenderer>();
        atmoRenderer.sharedMaterial = atmoMat;
        atmoRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        atmoRenderer.receiveShadows = false;

        // 行星环
        Transform ring = null;
        if (def.hasRing && ringMat != null)
        {
            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(rig.transform, false);
            ringGo.transform.localScale = Vector3.one * (def.radius * def.ringOuter);
            ringGo.transform.localRotation = Quaternion.Euler(def.ringTilt, 0f, 0f);
            var ringFilter = ringGo.AddComponent<MeshFilter>();
            ringFilter.sharedMesh = ringMesh;
            var ringRenderer = ringGo.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = ringMat;
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            ring = ringGo.transform;
        }

        var visual = rig.AddComponent<PlanetVisual>();
        visual.planetId = def.id;
        visual.planetRadius = def.radius;
        visual.lod0 = lodMeshes[0];
        visual.lod1 = lodMeshes[1];
        visual.lod2 = lodMeshes[2];
        visual.body = body.transform;
        visual.cloud = cloud.transform;
        visual.atmosphere = atmo.transform;
        visual.ring = ring;

        var motion = rig.AddComponent<CelestialMotion>();
        motion.spinDegreesPerSecond = def.spinDegreesPerSecond;

        Debug.Log($"[PlanetSetup] 行星 {def.displayName}（{def.id}）半径 {def.radius:F0} m，环={def.hasRing}");
        return new Built { def = def, rig = rig, visual = visual };
    }

    // ---------------- 材质 ----------------

    static Material SurfaceMaterial(PlanetDefinition def)
    {
        return EnsureMaterial(def.id + "_Surface", "Starship/PlanetSurface", mat =>
        {
            mat.SetColor("_DeepColor", def.deep);
            mat.SetColor("_ShallowColor", def.shallow);
            mat.SetColor("_LandColor", def.land);
            mat.SetColor("_SandColor", def.sand);
            mat.SetColor("_IceColor", def.ice);
            mat.SetColor("_AtmosphereColor", def.atmosphere);
            mat.SetColor("_NightColor", def.night);
            mat.SetFloat("_NoiseScale", def.noiseScale);
            mat.SetFloat("_Seed", def.noiseSeed);
            mat.SetFloat("_SeaLevel", def.seaLevel);
            mat.SetFloat("_IceAmount", def.iceAmount);
            mat.SetFloat("_NightGlow", def.nightGlow);
            mat.SetFloat("_RimPower", 3.2f);

            float lavaGlow = def.kind == "lava" ? 1.0f : 0f;
            mat.SetFloat("_LavaGlow", lavaGlow);

            float bands = def.kind == "gas" ? 11f : (def.kind == "iceGiant" ? 5f : 0f);
            mat.SetFloat("_BandCount", bands);
        });
    }

    static Material CloudMaterial(PlanetDefinition def)
    {
        return EnsureMaterial(def.id + "_Cloud", "Starship/PlanetCloud", mat =>
        {
            var tint = def.cloud;
            bool gasType = def.kind == "gas" || def.kind == "iceGiant";
            // 气态行星的表面本身已有条带，云层只做轻微高光薄纱，别整盘压暗
            float tintK = gasType ? 0.92f : 0.70f;
            mat.SetColor("_CloudColor", new Color(tint.r * tintK, tint.g * tintK, tint.b * tintK, 1f));
            mat.SetFloat("_NoiseScale", gasType ? 3.4f : 4.6f);
            mat.SetFloat("_Seed", def.noiseSeed + 5f);
            mat.SetFloat("_Coverage", gasType ? 0.90f : 0.86f);
            mat.SetFloat("_Softness", 0.14f);
            mat.SetFloat("_Opacity", gasType ? 0.16f : 0.30f);
            mat.SetFloat("_BandFactor", def.kind == "gas" ? 14f : 8f);
        });
    }

    static Material AtmosphereMaterial(PlanetDefinition def)
    {
        return EnsureMaterial(def.id + "_Atmosphere", "Starship/PlanetAtmosphere", mat =>
        {
            mat.SetColor("_AtmoColor", def.atmosphere);
            mat.SetFloat("_RimPower", def.kind == "iceGiant" ? 2.6f : 3.2f);
            mat.SetFloat("_Intensity", def.kind == "lava" ? 1.05f : (def.kind == "gas" ? 0.75f : 0.9f));
            mat.SetFloat("_SunBoost", 1.2f);
        });
    }

    static Material RingMaterial(PlanetDefinition def)
    {
        return EnsureMaterial(def.id + "_Ring", "Starship/PlanetRing", mat =>
        {
            mat.SetColor("_RingColor", def.ringColor);
            mat.SetFloat("_Opacity", def.kind == "gas" ? 0.9f : 0.8f);
            mat.SetFloat("_BandFreq", def.kind == "gas" ? 58f : 42f);
            mat.SetFloat("_Seed", def.noiseSeed);
            mat.SetFloat("_SoftEdge", 0.10f);
        });
    }

    static Material EnsureMaterial(string name, string shaderName, Action<Material> setup)
    {
        string path = MatDir + "/" + name + ".mat";
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("[PlanetSetup] 找不到 shader " + shaderName);
            return null;
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        setup(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------- 网格 ----------------

    static Mesh[] EnsureLodMeshes()
    {
        var meshes = new[]
        {
            EnsureSphere("SM_Planet_L0", 96, 48),
            EnsureSphere("SM_Planet_L1", 48, 24),
            EnsureSphere("SM_Planet_L2", 24, 12)
        };
        return meshes;
    }

    static Mesh EnsureSphere(string name, int lonSegments, int latSegments)
    {
        string path = MeshDir + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var mesh = BuildSphere(lonSegments, latSegments);
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
        Debug.Log($"[PlanetSetup] 生成球网格 {name}（{lonSegments}×{latSegments}）");
        return mesh;
    }

    /// <summary>半径 1 的 UV 球：法线等于位置，便于 shader 用物体空间方向做噪声。</summary>
    public static Mesh BuildSphere(int lonSegments, int latSegments)
    {
        var verts = new List<Vector3>(lonSegments * latSegments + 2);
        var normals = new List<Vector3>(lonSegments * latSegments + 2);
        var uvs = new List<Vector2>(lonSegments * latSegments + 2);
        var tris = new List<int>();

        for (int y = 0; y <= latSegments; y++)
        {
            float v = (float)y / latSegments;
            float theta = v * Mathf.PI;
            for (int x = 0; x <= lonSegments; x++)
            {
                float u = (float)x / lonSegments;
                float phi = u * Mathf.PI * 2f;
                var pos = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                verts.Add(pos);
                normals.Add(pos.normalized);
                uvs.Add(new Vector2(u, 1f - v));
            }
        }

        for (int y = 0; y < latSegments; y++)
        {
            for (int x = 0; x < lonSegments; x++)
            {
                int a = y * (lonSegments + 1) + x;
                int b = a + lonSegments + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh EnsureRingMesh()
    {
        string path = MeshDir + "/SM_PlanetRing.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var mesh = BuildRing(128, 6, 0.70f, 1.0f);
        mesh.name = "SM_PlanetRing";
        AssetDatabase.CreateAsset(mesh, path);
        Debug.Log("[PlanetSetup] 生成行星环网格");
        return mesh;
    }

    /// <summary>环形网格：UV.x 是径向 0→1，UV.y 是角向，shader 用 uv.x 做条带。</summary>
    public static Mesh BuildRing(int angularSegments, int radialSegments, float inner, float outer)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int r = 0; r <= radialSegments; r++)
        {
            float rt = (float)r / radialSegments;
            float radius = Mathf.Lerp(inner, outer, rt);
            for (int a = 0; a <= angularSegments; a++)
            {
                float at = (float)a / angularSegments;
                float ang = at * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius));
                uvs.Add(new Vector2(rt, at));
            }
        }

        int stride = angularSegments + 1;
        for (int r = 0; r < radialSegments; r++)
        {
            for (int a = 0; a < angularSegments; a++)
            {
                int i0 = r * stride + a;
                int i1 = i0 + 1;
                int i2 = i0 + stride;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void EnsureFolders()
    {
        EnsureFolder("Assets/Materials");
        EnsureFolder(MatDir);
        EnsureFolder("Assets/Meshes");
        EnsureFolder(MeshDir);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
