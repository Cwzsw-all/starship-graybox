using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗通用特效层：命中火花、舰体崩解碎片、核心白闪、击毁慢动作。
/// 全部走对象池，交火时只有 SetActive 与位移，不产生 Instantiate/Destroy 抖动。
/// </summary>
public class CombatFx : MonoBehaviour
{
    static CombatFx host;
    static Material sparkMat;
    static Material debrisMat;
    static Material flashMat;

    class Piece
    {
        public Transform t;
        public Vector3 vel;
        public Vector3 spin;
        public float age;
        public float life;
        public float startScale;
        public Vector3 baseScale = Vector3.one;
        public float drag;
    }

    static readonly Stack<Piece> SparkPool = new Stack<Piece>();
    static readonly Stack<Piece> DebrisPool = new Stack<Piece>();
    static readonly List<Piece> LiveSparks = new List<Piece>();
    static readonly List<Piece> LiveDebris = new List<Piece>();

    static float nextSlowMo;
    static bool slowMoRunning;

    static CombatFx Host()
    {
        if (host != null) return host;

        var existing = GameObject.Find("CombatFxHost");
        if (existing == null) existing = new GameObject("CombatFxHost");

        host = existing.GetComponent<CombatFx>();
        if (host == null) host = existing.AddComponent<CombatFx>();

        host.PrepareMaterials();
        return host;
    }

    void PrepareMaterials()
    {
        if (sparkMat != null && debrisMat != null) return;

        var source = Resources.Load<Material>("P2Glow/Core");
        Shader shader = Resources.Load<Shader>("Shaders/P2Thruster");
        if (shader == null && source != null) shader = source.shader;
        if (shader == null) shader = Shader.Find("Hidden/P2Thruster");

        sparkMat = MakeGlow(shader, new Color(0.80f, 0.96f, 1.0f), 1.6f, 0f);
        debrisMat = MakeGlow(shader, new Color(1.0f, 0.42f, 0.16f), 1.9f, 1f);
        flashMat = MakeGlow(shader, new Color(1.0f, 0.98f, 0.94f), 2.4f, 1f);
    }

    static Material MakeGlow(Shader shader, Color color, float intensity, float halo)
    {
        if (shader == null) return null;
        var mat = new Material(shader);
        mat.SetColor("_Color", color);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Halo", halo);
        mat.SetFloat("_RadialPow", 2.2f);
        mat.SetFloat("_TailPow", 1.9f);
        return mat;
    }

    /// <summary>核心白闪材质（供跃迁入场、背景演出等外部调用者复用，避免传空材质渲染成品红）。</summary>
    public static Material FlashMaterial
    {
        get
        {
            Host();
            return flashMat;
        }
    }

    // ---------------------------------------------------------------- 公共入口

    /// <summary>命中火花：沿命中法线喷一小束亮片，0.2 s 内收缩消失。</summary>
    public static void Spark(Vector3 position, Vector3 normal, int count, float scale = 1f)
    {
        if (count <= 0) return;
        var h = Host();
        if (h == null || sparkMat == null) return;

        for (int i = 0; i < count; i++)
        {
            var piece = h.Take(SparkPool, true, sparkMat, 0.12f * scale);
            piece.life = Random.Range(0.16f, 0.30f);
            piece.drag = 0.55f;
            Vector3 dir = (normal + Random.insideUnitSphere * 0.65f).normalized;
            piece.vel = dir * Random.Range(8f, 22f) * scale;
            piece.spin = Random.insideUnitSphere * 360f;
            piece.t.rotation = Quaternion.LookRotation(dir);
            piece.t.position = position + dir * 0.35f;
            LiveSparks.Add(piece);
        }
    }

    /// <summary>舰体崩解：按包围盒撒出若干发光残片，向外飞散并自旋，2 s 内收缩。</summary>
    public static void Debris(Vector3 center, Vector3 size, int count, float duration = 1.8f)
    {
        if (count <= 0) return;
        var h = Host();
        if (h == null || debrisMat == null) return;

        float unit = Mathf.Max(0.6f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
        for (int i = 0; i < count; i++)
        {
            var piece = h.Take(DebrisPool, false, debrisMat, Random.Range(unit * 0.10f, unit * 0.26f));
            piece.life = duration * Random.Range(0.85f, 1.25f);
            piece.drag = 0.30f;

            Vector3 start = center + new Vector3(
                Random.Range(-size.x, size.x),
                Random.Range(-size.y, size.y),
                Random.Range(-size.z, size.z)) * 0.42f;

            Vector3 dir = (start - center);
            if (dir.sqrMagnitude < 0.01f) dir = Random.onUnitSphere;
            piece.vel = dir.normalized * Random.Range(9f, 26f) + Vector3.up * Random.Range(1f, 6f);
            piece.spin = Random.onUnitSphere * Random.Range(120f, 420f);

            piece.t.position = start;
            piece.t.rotation = Random.rotation;
            piece.baseScale = new Vector3(piece.startScale, piece.startScale * 0.45f, piece.startScale * 1.6f);
            piece.t.localScale = piece.baseScale;
            LiveDebris.Add(piece);
        }
    }

    /// <summary>核心白闪（击毁瞬间的第一次爆闪）。</summary>
    public static void CoreFlash(Vector3 position, float size)
    {
        Host();
        if (flashMat == null) return;
        BurstEffect.Play(position, 0.8f * size, 7f * size, flashMat, 0.40f);
    }

    /// <summary>二次等离子云（分件飞散后补一朵扩散光球，读起来像"补刀"）。</summary>
    public static void PlasmaCloud(Vector3 position, float size, float delay)
    {
        var h = Host();
        if (h == null) return;
        h.StartCoroutine(h.PlasmaRoutine(position, size, delay));
    }

    IEnumerator PlasmaRoutine(Vector3 position, float size, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (debrisMat != null)
            BurstEffect.Play(position, 0.6f * size, 5.5f * size, debrisMat, 0.5f);
        Spark(position, Vector3.up, 6, size * 0.8f);
    }

    /// <summary>
    /// 击毁慢动作：0.12 s 的时间膨胀，让爆炸的第一次白闪被看清。带 0.9 s 冷却，停靠时不触发。
    /// </summary>
    public static void SlowMo(float duration = 0.12f)
    {
        if (slowMoRunning) return;
        if (Time.unscaledTime < nextSlowMo) return;
        if (Time.timeScale <= 0f) return;

        var h = Host();
        if (h == null) return;

        nextSlowMo = Time.unscaledTime + 0.9f;
        h.StartCoroutine(h.SlowMoRoutine(duration));
    }

    IEnumerator SlowMoRoutine(float duration)
    {
        slowMoRunning = true;
        float previous = Time.timeScale;
        Time.timeScale = 0.32f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = previous;
        slowMoRunning = false;
    }

    // ---------------------------------------------------------------- 池与驱动

    Piece Take(Stack<Piece> pool, bool spark, Material material, float scale)
    {
        Piece piece = null;
        while (pool.Count > 0)
        {
            piece = pool.Pop();
            if (piece != null && piece.t != null) break;
            piece = null;
        }

        if (piece == null)
        {
            // 残片走立方体（有翻滚体积感），火花走四边形（永远正对相机）
            var go = FxMesh.Create(spark ? "Spark" : "Debris", spark ? FxMesh.Quad() : FxMesh.Box());
            piece = new Piece { t = go.transform };
        }

        piece.t.gameObject.SetActive(true);
        piece.t.GetComponent<MeshRenderer>().sharedMaterial = material;
        piece.startScale = scale;
        piece.baseScale = Vector3.one * scale;
        piece.t.localScale = piece.baseScale;
        piece.age = 0f;
        return piece;
    }

    void Update()
    {
        Step(LiveSparks, SparkPool, 7f);
        Step(LiveDebris, DebrisPool, 0.5f);
    }

    void Step(List<Piece> list, Stack<Piece> pool, float gravity)
    {
        if (list.Count == 0) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            if (p == null || p.t == null)
            {
                list.RemoveAt(i);
                continue;
            }

            p.age += dt;
            float t = p.life > 0.0001f ? p.age / p.life : 1f;
            if (t >= 1f)
            {
                p.t.gameObject.SetActive(false);
                pool.Push(p);
                list.RemoveAt(i);
                continue;
            }

            p.vel.y -= gravity * dt;
            if (p.drag > 0f) p.vel *= Mathf.Clamp01(1f - p.drag * dt);

            p.t.position += p.vel * dt;
            p.t.Rotate(p.spin * dt, Space.Self);

            float shrink = 1f - Mathf.SmoothStep(0f, 1f, t) * 0.85f;
            p.t.localScale = p.baseScale * shrink;
        }
    }
}


