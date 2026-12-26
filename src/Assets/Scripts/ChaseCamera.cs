using UnityEngine;

/// <summary>
/// 第三人称跟随相机：带位置平滑、朝向平滑和轻微的速度 FOV 变化。
/// </summary>
public class ChaseCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 2.6f, -14f);
    public float followSmooth = 6f;
    public float lookSmooth = 8f;

    /// <summary>取景看向的距离：足够远时准星基本与舰艏同向，
    /// 准星不再比舰艏低（旧值 12m 时低约 7°，平飞时敌机全在准星上方）。</summary>
    public float lookAhead = 240f;
    public float baseFov = 72f;
    public float boostFov = 86f;
    public float fovSmooth = 3f;

    Camera cam;
    ShipController ship;
    PlayerLoadout loadout;
    float shake;

    /// <summary>体型上限：大舰不把跟随距离按体型等比例放大，否则 4 倍舰看着和普通舰一样大。
    /// 用 0.65 次幂的折中值：泰坦(3.6x)约为 2.3 倍距离，屏幕上仍有明显的巨型感。</summary>
    const float MaxSizeFactor = 3f;

    float SizeFactor
    {
        get
        {
            if (loadout == null || loadout.visualRoot == null) return 1f;
            float raw = loadout.visualRoot.localScale.x;
            if (raw <= 1.01f) return 1f;
            return Mathf.Min(MaxSizeFactor, Mathf.Pow(raw, 0.65f));
        }
    }

    public static ChaseCamera Instance { get; private set; }

    /// <summary>受击/爆炸时的镜头抖动，数值越大越明显，可叠加取最大值。</summary>
    public static void Shake(float amount)
    {
        if (Instance != null) Instance.shake = Mathf.Max(Instance.shake, amount);
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        cam = GetComponent<Camera>();
        if (target != null)
        {
            ship = target.GetComponent<ShipController>();
            loadout = target.GetComponent<PlayerLoadout>();
            transform.position = target.position + target.rotation * (offset * SizeFactor);
            transform.rotation = Quaternion.LookRotation(
                target.position + target.forward * (lookAhead * SizeFactor) - transform.position, target.up);
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        float dt = Time.deltaTime;

        Vector3 desiredPosition = target.position + target.rotation * (offset * SizeFactor);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, 1f - Mathf.Exp(-followSmooth * dt));

        if (shake > 0.001f)
        {
            transform.position += Random.insideUnitSphere * shake;
            shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 2.4f);
        }

        Vector3 lookPoint = target.position + target.forward * (lookAhead * SizeFactor);
        Quaternion desiredRotation = Quaternion.LookRotation(lookPoint - transform.position, target.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-lookSmooth * dt));

        if (cam != null && ship != null)
        {
            float t = Mathf.Clamp01(ship.Speed / (ship.maxSpeed * ship.boostMultiplier));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Mathf.Lerp(baseFov, boostFov, t), 1f - Mathf.Exp(-fovSmooth * dt));
        }
    }
}

