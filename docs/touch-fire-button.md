# 阶段 2F：手机专用开火键（真实发射弹丸）

## 用户诉求

> 手机没有开火键，单独设置一个代表鼠标右键的开火键（f 按钮不开火）

## 结论：触摸开火信号本来是通的，挡住开火的是"弹丸预制体悬空引用"

诊断过程与证据（不是推测，来自临时诊断日志）：

| 步骤 | 诊断输出 | 含义 |
| --- | --- | --- |
| 修引用前 | `[DIAG] firing shots=0 prefab=False muzzle=True` | 触摸开火信号已到达 `WeaponSystem`（`firing=True`），但 `projectilePrefab == null`，`Fire()` 在开头就 return，一发都发不出去 |
| 重建场景后 | `[DIAG] firing shots=2 … 59 prefab=True muzzle=True` | 按住"开火"4 秒，实际射出 59 发 |
| 按住 F 键 | 无任何 `[DIAG]` 行 | F 不再触发开火，只做停靠 |

`WeaponSystem.Fire()` 开头有 `if (projectilePrefab == null || muzzle == null) return;`，所以"没有开火键"的观感其实是：按钮按下去有高亮、外面看什么都不发生。这也解释了为什么 2D～2E 阶段"手机永远开火"的现象只表现为 HUD 不变——当时弹丸引用就已经是坏的。

### 根因

`Assets/Scenes/Graybox.unity` 里 `projectilePrefab` 写的是 `fileID: 7850349982969664826`（Bolt）/ `3155330357997617202`（EnemyBolt），而两个预制体实际根节点是 `1078485986954048722` / `1633831067456716587`。**引用悬空 → Unity 加载场景时该字段为 null。**

成因：上一轮把 Unity 重新序列化后"纯 fileID churn"的 `Bolt.prefab` / `EnemyBolt.prefab` 用 `git checkout --` 回退了，但场景文件是在回退前用 `GrayboxSceneBuilder.Build()` 生成的、引用的是回退后的新 fileID → 场景与预制体脱钩。

> 教训：Unity 重序列化产生的 prefab fileID 变化**不能单独回退**，必须让场景（由 builder 重生成）和预制体一起提交。

### 修法

重跑 `GrayboxSceneBuilder.Build()` 重生成场景，使引用与预制体当前根节点一致：

- `projectilePrefab: {fileID: 1843300079619377733, guid: fb8c1299b6f2dfb469aa25845f554119}` = `Bolt.prefab` 根节点
- `projectilePrefab: {fileID: 314773280079869756, guid: 791d955bba824ab469992233f34de2e1}` = `EnemyBolt.prefab` 根节点

敌舰武器（`EnemyWeapon`/`HeavyWeapon`/`StationFacilities`/`Wingman`）用的是同一批引用，因此**敌人和炮塔的射击也一并修好了**，不是只修玩家。

## 开火键本身（本轮代码）

- `GameInput`：新增 `syntheticFire` / `SetSyntheticFire(bool)` / `HasSyntheticFire`；`FireHeld()` 改为
  `if (syntheticFire) return true; if (TouchPrimary) return false; return ActionHeld(FireOrDock) || Input.GetMouseButton(0);`
  → 桌面（键盘 F / 鼠标左键）行为不变；触摸端 F 不再开火。
- `TouchControls`：`Pad` 增加 `fire` 字段；`pads` 扩到 9 个（0 专用开火 / 1 ↑ / 2 ↓ / 3 ← / 4 → / 5 加速 Shift / 6 Q 翻转 / 7 E 翻转 / 8 停靠 F）；右下角是一个 1.55 倍的大键"开火"，其上方一排 `[Shift][F]` 右对齐；`ResetFlight()` 一并清理合成开火状态。

## 验证

| 项 | 方法 | 结果 |
| --- | --- | --- |
| 开火键面命中 | WebGL 派发原生 TouchEvent 到"开火"大键 | 按钮高亮（held=true） |
| 触摸开火真实出弹 | 临时 `[DIAG]` 日志读 Unity 控制台 | 按住 4s：`shots` 0→59，`prefab=True` |
| F 不再开火 | 按住 F 2.5s 读日志 | 零条 `[DIAG]`（未进入开火分支） |
| 发布包不回归 | `starship_preview_test.ps1`（18s 飞行 + 50 次 F 停靠 + 7 张截图） | `alive=True`，7 张截图正常产出 |
| 存档基线 | `savegame.json` SHA256 | `51E5369F…F695C6` / 659 字节，未变 |
| 进度基线 | 注册表 | `prog.lineup = 2,1,1,1`，`fragments=53`，`draws=20` |

诊断代码已删除（`WeaponSystem.cs` 里已无 `DIAG` / `Debug.Log`），release / dev / WebGL 三包重新构建均 `Build Finished, Result: Success.`。

## 已知噪声（不影响开火）

正式 WebGL 包控制台会出现一条 `Can't add component because class 'SphereCollider' doesn't exist!`。仓库里没有任何脚本 `AddComponent<SphereCollider>`，这是引擎链接阶段把 Physics 模块中的 SphereCollider 类剥掉后，某个预制体实例化时的告警。弹丸命中走的是 `Physics.Raycast`（`Projectile.Update` 里逐帧射线），不依赖弹丸自身碰撞体，因此不影响命中判定；本轮未改动它。

## 遗留

- 触摸端为了去掉摇杆，已经没有俯仰/视角控制，也没有 `ThrottleDown`（减速）。用户尚未表态是否补。
- 手机面板仍是桌面 1280×760 布局整体塞进视口，`FontTiny` 档约 6.5 CSS px 偏小。
- 弹丸视觉只有 0.12×0.5 米，在手机屏上几乎看不见——"打出去有没有生效"目前靠判据而非肉眼。

## 截图

- `phase2f_fire_fixed_hold.png`：按住"开火"大键、`shots` 正在增长时的画面
- `phase2f_f_no_fire.png`：按住 F 键、未触发开火的画面
