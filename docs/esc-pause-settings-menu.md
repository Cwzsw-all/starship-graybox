# ESC 暂停菜单与设置界面

## Context

当前游戏只有 F11 全屏/窗口切换，飞行、开火、编队、抽奖等按键全部硬编码，也没有统一的暂停菜单。此次增加一个与现有灰盒风格一致的 ESC 菜单：暂停战斗后可继续游戏、重绑定主要键盘按键、调整画面，并通过 PlayerPrefs 持久化，重启后仍有效。不新增主菜单场景，不引入 Input System 或 uGUI。

## 推荐实现

### 1. 统一键位数据与运行时查询

新增 `Assets/Scripts/InputBindings.cs`，作为静态键位服务：

- 用 `GameAction` 枚举和字典保存“动作 → KeyCode”，首次使用时从 PlayerPrefs 加载。
- 每个动作用独立键 `input.bindings.<动作名>` 保存；只清理本功能的键，不调用 `PlayerPrefs.DeleteAll()`，避免影响碎片、机库与编队进度。
- 提供 `Get`、`GetDown`、`KeyName`、`TryRebind`、`ResetBindings` 和动作显示列表。
- 重绑定采用“点击动作 → 按下新键”；Esc 取消本次捕获，冲突时拒绝并提示占用动作，原键位不变；提供“恢复默认键位”。
- Esc、F11、Enter、方向键保留给菜单/界面操作；鼠标左键继续作为固定开火备用键，不纳入键盘重绑定。

默认动作保持现有操作：W/S 油门、A/D 偏航、Q/E 滚转、左 Shift 加速、Space 刹车、R 复位/出击、F 开火/停靠、1/2/3 队形、G 攻击、H 跟随、Tab 优先目标、C 编队、T 抽奖。

### 2. 将现有硬编码输入切换到绑定表

- `ShipController.cs`：替换 W/S、A/D、Q/E、Shift、Space、R；鼠标视角逻辑不变。
- `WeaponSystem.cs`：保留鼠标左键，F 改为读取开火/停靠动作。
- `MissionDirector.cs`：停靠与 R 出击读取绑定，Enter 仍是固定确认键。
- `SquadCommander.cs`：1/2/3、G、H、Tab 读取绑定；菜单打开时只屏蔽命令输入，僚机槽位更新照常执行。
- `Progression.cs`：C/T 读取绑定，删除自身 Esc 关闭抽奖的分支，Esc 统一交给菜单；设置打开时屏蔽抽奖/编队输入。
- `PerfHud.cs`、`HangarScreen.cs`、`DrawScreen.cs`、`MissionDirector.cs` 的操作提示改用 `InputBindings.KeyName`，避免改键后 HUD 仍显示旧按键，并补充“Esc 菜单/设置”。

### 3. ESC 菜单、暂停与界面优先级

新增 `Assets/Scripts/PauseMenu.cs`，沿用 `HangarScreen` / `DrawScreen` 的 OnGUI 全屏遮罩、居中面板、中文字体和青橙色样式：

- 面板包含“继续游戏”“按键设置”“画面设置”以及当前状态提示；按键列表用滚动视图，保证 1280×720 可操作。
- 普通飞行中 Esc 打开菜单并暂停；再次 Esc 或点击继续恢复原状态。
- 抽奖打开时第一次 Esc 只关闭抽奖；普通编队打开时第一次 Esc 只关闭编队。
- 停靠机库中 Esc 打开设置，关闭后仍回到机库，不误触发出击。
- 打开时缓存并恢复 `Time.timeScale`、光标锁定与可见状态；战斗进入时恢复 1，停靠进入时恢复 0。
- 设置打开时隐藏 HUD、机库和抽奖绘制，并屏蔽底层游戏输入。
- 点击继续后吞掉本次鼠标左键直到松开，避免关闭菜单时误开火。

### 4. 画面设置

扩展现有 `Assets/Scripts/GameDisplay.cs`，让 F11、Alt+Enter 和菜单共用同一套应用逻辑：

- 显示模式：无边框全屏 / 窗口，沿用 `video.fullscreen`。
- 窗口分辨率：1280×720、1600×900、1920×1080、桌面原生；保存 `video.width` / `video.height`。全屏继续使用桌面原生分辨率，切回窗口恢复保存的尺寸。
- 画质：直接列出 `QualitySettings.names`，保存 `video.quality`。
- 垂直同步：开/关，保存 `video.vsync`；在切换画质之后重新应用，防止被画质档覆盖。
- 帧率上限：30 / 60 / 120 / 不限，保存 `video.fpsCap`；VSync 开启时由显示器刷新率控制，关闭时应用上限。
- 默认值保持当前体验：当前项目画质、1600×900 窗口、全屏、VSync 开、帧率不限；提供“恢复默认画面”。

### 5. 场景接入

修改 `Assets/Editor/GrayboxSceneBuilder.cs`，在现有 `DebugHUD` 对象上添加 `PauseMenu`，连接 `Progression`、`MissionDirector`、`GameDisplay`。静态 `InputBindings` 不需要额外场景对象或运行时查找。

新增/调整序列化内容后，先执行场景重建，再执行 Windows 打包，不能只打旧场景。

## 实施顺序

1. 新增键位服务并替换所有游戏输入与提示文案。
2. 扩展画面设置应用与持久化。
3. 实现 ESC 菜单、重绑定捕获、界面优先级和输入屏蔽。
4. 场景构建器挂载菜单。
5. 批处理重建场景、打包并实机验证。

## 验证

### 构建

- 用 `GrayboxSceneBuilder.Build` 重建场景，日志无 `error CS`。
- 用 `GrayboxSceneBuilder.BuildWindows` 打包，日志包含 `Build Finished, Result: Success.`，并检查 exe/Data 文件时间。

### 实机

- 战斗、跃迁、待停靠时 Esc 均能暂停敌机、弹丸、舰船和任务计时，继续后从原状态恢复。
- 抽奖、普通编队、停靠机库分别验证 Esc 优先级；菜单打开时 T/C/F/R/Enter/编队键不穿透。
- 修改油门、开火/停靠、复位/出击、队形、抽奖、编队按键，功能与 HUD 提示同步；冲突和保留键有提示，恢复默认及重启持久化正常。
- F11、Alt+Enter、菜单显示模式结果一致；窗口分辨率、画质、VSync、帧率档立即生效且重启保留。
- 1280×720 下菜单完整可用，最后切回 2560×1600 全屏。
- 设置操作前后碎片、抽奖次数、拥有战舰与编队不变；清理自动化临时文件，不重置玩家进度。
