using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 空间站五类设施的精细装配件：平台甲板、合金加工厂、舰船建造厂、武器模块、护盾模块。
/// 与母站精细模型同一套配色（浅灰装甲 / 藏青壳体 / 深色构件 / 深蓝板 / 青蓝灯带 / 暖橙警示），
/// 只做几何，不管数值与碰撞规则——碰撞只在主要结构件上开，细节件一律关掉。
/// </summary>
public static class StationFacilityKit
{
    /// <summary>设施可用的一套材质；缺项时用装甲兜底，避免出现粉红材质。</summary>
    public class Palette
    {
        public Material hull;
        public Material armor;
        public Material dark;
        public Material panel;
        public Material glow;
        public Material warm;

        public Material Hull => hull != null ? hull : armor;
        public Material Armor => armor != null ? armor : hull;
        public Material Dark => dark != null ? dark : Armor;
        public Material Panel => panel != null ? panel : Dark;
        public Material Glow => glow != null ? glow : Armor;
        public Material Warm => warm != null ? warm : Glow;
    }

    // ---------- 平台甲板 ----------

    public static void BuildPlatform(Transform root, int level, Palette palette, List<GameObject> sink)
    {
        var kit = new Kit(root, palette, sink);

        // 甲板主体：圆柱厚 6，上表面正好落在 -46（停放舰队贴在这里）
        kit.Part("DeckPlate", PrimitiveType.Cylinder, new Vector3(0f, -49f, 0f), new Vector3(500f, 3f, 500f), palette.Armor, Vector3.zero, true);
        kit.Part("DeckUnderside", PrimitiveType.Cylinder, new Vector3(0f, -53.5f, 0f), new Vector3(456f, 2f, 456f), palette.Dark, Vector3.zero);
        kit.Part("DeckRim", PrimitiveType.Cylinder, new Vector3(0f, -47.4f, 0f), new Vector3(512f, 1.4f, 512f), palette.Dark, Vector3.zero);

        // 甲板边缘的青色导引灯与暖橙警示条
        kit.Ring("DeckGlow", 244f, 20, new Vector3(18f, 0.7f, 3.2f), palette.Glow, -46.7f);
        kit.Ring("DeckHazard", 236f, 10, new Vector3(12f, 0.7f, 5f), palette.Warm, -46.7f);

        // 甲板下方径向梁 + 两道环形梁，让顶视之外的侧视也有结构
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30f;
            kit.Part("DeckBeam", PrimitiveType.Cube, new Vector3(0f, -55.5f, 0f), new Vector3(14f, 6f, 430f),
                palette.Dark, new Vector3(0f, angle, 0f), false);
        }
        kit.Ring("DeckRingA", 148f, 12, new Vector3(44f, 4f, 7f), palette.Dark, -54f);
        kit.Ring("DeckRingB", 192f, 12, new Vector3(40f, 4f, 7f), palette.Dark, -54f);

        // 中央塔座：套住母站下伸的塔身，让甲板看起来是“围着塔建的”
        kit.Part("DeckCollar", PrimitiveType.Cylinder, new Vector3(0f, -49f, 0f), new Vector3(150f, 7f, 150f), palette.Dark, Vector3.zero, true);
        kit.Part("DeckCollarRim", PrimitiveType.Cylinder, new Vector3(0f, -44.8f, 0f), new Vector3(158f, 1.2f, 158f), palette.Armor, Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            kit.Part("DeckCollarStrut", PrimitiveType.Cube, new Vector3(0f, -47f, 0f), new Vector3(9f, 9f, 84f),
                palette.Dark, new Vector3(0f, angle, 0f), false);
        }

        // 边缘立柱与护栏：甲板围一圈，不至于像一块光板
        kit.Ring("DeckPost", 247f, 18, new Vector3(3.4f, 15f, 3.4f), palette.Hull, -40f);
        kit.Ring("DeckRail", 247f, 18, new Vector3(36f, 2f, 2.4f), palette.Hull, -33.5f);

        // 六组泛光灯塔：朝甲板内侧打光
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f + 15f;
            Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 226f);
            kit.Part("DeckLampMast", PrimitiveType.Cylinder, at + new Vector3(0f, -30f, 0f), new Vector3(4f, 15f, 4f), palette.Dark, Vector3.zero);
            kit.Part("DeckLampHead", PrimitiveType.Cube, at + new Vector3(0f, -18f, 0f), new Vector3(14f, 6f, 10f),
                palette.Armor, new Vector3(0f, angle, 0f));
            kit.Part("DeckLampGlow", PrimitiveType.Sphere, at + new Vector3(0f, -17f, 0f), Vector3.one * 7f, palette.Warm, Vector3.zero);
        }

        if (level >= 2)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = 45f + i * 90f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 160f);
                kit.Part("DeckTower", PrimitiveType.Cube, at + new Vector3(0f, -33f, 0f), new Vector3(18f, 26f, 18f), palette.Armor, Vector3.zero, true);
                kit.Part("DeckTowerCap", PrimitiveType.Cube, at + new Vector3(0f, -19f, 0f), new Vector3(22f, 3f, 22f), palette.Dark, Vector3.zero);
                kit.Part("DeckBeacon", PrimitiveType.Sphere, at + new Vector3(0f, -15f, 0f), Vector3.one * 8f, palette.Glow, Vector3.zero);
                kit.Part("DeckAntenna", PrimitiveType.Cylinder, at + new Vector3(0f, -8f, 0f), new Vector3(2.4f, 12f, 2.4f), palette.Hull, Vector3.zero);
            }
        }

        if (level >= 3)
        {
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 232f);
                kit.Part("DeckWalkway", PrimitiveType.Cube, at + new Vector3(0f, -44f, 0f), new Vector3(78f, 4f, 14f),
                    palette.Hull, new Vector3(0f, angle, 0f));
                kit.Part("DeckWalkGlow", PrimitiveType.Cube, at + new Vector3(0f, -41.9f, 0f), new Vector3(70f, 0.8f, 2.6f),
                    palette.Glow, new Vector3(0f, angle, 0f));
            }
        }
    }

    // ---------- 连接支架（所有外环模块共用） ----------

    public static void BuildStrut(Transform anchor, Palette palette)
    {
        var kit = new Kit(anchor, palette, null);

        // 支架从外环外缘 230 一直伸到模块中心 300
        kit.Part("ModuleStrut", PrimitiveType.Cube, new Vector3(0f, -4f, -73f), new Vector3(18f, 12f, 134f), palette.Armor, Vector3.zero, true);
        kit.Part("StrutTop", PrimitiveType.Cube, new Vector3(0f, 3.5f, -70f), new Vector3(7f, 4f, 120f), palette.Hull, Vector3.zero);
        kit.Part("StrutGlow", PrimitiveType.Cube, new Vector3(0f, -9.6f, -70f), new Vector3(2.4f, 2f, 112f), palette.Glow, Vector3.zero);
        kit.Part("StrutCollar", PrimitiveType.Cylinder, new Vector3(0f, -4f, -140f), new Vector3(26f, 2.6f, 26f), palette.Dark, Vector3.zero, true);
        kit.Part("StrutJoint", PrimitiveType.Cylinder, new Vector3(0f, -4f, -3f), new Vector3(24f, 2.4f, 24f), palette.Dark, Vector3.zero);
        // 环带上方的连杆：让外环模块从顶视也能看出是挂在站体上的
        kit.Part("StrutTopBeam", PrimitiveType.Cube, new Vector3(0f, 9.4f, -35f), new Vector3(6f, 2.6f, 74f), palette.Hull, Vector3.zero, true);
        kit.Part("StrutTopGlow", PrimitiveType.Cube, new Vector3(0f, 11f, -35f), new Vector3(1.2f, 0.7f, 64f), palette.Glow, Vector3.zero);

        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 9f);
            kit.Part("StrutGusset", PrimitiveType.Cube, new Vector3(offset.x, -4f, -132f), new Vector3(5f, 14f, 20f),
                palette.Dark, new Vector3(0f, angle, 0f));
        }
    }

    // ---------- 合金加工厂 ----------

    public static void BuildRefinery(Transform anchor, int level, Palette palette)
    {
        var kit = new Kit(anchor, palette, null);

        kit.Part("RefineryBase", PrimitiveType.Cylinder, new Vector3(0f, -9f, 0f), new Vector3(76f, 4.5f, 76f), palette.Armor, Vector3.zero, true);
        kit.Part("RefineryRim", PrimitiveType.Cylinder, new Vector3(0f, -4.2f, 0f), new Vector3(80f, 1.6f, 80f), palette.Dark, Vector3.zero);
        kit.Part("RefineryDeck", PrimitiveType.Cylinder, new Vector3(0f, -2.6f, 0f), new Vector3(70f, 1.2f, 70f), palette.Hull, Vector3.zero);
        kit.Ring("RefineryHazard", 35f, 6, new Vector3(12f, 0.6f, 4f), palette.Warm, -1.9f);

        // 蒸馏塔：塔身 + 三道箍 + 顶帽 + 侧向发光线
        kit.Part("RefineryColumn", PrimitiveType.Cylinder, new Vector3(-20f, 30f, -26f), new Vector3(14f, 30f, 14f), palette.Armor, Vector3.zero, true);
        for (int i = 0; i < 3; i++)
        {
            kit.Part("ColumnCollar", PrimitiveType.Cylinder, new Vector3(-20f, 12f + i * 16f, -26f), new Vector3(17f, 1.5f, 17f), palette.Dark, Vector3.zero);
        }
        kit.Part("ColumnCap", PrimitiveType.Sphere, new Vector3(-20f, 60f, -26f), new Vector3(14f, 7f, 14f), palette.Armor, Vector3.zero);
        kit.Part("ColumnGlow", PrimitiveType.Cube, new Vector3(-12.5f, 30f, -26f), new Vector3(1.4f, 44f, 1.4f), palette.Glow, Vector3.zero);

        // 储罐：数量随等级 2 / 4 / 6
        Vector3[] spots =
        {
            new Vector3(22f, 0f, 8f),
            new Vector3(24f, 0f, -22f),
            new Vector3(0f, 0f, -34f),
            new Vector3(-2f, 0f, 18f),
            new Vector3(12f, 0f, 34f),
            new Vector3(-38f, 0f, -4f)
        };
        int tanks = level >= 3 ? 6 : level == 2 ? 4 : 2;
        for (int i = 0; i < tanks; i++)
        {
            Vector3 at = spots[i];
            kit.Part("RefineryTank", PrimitiveType.Cylinder, at + new Vector3(0f, 14f, 0f), new Vector3(26f, 15f, 26f), palette.Armor, Vector3.zero, true);
            kit.Part("TankCap", PrimitiveType.Sphere, at + new Vector3(0f, 29f, 0f), new Vector3(26f, 11f, 26f), palette.Hull, Vector3.zero);
            kit.Part("TankBand", PrimitiveType.Cylinder, at + new Vector3(0f, 7f, 0f), new Vector3(28f, 1.2f, 28f), palette.Dark, Vector3.zero);
            kit.Part("TankBandTop", PrimitiveType.Cylinder, at + new Vector3(0f, 20f, 0f), new Vector3(27f, 1.2f, 27f), palette.Dark, Vector3.zero);
            kit.Part("TankVent", PrimitiveType.Cylinder, at + new Vector3(0f, 37f, 0f), new Vector3(3.4f, 5f, 3.4f), palette.Dark, Vector3.zero);
            kit.Part("TankVentGlow", PrimitiveType.Sphere, at + new Vector3(0f, 41f, 0f), Vector3.one * 3.2f, palette.Glow, Vector3.zero);
            kit.Part("TankLadder", PrimitiveType.Cube, at + new Vector3(14f, 14f, 0f), new Vector3(2.4f, 28f, 1.6f), palette.Hull, Vector3.zero);
            for (int r = 0; r < 3; r++)
            {
                kit.Part("TankRung", PrimitiveType.Cube, at + new Vector3(13f, 6f + r * 10f, 0f), new Vector3(6f, 1.2f, 1.6f), palette.Hull, Vector3.zero);
            }
        }

        // 管线与阀门
        kit.Part("RefineryPipe", PrimitiveType.Cube, new Vector3(14f, 7f, -14f), new Vector3(4.5f, 4.5f, 46f), palette.Dark, Vector3.zero);
        kit.Part("RefineryPipeB", PrimitiveType.Cube, new Vector3(-6f, 5f, -18f), new Vector3(34f, 4f, 4f), palette.Dark, Vector3.zero);
        kit.Part("RefineryValveWheel", PrimitiveType.Cylinder, new Vector3(14f, 11f, -34f), new Vector3(7f, 1f, 7f), palette.Warm, new Vector3(90f, 0f, 0f));

        if (level >= 2)
        {
            // 二段管桥 + 二次分馏罐
            kit.Part("RefineryBridge", PrimitiveType.Cube, new Vector3(0f, 22f, -8f), new Vector3(48f, 3.5f, 8f), palette.Hull, Vector3.zero, true);
            kit.Part("RefineryManifold", PrimitiveType.Cylinder, new Vector3(-20f, 22f, -26f), new Vector3(9f, 4f, 9f), palette.Armor, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                kit.Part("BridgePipe", PrimitiveType.Cube, new Vector3(-14f + i * 8f, 25.5f, -8f), new Vector3(2.6f, 4f, 2.6f), palette.Dark, Vector3.zero);
            }
        }

        if (level >= 3)
        {
            // 火炬塔 + 吊装臂
            kit.Part("RefineryFlare", PrimitiveType.Cylinder, new Vector3(34f, 24f, 22f), new Vector3(7f, 24f, 7f), palette.Dark, Vector3.zero, true);
            kit.Part("FlareRing", PrimitiveType.Cylinder, new Vector3(34f, 44f, 22f), new Vector3(10f, 1.6f, 10f), palette.Warm, Vector3.zero);
            kit.Part("FlareGlow", PrimitiveType.Sphere, new Vector3(34f, 49f, 22f), Vector3.one * 7f, palette.Warm, Vector3.zero);
            kit.Part("RefineryCraneArm", PrimitiveType.Cube, new Vector3(-2f, 52f, 16f), new Vector3(5f, 5f, 52f), palette.Hull, new Vector3(0f, 20f, 0f), true);
            kit.Part("CraneCable", PrimitiveType.Cylinder, new Vector3(-20f, 40f, 34f), new Vector3(1.6f, 12f, 1.6f), palette.Dark, Vector3.zero);
            kit.Part("CraneHook", PrimitiveType.Cube, new Vector3(-20f, 31f, 34f), new Vector3(7f, 7f, 7f), palette.Dark, Vector3.zero);
        }
    }

    // ---------- 舰船建造厂 ----------

    public static void BuildShipyard(Transform anchor, int level, Palette palette)
    {
        var kit = new Kit(anchor, palette, null);

        // 船坞甲板
        kit.Part("ShipyardDeck", PrimitiveType.Cube, new Vector3(0f, -13f, 0f), new Vector3(96f, 7f, 68f), palette.Armor, Vector3.zero, true);
        kit.Part("ShipyardBay", PrimitiveType.Cube, new Vector3(0f, -9f, 2f), new Vector3(74f, 2f, 50f), palette.Dark, Vector3.zero);
        kit.Part("ShipyardBayGlow", PrimitiveType.Cube, new Vector3(0f, -7.8f, 2f), new Vector3(64f, 0.8f, 4f), palette.Glow, Vector3.zero);
        kit.Part("ShipyardBayGlowR", PrimitiveType.Cube, new Vector3(0f, -7.8f, 2f), new Vector3(0.8f, 0.8f, 44f), palette.Glow, Vector3.zero);

        // 横向滑轨与枕木
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -30f : 30f;
            kit.Part("ShipyardRail", PrimitiveType.Cube, new Vector3(x, -8.6f, 2f), new Vector3(6f, 3f, 58f), palette.Dark, Vector3.zero);
        }
        for (int i = 0; i < 5; i++)
        {
            kit.Part("ShipyardTie", PrimitiveType.Cube, new Vector3(0f, -9.6f, -20f + i * 11f), new Vector3(62f, 1.4f, 4f), palette.Hull, Vector3.zero);
        }

        // 两侧龙门立柱 + 斜撑 + 顶部横梁
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -40f : 40f;
            kit.Part("ShipyardTower", PrimitiveType.Cube, new Vector3(x, 24f, 0f), new Vector3(12f, 78f, 13f), palette.Armor, Vector3.zero, true);
            kit.Part("ShipyardTowerBase", PrimitiveType.Cube, new Vector3(x, -6f, 0f), new Vector3(20f, 8f, 20f), palette.Dark, Vector3.zero);
            kit.Part("ShipyardTowerGlow", PrimitiveType.Cube, new Vector3(x + (i == 0 ? 6.3f : -6.3f), 20f, 0f), new Vector3(1.2f, 54f, 1.2f), palette.Glow, Vector3.zero);
            for (int r = 0; r < 5; r++)
            {
                kit.Part("ShipyardLadder", PrimitiveType.Cube, new Vector3(x + (i == 0 ? 8.6f : -8.6f), 4f + r * 12f, 0f), new Vector3(1.4f, 1.2f, 8f), palette.Hull, Vector3.zero);
            }
            for (int b = 0; b < 2; b++)
            {
                float sign = b == 0 ? 1f : -1f;
                kit.Part("ShipyardBrace", PrimitiveType.Cube, new Vector3(x, 22f, sign * 20f), new Vector3(7f, 7f, 56f), palette.Hull,
                    new Vector3(sign * 55f, 0f, 0f));
            }
        }

        kit.Part("ShipyardBeam", PrimitiveType.Cube, new Vector3(0f, 64f, 0f), new Vector3(96f, 11f, 16f), palette.Armor, Vector3.zero, true);
        kit.Part("ShipyardBeamGlow", PrimitiveType.Cube, new Vector3(0f, 58.2f, 0f), new Vector3(80f, 0.8f, 4f), palette.Glow, Vector3.zero);
        kit.Part("ShipyardTrolley", PrimitiveType.Cube, new Vector3(0f, 50f, 0f), new Vector3(20f, 10f, 14f), palette.Dark, Vector3.zero, true);
        kit.Part("ShipyardCable", PrimitiveType.Cylinder, new Vector3(0f, 41f, 0f), new Vector3(1.6f, 9f, 1.6f), palette.Dark, Vector3.zero);
        kit.Part("ShipyardHook", PrimitiveType.Cube, new Vector3(0f, 35f, 0f), new Vector3(8f, 7f, 8f), palette.Dark, Vector3.zero);

        // 建造中的船体肋架（一圈拱肋，提示这里在造船）
        for (int i = 0; i < 4; i++)
        {
            float z = -22f + i * 15f;
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -24f : 24f;
                kit.Part("ShipyardRib", PrimitiveType.Cube, new Vector3(x, 6f, z), new Vector3(4f, 34f, 5f), palette.Hull, Vector3.zero);
            }
            kit.Part("ShipyardRibTop", PrimitiveType.Cube, new Vector3(0f, 24f, z), new Vector3(50f, 4f, 5f), palette.Hull, Vector3.zero);
            kit.Part("ShipyardRibGlow", PrimitiveType.Cube, new Vector3(0f, 21.6f, z), new Vector3(42f, 0.6f, 1.6f), palette.Glow, Vector3.zero);
        }

        if (level >= 2)
        {
            kit.Part("ShipyardLift", PrimitiveType.Cube, new Vector3(0f, -4.6f, 12f), new Vector3(56f, 4f, 44f), palette.Hull, Vector3.zero, true);
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -24f : 24f;
                float z = i % 2 == 0 ? -2f : 26f;
                kit.Part("ShipyardRam", PrimitiveType.Cylinder, new Vector3(x, -8f, z), new Vector3(5f, 6f, 5f), palette.Dark, Vector3.zero);
                kit.Part("ShipyardRamGlow", PrimitiveType.Cube, new Vector3(x, -10.5f, z), new Vector3(2.4f, 0.6f, 2.4f), palette.Glow, Vector3.zero);
            }
            for (int i = 0; i < 3; i++)
            {
                kit.Part("ShipyardHose", PrimitiveType.Cylinder, new Vector3(-14f + i * 14f, -1f, -30f), new Vector3(2.2f, 14f, 2.2f), palette.Dark, new Vector3(90f, 0f, 0f));
            }
        }

        if (level >= 3)
        {
            kit.Part("ShipyardSecondDeck", PrimitiveType.Cube, new Vector3(0f, -11f, 56f), new Vector3(74f, 6f, 42f), palette.Armor, Vector3.zero, true);
            kit.Part("ShipyardSecondGlow", PrimitiveType.Cube, new Vector3(0f, -7.4f, 56f), new Vector3(60f, 0.7f, 36f), palette.Glow, Vector3.zero, false);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -32f : 32f;
                kit.Part("ShipyardRack", PrimitiveType.Cube, new Vector3(x, 18f, 40f), new Vector3(7f, 7f, 62f), palette.Dark, Vector3.zero, true);
                kit.Part("ShipyardRackGlow", PrimitiveType.Cube, new Vector3(x, 14.2f, 40f), new Vector3(7.2f, 0.6f, 56f), palette.Glow, Vector3.zero);
            }
            kit.Part("ShipyardRadarMast", PrimitiveType.Cylinder, new Vector3(0f, 78f, 0f), new Vector3(3.6f, 8f, 3.6f), palette.Dark, Vector3.zero);
            kit.Part("ShipyardRadarDish", PrimitiveType.Cylinder, new Vector3(0f, 84f, 0f), new Vector3(22f, 0.8f, 22f), palette.Hull, new Vector3(12f, 0f, 0f));
            kit.Part("ShipyardRadarGlow", PrimitiveType.Sphere, new Vector3(0f, 85f, 0f), Vector3.one * 3f, palette.Glow, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                kit.Part("ShipyardStrobe", PrimitiveType.Sphere, new Vector3(0f, 68f, -34f + i * 24f), Vector3.one * 5f, palette.Warm, Vector3.zero);
            }
        }
    }

    // ---------- 武器模块 ----------

    public static void BuildWeaponPods(Transform anchor, int level, Palette palette)
    {
        var kit = new Kit(anchor, palette, null);

        kit.Part("WeaponBase", PrimitiveType.Cylinder, new Vector3(0f, -4f, 0f), new Vector3(56f, 8f, 56f), palette.Armor, Vector3.zero, true);
        kit.Part("WeaponBaseRim", PrimitiveType.Cylinder, new Vector3(0f, 3.4f, 0f), new Vector3(60f, 2f, 60f), palette.Dark, Vector3.zero);
        kit.Part("WeaponDeck", PrimitiveType.Cylinder, new Vector3(0f, 7f, 0f), new Vector3(48f, 2f, 48f), palette.Hull, Vector3.zero, true);
        kit.Ring("WeaponHazard", 27f, 6, new Vector3(11f, 0.6f, 3.6f), palette.Warm, 8.4f);

        // 装甲裙板
        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 25f);
            kit.Part("WeaponPlate", PrimitiveType.Cube, at + new Vector3(0f, 0f, 0f), new Vector3(9f, 16f, 26f),
                palette.Armor, new Vector3(0f, angle, 0f), true);
        }

        // 炮塔：数量随等级 2 / 4 / 6，炮口一律朝外（本地 +Z）
        int count = level >= 3 ? 6 : level == 2 ? 4 : 2;
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count);
            Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 16f);

            kit.Part("TurretRing", PrimitiveType.Cylinder, at + new Vector3(0f, 9f, 0f), new Vector3(20f, 2.4f, 20f), palette.Dark, Vector3.zero);
            kit.Part("TurretBase", PrimitiveType.Cylinder, at + new Vector3(0f, 11.4f, 0f), new Vector3(16f, 3f, 16f), palette.Hull, new Vector3(0f, angle, 0f), true);
            kit.Part("TurretHouse", PrimitiveType.Cube, at + new Vector3(0f, 15f, 0f), new Vector3(14f, 9f, 16f), palette.Armor, new Vector3(0f, angle, 0f), true);

            for (int b = 0; b < 2; b++)
            {
                float side = b == 0 ? -4.2f : 4.2f;
                Vector3 barrelAt = at + Quaternion.Euler(0f, angle, 0f) * new Vector3(side, 15.5f, 15f);
                kit.Part("TurretBarrel", PrimitiveType.Cylinder, barrelAt, new Vector3(3.2f, 11f, 3.2f), palette.Dark,
                    new Vector3(90f, angle, 0f));
                Vector3 muzzleAt = at + Quaternion.Euler(0f, angle, 0f) * new Vector3(side, 15.5f, 26f);
                kit.Part("TurretMuzzle", PrimitiveType.Cylinder, muzzleAt, new Vector3(4.6f, 1.6f, 4.6f), palette.Dark,
                    new Vector3(90f, angle, 0f));
            }

            Vector3 glowAt = at + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 19f, -7f);
            kit.Part("TurretGlow", PrimitiveType.Sphere, glowAt, Vector3.one * 4f, palette.Glow, Vector3.zero);
            Vector3 ammoAt = at + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 11f, -10f);
            kit.Part("TurretAmmo", PrimitiveType.Cube, ammoAt, new Vector3(12f, 9f, 10f), palette.Hull, new Vector3(0f, angle, 0f));
        }

        // 中央传感桅杆
        kit.Part("WeaponMast", PrimitiveType.Cylinder, new Vector3(0f, 22f, 0f), new Vector3(4.6f, 13f, 4.6f), palette.Dark, Vector3.zero, true);
        kit.Part("WeaponRadar", PrimitiveType.Cylinder, new Vector3(0f, 33f, 0f), new Vector3(24f, 1f, 24f), palette.Hull, new Vector3(0f, 0f, 14f));
        kit.Part("WeaponBeacon", PrimitiveType.Sphere, new Vector3(0f, 36f, 0f), Vector3.one * 6f, palette.Warm, Vector3.zero);

        if (level >= 3)
        {
            // 四组导弹箱，每个 6 个发射管口
            for (int i = 0; i < 4; i++)
            {
                float angle = 45f + i * 90f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 14f, 38f);
                kit.Part("MissileBox", PrimitiveType.Cube, at, new Vector3(16f, 14f, 22f), palette.Armor, new Vector3(0f, angle, 0f), true);
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < 2; c++)
                    {
                        Vector3 tube = at + Quaternion.Euler(0f, angle, 0f) * new Vector3(-3.6f + c * 7.2f, -4f + r * 4.4f, 12f);
                        kit.Part("MissileTube", PrimitiveType.Cylinder, tube, new Vector3(2.6f, 1f, 2.6f), palette.Dark,
                            new Vector3(90f, angle, 0f));
                    }
                }
            }
        }
    }

    // ---------- 护盾模块 ----------

    public static void BuildShieldEmitters(Transform anchor, int level, Palette palette)
    {
        var kit = new Kit(anchor, palette, null);

        kit.Part("ShieldBase", PrimitiveType.Cylinder, new Vector3(0f, -4f, 0f), new Vector3(52f, 7f, 52f), palette.Armor, Vector3.zero, true);
        kit.Part("ShieldBaseRim", PrimitiveType.Cylinder, new Vector3(0f, 2f, 0f), new Vector3(56f, 1.8f, 56f), palette.Dark, Vector3.zero);
        kit.Part("ShieldDeck", PrimitiveType.Cylinder, new Vector3(0f, 4.4f, 0f), new Vector3(44f, 1.6f, 44f), palette.Hull, Vector3.zero);
        kit.Ring("ShieldHazard", 25f, 6, new Vector3(10f, 0.5f, 3.4f), palette.Glow, 5.4f);

        // 发射塔：数量随等级 3 / 6 / 8，塔身分三段收细，顶部是发光盘
        int count = level >= 3 ? 8 : level == 2 ? 6 : 3;
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count);
            Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 17f);

            kit.Part("ShieldPylonBase", PrimitiveType.Cylinder, at + new Vector3(0f, 6f, 0f), new Vector3(10f, 3f, 10f), palette.Dark, Vector3.zero, true);
            kit.Part("ShieldPylonA", PrimitiveType.Cylinder, at + new Vector3(0f, 11f, 0f), new Vector3(8f, 5f, 8f), palette.Hull, new Vector3(0f, angle, 0f));
            kit.Part("ShieldPylonB", PrimitiveType.Cylinder, at + new Vector3(0f, 20f, 0f), new Vector3(6f, 5f, 6f), palette.Hull, new Vector3(0f, angle, 0f));
            kit.Part("ShieldPylonC", PrimitiveType.Cylinder, at + new Vector3(0f, 29f, 0f), new Vector3(4f, 5f, 4f), palette.Dark, new Vector3(0f, angle, 0f));
            kit.Part("ShieldRing", PrimitiveType.Cylinder, at + new Vector3(0f, 35f, 0f), new Vector3(14f, 0.8f, 14f), palette.Glow, new Vector3(0f, angle, 0f));
            kit.Part("ShieldNode", PrimitiveType.Sphere, at + new Vector3(0f, 37f, 0f), Vector3.one * 6f, palette.Glow, Vector3.zero);
            kit.Part("ShieldCapacitor", PrimitiveType.Cylinder, at + new Vector3(0f, 8f, -7f), new Vector3(7f, 5f, 7f), palette.Dark, Vector3.zero);
            kit.Part("ShieldCable", PrimitiveType.Cube, at + new Vector3(0f, 6.4f, -12f), new Vector3(2f, 1.6f, 16f), palette.Dark, new Vector3(0f, angle, 0f));
        }

        // 中央投影器：桅杆 + 光球 + 四根支撑臂
        kit.Part("ShieldProjector", PrimitiveType.Cylinder, new Vector3(0f, 16f, 0f), new Vector3(9f, 12f, 9f), palette.Hull, Vector3.zero, true);
        kit.Part("ShieldProjectorRing", PrimitiveType.Cylinder, new Vector3(0f, 27f, 0f), new Vector3(13f, 1.2f, 13f), palette.Dark, Vector3.zero);
        kit.Part("ShieldOrb", PrimitiveType.Sphere, new Vector3(0f, 31f, 0f), Vector3.one * 12f, palette.Glow, Vector3.zero);
        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 12f);
            kit.Part("ShieldArm", PrimitiveType.Cube, at + new Vector3(0f, 18f, 0f), new Vector3(3f, 14f, 3f), palette.Dark,
                new Vector3(0f, angle, 0f));
        }

        if (level >= 3)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 34f) + new Vector3(0f, 18f, 0f);
                kit.Part("ShieldOrbitPylon", PrimitiveType.Cylinder, at + new Vector3(0f, -6f, 0f), new Vector3(4f, 6f, 4f), palette.Dark, Vector3.zero);
                kit.Part("ShieldOrbitNode", PrimitiveType.Sphere, at, Vector3.one * 10f, palette.Glow, Vector3.zero);
                kit.Part("ShieldOrbitArm", PrimitiveType.Cube, at + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, -16f),
                    new Vector3(2.4f, 2.4f, 32f), palette.Hull, new Vector3(0f, angle, 0f));
            }
            kit.Part("ShieldDish", PrimitiveType.Cylinder, new Vector3(0f, 40f, 0f), new Vector3(18f, 0.8f, 18f), palette.Hull, new Vector3(10f, 0f, 0f));
        }
    }

    // ---------- 几何工具 ----------

    class Kit
    {
        readonly Transform root;
        readonly Palette palette;
        readonly List<GameObject> sink;

        public Kit(Transform root, Palette palette, List<GameObject> sink)
        {
            this.root = root;
            this.palette = palette;
            this.sink = sink;
        }

        public GameObject Part(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material,
            Vector3 euler, bool collide = false)
        {
            var part = FxMesh.CreatePrimitiveLike(type, name, collide);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(euler);

            var renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (material != null) renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            if (sink != null) sink.Add(part);
            return part;
        }

        /// <summary>沿一圈摆放盒子：yaw 跟随角度，盒子 +Z 朝外。</summary>
        public void Ring(string name, float radius, int count, Vector3 size, Material material, float y, float extraYaw = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * (360f / count) + extraYaw;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, radius) + new Vector3(0f, y, 0f);
                Part(name, PrimitiveType.Cube, at, size, material, new Vector3(0f, angle, 0f));
            }
        }
    }
}



