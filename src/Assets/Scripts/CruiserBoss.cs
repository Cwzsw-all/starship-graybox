using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 重型巡洋舰的"三段式 Boss"：血条分三段，跌破 66% / 33% 各触发一次阶段切换演出，
/// 同时提升该舰火力与压迫距离，让 52 m 的舰体在战斗里有一个明确的"越打越凶"节奏。
/// 只挂在 archetype = cruiser 的目标上（由 EnemyArmada 装配）。
/// </summary>
[DefaultExecutionOrder(130)]
public class CruiserBoss : MonoBehaviour
{
    static readonly List<CruiserBoss> all = new List<CruiserBoss>();

    /// <summary>HUD 只画离玩家最近的那一艘，避免多艘重巡时血条叠在一起。</summary>
    public static CruiserBoss Current { get; private set; }

    static readonly string[] PhaseNames = { "装甲完整", "装甲剥离", "结构崩解" };
    static readonly float[] Thresholds = { 0.66f, 0.33f };
    const float PickRange = 2600f;

    TargetDrone drone;
    EnemyPilot pilot;
    float baseSpeed;
    float baseStandoff;

    int phase;
    float lastRatio = 1f;
    static float nextPick;

    string title = "重型巡洋舰";
    string code = "破晓";

    GUIStyle titleStyle, smallStyle, smallRight;

    public int Phase => phase;
    public float HealthRatio => drone != null && drone.maxHealth > 0f
        ? Mathf.Clamp01(drone.Health / drone.maxHealth) : 0f;

    void Awake()
    {
        drone = GetComponent<TargetDrone>();
        pilot = GetComponent<EnemyPilot>();

        if (pilot != null)
        {
            baseSpeed = pilot.speed;
            baseStandoff = pilot.standoff;
        }

        var profile = GetComponent<EnemyProfile>();
        if (profile != null)
        {
            GameData.EnsureLoaded();
            var record = GameData.FindEnemy(profile.archetype);
            if (record != null && !string.IsNullOrEmpty(record.displayName)) title = record.displayName;
        }

        phase = 0;
        lastRatio = HealthRatio;
    }

    void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    void OnDisable()
    {
        all.Remove(this);
        if (Current == this) Current = null;
    }

    void Update()
    {
        if (drone == null) return;

        float ratio = HealthRatio;

        // 重生 / 换阶段补满：回到完整装甲，狂暴倍率一起清掉
        if (drone.IsAlive && ratio > lastRatio + 0.05f && phase > 0)
        {
            ResetPhases();
            ratio = HealthRatio;
        }

        if (drone.IsAlive)
        {
            while (phase < Thresholds.Length && ratio <= Thresholds[phase])
            {
                EnterPhase(phase + 1);
            }
        }

        lastRatio = ratio;
        PickCurrent();
    }

    void ResetPhases()
    {
        phase = 0;
        var heavy = GetComponent<HeavyWeapon>();
        if (heavy != null) heavy.SetEnrage(1f);
        var burst = GetComponent<EnemyWeapon>();
        if (burst != null) burst.SetEnrage(1f);
        if (pilot != null)
        {
            pilot.speed = baseSpeed;
            pilot.standoff = baseStandoff;
        }
        Debug.Log($"[CruiserBoss] {name} 装甲恢复，回到第 1 段");
    }

    /// <summary>阶段切换：白闪 + 冲击环 + 镜头抖 + 短促慢放，再把火力与逼近距离顶上去。</summary>
    void EnterPhase(int p)
    {
        phase = p;
        Vector3 at = transform.position;

        CombatFx.CoreFlash(at, 3.4f);
        BurstEffect.Play(at, 12f, 96f, CombatFx.FlashMaterial, 0.34f);
        CombatFx.Spark(at, Vector3.up, 10, 3.2f);
        ChaseCamera.Shake(0.5f + 0.2f * p);
        CombatFx.SlowMo(0.08f);

        float enrage = 1f + 0.22f * p;
        var heavy = GetComponent<HeavyWeapon>();
        if (heavy != null) heavy.SetEnrage(enrage);
        var burst = GetComponent<EnemyWeapon>();
        if (burst != null) burst.SetEnrage(enrage);

        if (pilot != null)
        {
            pilot.speed = baseSpeed * (1f + 0.10f * p);
            pilot.standoff = Mathf.Max(150f, baseStandoff - 32f * p);
        }

        string msg = p == 1 ? "重巡装甲剥离 · 火力压制升级" : "重巡结构崩解 · 拼死反扑";
        UiFeedback.Toast(msg, new Color(1f, 0.56f, 0.34f), 2.4f);
        StoryDirector.BossPhase(p);
        Debug.Log($"[CruiserBoss] {name} 进入第 {p + 1} 段：{PhaseNames[p]}，HP {HealthRatio:P0}，火力 ×{enrage:0.00}");
    }

    static void PickCurrent()
    {
        if (Time.unscaledTime < nextPick) return;
        nextPick = Time.unscaledTime + 0.4f;

        var player = PlayerLoadout.Instance;
        Vector3 from = player != null ? player.transform.position
            : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);

        CruiserBoss best = null;
        float bestDistance = PickRange;
        for (int i = 0; i < all.Count; i++)
        {
            var boss = all[i];
            if (boss == null || boss.drone == null) continue;
            if (!boss.drone.IsAlive || !boss.gameObject.activeInHierarchy) continue;

            float distance = Vector3.Distance(from, boss.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = boss;
            }
        }

        Current = best;
    }

    // ---------------- HUD ----------------

    void OnGUI()
    {
        if (Current != this || drone == null || !drone.IsAlive) return;
        if (BootScreen.IsOpen || PauseMenu.IsOpen) return;
        if (ShipViewerScreen.IsOpen || StarMapScreen.IsOpen || PlanetLogScreen.IsOpen) return;

        UiFont.ApplySkin();
        EnsureStyles();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        const float width = 640f;
        const float height = 76f;
        float x = (vw - width) * 0.5f;
        const float y = 196f;

        var rect = new Rect(x, y, width, height);
        UiAtlas.Panel(rect, new Color(0.03f, 0.05f, 0.08f, 0.90f), UiTheme.Alpha(UiTheme.Amber, 0.62f));
        UiAtlas.Fill(new Rect(x + 10f, y, width - 20f, 2f), UiTheme.Alpha(UiTheme.Amber, 0.92f));

        GUI.Label(new Rect(x + 14f, y + 5f, 340f, 22f), $"{title} · {code}", titleStyle);

        string phaseText = PhaseNames[Mathf.Clamp(phase, 0, PhaseNames.Length - 1)];
        GUI.Label(new Rect(x + width - 214f, y + 6f, 200f, 20f), phaseText,
            phase == 0 ? smallRight : titleStyle);

        // 三段血条：一条连续底条 + 两个 1/3、2/3 刻度，刻度就是"还剩几段"的读数
        const int segments = 3;
        float barX = x + 14f;
        float barY = y + 32f;
        float barW = width - 28f;
        const float barH = 12f;

        float ratio = HealthRatio;
        UiAtlas.Fill(new Rect(barX, barY, barW, barH), UiTheme.Alpha(UiTheme.Armor, 0.95f));

        Color fillColor = ratio > 0.666f
            ? new Color(1f, 0.78f, 0.38f)
            : (ratio > 0.333f ? new Color(1f, 0.60f, 0.32f) : new Color(1f, 0.40f, 0.30f));
        UiAtlas.Fill(new Rect(barX, barY, barW * Mathf.Clamp01(ratio), barH), fillColor);

        for (int i = 1; i < segments; i++)
        {
            float tickX = barX + barW * (i / (float)segments);
            UiAtlas.Fill(new Rect(tickX - 1f, barY - 3f, 2f, barH + 6f), UiTheme.Alpha(UiTheme.PanelBackdrop, 0.95f));
        }

        GUI.Label(new Rect(x + 14f, barY + 16f, 320f, 20f),
            $"结构 {Mathf.CeilToInt(drone.Health)} / {Mathf.CeilToInt(drone.maxHealth)}", smallStyle);

        float distance = Vector3.Distance(drone.transform.position,
            Camera.main != null ? Camera.main.transform.position : drone.transform.position);
        GUI.Label(new Rect(x + width - 214f, barY + 16f, 200f, 20f),
            $"距离 {distance:N0} m", smallRight);

        GUI.matrix = oldMatrix;
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            richText = true,
            normal = { textColor = new Color(1f, 0.80f, 0.50f) }
        };

        smallStyle = new GUIStyle(titleStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Normal,
            normal = { textColor = UiTheme.TextSecondary }
        };

        smallRight = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleRight };
    }
}
