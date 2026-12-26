# 阶段 0 基线确认报告

- **日期**：2026-11-15 18:04–18:10（UTC+8）
- **工程**：`<project-root>`
- **编辑器**：Unity `2022.3.62f3c1`（Built-in RP / 旧版 Input Manager / OnGUI）
- **机器**：AMD Radeon 780M，D3D11，显存 14.2 GB
- **机读清单**：`Reports/baseline_20261115.json`
- **基线截图**：`Reports/baseline_20261115_*.png`（5 张）

## 一、结论

**基线成立。** 存档零改动、场景可程序化重建、打包 Succeeded、运行 0 错误 0 异常、飞行→停靠→机库整备链路完整。后续任何改动都以本报告为对照。

| # | 检查项 | 结果 | 证据 |
|---|--------|------|------|
| 1 | 存档哈希与基线一致 | ✅ | `51E5369F…695C6`，659 B，mtime 停在 11-14 14:22 |
| 2 | 冒烟运行后存档未变 | ✅ | 运行后重算哈希，仍为 `51E5369F…695C6` |
| 3 | 场景可重建 | ✅ | `GrayboxSceneBuilder.Build` → `Graybox.unity` 18:04:53 刷新，1,002,743 B |
| 4 | 编译零错误零警告 | ✅ | `Logs/p2_scene_baseline.log`，error CS = 0，warning = 0 |
| 5 | 打包成功 | ✅ | `Succeeded`，80,367,413 B，`Logs/p2_build_baseline.log` |
| 6 | 当前源码已进包体 | ✅ | `Managed\Assembly-CSharp.dll` 03:01:46 晚于最后脚本改动 03:00:55 |
| 7 | 运行无异常 | ✅ | Player.log：Exception 0 / NullReference 0 / Error 0 |
| 8 | 飞行与停靠可用 | ✅ | HUD 117 FPS，站体 424 m，提示「按 F 停靠」，停靠后弹出「机库整备」 |
| 9 | 换舰后侧影随型号变化 | ❌ | 见 B1 |

## 二、发现的问题

### B1（阻断后续侧影工作）方向键在机库页未切换型号

- 三张「切舰」截图与停靠页**逐帧一致**，字节数 140536 / 140562 / 140568；画面里的主舰始终是「壁垒级 巡洋舰」。
- 上一轮会话留下的同类截图也全部是 129834 字节——**这处验证从来没有真正通过过**。
- 后果：6 种飞船侧影中，只有「壁垒级」被肉眼验证过；晨星 / 长矛 / 泰坦 / 蜂群 / 破晓 5 种没有任何画面证据。`ShipPreviewStage` 刚做完程序化重写，这 5 种是否存在轮廓自交、比例失衡、超出停机垫都不清楚。
- 初判不是渲染缺陷，而是**输送到位性**问题：要么冒烟脚本的 `keybd_event` 方向键没落到机库页，要么机库页换舰另有前置条件（需先选槽位或先进 T 抽奖页）。这一点必须在阶段 4 之前定死，否则改侧影等于盲改。

#### B1 已定位并修复（2026-11-15 18:20 前后）

**根因**：冒烟脚本用 `keybd_event(0x27, 0, 0, ...)` 发方向键。方向键在 Windows 里属于**扩展键**，必须给出扫描码（→ = 0x4D、↓ = 0x50）并置 `KEYEVENTF_EXTENDEDKEY(0x0001)`，抬键用 `0x0003`。原脚本两项都没给，事件到不了游戏侧，`Input.GetKeyDown(KeyCode.RightArrow)` 永远读不到。**游戏逻辑本身没有缺陷。**

**反证**：`Progression.CycleModel` 在主舰槽位的候选为晨星（可编入 15）/ 长矛（可编入 2）/ 壁垒（当前）/ 蜂群（可编入 3），`candidates.Count = 4 > 1`，不会走「没有其他可编入的战舰」报错分支。代码路径本来就是通的。

**修复**：`%TEMP%\starship_preview_test.ps1` 改为 `TapEx(vk, scan, hold)` 发键，并改成**每按一次只截一张**（原版连按 3 次 × 3 组，既跳型号又掩盖差异）。

**修复后实测**：主舰循环顺序 = 壁垒 → 蜂群 → 晨星 → 长矛 → 壁垒，与卡池索引 `[2, 4, 0, 1]` 完全吻合；↓ 切槽位正常（光标移到僚舰 1 后，长矛「已编入」由 3 降为 2，数据联动正确）。7 张截图哈希两两不同，见 `Reports/switchverify_20261115_*.png`。

**残留缺口**：泰坦级与破晓级在存档里是「未拥有」，而 `ShipPreviewStage` 只被 `HangarScreen` 使用，抽奖页（DrawScreen）只画概率列表、改造页（RefitScreen）也不渲染侧影——这 2 种型号**没有任何 UI 路径可以显示侧影**。当前可达验证上限 **4/6**。要验完只有两条路：抽奖到拥有（会写 `savegame.json`，破坏基线哈希）或加一个开发期预览入口。

**附带观感**：已截到的 4 种侧影整体偏扁——壁垒级是窄三角、长矛级是带尖的薄透镜、晨星级是小椭圆、蜂群级是细横条，飞船主体相对停机垫偏小。属阶段 4 打磨项，不是本次阻断项。

### B2（信息偏差，非缺陷）提示词里的文件清单已过时

| 提示词描述 | 实际 |
|---|---|
| 12 个关键文件 | Assets 下 **55** 个 `.cs`，10,899 行（Scripts 52 个 / 9,014 行，Editor 3 个 / 1,885 行） |
| 只提 OnGUI 三件套 | 另有 `PerfHud`、`UiAtlas`、`UiTheme`、`ScreenPanel`、`DrawScreen`、`PauseMenu`、`RefitScreen`、`UiFeedback`、`Economy`、`Progression`、`InputBindings`、`Wingman`、`SquadCommander`、`EnemyPilot`、`TargetDrone`、`PerfProbe`、`WorldStreamer`、`FloatingOrigin` 等 |
| 未提及 | `perf/` 已有 18 份历史性能样本；`Reports/` 已有 53 份验证截图 |

**影响**：更新方案里的「阶段 1 输入抽象层」不能只改 `ShipController` / `MissionDirector` / `StationBuildScreen`——`InputBindings.cs` 已存在，很可能是现有输入的中枢。阶段 1 开工前必须先读 `InputBindings.cs`，否则会把已有的绑定系统做重。

### B3（工程卫生）无版本控制

工程根目录没有 `.git`。105 分钟里我们就覆盖了场景文件和 Build 产物一次；阶段 1 起要动输入层和飞行手感，没有快照就无法回滚对比。

## 三、待确认的边界

- `Build\StarshipGraybox.exe` 的 mtime 仍是 11-13——这是 Unity 增量构建跳过重写未变化的启动壳，**不是打包失败**。判断包体新旧请看 `_Data\` 时间戳（18:07:35）和 `Managed\Assembly-CSharp.dll`，不要看 exe 时间戳。
- 本次运行不含音频、不含联网，与提示词的「后续可做」清单中音效 / 联机项无交集。
- 未测：多敌编队压力、站体被完全摧毁、连续多次重建站体。

## 四、准入动作完成情况

| 动作 | 状态 | 结果 |
|---|---|---|
| 建 Git 快照 | ✅ 已完成 | `main` 分支首提交 `c83e045`，333 个文件，36 MB，工作区干净 |
| 读 `InputBindings.cs` | ✅ 已完成 | 结论见下 |
| 修通换舰验证手段 | ✅ 已完成 | 扩展键标志修正，4 种侧影已留证 |

### 4.1 Git 快照细节

- `.gitignore` 用官方 Unity 模板，忽略 `Library/` `Temp/` `Build/` `Logs/` `UserSettings/` `obj/` 以及 `*.csproj` `*.sln` `*.exe` `*.dll` `*.pdb`。
- `Reports/` 与 `perf/` **不忽略**（验证证据必须进版本库）；`Assets/*.meta` 全部纳入（121 个）。
- 本地 `core.autocrlf=false`、`core.longpaths=true`，避免 Git 改写 Unity 的 LF 文本资源。
- 提交内容：Assets 229 / Reports 60 / ProjectSettings 22 / perf 18 / Packages 2 / Tools 1 / .gitignore 1。
- 回滚方式：`git checkout c83e045 -- <path>`，或 `git reset --hard c83e045`（后者会丢弃当前改动，慎用）。

### 4.2 `InputBindings.cs` 的真实结论（影响阶段 1 设计）

现有模型是**双层**的，不是「一堆裸 `Input.GetKey`」：

1. **可改键层**：`InputBindings` 静态类，管 20 个 `GameAction`（油门/偏航/滚转/加速/刹车/复位/开火停靠/队形/攻击/跟随/切目标/开编队/抽奖/改造/建造）。默认键硬编码在 `defaults[]`，运行时用 `PlayerPrefs`（键 `input.bindings.<Action>`）持久化，`TryRebind` 会做保留键与重复键校验，非法存档自动回落默认。
2. **固定键层**：`Esc`、`F11`、`Enter`、小键盘 Enter、`↑↓←→` 被 `IsBindable` 明确拒绝，直接在各界面类里裸调 `Input.GetKeyDown(KeyCode.Xxx)`（例如 `Progression` 的方向键、机库页的 Enter）。

**因此阶段 1 不能新建一个平行的 `InputRouter` 覆盖 `Input.GetKey`**——那会和 `InputBindings` 撞车。正确做法是在 `InputBindings` 之上补一层**语义查询 + 触摸注入**：把 `GameAction` 查询与固定界面键都收进同一入口，触摸虚拟摇杆只往这一层注入「合成键状态」，键盘路径保持原样。这样改动的爆炸半径最小，也不破坏现有改键功能与 PlayerPrefs 存档。

## 五、复现命令

```powershell
# 重建场景（约 80 秒，编译零错误即基线通过）
& "<unity-editor>" -batchmode -quit `
  -projectPath "<project-root>" `
  -executeMethod GrayboxSceneBuilder.Build `
  -logFile "<project-root>\Logs\p2_scene_baseline.log"

# 打包（判断成功看日志里的「构建结果：Succeeded」）
& "<unity-editor>" -batchmode -quit `
  -projectPath "<project-root>" `
  -executeMethod GrayboxSceneBuilder.BuildWindows `
  -logFile "<project-root>\Logs\p2_build_baseline.log"

# 冒烟（约 70 秒，占用前台窗口，会在 %TEMP%\starship_test 出 5 张图）
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:TEMP\starship_preview_test.ps1"

# 存档校验
(Get-FileHash "$env:USERPROFILE\AppData\LocalLow\DefaultCompany\StarshipGraybox\savegame.json" -Algorithm SHA256).Hash
```

> 注意：Unity 的 `Unity.exe` 是启动器，会立刻返回并派生子进程（名为 `Unity`）。批处理脚本必须等**子进程**退出再判定结果，只看 `$LASTEXITCODE` 会误判为 0.5 秒就完成。
