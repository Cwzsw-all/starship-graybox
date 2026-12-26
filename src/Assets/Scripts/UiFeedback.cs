using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 卡池与编队的反馈层：屏幕上方浮动提示 + 程序生成的短音效（不依赖音频资源）。
/// 通过静态方法调用，场景中没有实例时自动降级为仅 Debug.Log。
/// </summary>
[DefaultExecutionOrder(200)]
public class UiFeedback : MonoBehaviour
{
    public static UiFeedback Instance { get; private set; }

    class ToastItem
    {
        public string text;
        public Color color;
        public float born;
        public float until;
        public float width;
    }

    readonly List<ToastItem> toasts = new List<ToastItem>();

    AudioSource source;
    AudioClip blipClip;
    AudioClip switchClip;
    AudioClip drawClip;
    AudioClip rareClip;
    AudioClip errorClip;
    AudioClip confirmClip;
    AudioClip openClip;
    AudioClip closeClip;
    AudioClip hitClip;
    AudioClip killClip;
    AudioClip damageClip;

    class DamageNumber
    {
        public Vector3 position;
        public string text;
        public Color color;
        public float born;
    }

    readonly List<DamageNumber> damageNumbers = new List<DamageNumber>();

    /// <summary>常驻击杀列表：右侧竖排，最新的在最上面，7 s 后淡出。</summary>
    class FeedItem
    {
        public string text;
        public Color color;
        public float born;
        public float until;
    }

    readonly List<FeedItem> feed = new List<FeedItem>();

    float hitMarkerUntil;
    bool hitMarkerKill;
    float damageFlash;
    Camera worldCamera;

    GUIStyle toastStyle;
    GUIStyle damageStyle;
    GUIStyle feedStyle;

    void Awake()
    {
        Instance = this;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.volume = 0.4f;

        blipClip = BuildTone("fb_blip", new[] { 880f }, 0.05f, 0f, 0.5f);
        switchClip = BuildSweep("fb_switch", 660f, 990f, 0.08f, 0.5f);
        drawClip = BuildTone("fb_draw", new[] { 660f, 880f, 1320f }, 0.06f, 0.02f, 0.55f);
        rareClip = BuildTone("fb_rare", new[] { 880f, 1108f, 1320f, 1760f }, 0.09f, 0.02f, 0.6f);
        errorClip = BuildTone("fb_error", new[] { 196f, 147f }, 0.12f, 0f, 0.6f);
        confirmClip = BuildChord("fb_confirm", new[] { 523f, 659f, 784f }, 0.26f, 0.5f);
        openClip = BuildSweep("fb_open", 440f, 660f, 0.1f, 0.45f);
        closeClip = BuildSweep("fb_close", 660f, 440f, 0.1f, 0.45f);

        // 战斗手感音：命中轻响、击杀下坠、受击低频闷响（音量压低，避免长时间射击刺耳）
        hitClip = BuildTone("fb_hit", new[] { 1480f }, 0.025f, 0f, 0.16f);
        killClip = BuildSweep("fb_kill", 520f, 110f, 0.42f, 0.42f);
        damageClip = BuildTone("fb_damage", new[] { 130f, 96f }, 0.09f, 0f, 0.42f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static Color RarityColor(string rarity)
    {
        if (rarity == "史诗") return new Color(1f, 0.83f, 0.47f);
        if (rarity == "稀有") return new Color(0.44f, 0.89f, 1f);
        return new Color(0.81f, 0.90f, 0.95f);
    }

    // ---------- 对外接口 ----------

    public static void Toast(string text, Color color, float duration = 2.6f)
    {
        if (Instance == null)
        {
            Debug.Log($"[UiFeedback] {text}");
            return;
        }
        Instance.Push(text, color, duration);
    }

    public static void Blip()
    {
        if (Instance != null) Instance.Play(Instance.blipClip);
    }

    public static void Switch()
    {
        if (Instance != null) Instance.Play(Instance.switchClip);
    }

    public static void DrawResult(ShipDefinition ship, int ownedCount)
    {
        bool rare = ship.rarity != "普通";
        Toast($"获得 {ship.displayName}（拥有 {ownedCount} 艘）", RarityColor(ship.rarity), 3.2f);
        if (Instance != null) Instance.Play(rare ? Instance.rareClip : Instance.drawClip);
    }

    public static void Error(string text)
    {
        Toast(text, new Color(1f, 0.46f, 0.38f), 2.4f);
        if (Instance != null) Instance.Play(Instance.errorClip);
    }

    public static void Confirm(string text)
    {
        Toast(text, new Color(0.62f, 1f, 0.70f), 3f);
        if (Instance != null) Instance.Play(Instance.confirmClip);
    }

    /// <summary>常驻击杀列表：战果不随 Toast 消失，右侧保留最近 5 条。</summary>
    public static void KillFeed(string text, Color color, float duration = 7f)
    {
        if (Instance == null)
        {
            Debug.Log($"[KillFeed] {text}");
            return;
        }

        Instance.feed.Add(new FeedItem
        {
            text = text,
            color = color,
            born = Time.unscaledTime,
            until = Time.unscaledTime + duration
        });

        while (Instance.feed.Count > 5) Instance.feed.RemoveAt(0);
    }

    public static void PanelOpened()
    {
        Toast($"机库整备：↑/↓ 选槽位，←/→ 换战舰，{InputBindings.KeyName(GameAction.OpenDraw)} 抽奖界面，Enter 出击", new Color(0.55f, 0.86f, 1f), 3.2f);
        if (Instance != null) Instance.Play(Instance.openClip);
    }

    /// <summary>
    /// 非机库面板打开：只出音效，不冒充机库的提示。
    /// 报价单 / 索引这类「在机库里掀开的一层」如果复用 PanelOpened()，
    /// 屏幕上会冒出一句「机库整备……Enter 出击」，和眼前的界面完全对不上。
    /// </summary>
    public static void PanelOpenedQuiet()
    {
        if (Instance != null) Instance.Play(Instance.openClip);
    }

    public static void PanelClosed()
    {
        if (Instance != null) Instance.Play(Instance.closeClip);
    }

    /// <summary>玩家炮火命中：准星括号、伤害飘字与命中/击杀音。</summary>
    public static void WeaponHit(Vector3 point, float amount, bool killed)
    {
        if (Instance == null) return;

        Instance.PushDamage(point, amount, killed);
        Instance.hitMarkerUntil = Time.unscaledTime + (killed ? 0.34f : 0.14f);
        Instance.hitMarkerKill = killed;
        Instance.Play(killed ? Instance.killClip : Instance.hitClip);
    }

    /// <summary>玩家被命中：屏幕边缘红闪与受击音（镜头抖动由 PlayerDefense 触发）。</summary>
    public static void Damage(float amount)
    {
        if (Instance == null) return;

        Instance.damageFlash = Mathf.Clamp01(Instance.damageFlash + 0.5f);
        Instance.Play(Instance.damageClip);
    }

    // ---------- 内部实现 ----------

    void Push(string text, Color color, float duration)
    {
        toasts.Add(new ToastItem
        {
            text = text,
            color = color,
            born = Time.unscaledTime,
            until = Time.unscaledTime + duration,
            width = 0f
        });

        // 最多同时保留 3 条
        while (toasts.Count > 3) toasts.RemoveAt(0);
    }

    void Play(AudioClip clip)
    {
        if (source != null && clip != null) source.PlayOneShot(clip);
    }

    void PushDamage(Vector3 point, float amount, bool killed)
    {
        damageNumbers.Add(new DamageNumber
        {
            position = point + Random.insideUnitSphere * 0.8f,
            text = killed ? $"击毁 {Mathf.RoundToInt(amount)}" : Mathf.RoundToInt(amount).ToString(),
            color = killed ? new Color(1f, 0.83f, 0.47f) : new Color(0.85f, 0.95f, 1f),
            born = Time.unscaledTime
        });

        while (damageNumbers.Count > 24) damageNumbers.RemoveAt(0);
    }

    /// <summary>伤害飘字：世界坐标投影到屏幕，向上飘并淡出。</summary>
    void DrawDamageNumbers(float scale)
    {
        if (damageNumbers.Count == 0) return;

        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null)
        {
            damageNumbers.Clear();
            return;
        }

        for (int i = damageNumbers.Count - 1; i >= 0; i--)
        {
            var number = damageNumbers[i];
            float age = Time.unscaledTime - number.born;
            if (age > 0.9f)
            {
                damageNumbers.RemoveAt(i);
                continue;
            }

            Vector3 screen = worldCamera.WorldToScreenPoint(number.position);
            if (screen.z <= 0f) continue;

            float alpha = 1f - age / 0.9f;
            float x = screen.x / scale;
            float y = Screen.height / scale - screen.y / scale - age * 58f;
            GUI.color = new Color(number.color.r, number.color.g, number.color.b, alpha);
            GUI.Label(new Rect(x - 80f, y - 12f, 160f, 24f), number.text, damageStyle);
            GUI.color = Color.white;
        }
    }

    /// <summary>准星命中标记：四角括号，击杀时变为更大的金色标记。</summary>
    void DrawHitMarker(float vw, float vh)
    {
        if (Time.unscaledTime >= hitMarkerUntil) return;

        float cx = vw * 0.5f;
        float cy = vh * 0.5f;
        float gap = hitMarkerKill ? 15f : 11f;
        float len = hitMarkerKill ? 11f : 7f;

        GUI.color = hitMarkerKill
            ? new Color(1f, 0.80f, 0.38f, 0.95f)
            : new Color(0.82f, 0.94f, 1f, 0.85f);

        GUI.DrawTexture(new Rect(cx - gap - len, cy - gap, len, 2f), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx - gap, cy - gap - len, 2f, len), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx + gap, cy - gap, len, 2f), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx + gap, cy - gap - len, 2f, len), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx - gap - len, cy + gap, len, 2f), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx - gap, cy + gap, 2f, len), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx + gap, cy + gap, len, 2f), UiAtlas.White);
        GUI.DrawTexture(new Rect(cx + gap, cy + gap, 2f, len), UiAtlas.White);

        GUI.color = Color.white;
    }

    /// <summary>受击时屏幕四边红色渐隐，替代全屏遮挡。</summary>
    void DrawDamageFlash(float vw, float vh)
    {
        if (damageFlash <= 0f) return;

        damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 2.2f);

        float alpha = damageFlash * 0.42f;
        float thick = 48f;

        UiAtlas.Fill(new Rect(0f, 0f, vw, thick), new Color(1f, 0.18f, 0.12f, alpha));
        UiAtlas.Fill(new Rect(0f, vh - thick, vw, thick), new Color(1f, 0.18f, 0.12f, alpha));
        UiAtlas.Fill(new Rect(0f, 0f, thick, vh), new Color(1f, 0.18f, 0.12f, alpha));
        UiAtlas.Fill(new Rect(vw - thick, 0f, thick, vh), new Color(1f, 0.18f, 0.12f, alpha));
    }

    void OnGUI()
    {
        EnsureStyle();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        DrawDamageFlash(vw, vh);
        DrawDamageNumbers(scale);
        DrawHitMarker(vw, vh);
        DrawToasts(vw);
        DrawKillFeed(vw);

        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }

    void DrawToasts(float vw)
    {
        if (toasts.Count == 0) return;

        // 顶部整条被功能键（真实像素到 ~158）和 Boss 血条占着，Toast 改到底部居中、
        // 落在编队槽位条（真实 y ≈ 780）上方，多条时向上叠，不会压住任何常驻 UI。
        const float baseY = 872f;
        int row = 0;
        for (int i = toasts.Count - 1; i >= 0; i--, row++)
        {
            var toast = toasts[i];
            float remain = toast.until - Time.unscaledTime;
            if (remain <= 0f)
            {
                toasts.RemoveAt(i);
                continue;
            }

            float fadeIn = Mathf.Clamp01((Time.unscaledTime - toast.born) / 0.15f);
            float fadeOut = Mathf.Clamp01(remain / 0.5f);
            float alpha = Mathf.Min(fadeIn, fadeOut);

            if (toast.width <= 0f)
            {
                toast.width = Mathf.Min(1100f, toastStyle.CalcSize(new GUIContent(toast.text)).x + 40f);
            }
            float w = toast.width;
            float x = (vw - w) * 0.5f;
            float y = baseY - row * 44f;
            var rect = new Rect(x, y, w, 36f);

            UiAtlas.Panel(rect,
                new Color(0.02f, 0.05f, 0.09f, 0.88f * alpha),
                new Color(0.20f, 0.45f, 0.62f, 0.85f * alpha));
            UiAtlas.Fill(new Rect(x + 8f, y, w - 16f, 2f),
                new Color(toast.color.r, toast.color.g, toast.color.b, 0.9f * alpha));

            GUI.color = new Color(toast.color.r, toast.color.g, toast.color.b, alpha);
            GUI.Label(new Rect(x, y + 7f, w, 24f), toast.text, toastStyle);
        }
    }

    /// <summary>常驻击杀列表：右侧竖排（任务目标卡下方），最新一条在最上面。</summary>
    void DrawKillFeed(float vw)
    {
        if (feed.Count == 0) return;

        const float w = 268f;
        const float rowH = 26f;
        const float gap = 4f;
        float x = vw - 16f - w;
        float y = 16f + 132f + 12f;

        for (int i = feed.Count - 1, row = 0; i >= 0; i--, row++)
        {
            var item = feed[i];
            float remain = item.until - Time.unscaledTime;
            if (remain <= 0f)
            {
                feed.RemoveAt(i);
                continue;
            }

            float fadeIn = Mathf.Clamp01((Time.unscaledTime - item.born) / 0.12f);
            float fadeOut = Mathf.Clamp01(remain / 0.8f);
            float alpha = Mathf.Min(fadeIn, fadeOut);
            float ry = y + row * (rowH + gap);

            // 战果条：深底 + 左侧品色竖条。刻意不用九宫格面板，24~26 px 高的行会被边框吃掉大半
            UiAtlas.Fill(new Rect(x, ry, w, rowH), new Color(0.02f, 0.05f, 0.08f, 0.82f * alpha));
            UiAtlas.Fill(new Rect(x, ry, w, 1f), new Color(0.24f, 0.42f, 0.55f, 0.60f * alpha));
            UiAtlas.Fill(new Rect(x, ry + 3f, 3f, rowH - 6f),
                new Color(item.color.r, item.color.g, item.color.b, 0.95f * alpha));

            GUI.color = new Color(item.color.r, item.color.g, item.color.b, alpha);
            GUI.Label(new Rect(x + 12f, ry + 2f, w - 20f, rowH - 4f), item.text, feedStyle);
        }

        GUI.color = Color.white;
    }

    void EnsureStyle()
    {
        if (toastStyle != null) return;
        toastStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true,
            normal = { textColor = Color.white }
        };

        damageStyle = new GUIStyle(toastStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter
        };

        feedStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            richText = true,
            normal = { textColor = Color.white }
        };
    }

    AudioClip BuildTone(string name, float[] freqs, float toneDuration, float gap, float volume)
    {
        const int rate = 44100;
        int segment = Mathf.CeilToInt((toneDuration + gap) * rate);
        int toneSamples = Mathf.CeilToInt(toneDuration * rate);
        int total = segment * freqs.Length;
        var data = new float[total];

        for (int n = 0; n < freqs.Length; n++)
        {
            int start = n * segment;
            for (int i = 0; i < toneSamples; i++)
            {
                float t = (float)i / rate;
                float attack = Mathf.Clamp01(i / (rate * 0.006f));
                float decay = Mathf.Pow(1f - (float)i / toneSamples, 1.6f);
                float s = Mathf.Sin(2f * Mathf.PI * freqs[n] * t);
                s += 0.3f * Mathf.Sin(4f * Mathf.PI * freqs[n] * t);
                data[start + i] = s * attack * decay * volume * 0.5f;
            }
        }

        return MakeClip(name, data, rate);
    }

    AudioClip BuildSweep(string name, float from, float to, float duration, float volume)
    {
        const int rate = 44100;
        int length = Mathf.CeilToInt(duration * rate);
        var data = new float[length];
        float phase = 0f;

        for (int i = 0; i < length; i++)
        {
            float k = (float)i / length;
            float f = Mathf.Lerp(from, to, k);
            phase += 2f * Mathf.PI * f / rate;
            float env = Mathf.Sin(Mathf.PI * k);
            data[i] = Mathf.Sin(phase) * env * volume * 0.5f;
        }

        return MakeClip(name, data, rate);
    }

    AudioClip BuildChord(string name, float[] freqs, float duration, float volume)
    {
        const int rate = 44100;
        int length = Mathf.CeilToInt(duration * rate);
        var data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Pow(1f - (float)i / length, 2f) * Mathf.Clamp01(i / (rate * 0.008f));

            float s = 0f;
            foreach (float f in freqs) s += Mathf.Sin(2f * Mathf.PI * f * t);
            data[i] = s / freqs.Length * env * volume;
        }

        return MakeClip(name, data, rate);
    }

    AudioClip MakeClip(string name, float[] data, int rate)
    {
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
