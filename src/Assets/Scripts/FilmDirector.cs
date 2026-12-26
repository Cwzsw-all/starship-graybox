using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>分镜表里的一颗镜头。字段按 kind 各取所需，用不到的留着不影响。</summary>
[Serializable]
public class FilmShot
{
    public string id = "";
    public string kind = "planet";
    public float dur = 2.5f;

    public float fov = 45f;
    public float roll = 0f;

    /// <summary>相机到主体的距离（米）。行星/母站是到球心的环绕半径，跟拍是相机落在船后多远。</summary>
    public float distA = 3000f;
    public float distB = 2400f;

    /// <summary>机身起点到主体的距离（米），只给 approach 用。</summary>
    public float gap = 3000f;

    /// <summary>绕主体的水平角（度），从 -Z 起算。</summary>
    public float yawA = 0f;
    public float yawB = 0f;

    /// <summary>绕主体的俯仰角（度）。</summary>
    public float pitch = 10f;

    /// <summary>视点抬升量：行星按半径比例，母站按米。</summary>
    public float liftA = 0f;
    public float liftB = 0f;

    /// <summary>舰船前进速度（米/秒）。</summary>
    public float speed = 60f;

    public string subject = "";
    public string note = "";
}

[Serializable]
public class FilmPlan
{
    public string title = "STARBOX";
    public int fps = 30;
    public int width = 1080;
    public int height = 1920;
    public FilmShot[] shots = new FilmShot[0];
}

/// <summary>
/// 宣传片导播台：`-film &lt;目录&gt;` 启动后，按分镜表逐帧摆机位、逐帧出 PNG。
///
/// 三条设计口径：
/// 1. 不依赖真实帧率。`Time.captureFramerate = fps` 把每帧的时间步钉死成 1/fps，
///    同一份分镜表、同一台机器，两次渲染逐帧一致，改一个镜头可以只重渲那几秒。
/// 2. 机位不进游戏逻辑。全程 `ShipController.autopilot = true`，位移由这里直接写 transform，
///    不会和飞行手感、碰撞、停靠状态机打架。
/// 3. 出图走 RenderTexture，不走屏幕。分辨率与窗口无关，9:16 竖屏不必在 1080p 桌面上开一扇
///    1920 高的窗，也不会把小游戏 HUD 拍进去。
///
/// 加 `-filmpv` 进预览模式：每镜只出 3 帧（0 / 0.5 / 1），分辨率 432×768，用来对构图。
/// </summary>
public class FilmDirector : MonoBehaviour
{
    struct Pose
    {
        public Vector3 pos;
        public Vector3 look;
        public float fov;
        public float roll;
    }

    string outDir;
    bool preview;
    FilmPlan plan;

    Camera cam;
    ShipController ship;
    MissionDirector mission;
    WaveDirector wave;
    SpaceStation station;
    GameObject beltObject;

    RenderTexture rt;
    Texture2D tex;
    int frameIndex;
    int width;
    int height;

    // 镜头内部状态
    Vector3 flightDir = Vector3.forward;   // 机身航向
    Vector3 camBase;                       // 跟拍镜头的世界基准点
    Vector3 chasePos;                      // 交火镜头的滞后跟随位置
    bool chaseReady;
    readonly List<TargetDrone> battleDrones = new List<TargetDrone>();
    readonly List<GameObject> filmProps = new List<GameObject>();
    int battleBoomed;
    int battleBoomedBg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string dir = ArgValue("-film");
        if (string.IsNullOrEmpty(dir)) return;

        var go = new GameObject("~FilmDirector");
        DontDestroyOnLoad(go);
        var film = go.AddComponent<FilmDirector>();
        film.outDir = dir;
        film.preview = HasArg("-filmpv");
        Application.runInBackground = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Debug.Log($"[Film] 导播台上线 输出 {dir} preview={film.preview}");
    }

    // ---------------------------------------------------------------- 参数

    static bool HasArg(string key)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++) if (args[i] == key) return true;
        return false;
    }

    static string ArgValue(string key)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == key) return args[i + 1];
        return null;
    }

    // ---------------------------------------------------------------- 主流程

    IEnumerator Start()
    {
        if (string.IsNullOrEmpty(outDir)) yield break;

        plan = LoadPlan();
        if (plan == null || plan.shots == null || plan.shots.Length == 0)
        {
            Debug.LogError("[Film] 分镜表为空，退出");
            yield break;
        }

        width = preview ? 432 : Mathf.Max(64, plan.width);
        height = preview ? 768 : Mathf.Max(64, plan.height);

        cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("[Film] 找不到主相机，退出");
            yield break;
        }

        var chase = cam.GetComponent<ChaseCamera>();
        if (chase != null) chase.enabled = false;
        var hud = FindObjectOfType<PerfHud>();
        if (hud != null) hud.enabled = false;

        // 场景里有两座站：母站（名字就是 SpaceStation）和前哨站。FindObjectOfType 的返回顺序不保证，
        // 拿到前哨站的话，母站镜头会直接飞到两万米外去（踩过一次）。这里按名字取母站。
        station = null;
        var stationGo = FindSceneObject("SpaceStation");
        if (stationGo != null) station = stationGo.GetComponent<SpaceStation>();
        if (station == null) station = FindObjectOfType<SpaceStation>();
        ship = FindObjectOfType<ShipController>();
        wave = FindObjectOfType<WaveDirector>();
        mission = FindObjectOfType<MissionDirector>();
        beltObject = FindSceneObject("AsteroidBelt");

        // 跃迁入场那段 2.2 秒会让 ResetForMission 把舰船摆回去，先等它跑完再接管
        float waited = 0f;
        while (mission != null && mission.Current == MissionDirector.State.Jumping && waited < 8f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        PrepareWorld();

        rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        cam.targetTexture = rt;
        tex = new Texture2D(width, height, TextureFormat.RGB24, false);

        Directory.CreateDirectory(outDir);

        Time.captureFramerate = plan.fps;
        Debug.Log($"[Film] 开拍 《{plan.title}》 {width}x{height} @{plan.fps}fps 共 {plan.shots.Length} 镜");
        float clock = Time.realtimeSinceStartup;

        for (int si = 0; si < plan.shots.Length; si++)
        {
            FilmShot shot = plan.shots[si];
            BeginShot(shot);

            int frames = Mathf.Max(1, Mathf.RoundToInt(shot.dur * plan.fps));
            if (preview) frames = 3;

            for (int f = 0; f < frames; f++)
            {
                float u = frames <= 1 ? 0f : f / (float)(frames - 1);
                float dt = 1f / plan.fps;

                // 先推进世界，再按推进后的状态摆机位：两者同一帧，位移与机位不会错一拍
                TickShot(shot, u, dt);
                ApplyPose(shot, u);

                yield return new WaitForEndOfFrame();
                SaveFrame(shot, preview ? f : -1);
            }

            Debug.Log($"[Film] 镜头 {shot.id} 完成 · {frames} 帧 · 累计 {frameIndex} · 机位 {cam.transform.position:F0} · {ViewportOf(shot)}");
        }

        Time.captureFramerate = 0;
        cam.targetTexture = null;
        Debug.Log($"[Film] 杀青 {frameIndex} 帧 · 用时 {Time.realtimeSinceStartup - clock:F1}s");

        yield return null;
        yield return null;
        Application.Quit();

        yield return new WaitForSecondsRealtime(4f);
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    FilmPlan LoadPlan()
    {
        string path = Path.Combine(Application.streamingAssetsPath, Path.Combine("Data", "film.json"));
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var loaded = JsonUtility.FromJson<FilmPlan>(json);
                if (loaded != null && loaded.shots != null && loaded.shots.Length > 0)
                {
                    Debug.Log($"[Film] 分镜表 {path} · {loaded.shots.Length} 镜");
                    return loaded;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Film] 分镜表读取失败：" + e.Message);
        }

        Debug.LogWarning("[Film] 未找到 film.json，改用内置分镜");
        return new FilmPlan
        {
            title = "STARBOX",
            fps = 30,
            width = 1080,
            height = 1920,
            shots = new[]
            {
                new FilmShot { id = "01_planet", kind = "planet", dur = 2.6f, subject = "planet_azure", distA = 8200f, distB = 6200f, yawA = -34f, yawB = 2f, pitch = 12f, liftA = 0.30f, liftB = 0.45f, fov = 42f, roll = -4f },
                new FilmShot { id = "02_station", kind = "station", dur = 2.6f, distA = 1900f, distB = 1250f, yawA = -26f, yawB = 16f, pitch = -6f, liftA = -40f, liftB = 90f, fov = 46f, roll = 3f },
                new FilmShot { id = "03_approach", kind = "approach", dur = 2.6f, subject = "planet_azure", gap = 6000f, speed = 260f, distA = 120f, distB = 46f, fov = 50f },
                new FilmShot { id = "04_battle", kind = "chase", dur = 3.0f, speed = 46f, distA = 34f, distB = 9f, fov = 54f },
                new FilmShot { id = "05_belt", kind = "belt", dur = 2.2f, speed = 95f, fov = 62f, roll = 3f },
                new FilmShot { id = "06_finale", kind = "finale", dur = 1.6f, subject = "station", gap = 1550f, speed = 120f, distA = 60f, distB = 130f, fov = 50f }
            }
        };
    }

    void PrepareWorld()
    {
        UnityEngine.Random.InitState(20261210);

        if (ship != null)
        {
            // autopilot = true 时 ShipController.Update 直接早退，位置完全交给我写
            ship.autopilot = true;
            ship.ForceThrottle(1f);
            ship.forceBoost = true;
        }

        SetWaveActive(false);
        GameInput.SetSyntheticFire(false);
        WakeWorld();
        FreezeOrigin();

        Debug.Log($"[Film] 场景就位 主舰={ship != null} 母站={station != null} 小行星带={beltObject != null} 缩放={ShipScale():F2}");
    }

    /// <summary>
    /// 关掉浮动原点。它每帧把「场景所有根物体」整体平移回原点——相机也是根物体，
    /// 于是机位被偷偷搬走，而 PlanetCatalog 里的坐标是静态的，两边直接错开几千米
    /// （前几版预览里行星总是贴着画面边角，就是它干的）。出片期间世界坐标保持不动。
    /// </summary>
    void FreezeOrigin()
    {
        var fo = FloatingOrigin.Instance != null ? FloatingOrigin.Instance : FindObjectOfType<FloatingOrigin>();
        if (fo == null)
        {
            Debug.LogWarning("[Film] 找不到 FloatingOrigin，跳过");
            return;
        }
        fo.enabled = false;
        Debug.Log($"[Film] 浮动原点已关闭（累计偏移 {fo.Offset:F0}）");
    }

    /// <summary>
    /// 关掉世界分块流式加载，并把所有区块强制点亮。
    /// 它的休眠判定跟着主舰走：机位一拉到几千公里外拍行星，主舰还在原点，
    /// 区块就会把行星、母站整块卸掉，画面只剩星空（第一版预览就是这么空的）。
    /// 出片不关心内存与常驻开销，全开最稳。
    /// </summary>
    void WakeWorld()
    {
        var streamers = FindObjectsOfType<WorldStreamer>();
        for (int s = 0; s < streamers.Length; s++)
        {
            var streamer = streamers[s];
            if (streamer == null) continue;

            for (int i = 0; i < streamer.chunks.Count; i++)
            {
                var chunk = streamer.chunks[i];
                if (chunk != null && chunk.root != null) chunk.root.SetActive(true);
            }
            streamer.enabled = false;
        }

        Debug.Log($"[Film] 世界分块已全部点亮，流式加载关闭（{streamers.Length} 个）");
    }

    void SetWaveActive(bool active)
    {
        var drones = Resources.FindObjectsOfTypeAll<TargetDrone>();
        for (int i = 0; i < drones.Length; i++)
        {
            var d = drones[i];
            if (d == null || !d.gameObject.scene.IsValid()) continue;
            d.gameObject.SetActive(active);
        }
    }

    // ---------------------------------------------------------------- 每个镜头的开场布置

    void BeginShot(FilmShot shot)
    {
        Debug.Log($"[Film] 镜头 {shot.id} · {shot.kind} · {shot.dur}s · {shot.note}");
        battleBoomed = 0;
        battleBoomedBg = 0;
        chaseReady = false;
        battleDrones.Clear();
        GameInput.SetSyntheticFire(false);
        ClearProps();

        switch (shot.kind)
        {
            case "approach":
                StageApproach(shot);
                break;
            case "belt":
                StageBelt(shot);
                break;
            case "chase":
                StageBattle(shot);
                break;
            case "finale":
                StageApproach(shot);
                break;
            default:
                // 行星 / 母站环绕：把舰船挪出画面，免得穿帮
                ParkShipFarAway();
                break;
        }
    }

    void ParkShipFarAway()
    {
        if (ship == null) return;
        ship.transform.position = new Vector3(0f, -4000f, -9000f);
        chasePos = ship.transform.position;
    }

    /// <summary>跟拍：舰船从 gap 米外朝目标飞，相机挂在船后。</summary>
    void StageApproach(FilmShot shot)
    {
        if (ship == null) return;

        Vector3 target;
        if (!TryResolveSubject(shot.subject, out target))
        {
            ParkShipFarAway();
            return;
        }

        float gap = Mathf.Max(50f, shot.gap);
        flightDir = (target - (target - Vector3.forward * gap)).normalized;
        // 起点：目标正后方 gap 米（保持 -Z 朝向，母站与行星都在 +Z 一侧）
        Vector3 start = target - Vector3.forward * gap;
        flightDir = Vector3.forward;

        ship.transform.position = start;
        ship.transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
        chasePos = start - flightDir * shot.distA;
        Debug.Log($"[Film] {shot.id} 起点 {start} 目标 {target} 距离 {Vector3.Distance(start, target):F0} m");
    }

    bool TryResolveSubject(string subject, out Vector3 position)
    {
        position = Vector3.zero;

        if (!string.IsNullOrEmpty(subject) && subject.StartsWith("planet_"))
        {
            float radius;
            return TryGetPlanet(subject, out position, out radius);
        }

        if (station != null)
        {
            position = station.transform.position;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 取行星的实际位置与半径：优先读场景物体的 transform（浮动原点一旦动过，
    /// PlanetCatalog 里的静态坐标就和场景对不上了），取不到才退回目录值。
    /// </summary>
    bool TryGetPlanet(string id, out Vector3 position, out float radius)
    {
        position = Vector3.zero;
        radius = 1500f;

        string sceneName = null;
        switch (id)
        {
            case "planet_azure": sceneName = "Planet"; break;
            case "planet_jade": sceneName = "PlanetJade"; break;
            case "planet_ember": sceneName = "PlanetEmber"; break;
            case "planet_ice": sceneName = "PlanetIce"; break;
        }

        if (!string.IsNullOrEmpty(sceneName))
        {
            var go = FindSceneObject(sceneName);
            if (go != null)
            {
                position = go.transform.position;
                var visual = go.GetComponent<PlanetVisual>();
                if (visual != null && visual.planetRadius > 1f) radius = visual.planetRadius;
                return true;
            }
        }

        for (int i = 0; i < PlanetCatalog.All.Length; i++)
        {
            if (PlanetCatalog.All[i].id != id) continue;
            position = PlanetCatalog.All[i].position;
            radius = PlanetCatalog.All[i].radius;
            return true;
        }
        return false;
    }

    void StageBelt(FilmShot shot)
    {
        Vector3 center = BeltCenter();

        // 光有空镜头的碎屑不好看，把主舰摆进带里一起冲过去：船在前、碎屑两侧掠过
        if (ship == null) return;
        flightDir = Vector3.forward;
        Vector3 start = center + new Vector3(0f, 40f, -520f);
        ship.transform.position = start;
        ship.transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
        chasePos = start - flightDir * shot.distA;
        DressBelt(start);
        Debug.Log($"[Film] 小行星带中心 {center} 主舰起点 {start}");
    }

    /// <summary>
    /// 带里原本只有几十颗稀疏散石，镜头穿过去只剩几点灰斑。沿航路克隆一批碎石当前景，
    /// 再挂一盏暖色点光把石面点亮——不然整段是黑底上几个洞。拍完由 ClearProps 清掉。
    /// </summary>
    void DressBelt(Vector3 start)
    {
        if (beltObject == null) return;
        var rends = beltObject.GetComponentsInChildren<Renderer>();
        if (rends == null || rends.Length == 0) return;

        Transform proto = rends[0].transform;
        var rng = new System.Random(20261210);

        for (int i = 0; i < 52; i++)
        {
            // 竖屏水平视野只有 ±17°，石头贴着机位飞会糊成一堵墙：
            // 侧向拉到 55~315 m，纵向铺到前方 1 km，让它们从画面边缘擦过去
            float z = start.z + 30f + (float)rng.NextDouble() * 950f;
            float side = 55f + (float)rng.NextDouble() * 260f;
            float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            Vector3 p = new Vector3(
                start.x + Mathf.Cos(ang) * side,
                start.y + Mathf.Sin(ang) * side * 0.62f,
                z);

            var clone = Instantiate(proto.gameObject, p, UnityEngine.Random.rotation, beltObject.transform);
            clone.name = "film_belt_rock";

            float s = 0.35f + (float)rng.NextDouble() * 1.1f;
            clone.transform.localScale = proto.localScale * s;

            // 克隆体只当布景：碰撞盒必须拆掉，否则主舰会被石头撞飞，航线直接歪
            var cols = clone.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);

            filmProps.Add(clone);
        }

        var lightGo = new GameObject("film_belt_light");
        var key = lightGo.AddComponent<Light>();
        key.type = LightType.Point;
        key.range = 1500f;
        key.intensity = 4.5f;
        key.color = new Color(1f, 0.84f, 0.66f);
        lightGo.transform.SetParent(beltObject.transform, false);
        lightGo.transform.position = start + Vector3.forward * 420f + Vector3.up * 260f;
        filmProps.Add(lightGo);

        Debug.Log($"[Film] 小行星带布景 {filmProps.Count} 件");
    }

    void ClearProps()
    {
        for (int i = 0; i < filmProps.Count; i++)
            if (filmProps[i] != null) Destroy(filmProps[i]);
        filmProps.Clear();
    }

    /// <summary>AsteroidBelt 是个空的容器，transform.position 在星区外面（实测在两万米外）。
    /// 真正的位置要按子物体包围盒算，否则相机会飞进一片空白。</summary>
    Vector3 BeltCenter()
    {
        if (beltObject == null) return new Vector3(0f, 180f, 1600f);

        var renderers = beltObject.GetComponentsInChildren<Renderer>();
        if (renderers == null || renderers.Length == 0) return beltObject.transform.position;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        Debug.Log($"[Film] 小行星带包围盒 中心 {b.center} 尺寸 {b.size}");
        return b.center;
    }

    void StageBattle(FilmShot shot)
    {
        if (ship == null) return;

        // 从原点朝母站飞：母站正好落在画面上半，交火发生在站前
        flightDir = Vector3.forward;
        Vector3 start = Vector3.zero;
        ship.transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
        ship.transform.position = start;
        chasePos = start - flightDir * shot.distA + Vector3.up * shot.distB;
        chaseReady = true;

        SetWaveActive(false);
        if (wave != null)
        {
            SpawnBattleDrone(wave.drones, 0, start + new Vector3(-16f, 3f, 78f));
            SpawnBattleDrone(wave.drones, 1, start + new Vector3(12f, -5f, 112f));
            SpawnBattleDrone(wave.drones, 2, start + new Vector3(-5f, 7f, 146f));
            SpawnBattleDrone(wave.corvettes, 0, start + new Vector3(30f, 12f, 200f));
        }

        GameInput.SetSyntheticFire(true);
        Debug.Log($"[Film] 交火布阵 敌舰 {battleDrones.Count} 艘 主舰 {ShipPos()}");
    }

    void SpawnBattleDrone(List<TargetDrone> list, int index, Vector3 at)
    {
        if (list == null || index < 0 || index >= list.Count || list[index] == null) return;
        var drone = list[index];

        // 关掉 AI 与武器：这三秒只按脚本走，不能让它们临场发挥把节奏打乱
        var pilot = drone.GetComponent<EnemyPilot>();
        if (pilot != null) pilot.enabled = false;
        var weapon = drone.GetComponent<EnemyWeapon>();
        if (weapon != null) weapon.enabled = false;
        var heavy = drone.GetComponent<HeavyWeapon>();
        if (heavy != null) heavy.enabled = false;

        drone.gameObject.SetActive(true);
        drone.PlaceAt(at);
        drone.transform.rotation = Quaternion.LookRotation(Vector3.zero - at, Vector3.up);
        battleDrones.Add(drone);
    }

    // ---------------------------------------------------------------- 每帧机位

    void ApplyPose(FilmShot shot, float u)
    {
        Pose pose = BuildPose(shot, u);
        cam.transform.position = pose.pos;
        Vector3 dir = pose.look - pose.pos;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, pose.roll);
        cam.fieldOfView = pose.fov;
    }

    Pose BuildPose(FilmShot shot, float u)
    {
        switch (shot.kind)
        {
            case "planet": return PlanetPose(shot, u);
            case "station": return StationPose(shot, u);
            case "approach": return FollowPose(shot, u);
            case "finale": return FinalePose(shot, u);
            case "belt": return FollowPose(shot, u);
            case "chase": return ChasePose(shot, u);
            default: return PlanetPose(shot, u);
        }
    }

    Pose PlanetPose(FilmShot shot, float u)
    {
        Vector3 center;
        float radius;
        if (!TryGetPlanet(shot.subject, out center, out radius)) return StationPose(shot, u);

        float e = Ease(u);
        float dist = Mathf.Lerp(shot.distA, shot.distB, e);
        float yaw = Mathf.Lerp(shot.yawA, shot.yawB, e);
        Vector3 dir = Quaternion.Euler(shot.pitch, yaw, 0f) * Vector3.back;

        Vector3 pos = center + dir * dist;

        // 视点不用世界 up 抬，改用「相机自身的上下左右」偏：offY 为正 = 视点抬到球心之上，
        // 行星就整体落到画面下方。这样构图与俯仰角、偏航角解耦，改一个参数只动一个方向。
        Vector3 viewDir = (center - pos).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, viewDir).normalized;
        Vector3 up = Vector3.Cross(viewDir, right);
        Vector3 look = center + up * (Mathf.Lerp(shot.liftA, shot.liftB, e) * radius);

        return new Pose { pos = pos, look = look, fov = shot.fov, roll = shot.roll };
    }

    Pose StationPose(FilmShot shot, float u)
    {
        Vector3 center = station != null ? station.transform.position : Vector3.zero;
        float e = Ease(u);
        float dist = Mathf.Lerp(shot.distA, shot.distB, e);
        float yaw = Mathf.Lerp(shot.yawA, shot.yawB, e);
        Vector3 dir = Quaternion.Euler(shot.pitch, yaw, 0f) * Vector3.back;

        Vector3 pos = center + dir * dist;

        Vector3 viewDir = (center - pos).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, viewDir).normalized;
        Vector3 up = Vector3.Cross(viewDir, right);
        Vector3 look = center + up * Mathf.Lerp(shot.liftA, shot.liftB, e);

        return new Pose { pos = pos, look = look, fov = shot.fov, roll = shot.roll };
    }

    /// <summary>跟拍舰船：相机挂在船后上方，视点往前带一段，让船压在画面下三分之一。
    /// 距离一律用绝对米数——主舰是泰坦级（视觉缩放 3.6），再乘一遍缩放会直接把船推成一个小点。</summary>
    Pose FollowPose(FilmShot shot, float u)
    {
        if (ship == null) return new Pose { pos = Vector3.zero, look = Vector3.forward, fov = shot.fov };

        float e = Ease(u);
        float back = Mathf.Lerp(shot.distA, shot.distB, e);
        float up = Mathf.Lerp(shot.distB * 0.16f, shot.distB * 0.34f, e);

        Vector3 pos = ship.transform.position - flightDir * back + Vector3.up * up;
        Vector3 look = ship.transform.position + flightDir * (shot.distA * Mathf.Lerp(0.55f, 0.95f, e));
        return new Pose { pos = pos, look = look, fov = shot.fov, roll = shot.roll };
    }

    /// <summary>收尾：镜头挂在船后一直后退，视点压在母站上，让船在画面下方小下去、站体始终居中。</summary>
    Pose FinalePose(FilmShot shot, float u)
    {
        if (ship == null) return new Pose { pos = Vector3.zero, look = Vector3.forward, fov = shot.fov };

        float e = Ease(u);
        float back = Mathf.Lerp(shot.distA, shot.distB, e);
        float up = Mathf.Lerp(18f, 54f, e);

        Vector3 pos = ship.transform.position - flightDir * back + Vector3.up * up;
        // 视点压到站体中心以下：站整体抬到画面上半，下半留一片空星空给字幕
        Vector3 look = station != null
            ? station.transform.position + Vector3.up * Mathf.Lerp(-60f, -240f, e)
            : ship.transform.position + flightDir * 400f;
        return new Pose { pos = pos, look = look, fov = shot.fov, roll = shot.roll };
    }

    Pose ChasePose(FilmShot shot, float u)
    {
        if (ship == null) return new Pose { pos = Vector3.zero, look = Vector3.forward, fov = shot.fov };

        float k = ShipScale();
        Vector3 desired = ship.transform.position
                        - ship.transform.forward * shot.distA
                        + ship.transform.up * shot.distB;

        if (!chaseReady)
        {
            chasePos = desired;
            chaseReady = true;
        }
        chasePos = Vector3.Lerp(chasePos, desired, 0.12f);

        float t = u * shot.dur;
        Vector3 shake = new Vector3(Mathf.Sin(t * 11.3f), Mathf.Sin(t * 8.7f + 1.1f), 0f) * 0.30f;
        Vector3 look = ship.transform.position + ship.transform.forward * (shot.distA * 1.9f);
        return new Pose
        {
            pos = chasePos + shake,
            look = look,
            fov = shot.fov,
            roll = shot.roll + Mathf.Sin(t * 6.1f) * 0.5f
        };
    }

    // ---------------------------------------------------------------- 每帧推进

    void TickShot(FilmShot shot, float u, float dt)
    {
        switch (shot.kind)
        {
            case "approach":
            case "finale":
            case "chase":
            case "belt":
                if (ship != null) ship.transform.position += flightDir * (shot.speed * dt);
                if (shot.kind == "chase") ScriptedBooms(shot, u);
                break;
        }
    }

    /// <summary>交火镜头里的三连爆：白闪 → 碎片 → 等离子云，按时间点依次放。</summary>
    void ScriptedBooms(FilmShot shot, float u)
    {
        if (battleDrones.Count == 0) return;

        float[] cues = { 0.30f, 0.55f, 0.78f };
        for (int i = 0; i < cues.Length; i++)
        {
            if (battleBoomed != i) continue;
            if (u < cues[i]) continue;

            battleBoomed = i + 1;
            if (i >= battleDrones.Count) continue;

            var drone = battleDrones[i];
            if (drone == null) continue;

            Vector3 at = drone.transform.position;

            // 尺寸用绝对米数：主舰缩放 3.6，再乘缩放会炸成一团糊满半屏的白球
            CombatFx.CoreFlash(at, 1.5f);
            CombatFx.Debris(at, new Vector3(7f, 4f, 10f), 20, 1.6f);
            CombatFx.PlasmaCloud(at, 1.0f, 0.10f);
            CombatFx.Spark(at, Vector3.up, 12, 1.8f);

            drone.gameObject.SetActive(false);
            Debug.Log($"[Film] 爆点 {i} 在 u={u:F2} {at}");
        }

        // 纵深补爆：贴着站体下方与侧后各来一发，画面上才有「远处也在打」的层次
        float[] bgCues = { 0.42f, 0.68f };
        Vector3[] bgAt = { new Vector3(-140f, 30f, 300f), new Vector3(170f, -20f, 430f) };
        float[] bgSize = { 2.6f, 3.4f };

        for (int i = 0; i < bgCues.Length; i++)
        {
            if (battleBoomedBg != i) continue;
            if (u < bgCues[i]) continue;
            battleBoomedBg = i + 1;

            CombatFx.CoreFlash(bgAt[i], bgSize[i]);
            CombatFx.Debris(bgAt[i], new Vector3(9f, 6f, 12f) * (bgSize[i] * 0.5f), 16, 2.2f);
            CombatFx.PlasmaCloud(bgAt[i], 1.4f, 0.08f);
            Debug.Log($"[Film] 补爆 {i} 在 u={u:F2} {bgAt[i]}");
        }
    }

    // ---------------------------------------------------------------- 出图

    void SaveFrame(FilmShot shot, int previewIndex)
    {
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        string name = previewIndex >= 0
            ? $"pv_{shot.id}_{previewIndex}.png"
            : $"f_{frameIndex:D5}.png";

        File.WriteAllBytes(Path.Combine(outDir, name), tex.EncodeToPNG());
        frameIndex++;
    }

    // ---------------------------------------------------------------- 小工具

    string ShipPos()
    {
        return ship != null ? ship.transform.position.ToString("F0") : "无";
    }

    /// <summary>把主体在画面里的位置打出来（0~1，0.5 是正中），构图不用靠猜。</summary>
    string ViewportOf(FilmShot shot)
    {
        if (shot == null) return "";

        if (shot.kind == "chase" || shot.kind == "approach" || shot.kind == "finale" || shot.kind == "belt")
        {
            if (ship == null) return "主舰 无";
            Vector3 sv = cam.WorldToViewportPoint(ship.transform.position);
            string extra = "";
            if (station != null && shot.kind == "finale")
            {
                Vector3 st = cam.WorldToViewportPoint(station.transform.position);
                extra = $" 母站({st.x:F2},{st.y:F2})";
            }
            return $"主舰({sv.x:F2},{sv.y:F2}){extra}";
        }

        Vector3 p;
        if (!TryResolveSubject(shot.subject, out p)) return "主体 无";
        Vector3 vp = cam.WorldToViewportPoint(p);
        return $"主体({vp.x:F2},{vp.y:F2})";
    }

    float ShipScale()
    {
        if (ship == null) return 1f;
        var loadout = ship.GetComponent<PlayerLoadout>();
        if (loadout == null || loadout.visualRoot == null) return 1f;
        float raw = loadout.visualRoot.localScale.x;
        return raw <= 0.01f ? 1f : raw;
    }

    static float Ease(float u)
    {
        u = Mathf.Clamp01(u);
        return u * u * (3f - 2f * u);
    }

    static GameObject FindSceneObject(string name)
    {
        var objects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < objects.Length; i++)
        {
            var candidate = objects[i];
            if (candidate != null && candidate.name == name && candidate.scene.IsValid()) return candidate;
        }
        return null;
    }
}