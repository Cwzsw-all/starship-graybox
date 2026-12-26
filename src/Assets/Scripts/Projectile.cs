using UnityEngine;

/// <summary>
/// 弹丸：逐帧用射线检测命中，避免高速穿透。区分玩家弹与敌方弹。
/// 友军弹丸会穿过己方僚机，避免密集编队互相挡弹。
/// </summary>
public class Projectile : MonoBehaviour
{
    public bool isEnemy;
    /// <summary>对象池用：记录来源预制体，回收时按此归入对应池。</summary>
    public GameObject Prefab { get; set; }

    bool fromPlayer;

    Vector3 direction = Vector3.forward;
    float speed = 400f;
    float damage = 10f;
    float life = 5f;
    float age;

    public void Initialize(Vector3 dir, float projectileSpeed, float projectileDamage, float projectileLife, bool firedByPlayer = false)
    {
        direction = dir.normalized;
        speed = projectileSpeed;
        damage = projectileDamage;
        life = projectileLife;
        fromPlayer = firedByPlayer;
        age = 0f;
        transform.rotation = Quaternion.LookRotation(direction);

        EnsureTracer();
        if (tracer != null)
        {
            // 池复用时先清掉上一段轨迹，否则新弹会从旧弹消失的位置拉一条横贯星空的线
            tracer.Clear();
            // 弹速越快尾迹越长，240 m/s 与 450 m/s 的曳光线长度差一眼能看出来
            tracer.time = Mathf.Lerp(0.10f, 0.26f, Mathf.Clamp01(projectileSpeed / 500f));
            tracer.widthMultiplier = Mathf.Lerp(0.9f, 1.7f, Mathf.Clamp01(projectileSpeed / 500f));
        }
    }

    /// <summary>回收前清空拖尾，池里复用时不会带出上一发的轨迹。</summary>
    public void ClearTracer()
    {
        if (tracer != null) tracer.Clear();
    }

    TrailRenderer tracer;
    static Material friendlyTracerMat;
    static Material enemyTracerMat;

    void EnsureTracer()
    {
        if (tracer != null) return;

        var go = new GameObject("Tracer");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        tracer = go.AddComponent<TrailRenderer>();
        tracer.material = TracerMaterial(isEnemy);
        tracer.time = 0.18f;
        tracer.minVertexDistance = 0.8f;
        tracer.widthMultiplier = 1.2f;
        tracer.numCapVertices = 0;
        tracer.numCornerVertices = 2;
        tracer.alignment = LineAlignment.View;
        tracer.textureMode = LineTextureMode.Stretch;
        tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tracer.receiveShadows = false;
        tracer.generateLightingData = false;
        tracer.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.55f, 0.62f),
            new Keyframe(1f, 0f));
        tracer.colorGradient = isEnemy ? EnemyGradient() : FriendlyGradient();
        tracer.emitting = true;
    }

    static Material TracerMaterial(bool enemy)
    {
        if (enemy && enemyTracerMat != null) return enemyTracerMat;
        if (!enemy && friendlyTracerMat != null) return friendlyTracerMat;

        var source = Resources.Load<Material>("P2Glow/Core");
        Shader shader = source != null ? source.shader : Shader.Find("Unlit/Color");
        if (shader == null) return null;

        var mat = new Material(shader);
        mat.SetColor("_Color", enemy ? new Color(1.0f, 0.36f, 0.72f) : new Color(0.66f, 0.95f, 1.0f));
        mat.SetFloat("_Intensity", 2.0f);
        mat.SetFloat("_Halo", 0f);
        mat.SetFloat("_RadialPow", 2.2f);
        mat.SetFloat("_TailPow", 1.6f);

        if (enemy) enemyTracerMat = mat;
        else friendlyTracerMat = mat;
        return mat;
    }

    static Gradient FriendlyGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.92f, 1.0f, 1.0f), 0f),
                new GradientColorKey(new Color(0.35f, 0.80f, 1.0f), 0.5f),
                new GradientColorKey(new Color(0.10f, 0.35f, 0.75f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.45f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    static Gradient EnemyGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.88f, 0.95f), 0f),
                new GradientColorKey(new Color(1.0f, 0.32f, 0.70f), 0.5f),
                new GradientColorKey(new Color(0.55f, 0.10f, 0.45f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.42f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    void Update()
    {
        float step = speed * Time.deltaTime;
        Vector3 pos = transform.position;
        float remaining = step;

        for (int guard = 0; guard < 4; guard++)
        {
            if (!Physics.Raycast(pos, direction, out RaycastHit hit, remaining + 0.4f, ~0, QueryTriggerInteraction.Ignore))
                break;

            if (!isEnemy && hit.collider.GetComponentInParent<Wingman>() != null)
            {
                float advance = hit.distance + 0.05f;
                pos += direction * advance;
                remaining -= advance;
                if (remaining <= 0f) break;
                continue;
            }

            HandleHit(hit);
            ProjectilePool.Despawn(this);
            return;
        }

        transform.position = pos + direction * Mathf.Max(0f, remaining);

        age += Time.deltaTime;
        if (age >= life) ProjectilePool.Despawn(this);
    }

    void HandleHit(RaycastHit hit)
    {
        if (isEnemy)
        {
            var defense = hit.collider.GetComponentInParent<PlayerDefense>();
            if (defense != null)
            {
                defense.TakeDamage(damage, hit.point);
                CombatFx.Spark(hit.point, hit.normal, 3, 0.8f);
                return;
            }

            var wingman = hit.collider.GetComponentInParent<Wingman>();
            if (wingman != null)
            {
                wingman.TakeDamage(damage, hit.point);
                CombatFx.Spark(hit.point, hit.normal, 3, 0.7f);
                return;
            }

            // 玩家战舰都不在场时，敌方炮火会落在空间站上
            var station = hit.collider.GetComponentInParent<StationHealth>();
            if (station != null) station.TakeDamage(damage, hit.point);
        }
        else
        {
            var drone = hit.collider.GetComponentInParent<TargetDrone>();
            if (drone != null)
            {
                bool killed = drone.TakeDamage(damage, hit.point, fromPlayer);
                // 只有玩家自己的炮火才出手感反馈，僚机的火力不抢画面
                if (fromPlayer)
                {
                    CombatStats.Hits++;
                    UiFeedback.WeaponHit(hit.point, damage, killed);
                    CombatFx.Spark(hit.point, hit.normal, 5, 1f);
                }
            }
        }
    }
}
