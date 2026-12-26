using UnityEngine;

/// <summary>
/// 战术地图共用工具：距离压缩、俯视投影、高度换算、球体/光点贴图。
/// HUD 右下角雷达与全屏星图都从这里取算法，保证两处读数一致。
/// </summary>
public static class TacticalMap
{
    /// <summary>雷达近区：这个距离以内按真实比例，之外按对数压缩。</summary>
    public const float InnerRange = 1200f;
    /// <summary>雷达外区：超过这个距离统一贴在外环，只保留方位与距离数字。</summary>
    public const float OuterRange = 12000f;

    static Texture2D sphereTex;
    static Texture2D dotTex;

    public static Color EnemyColor(string archetype)
    {
        switch (archetype)
        {
            case "corvette": return UiTheme.Danger;
            case "cruiser": return new Color(1f, 0.56f, 0.26f);
            default: return UiTheme.Violet;
        }
    }

    public static string EnemyTag(string archetype)
    {
        switch (archetype)
        {
            case "corvette": return "护卫舰";
            case "cruiser": return "巡洋舰";
            default: return "无人机";
        }
    }

    public static Color PlanetColor(PlanetDefinition def)
    {
        if (def == null) return UiTheme.Cyan;
        return Color.Lerp(def.shallow, def.land, 0.35f);
    }

    /// <summary>
    /// 把真实距离压进环半径：1200 m 以内线性（保住近处缠斗的直觉），
    /// 1200–12000 m 走对数，12000 m 以外贴外环。
    /// </summary>
    public static float CompressedRadius(float distance, float innerRadius, float fullRadius)
    {
        distance = Mathf.Max(0f, distance);
        if (distance <= InnerRange) return innerRadius * distance / InnerRange;

        float u = (distance - InnerRange) / InnerRange;
        float uMax = (OuterRange - InnerRange) / InnerRange;
        float t = Mathf.Log(1f + Mathf.Min(u, uMax)) / Mathf.Log(1f + uMax);
        return innerRadius + (fullRadius - innerRadius) * t;
    }

    /// <summary>俯视投影：世界 +X 向右、+Z 向上，中心为本地原点。</summary>
    public static Vector2 TopDown(Vector3 local, float scale, Vector2 center)
    {
        return center + new Vector2(local.x, -local.z) * scale;
    }

    /// <summary>高度差换算成屏幕像素，带上限，避免高空目标把图撑爆。</summary>
    public static float AltitudePixels(float deltaY, float pixelsPerMeter, float maxPixels)
    {
        return Mathf.Clamp(-deltaY * pixelsPerMeter, -maxPixels, maxPixels);
    }

    /// <summary>在点位下方画一根高度竖线（正上方目标为亮琥珀，下方为青蓝）。</summary>
    public static void AltitudeStem(Vector2 point, float pixels, Color color)
    {
        if (Mathf.Abs(pixels) < 2f) return;

        float top = Mathf.Min(point.y, point.y + pixels);
        float height = Mathf.Abs(pixels);
        UiAtlas.Fill(new Rect(point.x - 0.7f, top, 1.4f, height), color);

        // 末端一个小横标，读起来知道高度线朝向哪边
        float tipY = point.y + pixels;
        UiAtlas.Fill(new Rect(point.x - 3f, tipY - 0.7f, 6f, 1.4f), color);
    }

    /// <summary>球体贴图：一次性生成，左上打光 + 边缘大气微光，用 GUI.color 染色。</summary>
    public static Texture2D SphereTexture()
    {
        if (sphereTex != null) return sphereTex;

        const int size = 96;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector3 light = new Vector3(-0.55f, 0.62f, 0.78f).normalized;

        for (int y = 0; y < size; y++)
        {
            // 贴图 y 轴朝上，GUI 绘制 y 轴朝下，这里翻一次，免得高光跑到右下
            float ny = -((y / (size - 1f)) * 2f - 1f);
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (size - 1f)) * 2f - 1f;
                float r2 = nx * nx + ny * ny;

                if (r2 > 1f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - r2));
                var n = new Vector3(nx, ny, nz);
                float lambert = Mathf.Max(0f, Vector3.Dot(n, light));
                float shade = 0.16f + 0.84f * Mathf.Pow(lambert, 1.05f);
                float rim = Mathf.Pow(1f - nz, 3.2f);
                float edge = Mathf.Clamp01((1f - Mathf.Sqrt(r2)) * 14f);

                var c = new Color(
                    shade + rim * 0.22f,
                    shade + rim * 0.34f,
                    shade + rim * 0.48f,
                    Mathf.Clamp01(edge));
                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        sphereTex = tex;
        return tex;
    }

    /// <summary>柔边光点贴图，用来画目标点。</summary>
    public static Texture2D DotTexture()
    {
        if (dotTex != null) return dotTex;

        const int size = 48;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            float ny = ((y / (size - 1f)) * 2f - 1f);
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (size - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = Mathf.Clamp01((0.62f - r) / 0.42f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        dotTex = tex;
        return tex;
    }

    public static void DrawSphere(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, SphereTexture(), ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    public static void DrawDot(Vector2 center, float size, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size),
            DotTexture(), ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    /// <summary>俯视下的行星环：画成一条扁椭圆，用短线段拼，段数不多但足够读。</summary>
    public static void DrawRing(Vector2 center, float radiusX, float radiusY, Color color, float tiltDegrees)
    {
        const int segments = 56;
        float tilt = tiltDegrees * Mathf.Deg2Rad;

        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            float x = Mathf.Cos(a) * radiusX;
            float y = Mathf.Sin(a) * radiusY;

            // 绕竖直轴旋转 tilt，让环显出一点斜切立体感
            float rx = x * Mathf.Cos(tilt);
            float ry = y - x * Mathf.Sin(tilt) * 0.35f;

            UiAtlas.Fill(new Rect(center.x + rx - 1.2f, center.y + ry - 1.2f, 2.4f, 2.4f),
                UiTheme.Alpha(color, 0.65f));
        }

        // 环的内外侧淡淡描一圈，避免只有虚线
        UiAtlas.Ring(new Rect(center.x - radiusX, center.y - radiusY, radiusX * 2f, radiusY * 2f),
            UiTheme.Alpha(color, 0.28f));
    }
}
