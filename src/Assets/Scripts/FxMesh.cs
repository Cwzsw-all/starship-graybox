using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 特效用的程序化网格：球（爆炸光球 / 护盾球壳）与四边形（火花亮片）。
/// 刻意不用 GameObject.CreatePrimitive —— 小游戏包里 SphereCollider / BoxCollider
/// 被引擎剥离时会报 "Can't add component because class 'SphereCollider' doesn't exist!"，
/// CreatePrimitive 因此可能返回空对象，连带把护盾和爆炸整条链路打断。
/// 这里自己出顶点，零 Collider 依赖，也省掉一次 Destroy(probe)。
/// </summary>
public static class FxMesh
{
    static Mesh sphere;
    static Mesh quad;
    static Mesh box;

    /// <summary>低面数 UV 球（16 经 × 10 纬，约 320 面），够做光球和护盾壳。</summary>
    public static Mesh Sphere()
    {
        if (sphere != null) return sphere;

        const int segments = 16;
        const int rings = 10;

        var vertices = new List<Vector3>((rings + 1) * (segments + 1));
        var uvs = new List<Vector2>(vertices.Capacity);
        var triangles = new List<int>(rings * segments * 6);

        for (int y = 0; y <= rings; y++)
        {
            float v = (float)y / rings;
            float phi = v * Mathf.PI;
            float sinPhi = Mathf.Sin(phi);
            float cosPhi = Mathf.Cos(phi);

            for (int x = 0; x <= segments; x++)
            {
                float u = (float)x / segments;
                float theta = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta)));
                uvs.Add(new Vector2(u, 1f - v));
            }
        }

        for (int y = 0; y < rings; y++)
        {
            for (int x = 0; x < segments; x++)
            {
                int a = y * (segments + 1) + x;
                int b = a + segments + 1;

                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(a + 1);

                triangles.Add(a + 1);
                triangles.Add(b);
                triangles.Add(b + 1);
            }
        }

        var mesh = new Mesh();
        mesh.name = "FxSphere";
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.MarkDynamic();

        sphere = mesh;
        return sphere;
    }

    /// <summary>朝向 +Z 的四边形，用作火花亮片。</summary>
    public static Mesh Quad()
    {
        if (quad != null) return quad;

        var mesh = new Mesh();
        mesh.name = "FxQuad";
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.normals = new[]
        {
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();

        quad = mesh;
        return quad;
    }

    /// <summary>单位立方体，用作崩解残片（有体积感，转起来能读出翻滚）。</summary>
    public static Mesh Box()
    {
        if (box != null) return box;

        var mesh = new Mesh();
        mesh.name = "FxBox";
        // 24 顶点（每面独立 4 个）—— 尾焰着色器靠 UV 做径向衰减，八个顶点共享 UV 会退化成全黑
        var verts = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        Vector3[] faceVerts =
        {
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
            new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f)
        };
        Vector2[] faceUvs =
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
        };
        var tris = new int[36];
        for (int f = 0; f < 6; f++)
        {
            int b = f * 4;
            verts.Add(faceVerts[b]);
            verts.Add(faceVerts[b + 1]);
            verts.Add(faceVerts[b + 2]);
            verts.Add(faceVerts[b + 3]);
            uvs.Add(faceUvs[0]);
            uvs.Add(faceUvs[1]);
            uvs.Add(faceUvs[2]);
            uvs.Add(faceUvs[3]);

            tris[f * 6 + 0] = b;
            tris[f * 6 + 1] = b + 1;
            tris[f * 6 + 2] = b + 2;
            tris[f * 6 + 3] = b;
            tris[f * 6 + 4] = b + 2;
            tris[f * 6 + 5] = b + 3;
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        box = mesh;
        return box;
    }

    /// <summary>建一个只有网格与材质槽的渲染对象，不带任何 Collider。</summary>
    public static GameObject Create(string name, Mesh mesh)
    {
        var go = new GameObject(name);

        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return go;
    }

    // ---------- 与 Unity 内置 Primitive 同尺寸的网格 ----------
    // 尺寸口径必须和 CreatePrimitive 一致，否则换掉之后靠 localScale 摆好的模型会整体变形：
    // Cube 是 1×1×1，Sphere / Capsule / Cylinder 的 Unity 版本都是直径 1、圆柱面高 2（胶囊总高 2）。

    static Mesh sphereUnit;
    static Mesh sphereDome;
    static Mesh cylinder;
    static Mesh capsule;

    /// <summary>直径 1 的 UV 球，替代 PrimitiveType.Sphere。</summary>
    public static Mesh SphereUnit()
    {
        if (sphereUnit != null) return sphereUnit;

        var profile = new List<Vector2>();
        const int rings = 12;
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.PI * i / rings;
            profile.Add(new Vector2(Mathf.Sin(phi) * 0.5f, -Mathf.Cos(phi) * 0.5f));
        }
        sphereUnit = Revolve("FxSphereUnit", profile, 20);
        return sphereUnit;
    }

    /// <summary>直径 1 的高细分球，专门给天空穹顶这类包住相机的大球用（低面数会看出棱）。</summary>
    public static Mesh SphereDome()
    {
        if (sphereDome != null) return sphereDome;

        var profile = new List<Vector2>();
        const int rings = 32;
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.PI * i / rings;
            profile.Add(new Vector2(Mathf.Sin(phi) * 0.5f, -Mathf.Cos(phi) * 0.5f));
        }
        sphereDome = Revolve("FxSphereDome", profile, 48);
        return sphereDome;
    }

    /// <summary>直径 1、高 2 的圆柱（带盖），替代 PrimitiveType.Cylinder。</summary>
    public static Mesh Cylinder()
    {
        if (cylinder != null) return cylinder;

        var profile = new List<Vector2>
        {
            new Vector2(0f, -1f),
            new Vector2(0.5f, -1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, 1f)
        };
        cylinder = Revolve("FxCylinder", profile, 24);
        return cylinder;
    }

    /// <summary>直径 1、总高 2 的胶囊（中段圆柱 + 上下半球），替代 PrimitiveType.Capsule。</summary>
    public static Mesh Capsule()
    {
        if (capsule != null) return capsule;

        var profile = new List<Vector2>();
        const int capRings = 6;
        // 下半球：从下极点绕到赤道
        for (int i = 0; i <= capRings; i++)
        {
            float phi = Mathf.PI * 0.5f * i / capRings;
            profile.Add(new Vector2(Mathf.Sin(phi) * 0.5f, -0.5f - Mathf.Cos(phi) * 0.5f));
        }
        // 上半球：从赤道绕到上极点
        for (int i = 0; i <= capRings; i++)
        {
            float phi = Mathf.PI * 0.5f * i / capRings;
            profile.Add(new Vector2(Mathf.Cos(phi) * 0.5f, 0.5f + Mathf.Sin(phi) * 0.5f));
        }
        capsule = Revolve("FxCapsule", profile, 20);
        return capsule;
    }

    /// <summary>把 PrimitiveType 映射到同尺寸的程序化网格；不认识的类型退回立方体。</summary>
    public static Mesh MeshFor(PrimitiveType type)
    {
        switch (type)
        {
            case PrimitiveType.Sphere: return SphereUnit();
            case PrimitiveType.Capsule: return Capsule();
            case PrimitiveType.Cylinder: return Cylinder();
            case PrimitiveType.Plane: return Quad();
            case PrimitiveType.Quad: return Quad();
            default: return Box();
        }
    }

    /// <summary>直接替代 CreatePrimitive：同名同尺寸的网格对象，可选加一个盒碰撞体。</summary>
    public static GameObject CreatePrimitiveLike(PrimitiveType type, string name, bool collide)
    {
        var go = Create(name, MeshFor(type));
        if (collide)
        {
            // 显式 AddComponent 才能让 BoxCollider 在托管剥离后仍然存在；
            // 站点甲板要挡子弹和舰体，靠的就是这些碰撞体。
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = Vector3.one;
        }
        return go;
    }

    /// <summary>把 (半径, 高度) 剖面绕 Y 轴旋成网格；剖面上半径为 0 的点自动收成极点。</summary>
    static Mesh Revolve(string name, List<Vector2> profile, int segments)
    {
        int rings = profile.Count;
        var vertices = new List<Vector3>((rings) * (segments + 1));
        var uvs = new List<Vector2>(vertices.Capacity);

        for (int r = 0; r < rings; r++)
        {
            float radius = profile[r].x;
            float height = profile[r].y;
            float v = (float)r / (rings - 1);

            for (int s = 0; s <= segments; s++)
            {
                float u = (float)s / segments;
                float theta = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(theta) * radius, height, Mathf.Sin(theta) * radius));
                uvs.Add(new Vector2(u, 1f - v));
            }
        }

        var triangles = new List<int>((rings - 1) * segments * 6);
        for (int r = 0; r < rings - 1; r++)
        {
            // 两个圈都收在极点时没有面
            if (profile[r].x <= 0.0001f && profile[r + 1].x <= 0.0001f) continue;

            for (int s = 0; s < segments; s++)
            {
                int a = r * (segments + 1) + s;
                int b = a + segments + 1;

                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(a + 1);

                triangles.Add(a + 1);
                triangles.Add(b);
                triangles.Add(b + 1);
            }
        }

        var mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
