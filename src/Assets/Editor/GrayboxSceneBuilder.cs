using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 用代码生成灰盒场景：行星、星空、玩家舰、跟随相机、调试 HUD、灯光。
/// 菜单：Starship Graybox/Rebuild Graybox Scene
/// 命令行：Unity.exe -projectPath <路径> -batchmode -quit -executeMethod GrayboxSceneBuilder.Build
/// </summary>
public static class GrayboxSceneBuilder
{
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Graybox.unity";
    const string MaterialDir = "Assets/Materials";
    const string TextureDir = "Assets/Textures";
    const string PrefabDir = "Assets/Prefabs";

    [MenuItem("Starship Graybox/Rebuild Graybox Scene")]
    public static void Build()
    {
        EnsureFolder(SceneDir);
        EnsureFolder(MaterialDir);
        EnsureFolder(TextureDir);
        EnsureFolder(PrefabDir);

        var starTexture = CreateStarTextureAsset();

        var matHull = CreateMaterial("M_Hull", "Standard", mat =>
        {
            mat.color = new Color(0.28f, 0.30f, 0.33f);
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Glossiness", 0.45f);
        });

        var matArmor = CreateMaterial("M_Armor", "Standard", mat =>
        {
            mat.color = new Color(0.78f, 0.76f, 0.70f);
            mat.SetFloat("_Metallic", 0.3f);
            mat.SetFloat("_Glossiness", 0.35f);
        });

        var matGlow = CreateMaterial("M_EngineGlow", "Standard", mat =>
        {
            mat.color = new Color(1f, 0.55f, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.12f) * 1.6f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matNavLight = CreateMaterial("M_NavLight", "Standard", mat =>
        {
            mat.color = new Color(0.25f, 0.85f, 1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.2f, 0.9f, 1f) * 3f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matPlanet = CreateMaterial("M_Planet", "Standard", mat =>
        {
            mat.color = new Color(0.13f, 0.19f, 0.28f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.12f);
        });

        var matPlanetJade = CreateMaterial("M_PlanetJade", "Standard", mat =>
        {
            mat.color = new Color(0.09f, 0.30f, 0.22f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.16f);
        });

        var matPlanetEmber = CreateMaterial("M_PlanetEmber", "Standard", mat =>
        {
            mat.color = new Color(0.38f, 0.15f, 0.10f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.10f);
        });

        var matPlanetIce = CreateMaterial("M_PlanetIce", "Standard", mat =>
        {
            mat.color = new Color(0.58f, 0.74f, 0.86f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.55f);
        });

        var matPlanetRing = CreateMaterial("M_PlanetRing", "Standard", mat =>
        {
            mat.color = new Color(0.55f, 0.48f, 0.40f);
            mat.SetFloat("_Metallic", 0.15f);
            mat.SetFloat("_Glossiness", 0.22f);
        });

        var matAsteroid = CreateMaterial("M_Asteroid", "Standard", mat =>
        {
            mat.color = new Color(0.30f, 0.28f, 0.25f);
            mat.SetFloat("_Metallic", 0.1f);
            mat.SetFloat("_Glossiness", 0.18f);
        });

        var nebulaTexture = CreateNebulaTextureAsset();
        // 单面加色：外表面与内表面各一套材质，进入星云后由 NebulaVolume 切换。
        // Tint 约提高 1.30 倍，补偿少渲染背面导致的亮度损失。
        var matNebulaBlue = CreateMaterial("M_NebulaBlue", "Graybox/NebulaAdditive", mat =>
        {
            mat.mainTexture = nebulaTexture;
            mat.SetColor("_TintColor", new Color(0.31f, 0.68f, 1.30f, 1f));
            mat.SetFloat("_Cull", 2f);
            mat.renderQueue = 3000;
        });

        var matNebulaViolet = CreateMaterial("M_NebulaViolet", "Graybox/NebulaAdditive", mat =>
        {
            mat.mainTexture = nebulaTexture;
            mat.SetColor("_TintColor", new Color(0.88f, 0.44f, 1.24f, 1f));
            mat.SetFloat("_Cull", 2f);
            mat.renderQueue = 3000;
        });

        var matNebulaBlueInside = CreateMaterial("M_NebulaBlueInside", "Graybox/NebulaAdditive", mat =>
        {
            mat.mainTexture = nebulaTexture;
            mat.SetColor("_TintColor", new Color(0.31f, 0.68f, 1.30f, 1f));
            mat.SetFloat("_Cull", 1f);
            mat.renderQueue = 3000;
        });

        var matNebulaVioletInside = CreateMaterial("M_NebulaVioletInside", "Graybox/NebulaAdditive", mat =>
        {
            mat.mainTexture = nebulaTexture;
            mat.SetColor("_TintColor", new Color(0.88f, 0.44f, 1.24f, 1f));
            mat.SetFloat("_Cull", 1f);
            mat.renderQueue = 3000;
        });

        var matStars = CreateMaterial("M_Stars", "Graybox/SkySphere", mat =>
        {
            mat.mainTexture = starTexture;
        });

        var matBolt = CreateMaterial("M_Bolt", "Standard", mat =>
        {
            mat.color = new Color(0.6f, 0.95f, 1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.3f, 0.9f, 1f) * 4f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        // 精细母站配色：浅灰装甲 + 藏青壳体 + 深色构件 + 青蓝舱窗灯 + 暖橙警示灯
        var matStationHull = CreateMaterial("M_StationHull", "Standard", mat =>
        {
            mat.color = new Color(0.52f, 0.57f, 0.64f);
            mat.SetFloat("_Metallic", 0.30f);
            mat.SetFloat("_Glossiness", 0.38f);
        });

        var matStationArmor = CreateMaterial("M_StationArmor", "Standard", mat =>
        {
            mat.color = new Color(0.80f, 0.81f, 0.79f);
            mat.SetFloat("_Metallic", 0.26f);
            mat.SetFloat("_Glossiness", 0.32f);
        });

        var matStationDark = CreateMaterial("M_StationDark", "Standard", mat =>
        {
            mat.color = new Color(0.17f, 0.20f, 0.25f);
            mat.SetFloat("_Metallic", 0.45f);
            mat.SetFloat("_Glossiness", 0.4f);
        });

        var matStationSolar = CreateMaterial("M_StationSolar", "Standard", mat =>
        {
            mat.color = new Color(0.07f, 0.13f, 0.28f);
            mat.SetFloat("_Metallic", 0.65f);
            mat.SetFloat("_Glossiness", 0.55f);
        });

        var matStationGlowCyan = CreateMaterial("M_StationGlowCyan", "Standard", mat =>
        {
            mat.color = new Color(0.30f, 0.85f, 1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.25f, 0.8f, 1f) * 1.6f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matStationGlowWarm = CreateMaterial("M_StationGlowWarm", "Standard", mat =>
        {
            mat.color = new Color(1f, 0.6f, 0.25f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.15f) * 1.4f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matDroneHull = CreateMaterial("M_DroneHull", "Standard", mat =>
        {
            mat.color = new Color(0.36f, 0.16f, 0.14f);
            mat.SetFloat("_Metallic", 0.3f);
            mat.SetFloat("_Glossiness", 0.4f);
        });

        var matDroneCore = CreateMaterial("M_DroneCore", "Standard", mat =>
        {
            mat.color = new Color(1f, 0.2f, 0.15f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.12f, 0.08f) * 3.5f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matHeavyHull = CreateMaterial("M_HeavyHull", "Standard", mat =>
        {
            mat.color = new Color(0.20f, 0.18f, 0.25f);
            mat.SetFloat("_Metallic", 0.35f);
            mat.SetFloat("_Glossiness", 0.5f);
        });

        var matHeavyCore = CreateMaterial("M_HeavyCore", "Standard", mat =>
        {
            mat.color = new Color(0.75f, 0.35f, 1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.6f, 0.25f, 1f) * 3.5f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matExplosion = CreateMaterial("M_Explosion", "Standard", mat =>
        {
            mat.color = new Color(1f, 0.6f, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.12f) * 5f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matEnemyBolt = CreateMaterial("M_EnemyBolt", "Standard", mat =>
        {
            mat.color = new Color(1f, 0.55f, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.4f, 0.1f) * 4f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var matShieldFlash = CreateMaterial("M_ShieldFlash", "Standard", mat =>
        {
            mat.color = new Color(0.4f, 0.9f, 1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.2f, 0.8f, 1f) * 4f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        var boltPrefab = CreateBoltPrefab("Bolt", matBolt, false);
        var enemyBoltPrefab = CreateBoltPrefab("EnemyBolt", matEnemyBolt, true);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.14f, 0.16f, 0.22f);

        // 主光源
        var sun = new GameObject("Sun");
        var sunLight = sun.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.color = new Color(1f, 0.96f, 0.90f);
        sunLight.intensity = 1.15f;
        sunLight.shadows = LightShadows.Soft;
        sunLight.shadowStrength = 0.75f;
        sun.transform.rotation = Quaternion.Euler(35f, -40f, 0f);

        // 补光，避免暗面全黑
        var fill = new GameObject("FillLight");
        var fillLight = fill.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.color = new Color(0.35f, 0.45f, 0.75f);
        fillLight.intensity = 0.28f;
        fillLight.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(12f, 150f, 0f);

        // 星空天空球（负缩放让内表面可见）
        var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sky.name = "StarSphere";
        Object.DestroyImmediate(sky.GetComponent<Collider>());
        sky.transform.position = Vector3.zero;
        sky.transform.localScale = Vector3.one * -20000f;
        var skyRenderer = sky.GetComponent<MeshRenderer>();
        skyRenderer.sharedMaterial = matStars;
        skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
        skyRenderer.receiveShadows = false;

        // 星系：恒星核心、行星、小行星带、星云
        var systemCore = new GameObject("SystemCore");
        systemCore.transform.position = Vector3.zero;

        // 六颗行星：地表/云/大气/环由 PlanetSetup 按 PlanetCatalog 生成（程序化外观，不依赖贴图）
        var planets = PlanetSetup.BuildAll(systemCore.transform);
        var planet = planets[0].rig;
        const float planetRadius = 1500f;

        var asteroidMesh = CreateAsteroidMeshAsset();
        var asteroidBelt = BuildAsteroidBelt(asteroidMesh, matAsteroid);
        var nebulaAlpha = BuildNebulaField("NebulaAlpha", new Vector3(-9000f, 2600f, 13000f),
            new[] { matNebulaBlue, matNebulaViolet },
            new[] { matNebulaBlueInside, matNebulaVioletInside });
        var nebulaBeta = BuildNebulaField("NebulaBeta", new Vector3(15000f, -4000f, -11000f),
            new[] { matNebulaViolet, matNebulaBlue },
            new[] { matNebulaVioletInside, matNebulaBlueInside });

        // 玩家舰
        var ship = new GameObject("PlayerShip");
        var shipController = ship.AddComponent<ShipController>();

        var shipBox = ship.AddComponent<BoxCollider>();
        shipBox.center = new Vector3(0f, 0f, -0.2f);
        shipBox.size = new Vector3(6.4f, 1.8f, 7.6f);

        var defense = ship.AddComponent<PlayerDefense>();
        defense.shieldHitMaterial = matShieldFlash;

        var spawnPoint = new GameObject("PlayerSpawn");
        spawnPoint.transform.position = ship.transform.position;
        spawnPoint.transform.rotation = ship.transform.rotation;
        defense.spawnPoint = spawnPoint.transform;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(ship.transform, false);

        AddPart(visual, "Hull", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(1.6f, 0.7f, 5.5f), matHull, Vector3.zero);
        AddPart(visual, "Belly", PrimitiveType.Cube, new Vector3(0f, -0.45f, 0f), new Vector3(1.2f, 0.4f, 4.2f), matHull, Vector3.zero);
        AddPart(visual, "ArmorPlate", PrimitiveType.Cube, new Vector3(0f, 0.45f, -0.4f), new Vector3(1.1f, 0.18f, 2.6f), matArmor, Vector3.zero);
        AddPart(visual, "Nose", PrimitiveType.Cube, new Vector3(0f, 0.05f, 3.3f), new Vector3(0.9f, 0.45f, 1.5f), matHull, Vector3.zero);
        AddPart(visual, "Cockpit", PrimitiveType.Cube, new Vector3(0f, 0.52f, 1.5f), new Vector3(0.7f, 0.3f, 1.1f), matArmor, Vector3.zero);
        AddPart(visual, "WingL", PrimitiveType.Cube, new Vector3(-1.95f, -0.05f, -0.7f), new Vector3(2.4f, 0.12f, 2.3f), matArmor, new Vector3(0f, 0f, -7f));
        AddPart(visual, "WingR", PrimitiveType.Cube, new Vector3(1.95f, -0.05f, -0.7f), new Vector3(2.4f, 0.12f, 2.3f), matArmor, new Vector3(0f, 0f, 7f));
        AddPart(visual, "EngineL", PrimitiveType.Cylinder, new Vector3(-0.55f, 0f, -2.9f), new Vector3(0.35f, 0.6f, 0.35f), matHull, new Vector3(90f, 0f, 0f));
        AddPart(visual, "EngineR", PrimitiveType.Cylinder, new Vector3(0.55f, 0f, -2.9f), new Vector3(0.35f, 0.6f, 0.35f), matHull, new Vector3(90f, 0f, 0f));
        AddPart(visual, "GlowL", PrimitiveType.Sphere, new Vector3(-0.55f, 0f, -3.55f), new Vector3(0.32f, 0.32f, 0.32f), matGlow, Vector3.zero);
        AddPart(visual, "GlowR", PrimitiveType.Sphere, new Vector3(0.55f, 0f, -3.55f), new Vector3(0.32f, 0.32f, 0.32f), matGlow, Vector3.zero);
        AddPart(visual, "NavL", PrimitiveType.Cube, new Vector3(-3.1f, -0.05f, -0.7f), new Vector3(0.14f, 0.14f, 0.14f), matNavLight, Vector3.zero);
        AddPart(visual, "NavR", PrimitiveType.Cube, new Vector3(3.1f, -0.05f, -0.7f), new Vector3(0.14f, 0.14f, 0.14f), matNavLight, Vector3.zero);

        // 炮口
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(ship.transform, false);
        muzzle.localPosition = new Vector3(0f, 0.05f, 4.1f);

        // 敌方编队锚点：只作为出生区域，移动与索敌完全交给 EnemyPilot
        var enemyAnchor = new GameObject("EnemyFormation");
        enemyAnchor.transform.position = new Vector3(0f, 8f, 150f);

        Vector3[] formationSlots =
        {
            new Vector3(-16f, 0f, 0f),
            new Vector3(16f, 0f, 0f),
            new Vector3(-32f, 0f, -16f),
            new Vector3(32f, 0f, -16f),
            new Vector3(-48f, 0f, -32f),
            new Vector3(48f, 0f, -32f)
        };

        var waveObject = new GameObject("WaveDirector");
        var director = waveObject.AddComponent<WaveDirector>();

        for (int i = 0; i < formationSlots.Length; i++)
        {
            // 血量、速度、站位与火力由 enemies.json 的 scout 原型提供，这里只负责编队位置与展开角
            var drone = CreateDrone(
                $"TargetDrone{i + 1}", enemyAnchor.transform, formationSlots[i],
                matDroneHull, matDroneCore, matExplosion,
                ship.transform, enemyBoltPrefab, i * 62f);

            director.drones.Add(drone);

            // 后两架作为难度提升后的增援，初始不激活
            if (i >= 4) drone.gameObject.SetActive(false);
        }

        // 后期投入的重型战舰：更大更强的模型，初始待命
        Vector3[] heavySlots = { new Vector3(-14f, 0f, -62f), new Vector3(14f, 0f, -62f) };
        for (int i = 0; i < heavySlots.Length; i++)
        {
            var heavy = CreateHeavy(
                $"HeavyCruiser{i + 1}", enemyAnchor.transform, heavySlots[i],
                matHeavyHull, matHeavyCore, matGlow, matNavLight, matExplosion,
                ship.transform, enemyBoltPrefab, i == 0 ? -48f : 48f);

            director.heavies.Add(heavy);
            heavy.gameObject.SetActive(false);
        }

        // 护卫舰：中型快速舰，T2 起从侧翼切入
        Vector3[] corvetteSlots = { new Vector3(-42f, 0f, -34f), new Vector3(42f, 0f, -34f) };
        for (int i = 0; i < corvetteSlots.Length; i++)
        {
            var corvette = CreateCorvette(
                $"Corvette{i + 1}", enemyAnchor.transform, corvetteSlots[i],
                matHeavyHull, matGlow, matNavLight, matExplosion,
                ship.transform, enemyBoltPrefab, i == 0 ? -90f : 90f);

            director.corvettes.Add(corvette);
            corvette.gameObject.SetActive(false);
        }

        // 难度阶段由 enemies.json 提供（WaveDirector 在阶段列表为空时自动读取数据表）

        // 长期进度：碎片与抽奖
        var progressionObject = new GameObject("GameProgression");
        var progression = progressionObject.AddComponent<Progression>();

        // 卡池/编队的提示与音效反馈
        var feedbackObject = new GameObject("GameFeedback");
        feedbackObject.AddComponent<UiFeedback>();

        // 空间站：任务终点（Blender 精细母站，正前方带实体停泊通道）
        var stationObject = new GameObject("SpaceStation");
        stationObject.transform.position = new Vector3(0f, 60f, 1600f);
        var station = stationObject.AddComponent<SpaceStation>();
        station.bodyRadius = 300f;
        // 母站带实体机库，保持固定朝向，机库入口才能稳定进入
        station.spinSpeed = 0f;
        var stationVisual = new GameObject("Visual").transform;
        stationVisual.SetParent(stationObject.transform, false);
        // 精细模型替换灰盒：外环缩放到 230、入口朝 -Z、材质按游戏配色重映射
        var stationModel = MotherStationInstaller.Install(stationVisual, matStationHull, matStationArmor,
            matStationDark, matStationSolar, matStationGlowCyan, matStationGlowWarm);

        // 实体停泊口：落在精细站入口平台内缘，舰船在这里被吸附
        var dockPort = new GameObject("DockPort").transform;
        dockPort.SetParent(stationObject.transform, false);
        dockPort.localPosition = new Vector3(0f, stationModel.mouthY, stationModel.mouthZ + 46f);
        dockPort.localRotation = Quaternion.identity;
        BuildDockBay(dockPort, matArmor, matGlow);
        station.dockPort = dockPort;

        // 机库入口引导点：HUD 的停靠距离与停靠动画的进场目标
        var dockApproach = new GameObject("DockApproach").transform;
        dockApproach.SetParent(stationObject.transform, false);
        dockApproach.localPosition = new Vector3(0f, stationModel.mouthY, stationModel.mouthZ - 150f);
        dockApproach.localRotation = Quaternion.identity;
        BuildApproachLights(dockApproach, matGlow, matNavLight);
        station.dockApproach = dockApproach;
        station.dockRadius = 180f;

        // 站体碰撞由各建筑构件自己的碰撞体提供：舰船可从结构缝隙穿过，撞到构件才会被挡住
        // 站体血量与可建设施：建造后立即改变外形，武器设施会自动对敌开火
        var stationHealth = stationObject.AddComponent<StationHealth>();
        var facilities = stationObject.AddComponent<StationFacilities>();
        facilities.isHome = true;
        facilities.stationId = "Station_Home";
        facilities.visualRoot = stationVisual;
        facilities.hullMaterial = matStationHull;
        facilities.armorMaterial = matStationArmor;
        facilities.glowMaterial = matStationGlowCyan;
        facilities.darkMaterial = matStationDark;
        facilities.panelMaterial = matStationSolar;
        facilities.warmMaterial = matStationGlowWarm;
        facilities.health = stationHealth;
        facilities.projectilePrefab = boltPrefab;

        // 前哨站：星系第二座空间站，位于另一侧航线，提供第二个可识别地标
        var outpostObject = new GameObject("OutpostStation");
        outpostObject.transform.position = new Vector3(4800f, 400f, -3400f);
        outpostObject.transform.rotation = Quaternion.Euler(0f, 28f, 0f);
        outpostObject.transform.localScale = Vector3.one * 0.72f;
        var outpost = outpostObject.AddComponent<SpaceStation>();
        outpost.bodyRadius = 300f;
        var outpostVisual = new GameObject("Visual").transform;
        outpostVisual.SetParent(outpostObject.transform, false);
        BuildStation(outpostVisual, matHull, matArmor, matGlow, matNavLight);

        var outpostDock = new GameObject("DockPort").transform;
        outpostDock.SetParent(outpostObject.transform, false);
        outpostDock.localPosition = new Vector3(0f, -16f, -240f);
        outpostDock.localRotation = Quaternion.identity;
        BuildDockBay(outpostDock, matArmor, matGlow);
        outpost.dockPort = outpostDock;
        outpost.dockRadius = 110f;

        // 玩家编队：3 架僚机由指挥系统统一调度
        var squadObject = new GameObject("PlayerSquad");
        var commander = squadObject.AddComponent<SquadCommander>();
        commander.leader = ship.transform;
        commander.spacing = 16f;

        for (int i = 0; i < 3; i++)
        {
            CreateWingman($"Wingman{i + 1}", commander, matHull, matArmor, matGlow, matNavLight, matExplosion, boltPrefab);
        }


        // 相机
        var camObject = new GameObject("MainCamera");
        camObject.tag = "MainCamera";
        var cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.004f, 0.006f, 0.012f);
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 30000f;
        cam.fieldOfView = 72f;
        camObject.AddComponent<AudioListener>();
        var chase = camObject.AddComponent<ChaseCamera>();
        chase.target = ship.transform;
        camObject.transform.position = ship.transform.position + new Vector3(0f, 2.6f, -9.5f);

        var skyFollow = sky.AddComponent<SkyFollow>();
        skyFollow.target = camObject.transform;

        var weapon = ship.AddComponent<WeaponSystem>();
        weapon.muzzle = muzzle;
        weapon.aimSource = camObject.transform;
        weapon.projectilePrefab = boltPrefab;
        weapon.projectileSpeed = 900f;
        weapon.damage = 20f;

        // 出战战舰：把卡池中选中的属性应用到这艘船
        var loadout = ship.AddComponent<PlayerLoadout>();
        loadout.visualRoot = visual;

        // 舰队编成：主舰 + 3 艘僚舰同时上场
        var fleet = ship.AddComponent<FleetLoadout>();
        fleet.mainShip = loadout;
        fleet.squad = commander;

        // 任务流程：跃迁进入 → 击毁敌舰 → 实体停靠空间站 → 机库整备
        var missionObject = new GameObject("MissionDirector");
        var mission = missionObject.AddComponent<MissionDirector>();
        mission.ship = ship.transform;
        mission.controller = shipController;
        mission.defense = defense;
        mission.station = station;
        mission.progress = progression;
        mission.wave = director;

        // 调试 HUD
        var hudObject = new GameObject("DebugHUD");
        var hud = hudObject.AddComponent<PerfHud>();
        hud.ship = ship.transform;
        hud.planet = planet.transform;
        hud.planetRadius = planetRadius;
        hud.defense = defense;
        hud.squad = commander;
        hud.wave = director;
        hud.progress = progression;
        hud.mission = mission;

        // 停靠整备：全屏机库（编队选择）
        var hangar = hudObject.AddComponent<HangarScreen>();
        hangar.progress = progression;
        hangar.mission = mission;

        // 游戏内 360° 舰船查看器（机库放大镜打开，后台独立相机渲染到 RenderTexture）
        hudObject.AddComponent<ShipViewerScreen>();

        // 启动加载遮罩（单场景无异步进度，按启动检查项推进进度条）
        hudObject.AddComponent<BootScreen>();

        // 独立抽奖界面（T 打开）
        var drawScreen = hudObject.AddComponent<DrawScreen>();
        drawScreen.progress = progression;

        // 舰船改造：停靠整备时 B 打开，按型号保存四槽位模块配置
        var refitScreen = hudObject.AddComponent<RefitScreen>();
        refitScreen.progress = progression;
        refitScreen.fleet = fleet;
        refitScreen.mission = mission;

        // 空间站建造：停靠时 N 打开，建造后站体外形与属性即时变化
        var buildScreen = hudObject.AddComponent<StationBuildScreen>();
        buildScreen.facilities = facilities;
        buildScreen.health = stationHealth;
        buildScreen.mission = mission;
        buildScreen.progress = progression;

        // 窗口 / 全屏切换与 ESC 设置菜单
        var display = hudObject.AddComponent<GameDisplay>();
        var pauseMenu = hudObject.AddComponent<PauseMenu>();
        pauseMenu.progress = progression;
        pauseMenu.mission = mission;
        pauseMenu.display = display;

        // 触摸控件：移动端 / WebGL 触摸设备出现虚拟摇杆与按钮（桌面键鼠下不绘制，零影响）
        hudObject.AddComponent<TouchControls>();

        // 浏览器尺寸桥：WebGL 模板启动与 resize 时 SendMessage("DebugHUD", "SetDeviceMetrics", "dpr|cssW|cssH")，
        // 让 UI 缩放与触摸层能按 CSS 尺寸算，而不是被 DPR 放大三倍的后备缓冲像素。
        hudObject.AddComponent<BrowserMetricsBridge>();

        // 存档服务：暂停菜单里的保存/读取（F5/F9）由它执行
        var saveObject = new GameObject("SaveService");
        var saves = saveObject.AddComponent<SaveService>();
        saves.ship = ship.transform;
        saves.controller = shipController;
        saves.defense = defense;
        saves.mission = mission;
        saves.wave = director;
        saves.progress = progression;
        saves.display = display;
        saves.stationFacilities = facilities;
        pauseMenu.saves = saves;

        // 世界分块流式加载：玩家靠近时唤醒区块，远离后休眠（距离用局部坐标判定，不受重定位影响）
        var streamerObject = new GameObject("WorldStreamer");
        var streamer = streamerObject.AddComponent<WorldStreamer>();
        streamer.target = ship.transform;
        streamer.chunks.Add(new WorldStreamer.Chunk { id = "空间站", root = stationObject, radius = 2800f });
        streamer.chunks.Add(new WorldStreamer.Chunk { id = "前哨站", root = outpostObject, radius = 3200f });
        foreach (var built in planets)
        {
            streamer.chunks.Add(new WorldStreamer.Chunk
            {
                id = "行星·" + built.def.displayName,
                root = built.rig,
                radius = built.def.streamRadius
            });
        }
        streamer.chunks.Add(new WorldStreamer.Chunk { id = "小行星带", root = asteroidBelt, radius = 5200f });
        streamer.chunks.Add(new WorldStreamer.Chunk { id = "星云·蓝", root = nebulaAlpha, radius = 20000f });
        streamer.chunks.Add(new WorldStreamer.Chunk { id = "星云·紫", root = nebulaBeta, radius = 20000f });
        hud.streamer = streamer;

        // 浮动原点：远距离飞行时整体重定位，避免大尺度坐标的浮点抖动
        var originObject = new GameObject("FloatingOrigin");
        var floatingOrigin = originObject.AddComponent<FloatingOrigin>();
        floatingOrigin.target = ship.transform;

        QualitySettings.shadowDistance = 400f;

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[GrayboxSceneBuilder] 场景已生成：{ScenePath}");
    }

    [MenuItem("Starship Graybox/Build Windows Player")]
    public static void BuildWindows()
    {
        // 跑过开发构建后 EditorUserBuildSettings.development 会留成 true，
        // 单靠 BuildOptions.None 压不住，会产出带 Development Build 水印的包，必须显式清零
        EditorUserBuildSettings.development = false;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/StarshipGraybox.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[GrayboxSceneBuilder] 构建结果：{report.summary.result}，大小 {report.summary.totalSize} 字节");
    }

    [MenuItem("Starship Graybox/Build Windows Player (Development)")]
    public static void BuildWindowsDev()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/StarshipGraybox_Dev.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        };

        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[GrayboxSceneBuilder] 开发构建结果：{report.summary.result}，大小 {report.summary.totalSize} 字节");
    }

    [MenuItem("Starship Graybox/Build WebGL")]
    public static void BuildWebGL()
    {
        // 本机编辑器的 WebGL 模块曾缺少内置模板目录（WebGLTemplates/Default），
        // 现已用项目级模板 Assets/WebGLTemplates/Graybox，构建不再依赖编辑器内置模板
        PlayerSettings.WebGL.template = "PROJECT:Graybox";

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "BuildWebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[GrayboxSceneBuilder] WebGL 构建结果：{report.summary.result}，大小 {report.summary.totalSize} 字节");
    }

    [MenuItem("Starship Graybox/Capture Preview")]
    public static void CapturePreview()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var ship = GameObject.Find("PlayerShip");
        var cam = Camera.main;
        if (ship == null || cam == null)
        {
            Debug.LogError("[GrayboxSceneBuilder] 场景中缺少 PlayerShip 或 MainCamera");
            return;
        }

        RenderPreview(cam, ship.transform.position + new Vector3(0f, 2.6f, -9.5f),
            ship.transform.position + ship.transform.forward * 12f, "graybox_preview.png");
    }

    /// <summary>批量渲染星系各区域，用于不启动游戏时检查行星、小行星带、星云与前哨站。</summary>
    [MenuItem("Starship Graybox/Capture Galaxy Preview")]
    public static void CaptureGalaxyPreview()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("[GrayboxSceneBuilder] 场景中缺少 MainCamera");
            return;
        }

        RenderPreview(cam, new Vector3(3500f, 300f, 4600f), new Vector3(3500f, -900f, 7000f), "galaxy_planet.png");
        RenderPreview(cam, new Vector3(0f, 900f, 7400f), new Vector3(0f, 180f, 4600f), "galaxy_belt.png");
        RenderPreview(cam, new Vector3(-9000f, 2600f, 9600f), new Vector3(-9000f, 2600f, 13000f), "galaxy_nebula.png");
        RenderPreview(cam, new Vector3(4800f, 520f, -2300f), new Vector3(4800f, 400f, -3400f), "galaxy_outpost.png");
    }

    static void RenderPreview(Camera cam, Vector3 position, Vector3 lookAt, string fileName)
    {
        cam.transform.position = position;
        cam.transform.LookAt(lookAt);

        const int width = 1600;
        const int height = 900;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        cam.targetTexture = null;
        rt.Release();

        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../" + fileName));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        Debug.Log($"[GrayboxSceneBuilder] 预览已输出：{outPath}");
    }

    static GameObject CreateBoltPrefab(string name, Material material, bool isEnemy)
    {
        var root = new GameObject(name);
        var projectile = root.AddComponent<Projectile>();
        projectile.isEnemy = isEnemy;

        var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(root.transform, false);
        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        visual.transform.localScale = new Vector3(0.12f, 0.5f, 0.12f);

        var renderer = visual.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        string path = $"{PrefabDir}/{name}.prefab";
        AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static TargetDrone CreateDrone(
        string name, Transform parent, Vector3 localPosition,
        Material hull, Material core, Material explosion,
        Transform enemyTarget, GameObject enemyBoltPrefab, float angle)
    {
        var drone = new GameObject(name);
        drone.transform.SetParent(parent, false);
        drone.transform.localPosition = localPosition;

        var box = drone.AddComponent<BoxCollider>();
        box.size = new Vector3(7f, 7f, 7f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(drone.transform, false);
        AddPart(visual, "Core", PrimitiveType.Cube, Vector3.zero, new Vector3(2.2f, 2.2f, 2.2f), hull, Vector3.zero);
        AddPart(visual, "ArmX", PrimitiveType.Cube, Vector3.zero, new Vector3(6.6f, 0.5f, 0.5f), hull, Vector3.zero);
        AddPart(visual, "ArmZ", PrimitiveType.Cube, Vector3.zero, new Vector3(0.5f, 0.5f, 6.6f), hull, Vector3.zero);
        AddPart(visual, "Eye", PrimitiveType.Sphere, new Vector3(0f, 0f, 1.4f), new Vector3(1.4f, 1.4f, 1.4f), core, Vector3.zero);

        var droneTarget = drone.AddComponent<TargetDrone>();
        droneTarget.explosionMaterial = explosion;

        // AI 与武器参数在运行时由 enemies.json 的 scout 原型写入
        drone.AddComponent<EnemyPilot>();
        var profile = drone.AddComponent<EnemyProfile>();
        profile.archetype = "scout";
        profile.angle = angle;

        var droneMuzzle = new GameObject("Muzzle").transform;
        droneMuzzle.SetParent(drone.transform, false);
        droneMuzzle.localPosition = new Vector3(0f, 0f, 4f);

        var enemyWeapon = drone.AddComponent<EnemyWeapon>();
        enemyWeapon.target = enemyTarget;
        enemyWeapon.muzzle = droneMuzzle;
        enemyWeapon.projectilePrefab = enemyBoltPrefab;

        return droneTarget;
    }

    /// <summary>
    /// 护卫舰：干舷比无人机高一级的中型舰，碰撞盒按 12 m 舰长给出；外观由 enemies.json 的 corvette 模型覆盖。
    /// </summary>
    static TargetDrone CreateCorvette(
        string name, Transform parent, Vector3 localPosition,
        Material hull, Material glow, Material nav, Material explosion,
        Transform enemyTarget, GameObject enemyBoltPrefab, float angle)
    {
        var corvette = new GameObject(name);
        corvette.transform.SetParent(parent, false);
        corvette.transform.localPosition = localPosition;

        var box = corvette.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, 0.3f);
        box.size = new Vector3(6f, 3f, 12f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(corvette.transform, false);
        AddPart(visual, "Hull", PrimitiveType.Cube, Vector3.zero, new Vector3(2.4f, 1.3f, 9f), hull, Vector3.zero);
        AddPart(visual, "Prow", PrimitiveType.Cube, new Vector3(0f, 0.1f, 5.2f), new Vector3(1.1f, 0.8f, 2.6f), hull, Vector3.zero);
        AddPart(visual, "Bridge", PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.2f), new Vector3(1.2f, 0.8f, 2.2f), hull, Vector3.zero);
        AddPart(visual, "Glow", PrimitiveType.Sphere, new Vector3(0f, 0.1f, -4.6f), new Vector3(1.2f, 0.9f, 0.7f), glow, Vector3.zero);
        AddPart(visual, "NavL", PrimitiveType.Cube, new Vector3(-1.5f, 0.1f, -1f), new Vector3(0.12f, 0.12f, 0.12f), nav, Vector3.zero);
        AddPart(visual, "NavR", PrimitiveType.Cube, new Vector3(1.5f, 0.1f, -1f), new Vector3(0.12f, 0.12f, 0.12f), nav, Vector3.zero);

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(corvette.transform, false);
        muzzle.localPosition = new Vector3(0f, 0.1f, 6.2f);

        var target = corvette.AddComponent<TargetDrone>();
        target.explosionMaterial = explosion;

        corvette.AddComponent<EnemyPilot>();
        var profile = corvette.AddComponent<EnemyProfile>();
        profile.archetype = "corvette";
        profile.angle = angle;

        var weapon = corvette.AddComponent<EnemyWeapon>();
        weapon.target = enemyTarget;
        weapon.muzzle = muzzle;
        weapon.projectilePrefab = enemyBoltPrefab;

        return target;
    }

    static TargetDrone CreateHeavy(
        string name, Transform parent, Vector3 localPosition,
        Material hull, Material core, Material glow, Material nav, Material explosion,
        Transform enemyTarget, GameObject enemyBoltPrefab, float angle)
    {
        var heavy = new GameObject(name);
        heavy.transform.SetParent(parent, false);
        heavy.transform.localPosition = localPosition;
        heavy.transform.localScale = Vector3.one * 1.6f;

        var box = heavy.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, 0.5f);
        box.size = new Vector3(13f, 7f, 17f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(heavy.transform, false);
        AddPart(visual, "Hull", PrimitiveType.Cube, Vector3.zero, new Vector3(5.5f, 2.4f, 12f), hull, Vector3.zero);
        AddPart(visual, "Belly", PrimitiveType.Cube, new Vector3(0f, -1.4f, 0f), new Vector3(4.2f, 1.2f, 10f), hull, Vector3.zero);
        AddPart(visual, "Prow", PrimitiveType.Cube, new Vector3(0f, 0f, 6.6f), new Vector3(2.6f, 1.6f, 4.4f), hull, Vector3.zero);
        AddPart(visual, "Bridge", PrimitiveType.Cube, new Vector3(0f, 1.6f, -1f), new Vector3(2.6f, 1.2f, 3.4f), hull, Vector3.zero);
        AddPart(visual, "WingL", PrimitiveType.Cube, new Vector3(-5.4f, -0.2f, -2.5f), new Vector3(5.5f, 0.5f, 4.5f), hull, new Vector3(0f, 0f, -6f));
        AddPart(visual, "WingR", PrimitiveType.Cube, new Vector3(5.4f, -0.2f, -2.5f), new Vector3(5.5f, 0.5f, 4.5f), hull, new Vector3(0f, 0f, 6f));
        AddPart(visual, "EngineGlow", PrimitiveType.Sphere, new Vector3(0f, 0f, -6.6f), new Vector3(2.2f, 2.2f, 1.4f), glow, Vector3.zero);
        var eyeL = AddPart(visual, "EyeL", PrimitiveType.Sphere, new Vector3(-1.6f, 0.2f, 5.6f), new Vector3(1.5f, 1.5f, 1.5f), core, Vector3.zero);
        var eyeR = AddPart(visual, "EyeR", PrimitiveType.Sphere, new Vector3(1.6f, 0.2f, 5.6f), new Vector3(1.5f, 1.5f, 1.5f), core, Vector3.zero);
        AddPart(visual, "NavL", PrimitiveType.Cube, new Vector3(-7.8f, 0f, -2.5f), new Vector3(0.2f, 0.2f, 0.2f), nav, Vector3.zero);
        AddPart(visual, "NavR", PrimitiveType.Cube, new Vector3(7.8f, 0f, -2.5f), new Vector3(0.2f, 0.2f, 0.2f), nav, Vector3.zero);

        var drone = heavy.AddComponent<TargetDrone>();
        drone.explosionMaterial = explosion;

        // AI 与武器参数在运行时由 enemies.json 的 cruiser 原型写入
        heavy.AddComponent<EnemyPilot>();
        var profile = heavy.AddComponent<EnemyProfile>();
        profile.archetype = "cruiser";
        profile.angle = angle;

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(heavy.transform, false);
        muzzle.localPosition = new Vector3(0f, 0f, 9.5f);

        var weapon = heavy.AddComponent<HeavyWeapon>();
        weapon.target = enemyTarget;
        weapon.muzzle = muzzle;
        weapon.projectilePrefab = enemyBoltPrefab;
        weapon.chargeGlowA = eyeL.transform;
        weapon.chargeGlowB = eyeR.transform;

        return drone;
    }

    static void CreateWingman(
        string name, SquadCommander commander, Material hull, Material armor, Material glow,
        Material nav, Material explosion, GameObject boltPrefab)
    {
        var wing = new GameObject(name);
        int index = commander.wingmen.Count;
        wing.transform.position = commander.leader.position +
                                 commander.leader.rotation * new Vector3((index - 1) * 12f, -2f, -22f - index * 6f);

        var box = wing.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, 0.2f);
        box.size = new Vector3(2.6f, 1.2f, 4.6f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(wing.transform, false);
        AddPart(visual, "Hull", PrimitiveType.Cube, Vector3.zero, new Vector3(1f, 0.5f, 3.2f), hull, Vector3.zero);
        AddPart(visual, "Nose", PrimitiveType.Cube, new Vector3(0f, 0f, 2.1f), new Vector3(0.6f, 0.3f, 1.1f), armor, Vector3.zero);
        AddPart(visual, "WingL", PrimitiveType.Cube, new Vector3(-1.2f, 0f, -0.3f), new Vector3(1.8f, 0.1f, 1.2f), armor, new Vector3(0f, 0f, -10f));
        AddPart(visual, "WingR", PrimitiveType.Cube, new Vector3(1.2f, 0f, -0.3f), new Vector3(1.8f, 0.1f, 1.2f), armor, new Vector3(0f, 0f, 10f));
        AddPart(visual, "Glow", PrimitiveType.Sphere, new Vector3(0f, 0f, -1.7f), new Vector3(0.22f, 0.22f, 0.22f), glow, Vector3.zero);
        AddPart(visual, "NavL", PrimitiveType.Cube, new Vector3(-2f, 0f, -0.3f), new Vector3(0.1f, 0.1f, 0.1f), nav, Vector3.zero);
        AddPart(visual, "NavR", PrimitiveType.Cube, new Vector3(2f, 0f, -0.3f), new Vector3(0.1f, 0.1f, 0.1f), nav, Vector3.zero);

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(wing.transform, false);
        muzzle.localPosition = new Vector3(0f, 0f, 2.6f);

        var wingman = wing.AddComponent<Wingman>();
        wingman.muzzle = muzzle;
        wingman.projectilePrefab = boltPrefab;
        wingman.explosionMaterial = explosion;
        wingman.maxHealth = 55f;
        wingman.attackAngle = (index - 1) * 35f;
        commander.wingmen.Add(wingman);
    }

    /// <summary>灰盒空间站：中央轮毂 + 支撑臂 + 12 段外环（-Z 留机库开口）+ 导航灯。结构件保留碰撞体。</summary>
    static void BuildStation(Transform root, Material hull, Material armor, Material glow, Material nav)
    {
        AddPart(root, "Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(56f, 40f, 56f), hull, Vector3.zero, true);
        AddPart(root, "HubCap", PrimitiveType.Cylinder, new Vector3(0f, 42f, 0f), new Vector3(40f, 4f, 40f), armor, Vector3.zero, true);
        AddPart(root, "Beacon", PrimitiveType.Sphere, new Vector3(0f, 50f, 0f), new Vector3(10f, 10f, 10f), glow, Vector3.zero);

        AddPart(root, "ArmXPos", PrimitiveType.Cube, new Vector3(115f, 0f, 0f), new Vector3(230f, 8f, 14f), armor, Vector3.zero, true);
        AddPart(root, "ArmXNeg", PrimitiveType.Cube, new Vector3(-115f, 0f, 0f), new Vector3(230f, 8f, 14f), armor, Vector3.zero, true);
        AddPart(root, "ArmZPos", PrimitiveType.Cube, new Vector3(0f, 0f, 115f), new Vector3(14f, 8f, 230f), armor, Vector3.zero, true);
        // -Z 方向由机库取代支撑臂，只保留轮毂到机库的连接脊
        AddPart(root, "HangarSpine", PrimitiveType.Cube, new Vector3(0f, 0f, -68f), new Vector3(14f, 8f, 86f), armor, Vector3.zero, true);

        // 外环：12 段短舱，绕 Y 轴均匀排布，正 -Z 一段留作机库开口
        for (int i = 0; i < 12; i++)
        {
            if (i == 6) continue;

            float angle = i * 30f;
            float rad = angle * Mathf.Deg2Rad;
            var pos = new Vector3(Mathf.Sin(rad) * 230f, 0f, Mathf.Cos(rad) * 230f);
            AddPart(root, $"Ring{i + 1}", PrimitiveType.Cube, pos, new Vector3(112f, 14f, 32f), hull, new Vector3(0f, angle, 0f), true);
            AddPart(root, $"RingGlow{i + 1}", PrimitiveType.Cube, pos + new Vector3(0f, -9f, 0f),
                new Vector3(88f, 2f, 6f), glow, new Vector3(0f, angle, 0f));
        }

        // 导航灯放在对角位置，避开 -Z 的机库入口
        float[] lightAngles = { 45f, 135f, 225f, 315f };
        foreach (float angle in lightAngles)
        {
            float rad = angle * Mathf.Deg2Rad;
            var pos = new Vector3(Mathf.Sin(rad) * 230f, 8f, Mathf.Cos(rad) * 230f);
            AddPart(root, "NavLight", PrimitiveType.Cube, pos, new Vector3(7f, 7f, 7f), nav, Vector3.zero);
        }
    }

    /// <summary>
    /// 实体机库：开口朝 -Z 的大型停泊通道（地板/顶棚/侧墙/后墙 + 肋梁与引导灯），
    /// 舰船可以从入口飞入，滑到泊位后停稳。
    /// </summary>
    static void BuildHangar(Transform root, Material hull, Material armor, Material glow, Material nav)
    {
        // 主体框架：z 从 -350 到 -110，内部净高约 50 m
        AddPart(root, "HangarFloor", PrimitiveType.Cube, new Vector3(0f, -36f, -230f), new Vector3(104f, 10f, 240f), armor, Vector3.zero, true);
        AddPart(root, "HangarCeiling", PrimitiveType.Cube, new Vector3(0f, 26f, -230f), new Vector3(104f, 10f, 240f), armor, Vector3.zero, true);
        AddPart(root, "HangarWallL", PrimitiveType.Cube, new Vector3(-54f, -5f, -230f), new Vector3(10f, 72f, 240f), hull, Vector3.zero, true);
        AddPart(root, "HangarWallR", PrimitiveType.Cube, new Vector3(54f, -5f, -230f), new Vector3(10f, 72f, 240f), hull, Vector3.zero, true);
        AddPart(root, "HangarBack", PrimitiveType.Cube, new Vector3(0f, -5f, -116f), new Vector3(104f, 72f, 12f), armor, Vector3.zero, true);

        // 内部肋梁与灯带
        for (int i = 0; i < 4; i++)
        {
            float z = -150f - i * 56f;
            AddPart(root, "HangarRibL", PrimitiveType.Cube, new Vector3(-47f, -5f, z), new Vector3(6f, 58f, 8f), hull, Vector3.zero);
            AddPart(root, "HangarRibR", PrimitiveType.Cube, new Vector3(47f, -5f, z), new Vector3(6f, 58f, 8f), hull, Vector3.zero);
            AddPart(root, "HangarTopGlow", PrimitiveType.Cube, new Vector3(0f, 19f, z), new Vector3(76f, 2f, 5f), glow, Vector3.zero);
            AddPart(root, "HangarSideGlowL", PrimitiveType.Cube, new Vector3(-48f, 2f, z), new Vector3(2f, 2f, 40f), glow, Vector3.zero);
            AddPart(root, "HangarSideGlowR", PrimitiveType.Cube, new Vector3(48f, 2f, z), new Vector3(2f, 2f, 40f), glow, Vector3.zero);
        }

        // 泊位停机垫与地面引导线
        AddPart(root, "HangarPad", PrimitiveType.Cylinder, new Vector3(0f, -30f, -190f), new Vector3(74f, 2f, 74f), armor, Vector3.zero, true);
        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 30f);
            AddPart(root, "PadGuide", PrimitiveType.Cube, new Vector3(0f, -27.4f, -190f) + offset,
                new Vector3(8f, 1f, 2f), glow, new Vector3(0f, angle, 0f));
        }

        AddPart(root, "GuideLineL", PrimitiveType.Cube, new Vector3(-20f, -30.5f, -252f), new Vector3(3f, 1f, 150f), glow, Vector3.zero);
        AddPart(root, "GuideLineR", PrimitiveType.Cube, new Vector3(20f, -30.5f, -252f), new Vector3(3f, 1f, 150f), glow, Vector3.zero);

        // 机库门框与入口灯
        AddPart(root, "MouthTop", PrimitiveType.Cube, new Vector3(0f, 34f, -352f), new Vector3(132f, 14f, 16f), armor, Vector3.zero, true);
        AddPart(root, "MouthBottom", PrimitiveType.Cube, new Vector3(0f, -44f, -352f), new Vector3(132f, 10f, 16f), armor, Vector3.zero, true);
        AddPart(root, "MouthL", PrimitiveType.Cube, new Vector3(-62f, -5f, -352f), new Vector3(16f, 78f, 16f), armor, Vector3.zero, true);
        AddPart(root, "MouthR", PrimitiveType.Cube, new Vector3(62f, -5f, -352f), new Vector3(16f, 78f, 16f), armor, Vector3.zero, true);
        AddPart(root, "MouthLightL", PrimitiveType.Sphere, new Vector3(-46f, 20f, -344f), new Vector3(4f, 4f, 4f), nav, Vector3.zero);
        AddPart(root, "MouthLightR", PrimitiveType.Sphere, new Vector3(46f, 20f, -344f), new Vector3(4f, 4f, 4f), nav, Vector3.zero);
        AddPart(root, "MouthHazard", PrimitiveType.Cube, new Vector3(0f, 26f, -344f), new Vector3(96f, 1.5f, 2f), glow, Vector3.zero);
    }

    /// <summary>机库外的进场引导灯：两条由远及近的灯带，提示入港轴线。</summary>
    static void BuildApproachLights(Transform root, Material glow, Material nav)
    {
        for (int i = 0; i < 4; i++)
        {
            float z = -i * 32f;
            AddPart(root, "ApproachLightL", PrimitiveType.Sphere, new Vector3(-30f, 0f, z), new Vector3(4f, 4f, 4f), glow, Vector3.zero);
            AddPart(root, "ApproachLightR", PrimitiveType.Sphere, new Vector3(30f, 0f, z), new Vector3(4f, 4f, 4f), glow, Vector3.zero);
        }
        AddPart(root, "ApproachBeacon", PrimitiveType.Cube, new Vector3(0f, 12f, 32f), new Vector3(3f, 3f, 3f), nav, Vector3.zero);
    }

    /// <summary>停泊口灰盒：对接环 + 两侧夹臂 + 引导灯（舰船停靠时吸附在原点）。</summary>
    static void BuildDockBay(Transform root, Material armor, Material glow)
    {
        AddPart(root, "Socket", PrimitiveType.Cylinder, new Vector3(0f, 0f, -8f), new Vector3(18f, 5f, 18f), armor, new Vector3(90f, 0f, 0f), true);
        AddPart(root, "ClampL", PrimitiveType.Cube, new Vector3(-12f, 0f, -12f), new Vector3(4f, 5f, 22f), armor, Vector3.zero, true);
        AddPart(root, "ClampR", PrimitiveType.Cube, new Vector3(12f, 0f, -12f), new Vector3(4f, 5f, 22f), armor, Vector3.zero, true);
        AddPart(root, "DockLightL", PrimitiveType.Sphere, new Vector3(-9f, 7f, -4f), new Vector3(2.5f, 2.5f, 2.5f), glow, Vector3.zero);
        AddPart(root, "DockLightR", PrimitiveType.Sphere, new Vector3(9f, 7f, -4f), new Vector3(2.5f, 2.5f, 2.5f), glow, Vector3.zero);
    }

    /// <summary>行星载体：根节点负责位置/流式加载，球体作为子物体负责外观。</summary>
    static GameObject CreatePlanet(string name, Vector3 position, float diameter, Material material)
    {
        var rig = new GameObject(name);
        rig.transform.position = position;

        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(rig.transform, false);
        body.transform.localScale = Vector3.one * diameter;

        var renderer = body.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return rig;
    }

    /// <summary>行星环：24 段薄板围成一圈，跟着行星一起自转/公转。</summary>
    static void BuildPlanetRing(Transform planet, float radius, Material material)
    {
        const int segments = 24;
        float segmentLength = Mathf.PI * 2f * radius / segments * 1.08f;

        for (int i = 0; i < segments; i++)
        {
            float angle = i * 360f / segments;
            float rad = angle * Mathf.Deg2Rad;
            var position = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);
            AddPart(planet, $"Ring{i + 1:00}", PrimitiveType.Cube, position,
                new Vector3(segmentLength, 14f, 260f), material, new Vector3(0f, angle, 8f));
        }
    }

    /// <summary>程序化低模岩石网格，作为小行星带所有实例的共享网格。</summary>
    static Mesh CreateAsteroidMeshAsset()
    {
        const string meshDir = "Assets/Meshes";
        EnsureFolder(meshDir);
        string path = $"{meshDir}/SM_Asteroid.asset";
        AssetDatabase.DeleteAsset(path);

        var mesh = BuildAsteroidMesh();
        mesh.name = "SM_Asteroid";
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    static Mesh BuildAsteroidMesh()
    {
        const float t = 1.618034f;
        var verts = new List<Vector3>
        {
            new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
            new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
            new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
        };

        int[] baseTriangles =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        // 一级细分，让岩石从二十面体变成有起伏的低模石块
        var midpoints = new Dictionary<long, int>();
        var triangles = new List<int>(baseTriangles.Length * 4);
        for (int i = 0; i < baseTriangles.Length; i += 3)
        {
            int a = baseTriangles[i];
            int b = baseTriangles[i + 1];
            int c = baseTriangles[i + 2];
            int ab = Midpoint(verts, midpoints, a, b);
            int bc = Midpoint(verts, midpoints, b, c);
            int ca = Midpoint(verts, midpoints, c, a);

            triangles.Add(a); triangles.Add(ab); triangles.Add(ca);
            triangles.Add(b); triangles.Add(bc); triangles.Add(ab);
            triangles.Add(c); triangles.Add(ca); triangles.Add(bc);
            triangles.Add(ab); triangles.Add(bc); triangles.Add(ca);
        }

        var finalVerts = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++)
        {
            Vector3 direction = verts[i].normalized;
            float jitter = 0.82f
                         + Mathf.PerlinNoise(direction.x * 2.7f + 5.3f, direction.y * 2.7f + 1.7f) * 0.26f
                         + Mathf.PerlinNoise(direction.z * 3.9f + 9.1f, direction.x * 3.9f + 2.3f) * 0.16f;
            finalVerts[i] = direction * jitter;
        }

        var mesh = new Mesh();
        mesh.SetVertices(finalVerts);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static int Midpoint(List<Vector3> verts, Dictionary<long, int> cache, int a, int b)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (cache.TryGetValue(key, out int existing)) return existing;

        Vector3 midpoint = (verts[a] + verts[b]) * 0.5f;
        midpoint.Normalize();
        verts.Add(midpoint);

        int index = verts.Count - 1;
        cache[key] = index;
        return index;
    }

    /// <summary>小行星带：共享网格 + 随机缩放/旋转，根部整体参与流式加载。</summary>
    static GameObject BuildAsteroidBelt(Mesh rockMesh, Material rockMaterial)
    {
        var root = new GameObject("AsteroidBelt");
        root.transform.position = new Vector3(0f, 180f, 4600f);

        var random = new System.Random(20261114);
        const int rockCount = 130;

        for (int i = 0; i < rockCount; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float radius = 1500f + (float)random.NextDouble() * 700f;
            float height = ((float)random.NextDouble() - 0.5f) * 520f;

            var rock = new GameObject($"Rock{i + 1:000}");
            rock.transform.SetParent(root.transform, false);
            rock.transform.localPosition = new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);

            float size = 7f + (float)random.NextDouble() * 33f;
            rock.transform.localScale = new Vector3(
                size * (0.7f + (float)random.NextDouble() * 0.8f),
                size * (0.6f + (float)random.NextDouble() * 0.7f),
                size * (0.7f + (float)random.NextDouble() * 0.8f));
            rock.transform.localRotation = Quaternion.Euler(
                (float)random.NextDouble() * 360f,
                (float)random.NextDouble() * 360f,
                (float)random.NextDouble() * 360f);

            rock.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            var renderer = rock.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = rockMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = false;

            // 注意：不要给岩石打 BatchingStatic。静态合批会把岩石的世界坐标烘进合并网格，
            // 浮动原点重定位后根节点被平移、合批网格却留在原地，远看就是"陨石堆刷新到别处"。
            // 130 块共用同一网格与材质，运行时动态合批/少量 draw call 可以接受。
        }

        return root;
    }

    /// <summary>星云：两层单面加色球壳，外部只渲染外表面，进入后切换内表面，降低 overdraw。</summary>
    static GameObject BuildNebulaField(string name, Vector3 position, Material[] outsideMaterials, Material[] insideMaterials)
    {
        var root = new GameObject(name);
        root.transform.position = position;

        var shells = new Renderer[2];
        var outside = new Material[2];
        var inside = new Material[2];

        for (int i = 0; i < 2; i++)
        {
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = $"Shell{i + 1}";
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.transform.SetParent(root.transform, false);
            shell.transform.localPosition = new Vector3((i - 0.5f) * 320f, i * 160f, i * 220f);
            shell.transform.localScale = Vector3.one * (2800f + i * 1100f);
            shell.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);

            var renderer = shell.GetComponent<MeshRenderer>();
            outside[i] = outsideMaterials[i % outsideMaterials.Length];
            inside[i] = insideMaterials[i % insideMaterials.Length];
            renderer.sharedMaterial = outside[i];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            shells[i] = renderer;

            var motion = shell.AddComponent<CelestialMotion>();
            motion.spinDegreesPerSecond = 1.2f + i * 0.7f;
        }

        var volume = root.AddComponent<NebulaVolume>();
        volume.shells = shells;
        volume.outsideMaterials = outside;
        volume.insideMaterials = inside;
        volume.radius = 2150f;

        return root;
    }

    static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material, Vector3 localEuler, bool collide = false)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        if (!collide) Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localEulerAngles = localEuler;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }

    static Material CreateMaterial(string name, string shaderName, System.Action<Material> setup)
    {
        string path = $"{MaterialDir}/{name}.mat";
        AssetDatabase.DeleteAsset(path);

        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[GrayboxSceneBuilder] 找不到着色器：{shaderName}");
            return null;
        }

        var material = new Material(shader) { name = name };
        setup?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Texture2D CreateStarTextureAsset()
    {
        string path = $"{TextureDir}/T_Stars.png";
        var texture = StarTextureUtility.Create();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D CreateNebulaTextureAsset()
    {
        string path = $"{TextureDir}/T_Nebula.png";
        var texture = StarTextureUtility.CreateNebula();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}




