using UnityEngine;

/// <summary>
/// 星域环境配色：按玩家所在星域平滑改变环境光、星空球色调和深空视差层的浓度。
/// 核心区偏暖亮，碎屑带偏冷暗，深空与星云偏蓝紫。全部在运行时平滑插值，不改场景。
/// </summary>
[DisallowMultipleComponent]
public class SectorEnvironment : MonoBehaviour
{
    class Palette
    {
        public string name;
        public string key;      // 调试 HUD 用的英文标识
        public Color ambient;   // 环境光
        public Color sky;       // 星空球 _Tint
        public float nebula;    // 视差层浓度倍率
    }

    // 验收期临时打开，出正式包时改 false
    const bool DebugHud = false;

    static readonly Palette Core = new Palette
    {
        name = "核心区",
        key = "CORE",
        ambient = new Color(0.238f, 0.242f, 0.262f),
        sky = new Color(1.005f, 1.0f, 0.995f),
        nebula = 0.40f
    };

    static readonly Palette Belt = new Palette
    {
        name = "碎屑带",
        key = "BELT",
        ambient = new Color(0.135f, 0.148f, 0.190f),
        sky = new Color(0.965f, 0.985f, 1.040f),
        nebula = 1.05f
    };

    static readonly Palette Deep = new Palette
    {
        name = "深空",
        key = "DEEP",
        ambient = new Color(0.098f, 0.116f, 0.178f),
        sky = new Color(0.910f, 0.935f, 1.090f),
        nebula = 1.45f
    };

    static readonly Palette Nebula = new Palette
    {
        name = "星云",
        key = "NEBULA",
        ambient = new Color(0.130f, 0.150f, 0.255f),
        sky = new Color(0.900f, 0.940f, 1.130f),
        nebula = 1.80f
    };

    public static SectorEnvironment Instance { get; private set; }

    Transform station;
    NebulaVolume[] nebulae;
    Renderer skyRenderer;
    Material skyMaterial;
    ParallaxSky parallax;

    Palette target = Deep;
    Color ambientNow;
    Color skyNow;
    float nebulaNow = 1f;
    float scanTimer;
    bool ready;
    bool firstApply = true;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("~SectorEnvironment");
        go.AddComponent<SectorEnvironment>();
    }

    void Start()
    {
        var sky = FindObjectOfType<SkyFollow>();
        if (sky != null) skyRenderer = sky.GetComponent<Renderer>();
        if (skyRenderer != null)
        {
            // 克隆一份材质，别把改动写回场景里的共享材质
            skyMaterial = new Material(skyRenderer.sharedMaterial);
            skyRenderer.material = skyMaterial;
        }

        parallax = ParallaxSky.Instance != null ? ParallaxSky.Instance : FindObjectOfType<ParallaxSky>();
        nebulae = FindObjectsOfType<NebulaVolume>();

        var shipStation = FindObjectOfType<SpaceStation>();
        if (shipStation != null) station = shipStation.transform;

        ambientNow = Core.ambient;
        skyNow = Core.sky;
        ready = skyMaterial != null || parallax != null;
    }

    void Update()
    {
        if (!ready) return;

        scanTimer -= Time.deltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = 0.4f;
            Palette next = Pick();
            if (next != target)
            {
                Debug.Log($"[Sector] 进入{next.name}");
                target = next;
            }
        }

        // 平滑过渡：环境光与背景色用指数插值，约 2 秒完成
        float smooth = 1f - Mathf.Exp(-1.1f * Time.deltaTime);
        ambientNow = Color.Lerp(ambientNow, target.ambient, smooth);
        skyNow = Color.Lerp(skyNow, target.sky, smooth);
        nebulaNow = Mathf.Lerp(nebulaNow, target.nebula, smooth);

        RenderSettings.ambientLight = ambientNow;
        if (skyMaterial != null) skyMaterial.SetColor("_Tint", skyNow);
        if (parallax != null) parallax.SetSector(skyNow, nebulaNow);

        if (firstApply)
        {
            firstApply = false;
            Debug.Log($"[Sector] 初始星域：{target.name}");
        }
    }

    GUIStyle hudStyle;

    void OnGUI()
    {
        if (!DebugHud) return;
        GUI.depth = -100;
        // 品红方块：只要脚本在跑就一定能看到，用来确认代码是否真的进了包
        GUI.color = Color.magenta;
        GUI.DrawTexture(new Rect(630f, 40f, 34f, 34f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label);
            hudStyle.fontSize = 15;
            hudStyle.normal.textColor = new Color(1f, 0.85f, 0.25f, 1f);
        }
        GUI.Label(new Rect(426f, 46f, 380f, 24f),
            target.key + "  amb " + ambientNow.r.ToString("F2") + "  neb " + nebulaNow.ToString("F2"), hudStyle);
    }

    Palette Pick()
    {        var cam = Camera.main;
        Vector3 p = cam != null ? cam.transform.position : Vector3.zero;

        // 星云球内优先级最高
        if (nebulae != null)
        {
            foreach (var n in nebulae)
            {
                if (n == null) continue;
                float r = n.radius * 0.92f;
                if (r > 0f && (n.transform.position - p).sqrMagnitude < r * r) return Nebula;
            }
        }

        if (station != null)
        {
            float d = Vector3.Distance(p, station.position);
            if (d < 900f) return Core;
            if (d < 2600f) return Belt;
        }

        return Deep;
    }
}
