# 阶段 2A 验收报告：WebGL 构建 + OnGUI 虚拟摇杆 + 存档双写

日期：2026-11-15
工程：`<project-root>`
编辑器：Unity `2022.3.62f3c1`（`<unity-editor>`）
前置：阶段 1a/1b/1c 已提交（`f62c7a6` / `d9a76c8` / `4747a08`）

---

## 一、本轮目标

把「输入访问层」真正接到触摸 / 浏览器场景上，且不破坏桌面既有行为：

1. `GameInput` 能被外部注入合成动作与合成视角（触摸层必须能驱动俯仰，而 `Look()` 原本只读鼠标轴）。
2. 存档在 WebGL 这种拿不到可写文件系统的环境下仍能保存（PlayerPrefs 后备），桌面仍以 `savegame.json` 为准且 schema、默认值、基线哈希不变。
3. 新增自绘触摸摇杆 + 飞行按键层（OnGUI），仅在触摸环境或开发期强制显示时生效。
4. 产出可运行的 WebGL 包。

---

## 二、代码改动

| 文件 | 改动 |
|---|---|
| `Assets/Scripts/GameInput.cs` | 新增 `SetSyntheticAction(GameAction,bool)`（自动解析 `InputBindings.GetKey`）、`SetSyntheticLook(Vector2)`、`ClearSyntheticLook()`、`HasSyntheticLook`；`Look()` 改为「鼠标轴 + 合成视角」叠加；`ClearSynthetic()` 一并清空视角 |
| `Assets/Scripts/SaveService.cs` | 新增 `PrefsKey = "savegame.json.v2"`；`HasSave` 改为文件或 PlayerPrefs 任一存在；`SaveGame` 先 `JsonUtility.ToJson(data,true)`，文件写入 try/catch（失败仅 warning），**始终双写** `PlayerPrefs`，两者都失败才返回 false；`LoadGame` 文件优先、失败回落 PlayerPrefs。**schema 与默认值未改** |
| `Assets/Scripts/TouchControls.cs`（新增） | OnGUI 自绘：左下圆形摇杆（`stickRadius=118`、`stickDeadZone=0.14`、`lookScale=0.5`）→ `SetSyntheticLook`；右下 5 键 `FIRE`/`THR+`/`THR-`/`BOOST`/`BRAKE` → `SetSyntheticAction`。`Active = (touchSupported || ForceActive) && !ModalOpen && timeScale>0`，非活跃时 `ResetInputs()` 释放合成输入。`#if DEVELOPMENT_BUILD || UNITY_EDITOR` 下 F6 切换 `ForceActive`。标签全 ASCII，圆形贴图程序化生成 |
| `Assets/Scripts/WebGLPointerLock.cs`（新增） | `#if UNITY_WEBGL && !UNITY_EDITOR`，`RuntimeInitializeOnLoadMethod` 自举，非模态 / 非触摸时左键点击即 `Cursor.lockState = Locked`（浏览器要求用户手势触发） |
| `Assets/Editor/GrayboxSceneBuilder.cs` | 新增 `BuildWindowsDev`（`BuildOptions.Development` → `Build/StarshipGraybox_Dev.exe`）、`Build WebGL`（`BuildTarget.WebGL` → `BuildWebGL`）；场景生成时 `hudObject.AddComponent<TouchControls>()`；`BuildWebGL` 指定项目模板；`BuildWindows` 显式 `EditorUserBuildSettings.development = false` |
| `Assets/WebGLTemplates/Graybox/index.html`（新增） | 项目级 WebGL 模板（本机编辑器内置模板目录缺失时的替代，见第五节） |

设计取舍：

- 合成视角走「叠加」而不是「替换鼠标」，桌面端鼠标行为一格不动。
- 存档双写而不是「检测到 WebGL 才写 PlayerPrefs」：桌面端多写一次 PlayerPrefs 不影响任何既有行为，反而让「文件系统坏了也能读档」成立。
- 触摸层挂在 HUD 对象上，紧随 `GameDisplay`/`PauseMenu`，靠 `Active` 自我门控，不做全局开关。

---

## 三、验证结果

### 3.1 编译

- 编辑器自检构建：`error CS 0`（中途曾出现 `TouchControls.cs(134) CS0136`——`UpdateStick` 内层 `Vector2 pos` 与方法级 `out Vector2 pos` 重名，改名 `startId/startPos` 后清零）。

### 3.2 输入 API 自检（临时 Editor 方法，跑完已删）

```
[Ph2aSelfTest] thr=True thrOff=False fire=True look=(0.300,-0.200) lookOk=True lookCleared=True
[Ph2aSelfTest] PASS
```

覆盖：合成动作按下 / 释放、`FireHeld` 走合成路径、合成视角叠加、`ClearSynthetic` 后归零。

### 3.3 桌面零漂移（release 包）

release 包 `Build/StarshipGraybox.exe`，`Build/StarshipGraybox_Data/Managed/Assembly-CSharp.dll` mtime `20:25:15`，总大小 **80,374,693 字节**（1c 为 80,368,949，+5,744）。

用 `%TEMP%\starship_noise` 的 canonical 7 帧与基线 `runA` 比（`python imgdiff.py <A> <B> 4`，阈值 4）：

| 帧 | 2A release 对基线 A |
|---|---|
| `10_fly.png` | 5.373% |
| `20_docked_hangar.png` ~ `25_slot2.png` | 0.679% ~ 0.680% |

同 build 连跑两次（`runK` vs `runL`）**像素级完全一致（0 差异）**——说明本 build 的冒烟是确定性的，0.68% 不是随机噪声。

噪声口径与差异定位：

- 历史同 build 噪声底：飞行 2.938%、机库 0.470%（1a 期测得）；本次同 build 复测机库 **0.051%**。
- 对基线 A 的 0.68% 差异经区域定位（100×100 网格）后 **集中在右边缘 x≈1500–1600 的竖直条带（约 45×450 px）**，即窗口最右侧的标签栏/滚动条区域，**不在机库面板内**；机库面板内所有数值逐项一致：碎片 53/10、合金 162、已抽 20 次、机库 24 艘、4 种型号、拥有 15/5/1/0/3/0、速度 70、护盾 175、船体 145、伤害 28、射速 0.16s。
- 该右边缘条带在本轮多个 build 间表现为「浅灰竖条 + 滚动条」替代了基线里的竖排文字，属于 HUD 边缘绘制差异，**本轮未彻底归因**（不是触摸层误绘：触摸层若误绘会在左下/右下出现摇杆与按键块，差异会是 10% 量级，且截图里没有）。
- 飞行帧 5.373% 落在历史飞行噪声带（2.9%~9%，1b 期实测同版本 8.982%）内。

### 3.4 存档基线（不可变项）

```
SHA256 = 51E5369F4FB5674C1069D041A65BE617366A6904C99D36E87A9FEC0502F695C6
mtime  = 2026-11-14 14:22:02
size   = 659 字节
```

全程（含多次打包、多次冒烟、dev 包与 WebGL 构建）未变。

### 3.5 触摸层（Windows dev 包，F6 强制显示）

`Build/StarshipGraybox_Dev.exe`，105,493,872 字节；`%TEMP%\starship_touch_capture.ps1` 发 F6 + 定位客户区 + `SetCursorPos`/`mouse_event` 拖摇杆。

- `phase2a_touch_rest.png`：左下青色圆形摇杆居中；右下 `BOOST`/`THR+`/`BRAKE`/`THR-` 与 `FIRE` 五键；右下角 `Development Build` 水印。
- `phase2a_touch_drag.png`：摇杆头明显偏向右上，同时 3D 视角发生滚转 —— 证明合成视角真的进了 `ShipController`。

### 3.6 WebGL 构建与浏览器实测

- 构建：`WebGL 构建结果：Succeeded，大小 22,483,163 字节`；产出 `BuildWebGL/index.html` + `BuildWebGL/Build/BuildWebGL.{data,framework.js,wasm}.gz` + `loader.js`。
- 本地验证：用带 `Content-Encoding: gzip` 与 `Content-Type: application/wasm` 的小型静态服务器（`%TEMP%\graybox_webgl_server.py`）提供，浏览器打开 `http://127.0.0.1:8123/`：
  - 场景正常渲染（飞船、空间站、行星、HUD 全部到位）；
  - 控制台除一次 404（favicon 类请求）与一次 pointer lock `not granted` 外无异常；`[UnityCache] ... data.gz successfully downloaded`、`navigator.mediaDevices support available` 正常。
  - **触摸层在桌面浏览器里自动出现**：Unity WebGL 会把 pointer 能力报成 `touchSupported=true`，摇杆与五键均绘制。
  - `phase2a_webgl_rest.png` / `phase2a_webgl_drag.png`：向 canvas 直接派发 `mousedown`/`mousemove` 后，摇杆头移到右上、视角随之滚转，证明浏览器内指针 → 摇杆 → 游戏俯仰的链路成立。

### 3.7 包体体积演进

| 阶段 | release | dev | WebGL |
|---|---|---|---|
| 阶段0 基线 | 80,367,413 | — | — |
| 1a | 80,367,925 | — | — |
| 1b | 80,368,437 | — | — |
| 1c | 80,368,949 | 105,493,872 | — |
| **2A** | **80,374,693**（+5,744） | **105,493,872** | **22,483,163** |

---

## 四、验证过程中发现并修复的问题

1. **`TouchControls.cs` CS0136**：`UpdateStick` 内层 `Vector2 pos` 与方法级 `out Vector2 pos` 重名 → 改名 `startId/startPos`。
2. **FIRE 按钮压住战术雷达**：原布局 `fire.x = Screen.width - 36 - fireSize` 正好盖在右下角雷达面板上 → FIRE 左移 152px，雷达完整露出（`phase2a_touch_rest.png` 可见）。
3. **桌面浏览器里鼠标拖不动摇杆**：`MouseAsPointer` 原为 `ForceActive && touchCount==0`，但 Unity WebGL 在桌面浏览器会把 `touchSupported` 报成 true，触摸层自动显示后鼠标分支被挡死 → 改为 `Input.touchCount == 0`（真机 touchCount>0 时鼠标分支自动让位）。
4. **release 包带 `Development Build` 水印**：跑过 `BuildWindowsDev` 后 `EditorUserBuildSettings.development` 留成 true，仅靠 `BuildOptions.None` 压不住，导致「release」实为半开发包 → `BuildWindows` 开头显式 `EditorUserBuildSettings.development = false`，重建后水印消失。

---

## 五、环境修复记录（WebGL 模块，影响系统）

首次 WebGL 构建失败，根因是**本机编辑器的 WebGL Build Support 模块装残**，而非代码问题：

- `WebGLSupport\BuildTools\WebGLTemplates\` 整个目录缺失 → `Invalid WebGL template path: ...\WebGLTemplates\Default`；
- `WebGLSupport\BuildTools\Emscripten\python\` 缺失 → `EMSDK_PYTHON` 指向不存在的 `python.exe`，`emcc` 每个命令都以 “The system cannot find the path specified” 退出；
- `UnityLinker` 引擎模块裁剪解析不到 `UnityEngine.SharedInternalsModule`（同源损坏）。

处理：从官方源 `download.unitychina.cn` 下载 `UnitySetup-WebGL-Support-for-Editor-2022.3.62f3c1.exe`（587,819,520 字节，与官方 `modules.json` 的 `downloadSize` 一致），以管理员身份静默安装（`/S`，退出码 0）。安装后模块 **2,607.6 MB**，`python.exe`、`Default/Minimal/PWA/WebGLIncludes` 模板全部归位，WebGL 构建一次通过。

副作用与遗留：

- 该操作写入了 `<unity-editor>`（系统级变更，已由用户在 UAC 处确认）；
- `Assets/WebGLTemplates/Graybox` 与 `PlayerSettings.WebGL.template = "PROJECT:Graybox"` 保留：即便将来内置模板再次异常，构建也不依赖它。

---

## 六、未完成 / 风险

1. **各模态面板（编成 / 抽奖 / 改造 / 建造 / 暂停）在触摸下仍不可操作**：它们只认方向键 / Enter / Tab，触摸层目前只覆盖飞行控制。这是 2A 明确的覆盖边界。
2. **未在真实触摸设备上验证**：摇杆只在 Windows dev 包（鼠标模拟指针）和桌面浏览器（pointer 事件）验证；真机手指多点、按钮按压区域命中率未测。
3. **浏览器 pointer lock 未生效**：控制台持续报 `Uncaught (in promise) TypeError: not granted`，鼠标锁定在浏览器里没拿到，目前靠「点击画布后再拖摇杆」即可操作，不影响 2A 验收，但 WebGL 桌面鼠标视角体验未闭环。
4. **浏览器自动化拖拽不可靠**：`bu.drag`（CDP 合成鼠标事件）没能喂进 Unity，必须直接向 `unity-canvas` 派发 `mousedown`/`mousemove`；后续若要自动回归 WebGL，需要固定这套派发方式。
5. **右边缘 0.68% 差异未彻底归因**（见 3.3），已知其不涉及机库面板内容与 HUD 数值。
6. 侧影验证上限仍 4/6（泰坦/破晓未拥有、无 UI 预览路径）；4 种侧影偏扁的观感问题（原定阶段 4）未处理。

---

## 七、复现命令

```powershell
$ed  = "<unity-editor>"
$proj = "<project-root>"

# 场景 + release + dev + WebGL（必须等名为 Unity 的子进程退出再判定）
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.Build         -logFile "$proj\Logs\p2a_scene.log"
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWindows  -logFile "$proj\Logs\p2a_build.log"
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWindowsDev -logFile "$proj\Logs\p2a_builddev.log"
& $ed -batchmode -quit -projectPath $proj -executeMethod GrayboxSceneBuilder.BuildWebGL   -logFile "$proj\Logs\p2a_buildwebgl.log"

# 桌面冒烟（先清空 %TEMP%\starship_test，并杀掉残留的 StarshipGraybox / StarshipGraybox_Dev 进程）
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:TEMP\starship_preview_test.ps1"
python "$env:TEMP\imgdiff.py" "$env:TEMP\starship_noise\runA" "$env:TEMP\starship_noise\runL" 4

# 触摸层截图（dev 包 + F6）
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:TEMP\starship_touch_capture.ps1"

# WebGL 本地验证（需带 gzip 响应头的静态服务）
python "$env:TEMP\graybox_webgl_server.py"    # http://127.0.0.1:8123/

# 存档基线复核
Get-FileHash "$env:USERPROFILE\AppData\LocalLow\DefaultCompany\StarshipGraybox\savegame.json" -Algorithm SHA256
```

---

## 八、证据文件

| 文件 | 说明 |
|---|---|
| `Reports/phase2a_touch_rest.png` | Windows dev 包 F6 强制显示：摇杆居中 + 五键（FIRE 已左移避让雷达） |
| `Reports/phase2a_touch_drag.png` | 同包拖拽：摇杆头偏右上，视角随之滚转 |
| `Reports/phase2a_webgl_rest.png` | WebGL 在浏览器里加载完成，触摸层自动出现 |
| `Reports/phase2a_webgl_drag.png` | WebGL 里向 canvas 派发指针事件后摇杆偏移、视角滚转 |
| `Logs/p2a_selftest.log` | 输入 API 自检 |
| `Logs/p2a_scene.log` / `p2a_build.log` / `p2a_builddev.log` / `p2a_buildwebgl.log` | 各自构建日志（`Logs/` 已在 .gitignore 内） |
