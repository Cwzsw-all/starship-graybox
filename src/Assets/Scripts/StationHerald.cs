using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 空间站外挂广告屏矩阵：一圈全息广告牌挂在站体外侧，贴图由代码生成（不依赖任何美术资源）。
/// 每块屏独立材质、独立图集格，每隔几秒换一条广告，并带扫描带与偶发闪烁。
/// 只用 1 个 quad + 1 个材质/屏，7 块屏 = 7 个 draw call，对小游戏包友好。
/// 挂点全部用空间站局部坐标，浮动原点重定位时跟着站体一起搬，不会留在原地。
/// </summary>
public class StationHerald : MonoBehaviour
{
    class Board
    {
        public Transform node;
        public Material material;
        public Vector3 localBase;
        public Quaternion localRotation;
        public float seed;
        public float nextSwap;
        public float bobScale;
    }

    const int AtlasSize = 1024;
    const int TileCols = 2;
    const int TileRows = 4;
    const int TileCount = TileCols * TileRows;

    static Shader cachedShader;

    readonly List<Board> boards = new List<Board>();
    Texture2D atlas;
    Transform stationRoot;
    float radius;
    float localScaleFactor = 1f;

    public static StationHerald Create()
    {
        var station = Object.FindObjectOfType<SpaceStation>();
        if (station == null)
        {
            Debug.LogWarning("[StationHerald] 找不到空间站，跳过广告屏");
            return null;
        }

        var shader = Resources.Load<Shader>("Shaders/StationScreen");
        if (shader == null) shader = Shader.Find("STARBOX/StationScreen");
        if (shader == null)
        {
            Debug.LogWarning("[StationHerald] 找不到广告屏着色器，跳过");
            return null;
        }
        cachedShader = shader;

        var host = new GameObject("StationHerald");
        host.transform.SetParent(station.transform, false);

        var herald = host.AddComponent<StationHerald>();
        herald.stationRoot = station.transform;
        herald.Build(station);
        return herald;
    }

    void Build(SpaceStation station)
    {
        // 站体半径从实际渲染包围盒取：站体放大 1.2 倍后不用改任何常量
        var bounds = new Bounds(station.transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in station.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is TrailRenderer || r is ParticleSystemRenderer) continue;
            if (r is MeshRenderer == false) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any) bounds = new Bounds(station.transform.position, Vector3.one * 600f);

        radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        if (radius < 1f) radius = station.bodyRadius;

        localScaleFactor = Mathf.Max(0.01f, Mathf.Abs(stationRoot.lossyScale.x));

        atlas = BuildAtlas();

        // 主屏朝向玩家出生点，保证一进场景就看见广告
        Vector3 playerPos = PlayerLoadout.Instance != null
            ? PlayerLoadout.Instance.transform.position
            : station.transform.position + Vector3.forward * 900f;
        Vector3 toPlayer = playerPos - station.transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 1f) toPlayer = Vector3.forward;

        float heroAngle = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;

        int count = 6;
        for (int i = 0; i < count; i++)
        {
            // 排成两排交错的招牌带，整体抬到站体桅杆高度：不会被环形甲板挡住，也不会挡玩家视线
            float angle = heroAngle + (i - (count - 1) * 0.5f) * 26f;
            float rad = angle * Mathf.Deg2Rad;

            bool hero = Mathf.Abs(i - (count - 1) * 0.5f) < 0.6f;
            float width = radius * (hero ? 0.26f : 0.16f);
            float height = width * 0.58f;

            float lift = 0.20f + (i % 2) * 0.06f;
            Vector3 outward = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            // 479 m 是含帆板的包围盒半径，环形甲板外缘只有 ~360 m，所以招牌要挂在 0.87~0.92 之间才正好贴在外环外侧
            Vector3 worldPos = station.transform.position + outward * radius * (i % 2 == 0 ? 0.87f : 0.92f) + Vector3.up * radius * lift;
            Quaternion worldRot = Quaternion.LookRotation(-outward, Vector3.up);

            var go = FxMesh.Create("HeraldBoard_" + i, FxMesh.Quad());
            go.transform.SetParent(transform, false);

            // Quad 可见面朝 -Z：让 local +Z 指向站心，玩家从外侧看就是正面
            go.transform.localPosition = transform.InverseTransformPoint(worldPos);
            go.transform.localRotation = Quaternion.Inverse(transform.rotation) * worldRot;
            go.transform.localScale = new Vector3(width, height, 1f) / localScaleFactor;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var material = new Material(cachedShader);
            material.mainTexture = atlas;
            ApplyTile(material, i % TileCount);
            material.SetColor("_Color", TintFor(i));
            material.SetFloat("_ScanSpeed", 0.35f + 0.2f * ((i % 3) - 1));
            material.SetFloat("_Flicker", 1f);
            renderer.sharedMaterial = material;

            boards.Add(new Board
            {
                node = go.transform,
                material = material,
                localBase = go.transform.localPosition,
                localRotation = go.transform.localRotation,
                seed = i * 1.73f,
                nextSwap = Time.time + 3f + i * 1.4f,
                bobScale = 1f / localScaleFactor,
            });
        }

        Debug.Log($"[StationHerald] 广告屏就位：{boards.Count} 块，站体半径 {radius:F0} m（缩放 {localScaleFactor:F2}），主屏方位 {heroAngle:F0}°");
    }

    static void ApplyTile(Material material, int tile)
    {
        int col = tile % TileCols;
        int row = tile / TileCols;
        material.SetVector("_Tile", new Vector4(
            col / (float)TileCols,
            row / (float)TileRows,
            1f / TileCols,
            1f / TileRows));
    }

    static Color TintFor(int index)
    {
        // 加色混合下 1.0 以上的亮度会被压成纯白一片，这里整体收到 0.8 左右保住图案层次
        switch (index % 4)
        {
            case 0: return new Color(0.78f, 0.80f, 0.84f);
            case 1: return new Color(0.70f, 0.80f, 0.90f);
            case 2: return new Color(0.90f, 0.76f, 0.70f);
            default: return new Color(0.76f, 0.84f, 0.86f);
        }
    }

    void Update()
    {
        float now = Time.time;
        var cam = Camera.main;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        bool hasCam = cam != null;

        for (int i = 0; i < boards.Count; i++)
        {
            var board = boards[i];
            if (board.node == null) continue;

            // 全息屏轻微晃动 + 水平朝向相机：广告牌永远可读，不会因为站体自转变成一条细线
            float sway = Mathf.Sin(now * 0.5f + board.seed) * 1.6f;
            if (hasCam)
            {
                Vector3 toCam = camPos - board.node.position;
                if (toCam.sqrMagnitude > 0.01f)
                {
                    // 全息屏整块朝向相机（只保留水平摇摆）：Quad 可见面朝 -Z，所以 +Z 要背离相机
                    var face = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                    // 直接对齐而不是 Slerp：留插值会在运动中透视成平行四边形，广告读不清
                    board.node.rotation = face * Quaternion.Euler(0f, sway, 0f);
                }
            }

            board.node.position = transform.TransformPoint(board.localBase)
                + Vector3.up * (Mathf.Sin(now * 0.7f + board.seed) * 1.4f);

            if (now >= board.nextSwap)
            {
                board.nextSwap = now + 5f + Mathf.Repeat(board.seed * 3.1f, 4f);
                ApplyTile(board.material, Random.Range(0, TileCount));
                board.material.SetColor("_Color", TintFor(Random.Range(0, 4)));
                StartCoroutine(Flicker(board.material));
            }
        }
    }

    System.Collections.IEnumerator Flicker(Material material)
    {
        material.SetFloat("_Flicker", 0.35f);
        yield return new WaitForSeconds(0.08f);
        if (material != null) material.SetFloat("_Flicker", 1.15f);
        yield return new WaitForSeconds(0.06f);
        if (material != null) material.SetFloat("_Flicker", 1f);
    }

    void OnDestroy()
    {
        for (int i = 0; i < boards.Count; i++)
        {
            if (boards[i].material != null) Destroy(boards[i].material);
        }
        if (atlas != null) Destroy(atlas);
    }

    // ---------------- 图集：八条抽象广告，全部代码画 ----------------

    static Texture2D BuildAtlas()
    {
        var tex = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false, false);
        tex.name = "StationAdsAtlas";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color32[AtlasSize * AtlasSize];
        var bg = new Color32(0, 0, 0, 255);
        for (int i = 0; i < px.Length; i++) px[i] = bg;

        int tw = AtlasSize / TileCols;
        int th = AtlasSize / TileRows;

        for (int style = 0; style < TileCount; style++)
        {
            int col = style % TileCols;
            int row = style / TileCols;
            PaintAd(px, col * tw, row * th, tw, th, style);
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    static void PaintAd(Color32[] px, int ox, int oy, int w, int h, int style)
    {
        var rng = new System.Random(1337 + style * 97);
        Color32 accent;
        Color32 accent2;

        switch (style)
        {
            case 0: // 深蓝科技：网格 + 竖条数据图
                Fill(px, ox, oy, w, h, new Color32(6, 14, 34, 255));
                accent = new Color32(70, 210, 255, 255);
                accent2 = new Color32(20, 90, 160, 255);
                Grid(px, ox, oy, w, h, 24, new Color32(18, 40, 78, 255));
                for (int i = 0; i < 9; i++)
                {
                    int bh = 20 + rng.Next(h / 2);
                    Rect(px, ox + 26 + i * 30, oy + 24, 14, bh, i % 3 == 0 ? accent : accent2);
                }
                Rect(px, ox + 26, oy + h - 62, w / 2, 16, accent);
                Rect(px, ox + 26, oy + h - 36, w / 3, 9, new Color32(120, 160, 200, 255));
                break;

            case 1: // 暖橙促销：大行星圆 + 环
                Gradient(px, ox, oy, w, h, new Color32(46, 14, 8, 255), new Color32(190, 84, 26, 255));
                Circle(px, ox + w - 120, oy + h - 120, 78, new Color32(255, 176, 84, 255));
                Ring(px, ox + w - 120, oy + h - 120, 100, 108, new Color32(255, 220, 150, 200));
                Rect(px, ox + 26, oy + h - 56, w / 2 - 20, 18, new Color32(255, 240, 220, 255));
                Rect(px, ox + 26, oy + h - 30, w / 3, 8, new Color32(255, 190, 150, 220));
                Rect(px, ox + 26, oy + 34, 92, 26, new Color32(255, 120, 40, 255));
                break;

            case 2: // 黄黑警示：斜纹带
                Fill(px, ox, oy, w, h, new Color32(14, 14, 14, 255));
                for (int x = -h; x < w; x += 46)
                {
                    for (int y = 0; y < h; y++)
                    {
                        int xx = x + y;
                        for (int k = 0; k < 16; k++)
                        {
                            int sx = xx + k;
                            if (sx >= 0 && sx < w) Px(px, ox + sx, oy + y, new Color32(224, 182, 24, 255));
                        }
                    }
                }
                Rect(px, ox, oy + h / 3, w, h / 3 + 6, new Color32(10, 10, 10, 255));
                Rect(px, ox + 24, oy + h / 3 + 18, w - 48, 18, new Color32(240, 210, 70, 255));
                Rect(px, ox + 24, oy + h / 3 + 42, w / 2, 10, new Color32(180, 150, 40, 255));
                break;

            case 3: // 青绿科研：同心环 + 十字
                Fill(px, ox, oy, w, h, new Color32(6, 22, 24, 255));
                Ring(px, ox + w / 2, oy + h / 2, 54, 58, new Color32(60, 220, 190, 200));
                Ring(px, ox + w / 2, oy + h / 2, 82, 84, new Color32(40, 150, 140, 120));
                Rect(px, ox + w / 2 - 4, oy + h / 2 - 26, 8, 52, new Color32(140, 255, 220, 255));
                Rect(px, ox + w / 2 - 26, oy + h / 2 - 4, 52, 8, new Color32(140, 255, 220, 255));
                Rect(px, ox + 26, oy + h - 40, w / 2, 12, new Color32(90, 220, 200, 255));
                break;

            case 4: // 品红夜场：霓虹竖管
                Gradient(px, ox, oy, w, h, new Color32(28, 6, 30, 255), new Color32(96, 12, 78, 255));
                for (int i = 0; i < 6; i++)
                {
                    int x = 30 + i * 36;
                    Rect(px, ox + x, oy + 40, 6, h - 110, i % 2 == 0
                        ? new Color32(255, 90, 200, 255)
                        : new Color32(150, 70, 255, 255));
                }
                Rect(px, ox + 26, oy + h - 52, w / 2, 16, new Color32(255, 200, 240, 255));
                break;

            case 5: // 冷白极简：横线 + 方块 logo（底色压到中灰，加色混合下才不会被曝成一片白）
                Fill(px, ox, oy, w, h, new Color32(62, 72, 86, 255));
                for (int y = 0; y < h; y += 6) Rect(px, ox, oy + y, w, 2, new Color32(44, 54, 66, 255));
                Rect(px, ox + 30, oy + h - 92, 74, 74, new Color32(10, 14, 22, 255));
                Rect(px, ox + 46, oy + h - 76, 42, 42, new Color32(120, 170, 210, 255));
                Rect(px, ox + 120, oy + h - 62, w / 2, 20, new Color32(150, 178, 200, 255));
                Rect(px, ox + 120, oy + h - 34, w / 3, 10, new Color32(96, 120, 144, 255));
                break;

            case 6: // 星图：星点 + 航线
                Fill(px, ox, oy, w, h, new Color32(4, 8, 16, 255));
                for (int i = 0; i < 200; i++)
                {
                    int x = rng.Next(w);
                    int y = rng.Next(h);
                    byte v = (byte)(120 + rng.Next(135));
                    Px(px, ox + x, oy + y, new Color32(v, v, (byte)Mathf.Min(255, v + 20), 255));
                }
                for (int i = 0; i < 4; i++)
                {
                    int x0 = 20 + rng.Next(w - 140);
                    int y0 = 20 + rng.Next(h - 80);
                    Line(px, ox + x0, oy + y0, ox + x0 + 60 + rng.Next(60), oy + y0 + 30 + rng.Next(40), new Color32(80, 190, 255, 200));
                }
                Rect(px, ox + 24, oy + 24, 60, 10, new Color32(120, 220, 255, 255));
                break;

            default: // 军绿物流：大编号 + 斜切色块
                Fill(px, ox, oy, w, h, new Color32(18, 26, 18, 255));
                for (int i = 0; i < 5; i++)
                    Rect(px, ox + i * 62, oy, 40, h, new Color32(30, 44, 28, 255));
                Rect(px, ox + 24, oy + h - 120, 96, 76, new Color32(126, 176, 70, 255));
                Rect(px, ox + 40, oy + h - 104, 64, 44, new Color32(18, 26, 18, 255));
                Rect(px, ox + 150, oy + h - 74, w / 2, 18, new Color32(190, 224, 140, 255));
                Rect(px, ox + 150, oy + h - 46, w / 3, 9, new Color32(120, 150, 92, 255));
                break;
        }
    }

    // ---- 绘制原语（像素坐标以格子左下角为原点）----

    static void Px(Color32[] px, int x, int y, Color32 c)
    {
        int w = AtlasSize;
        if (x < 0 || y < 0 || x >= w || y >= w) return;
        px[y * w + x] = c;
    }

    static void Rect(Color32[] px, int x0, int y0, int w, int h, Color32 c)
    {
        for (int y = y0; y < y0 + h; y++)
        {
            for (int x = x0; x < x0 + w; x++) Px(px, x, y, c);
        }
    }

    static void Fill(Color32[] px, int x0, int y0, int w, int h, Color32 c)
    {
        Rect(px, x0, y0, w, h, c);
    }

    static void Gradient(Color32[] px, int x0, int y0, int w, int h, Color32 a, Color32 b)
    {
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)Mathf.Max(1, h - 1);
            var c = Color32.Lerp(a, b, t);
            for (int x = 0; x < w; x++) Px(px, x0 + x, y0 + y, c);
        }
    }

    static void Grid(Color32[] px, int x0, int y0, int w, int h, int step, Color32 c)
    {
        for (int y = 0; y < h; y += step) Rect(px, x0, y0 + y, w, 1, c);
        for (int x = 0; x < w; x += step) Rect(px, x0 + x, y0, 1, h, c);
    }

    static void Circle(Color32[] px, int cx, int cy, int r, Color32 c)
    {
        for (int y = -r; y <= r; y++)
        {
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y <= r * r) Px(px, cx + x, cy + y, c);
            }
        }
    }

    static void Ring(Color32[] px, int cx, int cy, int r0, int r1, Color32 c)
    {
        int r1s = r1 * r1;
        int r0s = r0 * r0;
        for (int y = -r1; y <= r1; y++)
        {
            for (int x = -r1; x <= r1; x++)
            {
                int d = x * x + y * y;
                if (d <= r1s && d >= r0s) Px(px, cx + x, cy + y, c);
            }
        }
    }

    static void Line(Color32[] px, int x0, int y0, int x1, int y1, Color32 c)
    {
        int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : i / (float)steps;
            Px(px, Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), c);
        }
    }
}
