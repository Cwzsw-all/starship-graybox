using UnityEngine;

/// <summary>
/// 天体运动：自转 + 可选绕中心公转，用于行星、星云壳层与小行星的自转。
/// 公转按角度累计，区块被流式加载休眠时暂停，重新激活后从原角度继续，不会跳变。
/// </summary>
public class CelestialMotion : MonoBehaviour
{
    [Tooltip("自转速度（度/秒），绕自身 Y 轴。")]
    public float spinDegreesPerSecond;

    [Tooltip("公转中心，留空则只自转。")]
    public Transform orbitCenter;

    [Tooltip("公转角速度（度/秒）。")]
    public float orbitDegreesPerSecond;

    [Tooltip("公转半径（米），0 表示启动时按初始位置自动计算。")]
    public float orbitRadius;

    public float orbitHeight;

    float orbitAngle;

    void Start()
    {
        if (orbitCenter == null) return;

        Vector3 offset = transform.position - orbitCenter.position;
        if (orbitRadius <= 0f) orbitRadius = new Vector2(offset.x, offset.z).magnitude;
        orbitHeight = offset.y;
        orbitAngle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (spinDegreesPerSecond != 0f)
        {
            transform.Rotate(0f, spinDegreesPerSecond * dt, 0f, Space.Self);
        }

        if (orbitCenter == null || orbitDegreesPerSecond == 0f) return;

        orbitAngle += orbitDegreesPerSecond * dt;
        float rad = orbitAngle * Mathf.Deg2Rad;
        transform.position = orbitCenter.position +
                             new Vector3(Mathf.Sin(rad) * orbitRadius, orbitHeight, Mathf.Cos(rad) * orbitRadius);
    }
}
