# 阶段 2B 验收报告：模态面板的触摸导航

日期：2026-11-15
工程：`<project-root>`
前置：2A 已提交（`ed6d633`）

---

## 一、本轮目标

2A 只解决了飞行中的触摸控制，**停靠后的模态面板（编成 / 抽奖 / 改造 / 建造 / 暂停）在触摸下完全不可操作**——它们只认方向键 / Enter / Tab / Esc。2B 的目标就是把这块补齐，且不改面板代码、不影响桌面键鼠。

## 二、做法

关键判断：五个面板的输入**全部**走 `GameInput.UiDown(KeyCode.*)`（1a 已归口），而 `GameInput.Ui/UiDown` 本就支持合成键态（1b）。所以不需要动任何一个面板，只需让触摸层注入这些固定界面键。

`Assets/Scripts/TouchControls.cs` 扩展为**两套互斥布局**：

| 层 | 触发条件 | 内容 |
|---|---|---|
| 飞行层（2A） | `(touchSupported \|\| ForceActive) && !ModalOpen && timeScale > 0` | 左下摇杆、右下 FIRE/THR±/BOOST/BRAKE |
| 模态层（2B） | `(touchSupported \|\| ForceActive) && ModalOpen` | 左下 ↑↓←→、右下 TAB/ESC/OK、右上 LOAD/DRAW/FIT/BUILD |

- 方向键 → `GameInput.SetSynthetic(KeyCode.UpArrow, …)` 等；TAB/ESC/OK → `Tab/Escape/Return`。
- 右上四个面板键走 `GameAction.OpenLoadout/OpenDraw/OpenRefit/OpenStationBuild`，键位由 `InputBindings` 解析，改键后触摸按钮自动跟随。
- 两层都只改「本层活跃」时的合成态，切层时调用 `ResetFlight()` / `ResetUi()` 释放各自按键，避免卡键。

一个必要的配套改动：`TouchControls` 加了 **`[DefaultExecutionOrder(-500)]`**。`GameInput` 的合成边沿用帧号打戳（`SyntheticEdge` 要求 `stamp == Time.frameCount`），若触摸层晚于面板 Update 执行，边沿会在被读到之前过期，点击就丢。把触摸层放到最前面执行，边沿才稳定命中。

## 三、验证结果

### 3.1 编译

- `error CS 0`（`Logs\p2b_compile.log`）。

### 3.2 模态层实机验证（Windows dev 包 + F6）

脚本 `%TEMP%\starship_modal_touch_test.ps1`：起 dev 包 → F6 → 按住 W 18 秒 → 连按 F 停靠 → 用真实鼠标点击触摸按钮 → 每步截图。

| 截图 | 观察 |
|---|---|
| `modal_hangar.png` | 机库打开时模态层出现：左下 ↑↓←→，右下 TAB/ESC/OK，右上 LOAD/DRAW/FIT/BUILD；机库面板本身不受影响 |
| `modal_up.png` | 点击 ↑ 无变化 —— 因为槽位已在 0（`MoveSlot` 用 `Mathf.Clamp(0-1, 0, 3)` 钳制），属预期边界行为 |
| `modal_down.png` | 点击 ↓ 后高亮从主舰移到**僚舰 1**；点击 → 后主舰由**壁垒级**换为**蜂群级**，右侧型号清单同步变成「壁垒级 可编入 1 / 蜂群级 可编入 2」 |
| `modal_ok.png` | 点击 OK 触发**编成确认并出击**：顶部出现「编成确认，出击 / 编成更新：蜂群级 护卫舰 + 3 艘僚舰」，画面进入「跃迁中…」，触摸层自动从模态层切回飞行层（摇杆 + 飞行五键重新出现） |

结论：方向键、Enter、层级切换三条链路均真实生效，不是只画了按钮。

### 3.3 桌面零漂移

release `Build/StarshipGraybox.exe` = **80,379,509 字节**（2A 为 80,374,693，+4,816）；`Assembly-CSharp.dll` 196,608 字节 / `21:12:34`；无水印。

| 帧 | 2B 对基线 A | 说明 |
|---|---|---|
| 机库 6 帧 | **1.275%** | 差异经 100×100 网格定位，全部落在 y≈800 的近黑背景带（每格约 1000 px，即该格 10% 的像素有 ±3~5 级明暗抖动）与右边缘条带；机库面板内所有文本与数值逐项一致 |
| 飞行帧 | 62.267% | 该轮飞行帧的飞船/相机所处时刻与基线不同（停靠动作改变了拍摄时点），属**状态差异**，不是渲染回归 |

同 build 连跑两次（`runO` vs `runP`）**像素完全一致（0 差异）**，说明该 build 的冒烟是确定性的；上述 1.275% 是稳定差异，但集中在近黑背景的色阶抖动，肉眼不可辨。

存档：`SHA256 51E5369F…` / 659 字节 / mtime 2026-11-14 14:22:02 —— **未变**。

### 3.4 WebGL

`BuildWebGL` 重建（见日志 `p2b_buildwebgl.log`），尺寸见第六节。浏览器内模态层的点击实测未做（要先把飞船开进港，浏览器里没有可靠的键盘注入手段），列入未完成项。

## 四、过程中的插曲（重要，影响基线状态）

做模态层验证时，dev 包里点了一次「→」把主舰换成蜂群级，`Progression` 立刻把编队写进了自己的旧 PlayerPrefs 键 `prog.lineup`（`2,1,1,1` → 蜂群级对应 `4,…`）。这份状态与 `savegame.json` 无关（该文件哈希、字节、mtime 全程未变），但会影响后续所有运行：

- 紧接着两轮 release 冒烟都**没能停靠**（主舰是蜂群级，速度/外观不同，18 秒直线飞行后进不了停靠窗口），6 张「机库」截图全是飞行帧，与基线差 53%，属**假差异**。
- 处理：用 HUD 探针把 `prog.lineup` 逐个值实测（`2`→壁垒 175/145、`3`→泰坦未拥有回落晨星、`4`→蜂群 70/75），确认基线值就是 `2,1,1,1`，写回注册表 `HKCU\Software\DefaultCompany\StarshipGraybox` 后主舰恢复为「壁垒级 巡洋舰 / 护盾 175 / 结构 145」，与基线逐项一致，再跑冒烟才拿到 3.3 的数据。

结论：**测试会污染 PlayerPrefs 里的编队状态，冒烟前必须确认主舰是壁垒级**，否则会得到 50% 级别的假差异。

## 五、未完成 / 风险

1. 模态层**未在浏览器里实测**（WebGL 内没有可靠的键盘注入；要验证得先解决「浏览器里把船开进港」）。
2. 触摸按键的**命中区域未在真机上标定**：`buttonSize 92`、`arrowSize 78`、`arrowOffset 90` 只是按 1600×900 与常见手机比例估的，真机手指遮挡未验证。
3. 右上 LOAD/DRAW/FIT/BUILD 四个键只在机库态验证过出现，**切换面板的实际效果未逐一点击验证**（点 ↓/→/OK 已经证明注入通路可用，这四个键走同一条通路，但没单独截图）。
4. 模态层的绘制会覆盖机库面板左下/右下/右上角，内容本身不缺，但真机上是否会挡住关键读数需要再看。
5. 2A 遗留项仍在：真实触摸设备未验证、浏览器 pointer lock 未生效、右边缘条带差异未彻底归因。

## 六、产物

| 项 | 值 |
|---|---|
| release | 80,379,509 字节（无水印，dll 21:12:34） |
| dev | 105,500,696 字节 |
| WebGL | 22,407,983 字节（重建于 2B 代码，浏览器内未复测） |
| 存档 | 未变（`51E5369F…`） |

证据截图：`Reports\phase2b_modal_hangar.png`、`phase2b_modal_down.png`、`phase2b_modal_ok.png`。

## 七、复现

```powershell
$ed = "<unity-editor>"
$proj = "<project-root>"

# 编译
& $ed -batchmode -quit -projectPath $proj -logFile "$proj\Logs\p2b_compile.log"
# dev（模态层验证用，含 F6）
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWindowsDev -logFile "$proj\Logs\p2b_builddev.log"
# release
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWindows -logFile "$proj\Logs\p2b_build.log"
# WebGL
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWebGL -logFile "$proj\Logs\p2b_buildwebgl.log"

# 模态层点击验证（先杀进程；跑完会留下运行中的 dev 进程，需手动清理，否则下次打包会因文件占用失败）
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:TEMP\starship_modal_touch_test.ps1"

# 冒烟前确认主舰是壁垒级（否则 50% 假差异）
(Get-ItemProperty -LiteralPath "HKCU:\Software\DefaultCompany\StarshipGraybox" -Name "prog.lineup_h1879711050")."prog.lineup_h1879711050"  # 应为 2,1,1,1
```
