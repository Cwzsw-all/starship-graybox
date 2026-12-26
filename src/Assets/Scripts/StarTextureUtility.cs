using UnityEngine;

/// <summary>
/// 程序化生成星空贴图，供天空球使用。
/// </summary>
public static class StarTextureUtility
{
    public static Texture2D Create(int size = 2048, int starCount = 7000)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color32[size * size];
        var random = new System.Random(20261113);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                // 低频星云：沿一条带状区域做柔和渐变
                float noise = Mathf.PerlinNoise(u * 2.5f, v * 2.5f) * 0.65f
                            + Mathf.PerlinNoise(u * 6f + 10f, v * 6f + 10f) * 0.35f;
                float bandCenter = 0.35f + 0.12f * Mathf.Sin(u * Mathf.PI * 2f);
                float band = Mathf.Exp(-Mathf.Pow((v - bandCenter) * 4.5f, 2f));
                float nebula = Mathf.Clamp01((noise - 0.45f) * 1.6f) * band;

                Color color = new Color(0.010f, 0.012f, 0.022f) + new Color(0.06f, 0.20f, 0.28f) * nebula * 1.5f;
                pixels[y * size + x] = color;
            }
        }

        // 星点：少量略大、偏色的亮星
        for (int i = 0; i < starCount; i++)
        {
            int x = random.Next(size);
            int y = random.Next(size);
            float brightness = (float)random.NextDouble();
            byte value = (byte)(110 + brightness * 145);

            Color32 color;
            int roll = random.Next(100);
            if (roll < 12) color = new Color32(value, (byte)(value * 0.82f), (byte)(value * 0.62f), 255);
            else if (roll < 30) color = new Color32((byte)(value * 0.78f), (byte)(value * 0.88f), value, 255);
            else color = new Color32(value, value, value, 255);

            pixels[y * size + x] = color;

            if (brightness > 0.93f)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = (x + dx + size) % size;
                        int ny = (y + dy + size) % size;
                        byte soft = (byte)(value * 0.45f);
                        pixels[ny * size + nx] = new Color32(soft, soft, soft, 255);
                    }
                }
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.name = "T_Stars";
        return texture;
    }

    /// <summary>
    /// 深空视差层专用：一条银河亮带 + 云絮噪声 + 稀疏恒星。
    /// RGB 是带宽颜色，alpha 是加色强度（NebulaAdditive 用 SrcAlpha One 叠加）。
    /// </summary>
    public static Texture2D CreateStarBand(int size, int seed, Color bandColor, Color cloudColor, float bandV)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color32[size * size];
        var random = new System.Random(seed);

        float phase = (seed % 17) * 0.37f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                float n1 = Mathf.PerlinNoise(u * 3.2f + 1.3f, v * 3.2f + 5.1f);
                float n2 = Mathf.PerlinNoise(u * 8.6f + 11.7f, v * 8.6f + 17.3f);
                float noise = n1 * 0.62f + n2 * 0.38f;

                // 银河带斜跨天幕：随经度倾斜 + 缓慢起伏，避免出现一条水平死带
                float bandCenter = bandV + 0.19f * (u - 0.5f)
                                 + 0.055f * Mathf.Sin(u * Mathf.PI * 4f + phase);
                float band = Mathf.Exp(-Mathf.Pow((v - bandCenter) * 4.2f, 2f));

                float cloud = Mathf.Clamp01((noise - 0.47f) * 2.4f) * band;
                float core = Mathf.Clamp01((noise - 0.61f) * 2.8f) * band;

                Color color = cloudColor * (cloud * 0.85f) + bandColor * core;
                float alpha = Mathf.Clamp01(cloud * 1.20f + core * 0.80f);

                pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
            }
        }

        // 恒星：少量亮点分布在整片天空，营造"层比星空更近"的疏密差
        int stars = Mathf.Max(64, size * size / 1100);
        for (int i = 0; i < stars; i++)
        {
            int x = random.Next(size);
            int y = random.Next(size);
            float bright = 0.35f + (float)random.NextDouble() * 0.65f;

            Color tint = Color.white;
            int roll = random.Next(100);
            if (roll < 15) tint = new Color(1f, 0.86f, 0.7f);
            else if (roll < 32) tint = new Color(0.78f, 0.9f, 1f);

            pixels[y * size + x] = new Color(tint.r, tint.g, tint.b, bright * 0.55f);

            if (bright > 0.9f)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = (x + dx + size) % size;
                        int ny = (y + dy + size) % size;
                        pixels[ny * size + nx] = new Color(tint.r, tint.g, tint.b, bright * 0.18f);
                    }
                }
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        texture.wrapModeU = TextureWrapMode.Repeat;
        texture.wrapModeV = TextureWrapMode.Clamp;
        texture.name = "T_StarBand_" + seed;
        return texture;
    }

    /// <summary>程序化生成星云贴图：中心浓、边缘淡的柔和云团，供加色材质使用。</summary>
    public static Texture2D CreateNebula(int size = 1024)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                float noise = Mathf.PerlinNoise(u * 3.2f + 3.1f, v * 3.2f + 7.7f) * 0.62f
                            + Mathf.PerlinNoise(u * 7.4f + 21.3f, v * 7.4f + 13.9f) * 0.38f;

                float dx = u - 0.5f;
                float dy = v - 0.5f;
                float radial = Mathf.Exp(-(dx * dx + dy * dy) * 5.5f);

                float cloud = Mathf.Clamp01((noise - 0.40f) * 2.2f) * radial;
                float core = Mathf.Clamp01((noise - 0.58f) * 3.2f) * radial;

                Color color = new Color(0.05f, 0.24f, 0.48f) * cloud
                            + new Color(0.52f, 0.30f, 0.72f) * core * 0.85f;
                float alpha = Mathf.Clamp01(cloud * 1.6f);

                pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.name = "T_Nebula";
        return texture;
    }
}
