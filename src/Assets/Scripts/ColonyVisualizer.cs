using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 殖民地实体（M3 后半）：在已殖民行星周围生成殖民舱与轨道站。
/// 纯程序化拼件，不依赖额外模型资产：殖民舱 = 舱体 + 舱段 + 太阳翼，轨道站 = 轮式环 + 桁架 + 停靠灯。
/// 由 ColonyService 的状态驱动，等级 2 时才出现轨道站；离得远时整组隐藏。
/// </summary>
public class ColonyVisualizer : MonoBehaviour
{
    public static ColonyVisualizer Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("ColonyVisualizer");
        go.AddComponent<ColonyVisualizer>();
    }

    class Group
    {
        public string planetId;
        public Transform root;
        public Transform pod;
        public Transform station;
        public List<Transform> lights = new List<Transform>();
        public float podAngle;
        public float stationAngle;
        public float tilt;
        public float planetRadius;
        public int builtLevel;
    }

    readonly List<Group> groups = new List<Group>();
    float syncTimer;
    Camera cam;

    static Material hullMat;
    static Material panelMat;
    static Material glowMat;
    static Material lightMat;

    void Awake()
    {
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;

        syncTimer -= Time.deltaTime;
        if (syncTimer <= 0f)
        {
            syncTimer = 0.75f;
            Sync();
        }

        float dt = Time.deltaTime;
        foreach (var group in groups)
        {
            if (group.root == null) continue;

            group.podAngle += dt * 0.018f;
            group.stationAngle += dt * 0.010f;

            if (group.pod != null)
            {
                group.pod.localPosition = OrbitPoint(group.podAngle, group.planetRadius * 1.22f, group.tilt);
                group.pod.localRotation = Quaternion.Euler(0f, -group.podAngle * Mathf.Rad2Deg, 0f);
            }
            if (group.station != null)
            {
                group.station.localPosition = OrbitPoint(-group.stationAngle, group.planetRadius * 1.62f, group.tilt);
                group.station.Rotate(0f, 0f, dt * 7f, Space.Self);
            }

            // 呼吸灯：殖民地有活动信号
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 2.2f + group.podAngle * 12f);
            foreach (var light in group.lights)
            {
                if (light != null) light.localScale = Vector3.one * (0.55f + pulse * 0.5f);
            }

            if (cam != null)
            {
                float distance = Vector3.Distance(cam.transform.position, group.root.position);
                bool visible = distance <= group.planetRadius * 12f;
                if (group.root.gameObject.activeSelf != visible) group.root.gameObject.SetActive(visible);
            }
        }
    }

    static Vector3 OrbitPoint(float angle, float distance, float tilt)
    {
        Vector3 flat = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
        return Quaternion.Euler(tilt, 0f, 0f) * flat;
    }

    void Sync()
    {
        ColonyService.EnsureLoaded();

        foreach (var def in PlanetCatalog.All)
        {
            var record = ColonyService.Get(def.id);
            if (record == null) continue;

            var group = FindGroup(def.id);
            if (group == null)
            {
                group = BuildGroup(def, record.level);
                if (group == null) continue;
                groups.Add(group);
            }
            else if (record.level != group.builtLevel)
            {
                Rebuild(group, def, record.level);
            }
        }
    }

    Group FindGroup(string planetId)
    {
        foreach (var group in groups)
        {
            if (group != null && group.planetId == planetId) return group;
        }
        return null;
    }

    Group BuildGroup(PlanetDefinition def, int level)
    {
        PlanetVisual planet = null;
        foreach (var visual in Resources.FindObjectsOfTypeAll<PlanetVisual>())
        {
            if (visual != null && visual.gameObject.scene.IsValid() && visual.planetId == def.id)
            {
                planet = visual;
                break;
            }
        }
        if (planet == null)
        {
            Debug.LogWarning($"[ColonyVisualizer] 找不到行星节点 {def.id}");
            return null;
        }

        EnsureMaterials();

        var group = new Group
        {
            planetId = def.id,
            planetRadius = planet.Radius,
            tilt = (def.hasRing ? def.ringTilt : 14f) + 6f,
            podAngle = def.noiseSeed * 0.7f
        };

        var rootGo = new GameObject("ColonyRig_" + def.id);
        group.root = rootGo.transform;
        group.root.SetParent(planet.transform, false);
        group.root.localPosition = Vector3.zero;

        float podScale = planet.Radius * 0.040f;
        group.pod = BuildPod(group.root, def, podScale, group.lights);
        group.pod.localPosition = OrbitPoint(group.podAngle, planet.Radius * 1.24f, group.tilt);

        if (level >= ColonyService.MaxLevel)
        {
            float stationScale = planet.Radius * 0.065f;
            group.station = BuildStation(group.root, def, stationScale, group.lights);
        }

        group.builtLevel = level;
        Debug.Log($"[ColonyVisualizer] 生成殖民地实体 {def.displayName} Lv{level}（舱 {podScale:F0} m 尺度）");
        return group;
    }

    void Rebuild(Group group, PlanetDefinition def, int level)
    {
        group.lights.Clear();
        if (group.pod != null) Destroy(group.pod.gameObject);
        if (group.station != null) Destroy(group.station.gameObject);

        group.planetRadius = group.planetRadius > 1f ? group.planetRadius : def.radius;
        group.pod = BuildPod(group.root, def, group.planetRadius * 0.040f, group.lights);
        if (level >= ColonyService.MaxLevel)
        {
            group.station = BuildStation(group.root, def, group.planetRadius * 0.065f, group.lights);
        }
        group.builtLevel = level;
        Debug.Log($"[ColonyVisualizer] {def.displayName} 殖民地重建为 Lv{level}");
    }

    // ---------------- 程序化模型 ----------------

    static Transform BuildPod(Transform parent, PlanetDefinition def, float scale, List<Transform> lights)
    {
        var root = new GameObject("ColonyPod").transform;
        root.SetParent(parent, false);
        root.localScale = Vector3.one * scale;

        Color accent = PlanetCatalog.KindColor(def.kind);

        Prim(PrimitiveType.Capsule, root, new Vector3(0f, 0f, 0f), new Vector3(1.7f, 2.2f, 1.7f),
            Quaternion.Euler(90f, 0f, 0f), hullMat, "PodBody");
        Prim(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0f), new Vector3(3.2f, 0.35f, 2.6f),
            Quaternion.identity, panelMat, "PodBelt");
        Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 0.7f, 1.1f),
            Quaternion.identity, hullMat, "PodDome");

        // 两侧生活舱
        Prim(PrimitiveType.Cube, root, new Vector3(1.55f, -0.15f, 0f), new Vector3(1.1f, 0.9f, 1.5f),
            Quaternion.identity, hullMat, "PodModuleL");
        Prim(PrimitiveType.Cube, root, new Vector3(-1.55f, -0.15f, 0f), new Vector3(1.1f, 0.9f, 1.5f),
            Quaternion.identity, hullMat, "PodModuleR");

        // 太阳翼
        Prim(PrimitiveType.Cube, root, new Vector3(3.6f, 0.1f, 0f), new Vector3(3.4f, 0.08f, 1.4f),
            Quaternion.identity, panelMat, "PodWingL");
        Prim(PrimitiveType.Cube, root, new Vector3(-3.6f, 0.1f, 0f), new Vector3(3.4f, 0.08f, 1.4f),
            Quaternion.identity, panelMat, "PodWingR");

        // 支撑腿
        for (int i = 0; i < 4; i++)
        {
            float a = 45f + i * 90f;
            Prim(PrimitiveType.Cube, root, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.1f, -1.7f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.1f),
                new Vector3(0.12f, 1.9f, 0.12f), Quaternion.Euler(18f * Mathf.Cos(a * Mathf.Deg2Rad), 0f, 18f * Mathf.Sin(a * Mathf.Deg2Rad)), hullMat, "PodLeg");
        }

        // 天线
        Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 2.7f, 0f), new Vector3(0.1f, 1.6f, 0.1f),
            Quaternion.identity, hullMat, "PodAntenna");

        // 舷窗灯带：小颗自发光方块，远看是舱体的窗光
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            Prim(PrimitiveType.Cube, root, new Vector3(Mathf.Cos(a) * 1.05f, 0.55f, Mathf.Sin(a) * 1.05f),
                new Vector3(0.34f, 0.16f, 0.34f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), lightMat, "PodWindow");
        }

        // 信号灯：黄绿 + 主题色
        lights.Add(Prim( PrimitiveType.Sphere, root, new Vector3(0f, 2.2f, 0f), Vector3.one * 0.45f,
            Quaternion.identity, lightMat, "PodBeacon1").transform);
        lights.Add(Prim(PrimitiveType.Sphere, root, new Vector3(2.0f, 0.5f, 0f), Vector3.one * 0.3f,
            Quaternion.identity, lightMat, "PodBeacon2").transform);

        // 主题色灯带
        PrimGlowRing(root, 1.35f, accent, 1.2f);

        return root;
    }

    static Transform BuildStation(Transform parent, PlanetDefinition def, float scale, List<Transform> lights)
    {
        var root = new GameObject("OrbitalStation").transform;
        root.SetParent(parent, false);
        root.localScale = Vector3.one * scale;

        Color accent = PlanetCatalog.KindColor(def.kind);

        // 中心枢纽
        Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(2.4f, 1.2f, 2.4f),
            Quaternion.Euler(90f, 0f, 0f), hullMat, "StationHub");
        Prim(PrimitiveType.Sphere, root, Vector3.zero, new Vector3(2.0f, 2.0f, 2.0f),
            Quaternion.identity, hullMat, "StationCore");

        // 轮式环（XY 平面），形成侧看很清楚的轮状轮廓
        int segments = 26;
        float ringRadius = 5.4f;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 p = new Vector3(Mathf.Cos(a) * ringRadius, Mathf.Sin(a) * ringRadius, 0f);
            Prim(PrimitiveType.Cube, root, p, new Vector3(0.55f, 1.05f, 0.9f),
                Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg), hullMat, "StationRingSegment");
        }

        // 辐条
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
            Vector3 mid = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (ringRadius * 0.5f);
            Prim(PrimitiveType.Cube, root, mid, new Vector3(ringRadius, 0.28f, 0.32f),
                Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg), hullMat, "StationSpoke");
        }

        // 对接口 / 停靠臂
        Prim(PrimitiveType.Cylinder, root, new Vector3(0f, -ringRadius - 0.8f, 0f), new Vector3(1.4f, 1.4f, 1.4f),
            Quaternion.identity, hullMat, "StationDock");
        Prim(PrimitiveType.Cube, root, new Vector3(0f, -ringRadius - 2.2f, 0f), new Vector3(3.0f, 1.6f, 2.0f),
            Quaternion.identity, panelMat, "StationDockBay");

        // 顶部太阳翼
        Prim(PrimitiveType.Cube, root, new Vector3(0f, 8.6f, 0f), new Vector3(9.5f, 0.12f, 3.2f),
            Quaternion.identity, panelMat, "StationWingTop");
        Prim(PrimitiveType.Cube, root, new Vector3(0f, -8.6f, 0f), new Vector3(9.5f, 0.12f, 3.2f),
            Quaternion.identity, panelMat, "StationWingBottom");

        // 停靠灯与航行灯：八盏环绕轮缘 + 轮缘呼吸
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            lights.Add(Prim(PrimitiveType.Sphere, root, new Vector3(Mathf.Cos(a) * 2.6f, Mathf.Sin(a) * 2.6f, 1.05f),
                Vector3.one * 0.5f, Quaternion.identity, lightMat, "StationLight").transform);
        }

        // 环内侧主题色灯带
        PrimGlowRing(root, ringRadius - 0.55f, accent, 1.5f);

        return root;
    }

    static readonly List<Transform> dummy = new List<Transform>();

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale,
        Quaternion rot, Material mat, string name)
    {
        // 小游戏包会剥离内置 Collider，CreatePrimitive 因此可能返回空对象；
        // 殖民地的这些件都不需要碰撞，直接用同尺寸的程序化网格。
        var go = FxMesh.Create(name, FxMesh.MeshFor(type));

        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;

        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go;
    }

    /// <summary>用一圈小方块拼一条发光环带，不需要额外纹理。</summary>
    static void PrimGlowRing(Transform parent, float radius, Color color, float intensity)
    {
        var mat = new Material(glowMat);
        mat.SetColor("_EmissionColor", color * intensity);

        int count = 20;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            var go = FxMesh.Create("GlowStrip", FxMesh.Box());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(0.5f, 0.18f, 0.5f);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    static void EnsureMaterials()
    {
        if (hullMat != null) return;

        hullMat = MakeMaterial("M_ColonyHull", new Color(0.38f, 0.44f, 0.52f), 0.5f, 0.52f, new Color(0.12f, 0.18f, 0.24f));
        panelMat = MakeMaterial("M_ColonyPanel", new Color(0.08f, 0.16f, 0.30f), 0.35f, 0.82f, new Color(0.03f, 0.08f, 0.14f));
        glowMat = MakeMaterial("M_ColonyGlow", new Color(0.10f, 0.16f, 0.20f), 0.2f, 0.5f, new Color(0.35f, 0.85f, 1f) * 1.8f);
        lightMat = MakeMaterial("M_ColonyLight", new Color(0.10f, 0.14f, 0.16f), 0.2f, 0.4f, new Color(0.75f, 1f, 0.85f) * 2.2f);
    }

    static Material MakeMaterial(string name, Color color, float metallic, float smoothness, Color emission)
    {
        var shader = Shader.Find("Standard");
        var mat = new Material(shader != null ? shader : Shader.Find("Diffuse"));
        mat.name = name;
        mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (emission.maxColorComponent > 0.001f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        return mat;
    }
}
