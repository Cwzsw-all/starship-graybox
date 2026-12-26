using UnityEngine;

/// <summary>
/// 行星定义：外观参数 + 轨道参数 + 玩法字段。数据驱动，后续可整体换成 planets.json。
/// 颜色字段全部走 HDR 友好色值，shader 侧直接吃。
/// </summary>
[System.Serializable]
public class PlanetDefinition
{
    public string id;
    public string displayName;
    public string kind;          // ocean / jungle / lava / ice / gas / iceGiant
    public string desc;          // 档案里的一句行星简介
    public float radius = 1500f;
    public Vector3 position;
    public float spinDegreesPerSecond = 1f;

    public int noiseSeed;
    public float noiseScale = 3.2f;
    public float seaLevel = 0.55f;
    public float iceAmount = 0.45f;
    public float nightGlow = 0.6f;

    public Color deep;
    public Color shallow;
    public Color land;
    public Color sand;
    public Color ice;
    public Color cloud;
    public Color atmosphere;
    public Color night;

    public bool hasRing;
    public float ringInner = 1.45f;   // 相对行星半径
    public float ringOuter = 2.15f;
    public float ringTilt = 18f;
    public Color ringColor = new Color(0.85f, 0.78f, 0.66f);

    public string[] resources = new string[0];
    public int colonyLevel;
    public float streamRadius = 9000f;
}

/// <summary>六颗行星的静态目录（M1 阶段先写死，M2 起包进 planets.json）。</summary>
public static class PlanetCatalog
{
    public static readonly PlanetDefinition[] All =
    {
        new PlanetDefinition
        {
            id = "planet_azure",
            displayName = "蓝",
            kind = "ocean",
            desc = "七成表面被海水覆盖的温带行星，夜面有连片城市灯带，是本星区人口最多的一颗。",
            radius = 1500f,
            position = new Vector3(3500f, -900f, 7000f),
            spinDegreesPerSecond = 1.2f,
            noiseSeed = 11,
            noiseScale = 3.4f,
            seaLevel = 0.54f,
            iceAmount = 0.5f,
            nightGlow = 1.0f,
            deep = new Color(0.035f, 0.10f, 0.22f),
            shallow = new Color(0.10f, 0.42f, 0.66f),
            land = new Color(0.20f, 0.42f, 0.30f),
            sand = new Color(0.76f, 0.67f, 0.45f),
            ice = new Color(0.86f, 0.92f, 0.96f),
            cloud = new Color(0.82f, 0.90f, 0.97f),
            atmosphere = new Color(0.42f, 0.76f, 1.00f),
            night = new Color(1.00f, 0.76f, 0.42f),
            resources = new[] { "合金", "晶体" },
            colonyLevel = 3,
            streamRadius = 9000f
        },
        new PlanetDefinition
        {
            id = "planet_jade",
            displayName = "翠",
            kind = "jungle",
            desc = "含氧大气与高密度植被，地表生物质层厚，适合建补给与生态舱。",
            radius = 900f,
            position = new Vector3(-5200f, 500f, -4200f),
            spinDegreesPerSecond = 3.6f,
            noiseSeed = 23,
            noiseScale = 3.0f,
            seaLevel = 0.50f,
            iceAmount = 0.35f,
            nightGlow = 0.35f,
            deep = new Color(0.05f, 0.13f, 0.10f),
            shallow = new Color(0.16f, 0.45f, 0.34f),
            land = new Color(0.24f, 0.40f, 0.17f),
            sand = new Color(0.72f, 0.60f, 0.36f),
            ice = new Color(0.88f, 0.93f, 0.86f),
            cloud = new Color(0.78f, 0.88f, 0.78f),
            atmosphere = new Color(0.55f, 0.86f, 0.52f),
            night = new Color(1.00f, 0.82f, 0.50f),
            resources = new[] { "合金", "生物质" },
            colonyLevel = 3,
            streamRadius = 9000f
        },
        new PlanetDefinition
        {
            id = "planet_ember",
            displayName = "烬",
            kind = "lava",
            desc = "被潮汐锁定的熔岩行星，地壳裂缝持续渗光，环带是喷发抛出的碎屑。",
            radius = 1200f,
            position = new Vector3(7600f, 1800f, -9500f),
            spinDegreesPerSecond = 0.8f,
            noiseSeed = 37,
            noiseScale = 3.6f,
            seaLevel = 0.42f,
            iceAmount = 0.0f,
            nightGlow = 1.6f,
            deep = new Color(0.09f, 0.03f, 0.02f),
            shallow = new Color(0.44f, 0.13f, 0.05f),
            land = new Color(0.20f, 0.10f, 0.07f),
            sand = new Color(0.66f, 0.32f, 0.13f),
            ice = new Color(0.35f, 0.20f, 0.15f),
            cloud = new Color(0.32f, 0.14f, 0.09f),
            atmosphere = new Color(1.00f, 0.46f, 0.22f),
            night = new Color(1.00f, 0.35f, 0.10f),
            hasRing = true,
            ringInner = 1.45f,
            ringOuter = 2.05f,
            ringTilt = 8f,
            ringColor = new Color(0.62f, 0.46f, 0.36f),
            resources = new[] { "晶体" },
            colonyLevel = 0,
            streamRadius = 9000f
        },
        new PlanetDefinition
        {
            id = "planet_frost",
            displayName = "霜",
            kind = "ice",
            desc = "冰壳包住全球海洋的冰封行星，只有赤道带存在液态水窗口。",
            radius = 750f,
            position = new Vector3(-9500f, -1600f, 8500f),
            spinDegreesPerSecond = 6f,
            noiseSeed = 41,
            noiseScale = 3.2f,
            seaLevel = 0.60f,
            iceAmount = 1.0f,
            nightGlow = 0.12f,
            deep = new Color(0.07f, 0.16f, 0.24f),
            shallow = new Color(0.36f, 0.62f, 0.76f),
            land = new Color(0.49f, 0.60f, 0.66f),
            sand = new Color(0.82f, 0.89f, 0.94f),
            ice = new Color(0.94f, 0.98f, 1.00f),
            cloud = new Color(0.89f, 0.95f, 1.00f),
            atmosphere = new Color(0.62f, 0.88f, 1.00f),
            night = new Color(0.60f, 0.80f, 1.00f),
            resources = new[] { "晶体" },
            colonyLevel = 1,
            streamRadius = 9000f
        },
        new PlanetDefinition
        {
            id = "planet_vast",
            displayName = "苍",
            kind = "gas",
            desc = "气态巨行星，米金条带是高速纬向风，环系由冰屑与尘埃组成。",
            radius = 2200f,
            position = new Vector3(-14000f, -2600f, -14000f),
            spinDegreesPerSecond = 0.9f,
            noiseSeed = 53,
            noiseScale = 2.2f,
            seaLevel = 0.30f,
            iceAmount = 0.0f,
            nightGlow = 0.0f,
            deep = new Color(0.42f, 0.32f, 0.19f),
            shallow = new Color(0.72f, 0.58f, 0.36f),
            land = new Color(0.84f, 0.70f, 0.47f),
            sand = new Color(0.52f, 0.40f, 0.25f),
            ice = new Color(0.80f, 0.73f, 0.58f),
            cloud = new Color(0.93f, 0.85f, 0.66f),
            atmosphere = new Color(0.95f, 0.78f, 0.50f),
            night = new Color(0.30f, 0.24f, 0.16f),
            hasRing = true,
            ringInner = 1.55f,
            ringOuter = 2.35f,
            ringTilt = 12f,
            ringColor = new Color(0.84f, 0.77f, 0.63f),
            resources = new[] { "氦-3" },
            colonyLevel = 0,
            streamRadius = 13000f
        },
        new PlanetDefinition
        {
            id = "planet_umbra",
            displayName = "玄",
            kind = "iceGiant",
            desc = "冰巨星，甲烷大气让整体偏紫，环细而薄，几乎侧对恒星。",
            radius = 1100f,
            position = new Vector3(12000f, 4200f, 16000f),
            spinDegreesPerSecond = 2.0f,
            noiseSeed = 67,
            noiseScale = 2.4f,
            seaLevel = 0.34f,
            iceAmount = 0.30f,
            nightGlow = 0.0f,
            deep = new Color(0.10f, 0.07f, 0.28f),
            shallow = new Color(0.26f, 0.20f, 0.60f),
            land = new Color(0.34f, 0.29f, 0.68f),
            sand = new Color(0.46f, 0.42f, 0.78f),
            ice = new Color(0.72f, 0.70f, 0.94f),
            cloud = new Color(0.60f, 0.56f, 0.88f),
            atmosphere = new Color(0.52f, 0.44f, 1.00f),
            night = new Color(0.20f, 0.18f, 0.38f),
            hasRing = true,
            ringInner = 1.6f,
            ringOuter = 2.0f,
            ringTilt = 24f,
            ringColor = new Color(0.60f, 0.58f, 0.78f),
            resources = new[] { "晶体", "氦-3" },
            colonyLevel = 0,
            streamRadius = 10000f
        }
    };

    public static PlanetDefinition Find(string id)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].id == id) return All[i];
        }
        return null;
    }

    /// <summary>行星类型的中文标签，HUD 与档案共用。</summary>
    public static string KindLabel(string kind)
    {
        switch (kind)
        {
            case "ocean": return "海洋行星";
            case "jungle": return "丛林行星";
            case "lava": return "熔岩行星";
            case "ice": return "冰封行星";
            case "gas": return "气态巨行星";
            case "iceGiant": return "冰巨星";
            default: return "未知天体";
        }
    }

    /// <summary>类型识别色（沿用 UI 的青蓝/琥珀体系，气态偏琥珀、冰体偏青）。</summary>
    public static Color KindColor(string kind)
    {
        switch (kind)
        {
            case "ocean": return UiTheme.Cyan;
            case "jungle": return UiTheme.Success;
            case "lava": return UiTheme.Amber;
            case "ice": return new Color(0.72f, 0.88f, 1.00f);
            case "gas": return new Color(0.95f, 0.82f, 0.58f);
            case "iceGiant": return UiTheme.Violet;
            default: return UiTheme.TextSecondary;
        }
    }

    /// <summary>资源汇总成一行，例如「合金 · 晶体」。</summary>
    public static string ResourceLine(PlanetDefinition def)
    {
        if (def == null || def.resources == null || def.resources.Length == 0) return "无探明资源";
        return string.Join(" · ", def.resources);
    }
}
