using UnityEngine;

/// <summary>
/// OnGUI 轻量图集：运行时生成圆角面板、雷达环、软光点与 1px 白纹理，
/// 用九宫格绘制替代每个面板各自的纯色矩形，保证风格统一且不引入外部资源。
/// 纹理由静态缓存，创建一次；绘制过程不产生 GC。
/// </summary>
public static class UiAtlas
{
    const int SliceSize = 48;
    const int SliceBorder = 12;

    static Texture2D white;
    static Texture2D fillSlice;
    static Texture2D borderSlice;
    static Texture2D ring;
    static Texture2D softDot;

    public static Texture2D White
    {
        get
        {
            EnsureTexture();
            return white;
        }
    }

    // ---------- 基础绘制 ----------

    public static void Fill(Rect rect, Color color)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, White);
        GUI.color = old;
    }

    public static void Frame(Rect rect, Color color, float thickness)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        thickness = Mathf.Max(1f, thickness);
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), white);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), white);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), white);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), white);
        GUI.color = old;
    }

    /// <summary>圆角面板：九宫格填充 + 细边框。</summary>
    public static void Panel(Rect rect, Color fill, Color border)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        EnsureTexture();
        NineSlice(rect, fillSlice, fill);
        NineSlice(rect, borderSlice, border);
    }

    /// <summary>条形进度：底槽 + 填充。</summary>
    public static void Bar(Rect rect, float ratio, Color fill, Color back)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        Fill(rect, back);
        float clamped = Mathf.Clamp01(ratio);
        if (clamped <= 0f) return;
        Fill(new Rect(rect.x, rect.y, rect.width * clamped, rect.height), fill);
    }

    /// <summary>目标锁定角框：只画四角，避免遮挡目标。</summary>
    public static void Bracket(Rect rect, Color color, float thickness, float arm)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        thickness = Mathf.Max(1f, thickness);
        arm = Mathf.Max(2f, arm);
        Color old = GUI.color;
        GUI.color = color;

        GUI.DrawTexture(new Rect(rect.x, rect.y, arm, thickness), white);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, arm), white);

        GUI.DrawTexture(new Rect(rect.xMax - arm, rect.y, arm, thickness), white);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, arm), white);

        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, arm, thickness), white);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - arm, thickness, arm), white);

        GUI.DrawTexture(new Rect(rect.xMax - arm, rect.yMax - thickness, arm, thickness), white);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.yMax - arm, thickness, arm), white);

        GUI.color = old;
    }

    public static void Ring(Rect rect, Color color)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        EnsureTexture();
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, ring, ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    public static void Dot(Vector2 center, float size, Color color)
    {
        if (size <= 0f) return;
        EnsureTexture();
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size),
            softDot, ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    // ---------- 九宫格 ----------

    static void NineSlice(Rect rect, Texture2D tex, Color color)
    {
        float u = SliceBorder / (float)SliceSize;
        float border = Mathf.Min(SliceBorder, Mathf.Min(rect.width, rect.height) * 0.4f);
        float innerW = rect.width - border * 2f;
        float innerH = rect.height - border * 2f;
        float uW = 1f - u * 2f;

        Color old = GUI.color;
        GUI.color = color;

        // 四角
        GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, border, border), tex, new Rect(0f, 0f, u, u));
        GUI.DrawTextureWithTexCoords(new Rect(rect.xMax - border, rect.y, border, border), tex, new Rect(1f - u, 0f, u, u));
        GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.yMax - border, border, border), tex, new Rect(0f, 1f - u, u, u));
        GUI.DrawTextureWithTexCoords(new Rect(rect.xMax - border, rect.yMax - border, border, border), tex, new Rect(1f - u, 1f - u, u, u));

        // 四边
        if (innerW > 0f)
        {
            GUI.DrawTextureWithTexCoords(new Rect(rect.x + border, rect.y, innerW, border), tex, new Rect(u, 0f, uW, u));
            GUI.DrawTextureWithTexCoords(new Rect(rect.x + border, rect.yMax - border, innerW, border), tex, new Rect(u, 1f - u, uW, u));
        }
        if (innerH > 0f)
        {
            GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y + border, border, innerH), tex, new Rect(0f, u, u, uW));
            GUI.DrawTextureWithTexCoords(new Rect(rect.xMax - border, rect.y + border, border, innerH), tex, new Rect(1f - u, u, u, uW));
        }

        // 中心
        if (innerW > 0f && innerH > 0f)
        {
            GUI.DrawTextureWithTexCoords(new Rect(rect.x + border, rect.y + border, innerW, innerH), tex,
                new Rect(u, u, uW, uW));
        }

        GUI.color = old;
    }

    // ---------- 纹理生成 ----------

    static void EnsureTexture()
    {
        if (white != null) return;

        white = NewTexture(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();

        fillSlice = MakeRoundedSlice(false);
        borderSlice = MakeRoundedSlice(true);
        ring = MakeRing(192);
        softDot = MakeSoftDot(16);
    }

    static Texture2D NewTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        return tex;
    }

    /// <summary>生成圆角矩形：fill=true 实心，false 只保留内侧 3px 描边。</summary>
    static Texture2D MakeRoundedSlice(bool border)
    {
        var tex = NewTexture(SliceSize, SliceSize);
        var pixels = new Color32[SliceSize * SliceSize];

        for (int y = 0; y < SliceSize; y++)
        {
            for (int x = 0; x < SliceSize; x++)
            {
                float distance = RoundedDistance(x + 0.5f, y + 0.5f);
                float alpha = border
                    ? Mathf.Clamp01(1.5f - Mathf.Abs(distance + 1.5f))
                    : Mathf.Clamp01(0.5f - distance);
                pixels[y * SliceSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>圆角矩形有符号距离：内部为负，边界为 0。</summary>
    static float RoundedDistance(float px, float py)
    {
        const float radius = SliceBorder;
        const float half = SliceSize * 0.5f;

        float qx = Mathf.Abs(px - half) - (half - radius);
        float qy = Mathf.Abs(py - half) - (half - radius);
        float ax = Mathf.Max(qx, 0f);
        float ay = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    /// <summary>雷达底板：外环 + 内环 + 十字准线。</summary>
    static Texture2D MakeRing(int size)
    {
        var tex = NewTexture(size, size);
        var pixels = new Color32[size * size];
        float center = size * 0.5f;
        float outer = center - 3f;
        float inner = outer - 2f;
        float mid = outer * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - center;
                float dy = y + 0.5f - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Band(distance, inner, outer);
                alpha = Mathf.Max(alpha, Band(distance, mid - 0.8f, mid + 0.8f) * 0.55f);

                // 十字准线（只画圆内部分）
                if (distance < outer)
                {
                    if (Mathf.Abs(dx) < 0.7f || Mathf.Abs(dy) < 0.7f) alpha = Mathf.Max(alpha, 0.20f);
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    static Texture2D MakeSoftDot(int size)
    {
        var tex = NewTexture(size, size);
        var pixels = new Color32[size * size];
        float center = size * 0.5f;
        float radius = center - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - center;
                float dy = y + 0.5f - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - distance / radius);
                alpha *= alpha;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    static float Band(float value, float min, float max)
    {
        return value >= min && value <= max ? 1f : 0f;
    }
}
