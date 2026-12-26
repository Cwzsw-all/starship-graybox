# 星盒 STARBOX（Starship Graybox）

Unity 2022.3 太空舰队射击 / 空间站经营原型。项目从一个「用 Cube / Cylinder / Sphere 拼出来的纯灰盒」起步，逐步演进为具备多舰型、武器与敌舰 AI、僚机编队指挥、空间站建造、行星探索、剧情分支、键位重绑定与 WebGL 移动端触控适配的可玩版本。

本仓库是**源码与设计文档展示版**：收录 110 个运行时 C# 脚本（约 2.4 万行）、25 个编辑器管线脚本（约 4,500 行）、7 个自定义 Shader、数据驱动 JSON 配置，以及 14 份设计 / 验收 / 复盘文档。

![标题页](screenshots/01-title.png)

## 画面

| 战斗 HUD（移动端触控层） | 战术星图 |
|---|---|
| ![战斗 HUD](screenshots/05-battle-hud.png) | ![战术星图](screenshots/06-tactical-starmap.png) |

| 行星近轨 | 交火 |
|---|---|
| ![行星近轨](screenshots/08-planet-close.png) | ![交火](screenshots/03-combat.png) |

| 舰型分色设计 · 长矛级 | 舰型分色设计 · 泰坦级 |
|---|---|
| ![长矛级](screenshots/design-spearhead.png) | ![泰坦级](screenshots/design-titan.png) |

| 概念图 · 深空巡航 | 概念图 · 舰队遭遇 |
|---|---|
| ![深空巡航](screenshots/concept-01-deep-space-cruise.jpg) | ![舰队遭遇](screenshots/concept-02-fleet-encounter.jpg) |

> 截图来自工程的验收报告与上架材料，均为实际构建运行画面（含浏览器 WebGL 与移动端视口实测）。

## 技术规模

| 项 | 数量 |
|---|---|
| 运行时 C# 脚本 | 110 个，约 24,249 行 |
| 编辑器 C# 脚本 | 25 个，约 4,474 行 |
| 自定义 Shader | 7 个（星云、行星表面 / 云层 / 环 / 大气、Bloom、SkySphere） |
| 数据驱动配置 | `Assets/Resources/Data/` 下 18 个 JSON（舰船、武器、敌舰、模块、建筑、剧情等） |
| 引擎与管线 | Unity 2022.3.62f3c1，内置渲染管线，旧版 Input Manager，OnGUI UI |
| 目标平台 | Windows 桌面、WebGL 浏览器、移动端浏览器（触控适配） |

## 玩法与系统

- **飞行与战斗**：`ShipController`、`WeaponSystem`、`Projectile` / `ProjectilePool`（对象池）、`HeavyWeapon`、`PlayerDefense`、`ShieldArc`、`CombatFx`、`BurstEffect`、`ChaseCamera`、`FloatingOrigin`（大尺度坐标防抖）。
- **敌舰与 AI**：`EnemySquad`、`EnemyArmada`、`EnemyPilot`、`EnemyProfile`、`EnemyWeapon`、`CruiserBoss`、`HostilePatrolSquad`、`WaveDirector`、`TargetDrone`。
- **编队指挥**：`SquadCommander`、`Wingman`、`FleetLoadout` —— 3 个僚机槽位，支持队形切换、集火 / 跟随、优先目标与阵亡 / 归位状态。
- **成长与经营**：`Economy`、`Progression`、`HangarScreen`（机库）、`RefitScreen`（改造）、`DrawScreen`（抽奖）、`StationBuildScreen`、`SpaceStation`、`StationFacilities`、`StationFacilityKit`、`StationHealth`、`ModuleCatalog`、`ShipModelCatalog`、`ShipCodex`。
- **行星与探索**：`PlanetVisual`、`PlanetSurface`、`PlanetProximity`、`PlanetKnowledge`、`PlanetLogScreen`、`PlanetNightLights`、`StarMapScreen`、`TacticalMap`、`CelestialMotion`、`SectorEnvironment`、`ParallaxSky`、`NebulaVolume`、`WorldStreamer`。
- **剧情与阵营**：`StoryDirector`、`StoryData`、`ChoiceCard`（带代价的决策卡）、`Contracts` / `ContractBoard`（合同）、`FactionSystem`、`FactionEscort`、`CommPanel`、`EndingDirector`、`EndingScreen`、`MemoryIndex`、`IndexScreen`。
- **存档与输入**：`SaveService`（PlayerPrefs 持久化，WebGL 后备方案）、`InputBindings`（动作→按键重绑定与冲突检测）、`GameInput`、`TouchControls`（虚拟摇杆与触摸层）、`WebGLPointerLock`、`PauseMenu`。
- **界面与性能**：`ScreenPanel`、`UiTheme` / `UiAtlas` / `UiFont` / `UiFeedback`、`PerfHud`、`PerfProbe`、`DeviceMetrics`、`BrowserMetricsBridge`。
- **编辑器管线**：`GrayboxSceneBuilder`（程序化搭建场景）、`AssetPipelineTools`、`BuildTT`（WebGL 打包）、`P2*` / `P3*` 资产与发光设置、`PlanetSetup`、`ShipAssetImportPostprocessor` 等。

## 文档

| 文档 | 内容 |
|---|---|
| [design-visual-overhaul.md](docs/design-visual-overhaul.md) | 界面 / 画质 / 环境 / 舰船与世界观优化方案：视觉定位、色板、OnGUI 信息架构与性能预算 |
| [esc-pause-settings-menu.md](docs/esc-pause-settings-menu.md) | ESC 暂停菜单与键位重绑定设计：统一键位服务、冲突处理、PlayerPrefs 持久化 |
| [baseline-report.md](docs/baseline-report.md) | 阶段 0 基线确认报告：现状问题、输入层结论、可复现的构建与冒烟命令 |
| [webgl-mobile-adaptation.md](docs/webgl-mobile-adaptation.md) | WebGL 构建与移动端适配：虚拟摇杆、视口缩放、真机接入 |
| [touch-modal-navigation.md](docs/touch-modal-navigation.md) | 模态面板的触摸导航（方向键 / Enter / Esc / Tab） |
| [mobile-fixes.md](docs/mobile-fixes.md) | 手机端三条缺陷修复：强制横屏、恒开火、菜单空白（CJK 字形缺失） |
| [touch-fire-button.md](docs/touch-fire-button.md) | 手机专用开火键与「F 键只停靠」修复记录 |
| [flight-collision-fixes.md](docs/flight-collision-fixes.md) | 航行与天体碰撞修复记录 |
| [planet-system-plan.md](docs/planet-system-plan.md) | 星球系统计划：分层渲染、LOD、六颗行星参数、轨道层玩法接口 |
| [enemy-ship-design.md](docs/enemy-ship-design.md) | 敌舰编制、美术方案、技术接入与验收标准 |
| [story-worldbuilding.md](docs/story-worldbuilding.md) | 三幕主线、六大势力、声望 / 合同 / 遗迹扫描 / 决策卡四个系统 |
| [mother-station-integration.md](docs/mother-station-integration.md) | 母站精细模型接入记录 |
| [douyin-minigame-feasibility.md](docs/douyin-minigame-feasibility.md) | 小游戏上架可行性评估与浏览器 WebGL 实测 |
| [minigame-refactor-checklist.md](docs/minigame-refactor-checklist.md) | 上架小游戏的改造清单与工时估算 |

## 仓库结构

```
starship-graybox/
├── docs/                         # 设计、验收与复盘文档（14 份）
├── screenshots/                  # 实机截图、舰型分色设计、概念图
└── src/
    ├── Assets/
    │   ├── Scripts/              # 110 个运行时 C# 脚本
    │   ├── Editor/               # 25 个编辑器管线脚本
    │   ├── Shaders/              # 7 个自定义 Shader
    │   └── Resources/Data/       # 18 个数据驱动 JSON
    ├── Packages/manifest.json
    └── ProjectSettings/ProjectVersion.txt
```

## 关于运行

本仓库**不包含** `Library/`、`Build*` 构建产物、第三方小游戏 SDK 插件、美术模型与贴图资源，因此不能直接在本仓库内一键打开或构建。完整工程需在本地 Unity `2022.3.62f3c1` 中打开原始项目。

为保护隐私，源码中的平台 AppID、构建输出路径与本机绝对路径已替换为占位符（`your-appid`、`Build`、`<project-root>` 等）。

## License

代码与文档采用 [MIT](LICENSE)。`screenshots/` 中的游戏画面、设计图与概念图版权归项目作者所有，仅用于本项目展示。
