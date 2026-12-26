# 抖音小游戏上架可行性评估（试跑记录）

日期：2026-11-22　工程：`<project-root>`
结论：**技术上能改出来，今天还不能直接上传。** 卡点是抖音侧工具/账号与资质，不是引擎能不能转。

## 一、已实际做的验证

| 项目 | 结果 |
| --- | --- |
| Unity WebGL 模块 | 已安装（2022.3.62f3c1 自带 WebGLSupport） |
| WebGL 构建（Release） | **成功**，`Build Finished, Result: Success`，Unity 报告 39,128,441 字节 |
| 产物大小（gzip 后） | wasm 6.77 MB + data 18.67 MB + framework 0.08 MB ≈ **25.5 MB** |
| 未压缩场景体量 | 50.7 MB（Unity 日志：Level 0 uses 19.0 MB compressed / 50.7 MB uncompressed） |
| 本地 HTTP 打开 | 加载页正常出现，WebGL 上下文可用（headless Edge `gl:true`），loader/framework 已拉取 |
| 进入游戏画面 | **已补齐（见第七节）**：真实显卡 headless Edge 下 75 FPS 进场景，开火与星图均验证通过 |

产物目录：`BuildWebGL/`（`index.html` + `Build/` + `StreamingAssets/`）。

## 二、抖音侧硬性要求（官方口径）

- Unity WebGL 方案**首包上限 100 MB**（宽松线），优秀参考 **10 MB**；新包体格式另有 **30 MB** 上传/提审上限，超了要用 Data CDN 把 data 剥离到 CDN。
- 转换/打包必须用 **TTSDK（原 StarkSDK）**，新包体格式要求 **6.6.3 以上**；当前最新 **6.9.7**（2026-11-16），6.9.4 起支持更高版本 Unity。
- 上传/送测要用 **抖音开发者工具 ≥4.4.3**（IDE 调试基础库 ≥3.77.0.0），本机**未安装**。
- 需要**小游戏 appid** 与抖音开放平台账号；发布链路是：TTSDKTools 构建 → 送测（latest）→ 平台提审 → 发布。
- 资质：**计算机软件著作权登记证书**必备；所有小游戏要做 **ICP 备案 + 小游戏备案**，有版号可免小游戏备案；**内购必须版号**。

## 三、本项目的三个真实卡点

1. **没有抖音侧工具链**：本机没有 TTSDK 包、没有抖音开发者工具、没有 appid，因此无法生成`tt-minigame`产物，也无法上传送测。这一步必须用你的抖音开放平台账号登录（TTSDK 走 ByteGame Develop Tools 安装，需登录）。
2. **WebGL 下数据表读不到**：`GameData.ReadTable` 用 `File.ReadAllText(Application.streamingAssetsPath/Data/...)`。WebGL 里 `streamingAssetsPath` 是 URL，`File.Exists/ReadAllText` 一律失败 → 会静默回退到内置默认表。后果：舰船/武器/模块/敌舰表都不是仓库里的 JSON，敌舰新航速（护卫舰 24、巡洋舰 14）、巡洋舰换破晓等数据全部丢失。**必须改成 UnityWebRequest（或把 7 个 JSON 放进 Resources 用 TextAsset 加载）**。
3. **资质门槛**：软著 + ICP 备案 + 小游戏备案，周期以周/月计；没有版号不能开内购。体验版/测试通道可以先跑，但正式上线绕不开。

## 四、包体判断

- 25.5 MB（gzip）距 100 MB 首包线很远，**能过上传**；
- 距新包体 30 MB 线只差约 4.5 MB，**比较贴边**：再加重模型/贴图就会超，需要 Brotli 压缩（可再降 3–5 MB）或 Data CDN；
- 距"优秀 10 MB"还有距离，主要是 18.7 MB 的 data（母站 311 件、敌舰模型、行星 LOD 网格）。真要冲小包，得走 AssetBundle/Addressables 按需下载。

## 五、建议的推进顺序

1. **先修 WebGL 数据加载**（半天）：`GameData` 改为 WebGL 分支走 UnityWebRequest，或 Resources/TextAsset；顺带确认存档（`SaveService` 已有 PlayerPrefs 兜底）。
2. **真机/真浏览器跑通一局**（半天）：本地 HTTP 起服务，桌面浏览器先确认能进场景、能开火、星图 M 能开；再用手机浏览器验证触摸操作（项目已有 `TouchControls`、横屏模板、`DeviceMetrics`）。
3. **装 TTSDK + 抖音开发者工具**（需要你登录）：TTSDK ≥6.9.4（新格式），按官方文档配 appid，用 TTSDKTools 出 `tt-minigame` 包，扫码送测。
4. **资质并行**：软著（已有可复用则直接传）、ICP 备案、小游戏备案；要内购再补版号。
5. **包体优化**（可选）：Brotli + 纹理 ASTC + 模型 LOD，必要时 Data CDN。

## 六、附带影响

- 本次 WebGL 构建把 Unity 的活动构建目标切成了 WebGL。下次打 Windows 包会触发一次资源重导入（几分钟），`Build/` 里的旧 Windows 包不受影响。
- 试跑用的临时 HTTP 服务与 Edge 测试实例已关闭；`BuildWebGL/` 产物保留，可直接用任意静态服务器（需给 `.gz` 加 `Content-Encoding: gzip`）打开。

## 七、WebGL 浏览器实测（2026-11-22 深夜补测）

### 1. 数据加载修复

- `Assets/Scripts/GameData.cs`：`ReadTable` 增加 `#if UNITY_WEBGL && !UNITY_EDITOR` 分支直接走 `Resources.Load<TextAsset>("Data/…")` + `JsonUtility`；桌面端仍以 StreamingAssets 优先，找不到或异常时回退 Resources。
- `Assets/Resources/Data/` 放 7 份 JSON 副本（ships / weapons / enemies / modules / buildings / station_modules / asset_catalog，合计约 16.4 KB）。
- 实测控制台：`[GameData] 已加载舰船 6 种、武器 6 种、敌舰 3 种、难度 4 阶段、模块 11 个、建筑 5 种、…` —— 走的是真实表，不再静默回退内置默认表。

### 2. 构建产物（`WebGLTestBuild.BuildTest`，无压缩，供本地验收）

| 文件 | 大小 |
| --- | --- |
| `BuildWebGLTest.wasm` | 24.69 MB |
| `BuildWebGLTest.data` | 25.48 MB |
| `BuildWebGLTest.framework.js` | 0.40 MB |
| 合计（Unity 报告） | 64,171,659 字节 |

正式 gzip 版 `BuildWebGL/` 仍是 25.5 MB（wasm 6.77 MB + data 18.67 MB + framework 0.08 MB），作为抖音路线参考。

### 3. 浏览器实测结果

环境：`py -m http.server 8790` 伺服 `BuildWebGLTest`，Edge `--headless=new --use-angle=d3d11`，WebGL 渲染器为 `ANGLE (AMD, AMD Radeon 780M Graphics, Direct3D11)`。

| 验证项 | 结果 |
| --- | --- |
| 引擎启动 | `unityInstance=true`，canvas 1250×705 |
| 进入场景 | **成功**，首帧即游戏内 HUD（舰船/任务/雷达/僚舰三格），**75–76 FPS** |
| 开火 | **成功**：点右下「开火」触摸大键后，武器探针按 0.13 s 间隔递增（shots = 1→2→3→4），证明 `WeaponSystem.Fire` 真实执行 |
| 星图 | **成功**：按 M 打开「战术星图」，图层（全部/敌情/天体/任务）、计数（行星 6、敌舰 4 活动目标、全图半径 24.6 km）、高度轴、图例齐全；Esc 关闭回战斗，再按 Esc 进暂停菜单，返回链正常 |
| 截图看不到弹道 | 属正常：追尾相机始终正对舰艏，弹丸朝屏幕纵深飞走、只有几像素，不是没开火 |

对比：此前 headless 用 swiftshader 软件渲染只有 1–7 FPS，属软件光栅化，不代表真机/显卡性能。

### 4. 实测暴露的问题（上架前必修）

1. **触摸层压在 HUD 与模态面板上**：星图左下方向键、底部 TAB/ESC/OK、右上 C/T/B/N 都盖在星图/暂停菜单边缘；战斗界面里方向十字挡住左下「航行/合金·生物质/K 扫描」信息卡。需要在 `StarMapScreen.IsOpen`、`PauseMenu.IsOpen`（以及机库等全屏面板）打开时隐藏或让位触摸层。
2. **桌面浏览器左键/F 不开火**：`GameInput.TouchPrimary` 在 WebGL 被判为触摸设备，`FireHeld()` 只认触摸层合成开火信号。抖音端是触摸，影响不大；但 PC 浏览器试玩会误判「开火坏了」，建议给非触摸环境留一条鼠标/F 的兜底。
3. **WebGL 包默认套手机触摸布局**：1250×705 横屏下顶部按键行、底部图例与按钮明显拥挤，需要按分辨率做一档紧凑样式。

结论：**「能进场景、能开火、能打开星图」已在真实浏览器闭环**，是技术上最关键的一步；剩下的是抖音侧账号/TTSDK 与资质。

图：`Reports/webgl/webgl_ingame.jpg`（75 FPS 游戏内）、`webgl_starmap.png`（M 开星图）、`webgl_starmap_compact.png`（960×560 紧凑布局）、`ui_overlap_hud.png`（触摸层遮挡 HUD 实证）。
