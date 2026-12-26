using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 机库舰船预览：完全用程序化贴图（Texture2D）绘制飞船停在机库泊位的画面。
/// 不再依赖 3D 模型与相机，避免模型过扁/过暗导致不可见的问题。
/// 画面包括：深色机库背景、透视地板、发光停机垫、飞船侧影、引导灯与光晕。
/// </summary>
public class ShipPreviewStage
{
    const int TexSize = 512;

    public Texture Texture { get; private set; }
    public bool HasModel => !string.IsNullOrEmpty(currentId);

    Texture2D texture;
    Color32[] pixels;
    string currentId = "";

    /// <summary>首次打开机库时创建贴图，之后复用。</summary>
    public void EnsureCreated()
    {
        if (texture != null) return;

        texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        pixels = new Color32[TexSize * TexSize];
        Texture = texture;
    }

    /// <summary>绘制指定型号的舰船停在机库泊位的画面。</summary>
    public void Show(string shipId)
    {
        EnsureCreated();

        if (shipId == currentId) return;
        currentId = shipId;
        Render(shipId);
    }

    public void Tick(float unscaledDelta)
    {
    }

    public void Hide()
    {
    }

    public void Dispose()
    {
        if (texture != null)
        {
            Object.Destroy(texture);
            texture = null;
            Texture = null;
        }
        pixels = null;
        currentId = "";
    }

    // ---------- 程序化绘制 ----------

    void Render(string shipId)
    {
        // 背景
        DrawBackground();

        // 透视地板与网格
        DrawFloor();

        // 停机垫
        DrawLandingPad();

        // 飞船
        DrawShip(shipId);

        // 顶部与两侧灯光
        DrawLights();

        texture.SetPixels32(pixels);
        texture.Apply(false);
    }

    void DrawBackground()
    {
        // 从上到下深色渐变：顶部近黑，底部（地板线附近）略偏深蓝
        for (int y = 0; y < TexSize; y++)
        {
            float t = y / (float)(TexSize - 1);
            // y=0 是底部（Unity 纹理坐标），y=TexSize-1 是顶部
            // 顶部更暗
            float topDark = Mathf.Lerp(0.06f, 0.015f, t);
            Color c = new Color(topDark * 0.5f, topDark * 0.7f, topDark * 1.1f, 1f);
            for (int x = 0; x < TexSize; x++)
            {
                pixels[y * TexSize + x] = c;
            }
        }
    }

    void DrawFloor()
    {
        // 地板占下半部分，y < 260 为地板区域（纹理坐标 y 从底部算起）
        int floorTop = TexSize / 2; // 256
        Color32 floorBase = new Color32(18, 24, 32, 255);
        Color32 floorDark = new Color32(8, 12, 18, 255);

        for (int y = 0; y < floorTop; y++)
        {
            float t = y / (float)floorTop; // 0=底部, 1=地板顶线（消失线）
            // 透视：越靠近消失线越暗
            Color32 c = Color32.Lerp(floorBase, floorDark, t);
            for (int x = 0; x < TexSize; x++)
            {
                pixels[y * TexSize + x] = c;
            }
        }

        // 地板网格线（透视线，向中心消失点汇聚）
        int vanishX = TexSize / 2;
        int vanishY = floorTop;
        Color32 gridColor = new Color32(40, 70, 90, 140);

        // 横向网格线（等距透视）
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 7f;
            // 透视压缩：靠近消失线的线间距更小
            int lineY = Mathf.RoundToInt(Mathf.Pow(t, 1.6f) * floorTop);
            if (lineY >= floorTop) continue;
            int thickness = Mathf.Max(1, Mathf.RoundToInt(1.5f - t));
            for (int x = 0; x < TexSize; x++)
            {
                for (int dy = 0; dy < thickness; dy++)
                {
                    int py = lineY + dy;
                    if (py >= 0 && py < TexSize)
                        pixels[py * TexSize + x] = gridColor;
                }
            }
        }

        // 纵向透视线（从底部边缘到消失点）
        for (int i = -4; i <= 4; i++)
        {
            if (i == 0) continue;
            int startX = vanishX + i * 70;
            DrawLine(startX, 0, vanishX, vanishY, new Color32(35, 60, 80, 100), 1);
        }

        // 地板两侧引导灯带
        DrawLine(TexSize / 2 - 130, 0, vanishX - 18, vanishY, new Color32(80, 200, 255, 200), 2);
        DrawLine(TexSize / 2 + 130, 0, vanishX + 18, vanishY, new Color32(80, 200, 255, 200), 2);
    }

    void DrawLandingPad()
    {
        // 停机垫：椭圆（透视效果），中心在画面中下方
        int cx = TexSize / 2;
        int cy = 150;
        int rx = 150;
        int ry = 55;

        // 垫子底色
        Color32 padDark = new Color32(25, 35, 45, 255);
        FillEllipse(cx, cy, rx, ry, padDark);

        // 发光边缘
        Color32 glow = new Color32(70, 180, 220, 255);
        DrawEllipse(cx, cy, rx, ry, glow, 2);
        DrawEllipse(cx, cy, rx - 8, ry - 4, new Color32(50, 130, 170, 200), 1);

        // 中心十字标记
        DrawLine(cx - 40, cy, cx + 40, cy, new Color32(120, 220, 255, 220), 2);
        DrawLine(cx, cy - 16, cx, cy + 16, new Color32(120, 220, 255, 220), 2);

        // 四角引导灯
        Color32 amber = new Color32(255, 170, 60, 255);
        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            float rad = angle * Mathf.Deg2Rad;
            int lx = cx + Mathf.RoundToInt(Mathf.Cos(rad) * (rx - 10));
            int ly = cy + Mathf.RoundToInt(Mathf.Sin(rad) * (ry - 4));
            FillCircle(lx, ly, 5, amber);
        }
    }

    void DrawShip(string shipId)
    {
        var sil = ShipSilhouette.Get(shipId);
        if (sil == null) return;

        // 飞船停在停机垫上，中心略高于垫子中心（y 更大）
        int cx = TexSize / 2;
        int cy = 150 + 12;
        // 按型号尺寸缩放舰长
        float length = 220f * sil.scale;
        float height = length * 0.32f;

        // 先画发光轮廓（外扩）
        DrawPolygon(sil.outline, cx, cy, length, height, sil.glow, true, 3);
        // 再画主体
        DrawPolygon(sil.outline, cx, cy, length, height, sil.body, false, 0);
        // 高光顶线
        DrawPolygonTopHighlight(sil.outline, cx, cy, length, height, sil.highlight);

        // 引擎光（尾部，右侧）
        int engineX = cx + Mathf.RoundToInt(length * 0.42f);
        int engineY = cy;
        FillCircle(engineX, engineY, 8, new Color32(120, 200, 255, 255));
        FillCircle(engineX, engineY, 4, new Color32(220, 240, 255, 255));
    }

    void DrawLights()
    {
        // 顶部中央柔光
        int cx = TexSize / 2;
        for (int r = 120; r > 0; r -= 2)
        {
            byte a = (byte)(30 * (1f - r / 120f));
            DrawCircle(cx, TexSize - 60, r, new Color32(120, 160, 200, a));
        }

        // 门框顶部危险条
        for (int x = cx - 120; x <= cx + 120; x++)
        {
            for (int dy = 0; dy < 6; dy++)
            {
                int y = TexSize - 100 + dy;
                if (y >= 0 && y < TexSize)
                {
                    float t = (x - (cx - 120)) / 240f;
                    bool on = Mathf.FloorToInt(t * 12) % 2 == 0;
                    pixels[y * TexSize + x] = on
                        ? new Color32(255, 180, 50, 255)
                        : new Color32(40, 30, 20, 255);
                }
            }
        }

        // 两侧墙面发光带
        Color32 wallGlow = new Color32(60, 160, 200, 180);
        for (int y = 200; y < TexSize - 110; y++)
        {
            for (int dx = 0; dx < 3; dx++)
            {
                if (80 + dx < TexSize) pixels[y * TexSize + 80 + dx] = wallGlow;
                if (TexSize - 81 - dx >= 0) pixels[y * TexSize + TexSize - 81 - dx] = wallGlow;
            }
        }
    }

    // ---------- 像素绘制工具 ----------

    void DrawLine(int x0, int y0, int x1, int y1, Color32 color, int thickness)
    {
        int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        if (steps == 0)
        {
            SetPixel(x0, y0, color);
            return;
        }
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
            int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            for (int dy = -thickness / 2; dy <= thickness / 2; dy++)
            {
                for (int dx = -thickness / 2; dx <= thickness / 2; dx++)
                {
                    SetPixel(x + dx, y + dy, color);
                }
            }
        }
    }

    void DrawEllipse(int cx, int cy, int rx, int ry, Color32 color, int thickness)
    {
        int steps = Mathf.Max(rx, ry) * 4;
        for (int i = 0; i < steps; i++)
        {
            float a = i / (float)steps * Mathf.PI * 2f;
            int x = cx + Mathf.RoundToInt(Mathf.Cos(a) * rx);
            int y = cy + Mathf.RoundToInt(Mathf.Sin(a) * ry);
            for (int dy = -thickness; dy <= thickness; dy++)
            {
                for (int dx = -thickness; dx <= thickness; dx++)
                {
                    if (dx * dx + dy * dy <= thickness * thickness)
                        SetPixel(x + dx, y + dy, color);
                }
            }
        }
    }

    void FillEllipse(int cx, int cy, int rx, int ry, Color32 color)
    {
        for (int y = -ry; y <= ry; y++)
        {
            int half = Mathf.RoundToInt(rx * Mathf.Sqrt(1f - (y * y) / (float)(ry * ry)));
            for (int x = -half; x <= half; x++)
            {
                SetPixel(cx + x, cy + y, color);
            }
        }
    }

    void DrawCircle(int cx, int cy, int r, Color32 color)
    {
        for (int y = -r; y <= r; y++)
        {
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y <= r * r)
                    SetPixel(cx + x, cy + y, color);
            }
        }
    }

    void FillCircle(int cx, int cy, int r, Color32 color)
    {
        DrawCircle(cx, cy, r, color);
    }

    /// <summary>绘制多边形，glow 模式下只画边缘外扩发光。</summary>
    void DrawPolygon(Vector2[] points, int cx, int cy, float length, float height,
        Color32 color, bool glow, int glowRadius)
    {
        if (points == null || points.Length < 3) return;

        // 变换到屏幕坐标
        var screen = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            screen[i] = new Vector2(
                cx + points[i].x * length,
                cy + points[i].y * height);
        }

        if (glow)
        {
            // 发光：画多边形边缘并外扩
            for (int i = 0; i < screen.Length; i++)
            {
                int j = (i + 1) % screen.Length;
                DrawLineGlow(
                    Mathf.RoundToInt(screen[i].x), Mathf.RoundToInt(screen[i].y),
                    Mathf.RoundToInt(screen[j].x), Mathf.RoundToInt(screen[j].y),
                    color, glowRadius);
            }
        }
        else
        {
            FillPolygon(screen, color);
        }
    }

    void DrawPolygonTopHighlight(Vector2[] points, int cx, int cy, float length, float height, Color32 color)
    {
        if (points == null || points.Length < 3) return;
        // 只画上半部分边缘作为高光
        var screen = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            screen[i] = new Vector2(
                cx + points[i].x * length,
                cy + points[i].y * height);
        }
        for (int i = 0; i < screen.Length; i++)
        {
            int j = (i + 1) % screen.Length;
            // 只画 y 较小的边（上半部分，纹理坐标 y 越小越靠下？不对）
            // 这里 y 是纹理坐标，cy 是中心，points.y 负为上
            if (points[i].y < 0.02f || points[j].y < 0.02f)
            {
                DrawLine(
                    Mathf.RoundToInt(screen[i].x), Mathf.RoundToInt(screen[i].y),
                    Mathf.RoundToInt(screen[j].x), Mathf.RoundToInt(screen[j].y),
                    color, 1);
            }
        }
    }

    void DrawLineGlow(int x0, int y0, int x1, int y1, Color32 color, int radius)
    {
        int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        if (steps == 0)
        {
            DrawCircle(x0, y0, radius, color);
            return;
        }
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
            int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            DrawCircle(x, y, radius, color);
        }
    }

    /// <summary>射线法填充多边形：对包围盒内每个像素判断是否在多边形内。</summary>
    void FillPolygon(Vector2[] pts, Color32 color)
    {
        if (pts == null || pts.Length < 3) return;

        float minX = pts[0].x, maxX = pts[0].x, minY = pts[0].y, maxY = pts[0].y;
        for (int i = 1; i < pts.Length; i++)
        {
            if (pts[i].x < minX) minX = pts[i].x;
            if (pts[i].x > maxX) maxX = pts[i].x;
            if (pts[i].y < minY) minY = pts[i].y;
            if (pts[i].y > maxY) maxY = pts[i].y;
        }

        int x0 = Mathf.FloorToInt(minX);
        int x1 = Mathf.CeilToInt(maxX);
        int y0 = Mathf.FloorToInt(minY);
        int y1 = Mathf.CeilToInt(maxY);

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (PointInPolygon(x + 0.5f, y + 0.5f, pts))
                {
                    SetPixel(x, y, color);
                }
            }
        }
    }

    static bool PointInPolygon(float px, float py, Vector2[] pts)
    {
        bool inside = false;
        for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
        {
            float xi = pts[i].x, yi = pts[i].y;
            float xj = pts[j].x, yj = pts[j].y;
            bool intersect = ((yi > py) != (yj > py))
                && (px < (xj - xi) * (py - yi) / (yj - yi) + xi);
            if (intersect) inside = !inside;
        }
        return inside;
    }

    void SetPixel(int x, int y, Color32 color)
    {
        if (x < 0 || x >= TexSize || y < 0 || y >= TexSize) return;
        // 半透明混合
        if (color.a < 255)
        {
            int idx = y * TexSize + x;
            Color32 dst = pixels[idx];
            float a = color.a / 255f;
            pixels[idx] = new Color32(
                (byte)(color.r * a + dst.r * (1 - a)),
                (byte)(color.g * a + dst.g * (1 - a)),
                (byte)(color.b * a + dst.b * (1 - a)),
                255);
        }
        else
        {
            pixels[y * TexSize + x] = color;
        }
    }

    // ---------- 飞船侧影数据 ----------

    class ShipSilhouette
    {
        public Vector2[] outline;
        public Color32 body;
        public Color32 glow;
        public Color32 highlight;
        public float scale;

        public static ShipSilhouette Get(string id)
        {
            switch (id)
            {
                case "dawnstar": return Dawnstar();
                case "spearhead": return Spearhead();
                case "bulwark": return Bulwark();
                case "titan": return Titan();
                case "swarm": return Swarm();
                case "daybreak": return Daybreak();
                default: return Dawnstar();
            }
        }

        // 坐标：x ∈ [-0.5, 0.5] 舰长方向（舰首 -0.5 在左），y ∈ [-0.5, 0.5] 高度（负为上）
        static ShipSilhouette Dawnstar() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.5f, 0f),
                new Vector2(-0.35f, -0.12f),
                new Vector2(-0.1f, -0.18f),
                new Vector2(0.15f, -0.16f),
                new Vector2(0.35f, -0.1f),
                new Vector2(0.5f, -0.04f),
                new Vector2(0.5f, 0.04f),
                new Vector2(0.35f, 0.1f),
                new Vector2(0.15f, 0.16f),
                new Vector2(-0.1f, 0.18f),
                new Vector2(-0.35f, 0.12f),
            },
            body = new Color32(150, 165, 180, 255),
            glow = new Color32(90, 140, 180, 220),
            highlight = new Color32(200, 220, 240, 255),
            scale = 0.85f,
        };

        static ShipSilhouette Spearhead() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.5f, 0f),
                new Vector2(-0.3f, -0.08f),
                new Vector2(-0.05f, -0.16f),
                new Vector2(0.2f, -0.2f),
                new Vector2(0.4f, -0.16f),
                new Vector2(0.5f, -0.08f),
                new Vector2(0.5f, 0.08f),
                new Vector2(0.4f, 0.16f),
                new Vector2(0.2f, 0.2f),
                new Vector2(-0.05f, 0.16f),
                new Vector2(-0.3f, 0.08f),
            },
            body = new Color32(160, 170, 185, 255),
            glow = new Color32(100, 150, 190, 220),
            highlight = new Color32(210, 225, 245, 255),
            scale = 0.95f,
        };

        static ShipSilhouette Bulwark() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.45f, -0.06f),
                new Vector2(-0.3f, -0.22f),
                new Vector2(0f, -0.26f),
                new Vector2(0.3f, -0.24f),
                new Vector2(0.45f, -0.14f),
                new Vector2(0.5f, -0.04f),
                new Vector2(0.5f, 0.04f),
                new Vector2(0.45f, 0.14f),
                new Vector2(0.3f, 0.24f),
                new Vector2(0f, 0.26f),
                new Vector2(-0.3f, 0.22f),
                new Vector2(-0.45f, 0.06f),
            },
            body = new Color32(120, 170, 200, 255),
            glow = new Color32(60, 180, 220, 220),
            highlight = new Color32(180, 230, 255, 255),
            scale = 1.05f,
        };

        static ShipSilhouette Titan() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.5f, -0.1f),
                new Vector2(-0.35f, -0.28f),
                new Vector2(-0.1f, -0.34f),
                new Vector2(0.15f, -0.32f),
                new Vector2(0.35f, -0.24f),
                new Vector2(0.5f, -0.1f),
                new Vector2(0.5f, 0.1f),
                new Vector2(0.35f, 0.24f),
                new Vector2(0.15f, 0.32f),
                new Vector2(-0.1f, 0.34f),
                new Vector2(-0.35f, 0.28f),
                new Vector2(-0.5f, 0.1f),
            },
            body = new Color32(220, 170, 90, 255),
            glow = new Color32(255, 160, 50, 220),
            highlight = new Color32(255, 220, 150, 255),
            scale = 1.15f,
        };

        static ShipSilhouette Swarm() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.4f, 0f),
                new Vector2(-0.25f, -0.1f),
                new Vector2(0f, -0.13f),
                new Vector2(0.25f, -0.1f),
                new Vector2(0.4f, -0.04f),
                new Vector2(0.4f, 0.04f),
                new Vector2(0.25f, 0.1f),
                new Vector2(0f, 0.13f),
                new Vector2(-0.25f, 0.1f),
            },
            body = new Color32(140, 160, 175, 255),
            glow = new Color32(80, 130, 170, 220),
            highlight = new Color32(190, 210, 230, 255),
            scale = 0.78f,
        };

        static ShipSilhouette Daybreak() => new ShipSilhouette
        {
            outline = new[]
            {
                new Vector2(-0.5f, 0f),
                new Vector2(-0.1f, -0.12f),
                new Vector2(0.2f, -0.16f),
                new Vector2(0.4f, -0.1f),
                new Vector2(0.5f, 0f),
                new Vector2(0.4f, 0.1f),
                new Vector2(0.2f, 0.16f),
                new Vector2(-0.1f, 0.12f),
            },
            body = new Color32(130, 185, 210, 255),
            glow = new Color32(70, 190, 230, 220),
            highlight = new Color32(190, 235, 255, 255),
            scale = 0.98f,
        };
    }
}
