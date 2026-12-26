using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// 性能基线探针：仅在启动参数包含 -perfbench 时创建，正常游戏完全不受影响。
/// 依次测量战斗、出生点、星云、小行星带、行星视角的帧时间分布，并通过逐组关闭渲染对象量化各组开销。
/// 结果写入 persistentDataPath/perf_report.json 与 Player.log。
/// </summary>
public class PerfProbe : MonoBehaviour
{
    [Serializable]
    public class Segment
    {
        public string name;
        public float seconds;
        public int frames;
        public float avgFps;
        public float avgMs;
        public float p50Ms;
        public float p95Ms;
        public float p99Ms;
        public float minMs;
        public float maxMs;
        public float low1Fps;
        public int spikes33;
        public int renderers;
        public long triangles;
        public long vertices;
        public int lights;
        public int activeChunks;
        public int chunkCount;
        public long monoMB;
        public long totalMB;
        public long gcAllocKB;
        public int gc0;
        public int gc1;
    }

    [Serializable]
    public class Report
    {
        public string timestamp;
        public string resolution;
        public int systemWidth;
        public int systemHeight;
        public int screenWidth;
        public int screenHeight;
        public string fullScreenMode;
        public string gpu;
        public int graphicsMemoryMB;
        public string cpu;
        public int systemMemoryMB;
        public string quality;
        public int qualityLevel;
        public string shadows;
        public float shadowDistance;
        public int antiAliasing;
        public float farClip;
        public string note;
        public List<Segment> segments = new List<Segment>();
    }

    const string ReportDirName = "perf";

    readonly List<float> frameMs = new List<float>(20000);
    bool sampling;
    int segmentFrames;

    GameObject shipRoot;
    Transform ship;
    PerfHud hud;
    WorldStreamer streamer;
    WaveDirector wave;
    MissionDirector mission;
    ShipController controller;
    Light sun;
    GameObject sky;
    GameObject belt;
    GameObject nebulaAlpha;
    GameObject nebulaBeta;
    readonly List<GameObject> planets = new List<GameObject>();
    readonly List<GameObject> allRoots = new List<GameObject>();

    Report report;
    int vsyncBefore;
    int fpsCapBefore;
    ShadowQuality shadowQualityBefore;
    LightShadows sunShadowsBefore;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!HasArg("-perfbench") && !HasArg("-perfbench-full")) return;

        var probeObject = new GameObject("PerfProbe");
        DontDestroyOnLoad(probeObject);
        probeObject.AddComponent<PerfProbe>();
    }

    static bool HasArg(string arg)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], arg, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    void Awake()
    {
        Application.runInBackground = true;
    }

    IEnumerator Start()
    {
        ResolveReferences();
        PrepareEnvironment();

        // 启动后等待跃迁遮罩、任务初始化与相机稳定
        yield return new WaitForSecondsRealtime(4.5f);

        yield return Measure("01_spawn_gameplay", 6f);

        // 关闭战斗与任务推进，避免敌机在隔离测量中乱入
        if (wave != null) wave.enabled = false;
        SetEnemiesActive(false);
        if (mission != null) mission.enabled = false;
        if (controller != null) controller.enabled = false;

        // 手动唤醒所有区块并停用流式加载，保证各视角的渲染内容固定
        if (streamer != null)
        {
            for (int i = 0; i < streamer.chunks.Count; i++)
            {
                var chunk = streamer.chunks[i];
                if (chunk != null && chunk.root != null) chunk.root.SetActive(true);
            }
            streamer.enabled = false;
        }
        for (int i = 0; i < allRoots.Count; i++)
        {
            if (allRoots[i] != null) allRoots[i].SetActive(true);
        }

        // 出生点渲染基线（静止）
        yield return SetView(Vector3.zero, Quaternion.identity);
        yield return Capture("shot_spawn");
        yield return Measure("02_spawn_render", 4f);

        // HUD（IMGUI）开销
        if (hud != null) hud.enabled = false;
        yield return Measure("03_spawn_nohud", 4f);
        if (hud != null) hud.enabled = true;

        // 实时阴影开销
        if (sun != null) sun.shadows = LightShadows.None;
        QualitySettings.shadowDistance = 0f;
        yield return Measure("04_spawn_noshadow", 4f);
        if (sun != null) sun.shadows = sunShadowsBefore;
        QualitySettings.shadowDistance = report.shadowDistance;

        // 硬阴影 vs 软阴影：为低配档位提供取舍依据
        if (sun != null) sun.shadows = LightShadows.Hard;
        yield return Measure("04b_spawn_hardshadow", 4f);
        if (sun != null) sun.shadows = sunShadowsBefore;

        // 星空天空球（全屏填充）
        if (sky != null) sky.SetActive(false);
        yield return Measure("05_spawn_nosky", 4f);
        if (sky != null) sky.SetActive(true);

        // 星云视角：所有图层开启 vs 关闭星云
        Vector3 nebulaCenter = nebulaAlpha != null ? nebulaAlpha.transform.position : new Vector3(-9000f, 2600f, 13000f);
        yield return SetView(nebulaCenter + new Vector3(0f, 0f, -3800f), Quaternion.identity);
        yield return Capture("shot_nebula");
        yield return Measure("06_nebula_all", 4f);
        if (nebulaAlpha != null) nebulaAlpha.SetActive(false);
        if (nebulaBeta != null) nebulaBeta.SetActive(false);
        yield return Measure("07_nebula_off", 4f);
        if (nebulaAlpha != null) nebulaAlpha.SetActive(true);
        if (nebulaBeta != null) nebulaBeta.SetActive(true);

        // 小行星带视角
        yield return SetView(new Vector3(0f, 180f, 1600f), Quaternion.identity);
        yield return Measure("08_belt_all", 4f);
        if (belt != null) belt.SetActive(false);
        yield return Measure("09_belt_off", 4f);
        if (belt != null) belt.SetActive(true);

        // 行星视角
        yield return SetView(new Vector3(3500f, -900f, 3000f), Quaternion.identity);
        yield return Measure("10_planet_all", 4f);
        for (int i = 0; i < planets.Count; i++)
        {
            if (planets[i] != null) planets[i].SetActive(false);
        }
        yield return Measure("11_planet_off", 4f);
        for (int i = 0; i < planets.Count; i++)
        {
            if (planets[i] != null) planets[i].SetActive(true);
        }

        RestoreEnvironment();
        WriteReport();

        yield return new WaitForSecondsRealtime(0.5f);
        Debug.Log("[PerfProbe] 基准测试完成");
        Application.Quit();

        // 播放器偶尔在退出时卡住，报告已落盘，兜底强制结束进程
        yield return new WaitForSecondsRealtime(3f);
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    void ResolveReferences()
    {
        shipRoot = FindSceneObject("PlayerShip");
        ship = shipRoot != null ? shipRoot.transform : null;
        if (shipRoot != null) controller = shipRoot.GetComponent<ShipController>();

        hud = FindObjectOfType<PerfHud>();
        streamer = FindObjectOfType<WorldStreamer>();
        wave = FindObjectOfType<WaveDirector>();
        mission = FindObjectOfType<MissionDirector>();

        var sunObject = FindSceneObject("Sun");
        if (sunObject != null) sun = sunObject.GetComponent<Light>();

        sky = FindSceneObject("StarSphere");
        belt = FindSceneObject("AsteroidBelt");
        nebulaAlpha = FindSceneObject("NebulaAlpha");
        nebulaBeta = FindSceneObject("NebulaBeta");

        string[] planetNames = { "Planet", "PlanetJade", "PlanetEmber", "PlanetIce" };
        for (int i = 0; i < planetNames.Length; i++)
        {
            var planet = FindSceneObject(planetNames[i]);
            if (planet != null) planets.Add(planet);
        }

        if (sky != null) allRoots.Add(sky);
        if (belt != null) allRoots.Add(belt);
        if (nebulaAlpha != null) allRoots.Add(nebulaAlpha);
        if (nebulaBeta != null) allRoots.Add(nebulaBeta);
        for (int i = 0; i < planets.Count; i++) allRoots.Add(planets[i]);

        var station = FindSceneObject("SpaceStation");
        if (station != null) allRoots.Add(station);
        var outpost = FindSceneObject("OutpostStation");
        if (outpost != null) allRoots.Add(outpost);
    }

    /// <summary>按名字查找场景对象，包含开局被流式加载休眠（未激活）的区块。</summary>
    static GameObject FindSceneObject(string name)
    {
        var objects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < objects.Length; i++)
        {
            var candidate = objects[i];
            if (candidate != null && candidate.name == name && candidate.scene.IsValid())
            {
                return candidate;
            }
        }
        return null;
    }

    void PrepareEnvironment()
    {
        vsyncBefore = QualitySettings.vSyncCount;
        fpsCapBefore = Application.targetFrameRate;
        shadowQualityBefore = QualitySettings.shadows;
        if (sun != null) sunShadowsBefore = sun.shadows;

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;

        if (HasArg("-perfbench-full"))
        {
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
        else
        {
            Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
        }

        report = new Report
        {
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            resolution = $"{Screen.width}x{Screen.height}",
            gpu = SystemInfo.graphicsDeviceName,
            graphicsMemoryMB = SystemInfo.graphicsMemorySize,
            cpu = SystemInfo.processorType,
            systemMemoryMB = SystemInfo.systemMemorySize,
            quality = QualitySettings.names[QualitySettings.GetQualityLevel()],
            qualityLevel = QualitySettings.GetQualityLevel(),
            shadows = QualitySettings.shadows.ToString(),
            shadowDistance = QualitySettings.shadowDistance,
            antiAliasing = QualitySettings.antiAliasing,
            farClip = Camera.main != null ? Camera.main.farClipPlane : 0f,
            note = "VSync 关闭、帧率不限；01 为战斗实景，02-11 为静止隔离测量（逐组关闭）"
        };

        Debug.Log($"[PerfProbe] 开始：桌面 {Display.main.systemWidth}x{Display.main.systemHeight} / {report.gpu} / 画质 {report.quality} / 阴影 {report.shadows} {report.shadowDistance}m");
    }

    void RestoreEnvironment()
    {
        if (sun != null) sun.shadows = sunShadowsBefore;
        QualitySettings.shadows = shadowQualityBefore;
        QualitySettings.shadowDistance = report.shadowDistance;
        QualitySettings.vSyncCount = vsyncBefore;
        Application.targetFrameRate = fpsCapBefore;
        if (hud != null) hud.enabled = true;
        SetEnemiesActive(true);
    }

    void SetEnemiesActive(bool active)
    {
        var drones = Resources.FindObjectsOfTypeAll<TargetDrone>();
        for (int i = 0; i < drones.Length; i++)
        {
            var drone = drones[i];
            if (drone != null && drone.gameObject.scene.IsValid()) drone.gameObject.SetActive(active);
        }

        var heavies = Resources.FindObjectsOfTypeAll<HeavyWeapon>();
        for (int i = 0; i < heavies.Length; i++)
        {
            var heavy = heavies[i];
            if (heavy != null && heavy.gameObject.scene.IsValid()) heavy.gameObject.SetActive(active);
        }
    }

    IEnumerator SetView(Vector3 position, Quaternion rotation)
    {
        if (ship != null)
        {
            ship.position = position;
            ship.rotation = rotation;
        }

        // 等待跟随相机与流式加载稳定
        yield return new WaitForSecondsRealtime(1.6f);
    }

    IEnumerator Capture(string name)
    {
        string directory = Path.Combine(Application.persistentDataPath, ReportDirName);
        Directory.CreateDirectory(directory);
        ScreenCapture.CaptureScreenshot(Path.Combine(directory, name + ".png"));
        yield return new WaitForEndOfFrame();
        yield return null;
    }

    IEnumerator Measure(string name, float seconds)
    {
        frameMs.Clear();
        segmentFrames = 0;
        int gc0Before = GC.CollectionCount(0);
        int gc1Before = GC.CollectionCount(1);
        long memoryBefore = GC.GetTotalMemory(false);
        sampling = true;

        yield return new WaitForSecondsRealtime(seconds);

        sampling = false;

        var segment = new Segment
        {
            name = name,
            seconds = seconds,
            frames = segmentFrames,
            gc0 = GC.CollectionCount(0) - gc0Before,
            gc1 = GC.CollectionCount(1) - gc1Before,
            gcAllocKB = (GC.GetTotalMemory(false) - memoryBefore) / 1024L,
            monoMB = Profiler.GetMonoUsedSizeLong() / (1024L * 1024L),
            totalMB = Profiler.GetTotalAllocatedMemoryLong() / (1024L * 1024L)
        };

        if (frameMs.Count > 0)
        {
            var sorted = new List<float>(frameMs);
            sorted.Sort();
            float sum = 0f;
            for (int i = 0; i < sorted.Count; i++) sum += sorted[i];

            segment.avgMs = sum / sorted.Count;
            segment.avgFps = 1000f / Mathf.Max(segment.avgMs, 0.0001f);
            segment.p50Ms = Percentile(sorted, 0.50f);
            segment.p95Ms = Percentile(sorted, 0.95f);
            segment.p99Ms = Percentile(sorted, 0.99f);
            segment.minMs = sorted[0];
            segment.maxMs = sorted[sorted.Count - 1];
            segment.low1Fps = 1000f / Mathf.Max(segment.p99Ms, 0.0001f);
            for (int i = 0; i < frameMs.Count; i++)
            {
                if (frameMs[i] > 33.4f) segment.spikes33++;
            }
        }

        CountScene(segment);
        report.segments.Add(segment);

        Debug.Log($"[PerfProbe] {segment.name}: {segment.avgFps:F1} fps  avg {segment.avgMs:F2}ms  p95 {segment.p95Ms:F2}ms  p99 {segment.p99Ms:F2}ms  " +
                  $"渲染器 {segment.renderers}  三角面 {segment.triangles}  顶点 {segment.vertices}  灯光 {segment.lights}  " +
                  $"区块 {segment.activeChunks}/{segment.chunkCount}  Mono {segment.monoMB}MB  总内存 {segment.totalMB}MB  GC {segment.gcAllocKB}KB({segment.gc0}/{segment.gc1})");
    }

    static float Percentile(List<float> sorted, float percentile)
    {
        if (sorted.Count == 0) return 0f;
        int index = Mathf.Clamp(Mathf.RoundToInt((sorted.Count - 1) * percentile), 0, sorted.Count - 1);
        return sorted[index];
    }

    void CountScene(Segment segment)
    {
        var renderers = FindObjectsOfType<Renderer>();
        segment.renderers = renderers.Length;
        var seenMeshes = new HashSet<int>();
        for (int i = 0; i < renderers.Length; i++)
        {
            var renderer = renderers[i];
            if (renderer == null || !renderer.enabled) continue;
            if (renderer is ParticleSystemRenderer) continue;

            Mesh mesh = null;
            var meshFilter = renderer.GetComponent<MeshFilter>();
            if (meshFilter != null) mesh = meshFilter.sharedMesh;
            if (mesh == null && renderer is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            // 静态合批后多个渲染器共享同一个合并网格，只统计一次，避免三角面数虚高
            if (!seenMeshes.Add(mesh.GetInstanceID())) continue;

            segment.triangles += mesh.triangles.Length / 3;
            segment.vertices += mesh.vertexCount;
        }

        var lights = FindObjectsOfType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].enabled) segment.lights++;
        }

        if (streamer != null)
        {
            segment.activeChunks = streamer.ActiveCount;
            segment.chunkCount = streamer.ChunkCount;
        }
    }

    void WriteReport()
    {
        // 分辨率在设置生效后采集，避免读到切换前的旧值
        report.resolution = $"{Screen.width}x{Screen.height}";
        report.systemWidth = Display.main.systemWidth;
        report.systemHeight = Display.main.systemHeight;
        report.screenWidth = Screen.width;
        report.screenHeight = Screen.height;
        report.fullScreenMode = Screen.fullScreenMode.ToString();

        string directory = Path.Combine(Application.persistentDataPath, ReportDirName);
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "perf_report.json");
        File.WriteAllText(path, JsonUtility.ToJson(report, true));

        var summary = new System.Text.StringBuilder();
        summary.AppendLine($"分辨率 {report.resolution} | GPU {report.gpu} | CPU {report.cpu} | 画质 {report.quality} | 阴影 {report.shadows} {report.shadowDistance}m");
        for (int i = 0; i < report.segments.Count; i++)
        {
            var segment = report.segments[i];
            summary.AppendLine($"{segment.name}  {segment.avgFps:F1} fps | avg {segment.avgMs:F2} ms | p95 {segment.p95Ms:F2} | p99 {segment.p99Ms:F2} | 渲染器 {segment.renderers} | 三角面 {segment.triangles}");
        }
        Debug.Log("[PerfProbe] 报告已写入 " + path + "\n" + summary);
    }

    void Update()
    {
        if (!sampling) return;
        if (frameMs.Count >= 20000) return;
        frameMs.Add(Time.unscaledDeltaTime * 1000f);
        segmentFrames++;
    }
}
