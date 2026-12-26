# 星球系统 · 计划与方案（v1 提案）

工程：`StarshipGraybox`（Unity 2022.3 / Built-in RP / IMGUI UI）
现状基线：4 颗行星（`Planet` 蓝 / `PlanetJade` 翠 / `PlanetEmber` 烬 / `PlanetIce` 霜）都是 `CreatePrimitive(Sphere)` + Standard 纯色材质，烬星环是 24 块薄板拼的；`CelestialMotion` 已有自转/公转，`WorldStreamer` 按 9000m 半径唤醒，`PerfHud` 已持有主行星与半径做 HUD 标记，`ColonyState`/`ColonyRecord` 只有空数据结构，没接玩法。

---

## 0. 结论

建议走 **方案 B：视觉重构 + 轨道层玩法 + 殖民产出**，不做真实地表降落。

- 工时 **17–22 人日**，分 4 个里程碑，2 周半到 3 周。
- 其中"视觉"部分 5–7 人日就能让四颗球从灰盒变成能看的主角，建议先做——这是玩家第一眼看到的东西。
- 地表降落/地形单独作为 P2 选做项，再加 **10–14 人日**，且会显著拉高包体与内存，与"上小游戏"的资源预算冲突。

---

## 1. 目标与范围

### 要做

1. **六颗风格可辨识的行星**：现有 4 颗重做外观，新增 2 颗（气态巨行星、冰巨星），每颗有独立的色彩、地形/云带、大气与环参数。
2. **程序化外观**：不依赖大贴图，用 shader + 3D 噪声出地形、云层、夜灯与大气边缘光；分辨率无关，天然适配小游戏包体。
3. **接近与档案**：飞近行星触发 HUD 提示，打开"行星档案"面板（类型、半径、重力、资源、殖民地状态）。
4. **扫描与资源**：消耗时间做一次扫描，得到该行星的资源标签与可殖民等级；未扫描时信息是"未知"。
5. **轨道站与殖民产出**：可殖民行星允许投放殖民舱，按等级周期产出合金/碎片，接入现有 `Economy` 与 `ColonyState`。
6. **远景/近景无缝**：从 200km 外到 500m 内不跳变；`FloatingOrigin` 与 `WorldStreamer` 协同，休眠时保留自转相位。

### 不做（本期）

- 真实地表降落、地形碰撞、步行/地表战斗
- 行星大气内飞行与再入热效应
- 多星系、星际跃迁（后续单独做）

---

## 2. 视觉方案

### 2.1 单颗行星的层结构（每层 1 个 draw call）

| 层 | 内容 | 实现 |
|---|---|---|
| 地表 | 大陆/海洋/极冠/山脉色带 | 表面 shader：物体空间三平面 3D 噪声（FBM 4 octave），避免球面 UV 接缝 |
| 云层 | 半透明流云带 | 同 shader 第二层壳（半径 ×1.03），噪声沿经度缓慢偏移 |
| 夜灯 | 暗面城市光点 | 暗面 + 噪声阈值 + 暖色，用 `_NightGlow` 强度控制 |
| 大气 | 边缘散射光 | 外扩壳（×1.08，BackFace），Fresnel + 太阳方向，加法混合 |
| 环 | 尘埃/冰粒环带 | 圆环 Mesh + 径向条带噪声 + alpha，投影可选 |

总计每颗 ≤ 4 draw call；六颗同屏 ≤ 24，符合小游戏预算。

### 2.2 LOD 与远景

- **L0 近景**（≤ 3000m）：球面细分 96×48（约 4.6k 三角面）+ 云壳 + 大气壳 + 环
- **L1 中景**（3–15km）：48×24（约 1.2k）
- **L2 远景**（>15km）：低模球（24×12）+ 关闭云与大气内层，只留边缘光
- **Impostor 备选**（>60km）：单张程序化生成的球体贴图 billboard，仅当 L2 仍超预算时启用

LOD 切换按相机距离 + 屏幕占比双阈值，带滞回，避免边界闪烁。

### 2.3 六颗行星的参数表（定稿待你确认）

| id | 名称 | 类型 | 主色 | 特征 | 环 |
|---|---|---|---|---|---|
| `planet_azure` | 蓝 | 海洋行星 | 深蓝 + 青蓝云带 | 夜灯最密，可殖民 | 无 |
| `planet_jade` | 翠 | 丛林行星 | 墨绿 + 暖黄沙漠带 | 云层厚，资源富 | 无 |
| `planet_ember` | 烬 | 熔岩行星 | 暗红 + 橙金裂隙 | 自发光裂隙，不可殖民 | 有（现成环重做） |
| `planet_frost` | 霜 | 冰行星 | 冰白 + 淡青极冠 | 高反照率，强边缘光 | 无 |
| `planet_vast` | 苍（新增） | 气态巨行星 | 米金 + 赭色条带 | 条纹湍流 + 大红斑式涡旋 | 有（多层薄环） |
| `planet_umbra` | 玄（新增） | 冰巨星 | 靛紫 + 深蓝 | 稀薄大气、强 rim | 有（细环） |

恒星保持现有 `SystemCore` 位置与程序化星表，作为唯一平行光方向来源。

---

## 3. 玩法方案（轨道层）

### 3.1 玩家流程

1. 远处看到行星 → HUD 目标框（复用现有目标标记样式），显示名称与距离。
2. 距离 < 8000m：出现"接近"提示，行星档案可打开（`Tab` 循环目标 / 触屏点按）。
3. 距离 < 3000m：可发起扫描，进度条 6–10 秒（可被打断），完成后解锁资源标签与殖民等级。
4. 可殖民行星：投放殖民舱（消耗合金 + 殖民舱道具），进入"轨道站"状态，可对接（复用现有停靠逻辑）。
5. 殖民地产出：按等级每 N 分钟结算合金/碎片，离线也结算（用 `savedAt` 时间差）。

### 3.2 与现有系统的接口

| 现有 | 复用方式 |
|---|---|
| `Progression`（碎片/抽卡/编成） | 殖民地直接产碎片，进入同一经济循环 |
| `Economy`（合金 162 起） | 殖民舱消耗合金；产出合金 |
| `StationFacilities`（空间站建造） | 轨道站作为"轻量站点"，只开 2–3 个设施位 |
| `ColonyState`/`ColonyRecord` | 直接补字段（等级、建筑、产出计时、上次结算时间） |
| `WorldStreamer` | 行星作为 chunk 已有，补"休眠时冻结自转相位" |
| `PerfHud` 行星标记 | 扩成"多天体标记"，支持 6 颗 |
| `ScreenPanel`（IMGUI 面板基类） | 行星档案/扫描/殖民面板直接继承，风格统一 |
| `SaveService`（v2 存档） | 加到 v3：`colonies[]`、`scanned[]` |

### 3.3 交互与按键（沿用现有 `InputBindings` / `GameAction`）

- 新增 `GameAction.ScanTarget`（默认 `V`）与 `GameAction.OpenPlanetLog`（默认 `P`）
- 触屏：接近提示气泡 + 右下"扫描"按钮；档案面板走模态层（`TouchControls` 已支持模态方向键）

---

## 4. 技术架构

### 4.1 新增文件

| 文件 | 职责 |
|---|---|
| `Assets/Scripts/PlanetDefinition.cs` | 数据类：id/名称/类型/半径/噪声种子/配色/环/资源/可殖民等级 |
| `Assets/Scripts/PlanetCatalog.cs` | 运行时目录（Resources 或统一数据层加载） |
| `Assets/Scripts/PlanetVisual.cs` | 应用参数、LOD 切换、自转相位、环与大气壳管理 |
| `Assets/Scripts/PlanetProximity.cs` | 距离分档（远/近/轨道）、触发提示与音效 |
| `Assets/Scripts/PlanetScanController.cs` | 扫描进度、中断、结果写档 |
| `Assets/Scripts/ColonyService.cs` | 殖民舱投放、等级升级、产出结算（含离线） |
| `Assets/Scripts/PlanetLogScreen.cs` | 继承 `ScreenPanel` 的档案/扫描/殖民界面 |
| `Assets/Shaders/PlanetSurface.shader` | 地表 + 云 + 夜灯 + 大气边缘（一个 shader 出主体） |
| `Assets/Shaders/PlanetAtmosphere.shader` | 外扩壳边缘散射 |
| `Assets/Shaders/PlanetRing.shader` | 环带条带 + alpha |
| `Assets/Editor/PlanetSetup.cs` | 批量建 6 颗行星、生成材质与 LOD、写入场景（替代现有手写 4 颗） |
| `Assets/Editor/PlanetPreview.cs` | 离屏渲染 6 颗行星特写，出 `Reports/planets/*.png` 供验收 |

### 4.2 场景改造（`GrayboxSceneBuilder`）

现有 4 颗改为由 `PlanetSetup` 按数据表实例化；保留 `CelestialMotion`（补 `orbitCenter` 与相位持久化）；`BuildPlanetRing` 从方块环改为环形 Mesh；`WorldStreamer` 的 4 个 chunk 扩到 6 个，半径按行星尺寸给（大行星 12km）。

### 4.3 性能与平台约束

- 目标：六颗行星同屏 ≤ 24 draw call，≤ 25k 三角面，材质实例 ≤ 6 套（共享 1 张 512 噪声图）。
- 不用曲面细分、不用屏幕空间后处理做大气；WebGL 下避开 `#pragma target 4.5`，控制到 3.0/3.5。
- 大尺度坐标：行星半径 1500m、轨道半径 10km 级，`FloatingOrigin` 位移时行星根节点需同步（沿用现有 chunk 机制，确认一次即可）。

---

## 5. 数据与存档

`Assets/StreamingAssets/Data/planets.json`（若上小游戏，需同时支持 Resources 加载，见改造清单 A 块）：

```json
{ "planets": [
  { "id": "planet_azure", "displayName": "蓝", "kind": "ocean",
    "radius": 1500, "noiseSeed": 11, "palette": "azure",
    "hasRing": false, "resources": ["合金","晶体"], "colonyLevel": 3,
    "orbit": { "center": "system", "radius": 8000, "degreesPerSecond": 0.12 } }
] }
```

存档升级到 v3：`colonies[]`（planetId、level、buildings、lastSettleAt）、`scanned[]`。旧档缺字段按"未扫描/无殖民地"处理，不做破坏性迁移。

---

## 6. 里程碑与验收

| 里程碑 | 内容 | 工时 | 验收标准 |
|---|---|---|---|
| M0 设计定稿 | 六颗参数表、面板线框、数据表字段 | 1 人日 | 你签字确认参数与范围 |
| M1 视觉 | 三个 shader + LOD + 环 Mesh + 大气；`PlanetPreview` 出 6 张特写 | 6 人日 | 6 颗外观可辨；同屏 draw call ≤ 24；500m–200km 无跳变 |
| M2 交互 | 接近分档、HUD 多天体标记、档案面板、扫描 | 4 人日 | 扫描可中断可续；档案信息与数据表一致 |
| M3 玩法 | 殖民舱、轨道站、产出结算（含离线）、存档 v3 | 6 人日 | 关闭游戏 8 小时后重进，产出正确结算 |
| M4 打磨 | 远景 impostor、真机性能、音效、文案 | 3–5 人日 | 中端机 30fps；切换场景无 GC 尖峰 |

合计 **17–22 人日**（M0 若你直接拍板可压到 0.5）。

### 选做：地表降落（+10–14 人日）

独立场景 + 球形地形分块 + 着陆点 + 地表基地建造；会新增 ~30–50MB 资源与移动端内存风险，建议放到上线后第二批。

---

## 7. 风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| 球面 UV 接缝 | 视觉硬伤 | 全程物体空间噪声，不用 UV 采样 |
| Built-in RP shader 在 WebGL 编译失败 | 上不了小游戏 | 只用 surface/vertex-fragment 基础特性；提前在 WebGL 包里跑一次 |
| LOD 切换闪烁 | 观感差 | 双阈值 + 滞回 + 交叉淡化 0.3s |
| 大尺度精度抖动 | 行星边缘锯齿/抖动 | 依赖 `FloatingOrigin`，行星根节点参与位移 |
| 六颗同屏开销 | 帧率掉 | 远景 L2/impostor、云与大气按距离关闭 |
| 与殖民地经济失衡 | 数值崩 | 产出按"每小时合金上限"封顶，先给保守值再调 |

---

## 8. 需要你拍板的三件事

1. **范围**：只做视觉（5–7 人日）／视觉 + 轨道玩法（17–22 人日）／再加地表（+10–14）。
2. **行星数量与命名**：6 颗（现有 4 + 苍、玄）是否符合你的世界观，名称要不要换。
3. **殖民地产出**：直接产碎片（和抽卡同循环）还是只产合金 + 新资源"晶体"（独立经济）。

拍板后我先做 M1 视觉，出 6 张特写给你看，再决定是否进 M2。
