using UnityEngine;

/// <summary>
/// 机库图鉴文案：每型战舰的插图、识别标签与介绍。
/// 插图放在 Resources/ShipArt/ 下，按 Art_&lt;型号&gt; 命名。
/// </summary>
public static class ShipCodex
{
    public class Entry
    {
        public string id;
        public string artPath;
        public string tagline;
        public string intro;
        public bool hasModel;

        Texture2D art;
        bool artLoaded;

        public Texture2D Art
        {
            get
            {
                if (!artLoaded)
                {
                    artLoaded = true;
                    art = Resources.Load<Texture2D>(artPath);
                }
                return art;
            }
        }
    }

    public static readonly Entry[] All =
    {
        new Entry
        {
            id = "dawnstar",
            artPath = "ShipArt/Art_Dawnstar",
            tagline = "高速拦截 · 薄甲快刀",
            intro = "四片主翼与双发喷口带来同级最高的加速度，腰线与翼尖的青蓝灯带让它在编队里一眼可辨。装甲偏薄，适合先手切入、贴身后迅速脱离。",
            hasModel = true
        },
        new Entry
        {
            id = "spearhead",
            artPath = "ShipArt/Art_Spearhead",
            tagline = "楔形突击 · 长炮压制",
            intro = "舰首长炮负责正面贯穿，背负双炮塔补足侧向火力，三具喷口在齐射时会亮起橙色环光。中等装甲，正面火力最集中。",
            hasModel = true
        },
        new Entry
        {
            id = "bulwark",
            artPath = "ShipArt/Art_Bulwark",
            tagline = "厚重装甲 · 护盾抗线",
            intro = "扁平宽体的重装舰，环形护盾发生器可短时间吸收成吨伤害，军绿识别带标示护盾状态。机动最慢，靠厚度把阵线顶住。",
            hasModel = true
        },
        new Entry
        {
            id = "titan",
            artPath = "ShipArt/Art_Titan",
            tagline = "四联主炮 · 巨舰压阵",
            intro = "四座三联主炮背负布置，舰尾四具矩形喷口提供推力。舰体按 4:1 长宽比校正，游戏内体量为晨星级的 4 倍，是整个舰队的支点。",
            hasModel = true
        },
        new Entry
        {
            id = "swarm",
            artPath = "ShipArt/Art_Swarm",
            tagline = "无人机母舰 · 蜂群突袭",
            intro = "小型高速护卫舰，两侧弹射舱可在数秒内放出无人机群，用数量换取战场视野与骚扰。单舰火力薄弱，靠机动与编队取胜。",
            hasModel = true
        },
        new Entry
        {
            id = "daybreak",
            artPath = "ShipArt/Art_Daybreak",
            tagline = "前倾突进 · 外露加速环",
            intro = "外露的加速环让它能短时间突破常规航速，外挂机械臂兼顾维修与登舰作业，靛紫识别带在深空里格外醒目。速度与火力的折中。",
            hasModel = true
        }
    };

    public static Entry Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].id == id) return All[i];
        }
        return null;
    }
}

