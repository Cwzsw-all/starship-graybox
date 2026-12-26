# 阶段 2D：手机三条缺陷修复（强制横屏 / 恒开火 / 菜单空白）

本阶段处理用户带手机截图提出的三条问题。核心发现：**「菜单空白」不是字号太小，而是 WebGL 构建里根本没有中文字形**——
Unity WebGL 的 IMGUI 默认字体是内置 LiberationSans，不含 CJK；所有中文渲染成空，只剩数字与字母。
Windows 桌面因为有系统字体兜底，这个缺陷从 2A 起就一直存在却没被任何一次验证发现（2A–2C 的浏览器截图里 HUD 中文其实一直是空的）。

## 1 结论速览

| 症状 | 根因 | 修复 | 证据 |
|---|---|---|---|
| 手机上不是横屏 | 模板没有任何方向锁定或竖屏提示，Unity WebGL 不会自己转屏 | 模板加竖屏遮罩 + `requestFullscreen` + `screen.orientation.lock('landscape')` | 竖屏遮罩逻辑仅对粗指针设备生效，桌面窗口拖成竖长条不会被挡 |
| 没按开火键却持续开火 | ① `GameInput.FireHeld()` 把鼠标左键等同开火，手机每次触摸都被合成为鼠标左键；② `TouchControls.MouseAsPointer` 依赖 `Input.touchCount == 0`，抬指瞬间 touchCount 归零而合成鼠标状态滞留 → FIRE 命中判定一直为真 | 输入层加 `TouchPrimary`（见过真实触摸后永久为真），触摸设备上 `FireHeld`/`MouseHeld` 忽略鼠标键；触摸层加同款门禁 + 「无任何指针按下就硬复位」兜底 | FIRE 内部平均亮度：静止 58.2 / 按下 168.4 / 抬起 58.2；空白处按 2 秒仍 58.2 |
| 菜单界面"空白" | ① WebGL 缺 CJK 字形（主因）；② DPR 把字号压到 4–5 CSS px（次因）；③ Noto 行高 1.36em 比 Arial 1.12em 大，直接换字体会让固定行距面板上下重叠 | 子集化内嵌 Noto Sans SC + 行高度量对齐 + 手机双向适配缩放 | 浏览器面板（`phase2d_webgl_panel_cjk.png`）、手机横向比例面板（`phase2d_panel_phone_aspect.png`） |

## 2 症状一：强制横屏

`Assets/WebGLTemplates/Graybox/index.html`：

- 新增 `#rotate-hint` 遮罩（`position: fixed; inset: 0; z-index: 2147483000`），只在 `(pointer: coarse)` 且 `innerHeight > innerWidth` 时显示，桌面拖动窗口不会被误挡。
- 遮罩内提供「全屏并锁定横屏」按钮：先 `requestFullscreen()`（Orientation Lock 必须用户手势 + 全屏才有机会成功），再 `screen.orientation.lock('landscape')`；`fullscreenchange` 后二次上锁，`orientationchange` 重新判定。
- 浏览器拒绝锁定时（iOS Safari 不支持 `screen.orientation.lock`）不静默失败：把副标题文案换成「请直接把手机横过来」，物理转屏后 Unity 视口会自动变横。

## 3 症状二：没按开火键却持续开火

### 根因

- `GameInput.FireHeld()` 原本是 `Input.GetMouseButton(0) || ActionHeld(FireOrDock)`。手机浏览器里**每一次触摸都会被 Unity 合成一次鼠标左键**，所以点屏幕任意位置都等于开火。
- `TouchControls.MouseAsPointer` 原本是 `Input.touchCount == 0`。手指抬起那一帧 `touchCount` 先归零，而 Unity 的合成鼠标状态可能滞留（touchend 与 mouseup 不是一一对应），于是 `AnyPointerInside(pad.rect)` 退回用 `Input.mousePosition` 判命中，位置又是上一下触摸点 → FIRE 保持 held，表现为**一直开火**。

### 修复

- `GameInput` 新增 `TouchPrimary`：`Input.touchCount > 0` 时永久置真（另加 `Application.isMobilePlatform`），一旦认定是触摸设备就不再信任鼠标键。
- `FireHeld()` / `MouseHeld()` 在 `TouchPrimary` 下不再读鼠标键；`TouchControls.MouseAsPointer` 增加 `!GameInput.TouchPrimary` 门禁。
- `TouchControls.Update()` 末尾兜底：`if (!AnyPointerDown()) { ResetFlight(); ResetUi(); }` —— 这一帧根本没有任何指针按着，就不允许存在任何"按住"残留。
- 桌面零影响：Windows 下 `touchSupported` / `touchCount` 均为假，`TouchPrimary` 恒为 false，鼠标开火路径不变。

### 证据（浏览器注入原生 `TouchEvent`，视口 668×464、DPR 1.8）

| 步骤 | FIRE 内部平均亮度 |
|---|---|
| A 静止 | 58.2 |
| B 空白处按住 2 秒 | 58.2（无误开火） |
| C 空白处抬起后 | 58.2 |
| D 按下 FIRE | 168.4（按下态正确） |
| E 抬起 FIRE | 58.2（完全回到静止态，无残留） |

## 4 症状三：菜单"空白"

### 4.1 主因：WebGL 缺 CJK 字形

在浏览器里打开编成面板，面板框线、行底色、数字（`0/10`、`9`、`4`）全部正常，**所有汉字完全不出现**——与用户手机截图"只剩左侧小短杠"的形态一致。

修复：内嵌字体。

- 新增 `Assets/Resources/UiFont.otf`：用本机已装的 Noto Sans SC（SIL OFL 授权）按「游戏源码 + 数据文件里实际出现过的字符」子集化，1120 个字符 / 978 个汉字，200,568 字节。
- 新增 `Assets/Scripts/UiFont.cs`：`Resources.Load<Font>("UiFont")` 后设置 `GUI.skin.font`。所有面板的 `GUIStyle` 都是从 `GUI.skin.label` 克隆的（`font` 为 null，回落皮肤字体），因此这一处设置覆盖全部文字。
- 在 `ScreenPanel` / `PerfHud` / `TouchControls` / `PauseMenu` / `UiFeedback` 五个 `OnGUI` 入口调用 `UiFont.ApplySkin()`。
- 授权声明见 `Assets/Resources/UiFont-NOTICE.txt`（OFL-1.1，发布前须随包附全文）。

### 4.2 次生问题：行高度量不一致

第一版换字体后，`HangarScreen` 的槽位卡片出现文字上下压叠。原因不是字号，而是 **Noto Sans SC 的 hhea 行高 1.36em，Arial 只有 1.12em**：面板是按 20–22px 行距硬排的固定矩形，行高一变大就互相侵入。

修复：子集化后把 `hhea.ascender/descender` 与 `OS/2 sTypoAscender/Descender` 改为 `905 / -212`（per 1000 upem，即 1.117em，与 Arial 一致），`usWinAscent/Descent` 保留足够裁剪框。**字形轮廓未改**，所以只是版式回到原设计，不需要动任何面板代码。

### 4.3 次因：DPR 把字号压成 4–5 CSS px

WebGL 里 `Screen.width/height` 是后备缓冲像素（CSS × DPR）。手机 DPR ≈ 3，原先 `UiTheme.Scale` 直接拿它算，字号折算回 CSS 后只剩 4–5 px——即使字形存在也读不出来。

修复：

- 新增 `Assets/Scripts/DeviceMetrics.cs`（静态类，保存 `dpr / cssW / cssH`）+ `Assets/Scripts/BrowserMetricsBridge.cs`（`SendMessage` 接收端，挂在 `DebugHUD`）。
- 模板在实例化完成、`resize`、`orientationchange` 时调用 `SendMessage("DebugHUD","SetDeviceMetrics","dpr|w|h")`；场景刚加载时多打几次直到成功。
- `UiTheme.Scale` 增加手机分支（CSS 高 < 700）：`min(cssW/1304, cssH/784)`，保证 1280×760 面板 + 12 内缩整块塞进视口，字号折算回 CSS 约 9 px；桌面分支保持原式，逐像素不变。
- `TouchControls.ComputeScale()` 改为在 **CSS 像素** 里算缩放比：`clamp(CSS 短边 / 900, 0.5, 1.25) × DPR`。原先按后备缓冲像素算，高 DPR 手机会饱和到上限，按键折算只有约 38 CSS px（低于 44pt 建议值）。
- **踩到的坑（真机反馈"按钮太大"）**：第一版把「已含 DPR 的短边比例」又乘了一次 DPR（`shortSide = CssShortSide * dpr` 之后再 `* dpr`），等效 DPR²，真机按键变成约 115 CSS px。现在只乘一次：手机横屏 CSS 短边约 390 → 系数被 0.5 下限兜住 → 按键 92×0.5 = 46 CSS px（约 8mm），FIRE 62 CSS px；下限 `minUiScale` 从 0.55 调到 0.5。

### 4.4 为什么不做滚动

先是实现了「宽度铺满 + 纵向 ScrollView + 滚动」，浏览器实测发现 **IMGUI 的 ScrollView 在触摸下只能用那条十几像素宽的滚动条拖动，手指拖动并不会平移**——手机上等于看得见却翻不动。因此改为「宽高双向适配、整块面板完整可见」：不裁切、不需要滚动，代价是字号略小于理想值。

## 5 验证

| 项目 | 结果 |
|---|---|
| 浏览器面板中文（DPR 1.8，668×464） | `Reports/phase2d_webgl_panel_cjk.png`，全部中文可读 |
| 浏览器 HUD 中文 | `Reports/phase2d_webgl_hud_cjk.png`，任务目标/船体/护盾等中文正常 |
| 手机横向比例面板（开发构建 1240×560） | `Reports/phase2d_panel_phone_aspect.png`，整块完整、无裁切、无压叠 |
| 触摸误开火 | FIRE 亮度 58.2 → 168.4 → 58.2（见 §3 表格） |
| 发布包冒烟 | `starship_preview_test.ps1` 全流程通过：18s 飞行 + 停靠 50 次 + 7 张截图 + `alive=True` |
| 机库面板（1600×900 桌面） | 正常，见冒烟产物 `20_docked_hangar.png` |
| 基线存档 | SHA256 `51E5369F...F695C6`、659 字节、mtime 2026-11-14 14:22:02 未变 |
| 进度基线 | `prog.lineup` 仍为 `2,1,1,1`；fragments 53 / draws 20 未变 |
| 场景重新生成 | `BrowserMetricsBridge` guid 在 `Graybox.unity` 中出现 1 次（首版写在 DeviceMetrics.cs 里导致引用为 0，已拆文件修正） |

## 6 变更清单

| 文件 | 变更 |
|---|---|
| `Assets/Scripts/DeviceMetrics.cs`（新） | 浏览器上报的 dpr/CSS 尺寸静态存储 |
| `Assets/Scripts/BrowserMetricsBridge.cs`（新） | `SendMessage` 接收端，挂在 DebugHUD |
| `Assets/Scripts/UiFont.cs`（新） | 加载内嵌字体并设置 `GUI.skin.font` |
| `Assets/Resources/UiFont.otf`（新） | Noto Sans SC 子集，200,568 字节 |
| `Assets/Resources/UiFont-NOTICE.txt`（新） | OFL 授权与修改声明 |
| `Assets/Scripts/GameInput.cs` | 新增 `TouchPrimary`；`FireHeld`/`MouseHeld` 触摸设备忽略鼠标键 |
| `Assets/Scripts/TouchControls.cs` | `MouseAsPointer` 加门禁；无指针时硬复位；`uiScale` 改按 CSS 短边 × DPR |
| `Assets/Scripts/UiTheme.cs` | `Scale` 感知 DPR；新增手机双向适配分支与 `MobileLayout`/`MobileInset` |
| `Assets/Scripts/ScreenPanel.cs` | 手机模式内缩 12；`UiFont.ApplySkin()`；拆出 `DrawPanelBody` |
| `Assets/Scripts/PerfHud.cs` / `PauseMenu.cs` / `UiFeedback.cs` | 各自 `OnGUI` 调用 `UiFont.ApplySkin()` |
| `Assets/Editor/GrayboxSceneBuilder.cs` | HUD 对象挂 `BrowserMetricsBridge` |
| `Assets/WebGLTemplates/Graybox/index.html` | 竖屏遮罩 + 方向锁 + DPR/CSS 上报 |
| `Assets/Scenes/Graybox.unity` | 由 `GrayboxSceneBuilder.Build()` 重新生成 |

## 7 构建产物

| 产物 | 数值 |
|---|---|
| `BuildWebGL/` | 13 个文件，9,318,405 字节（其中字体 200,568 进 data） |
| `Build/`（release + Data） | 71,428,271 字节（磁盘口径，非 buildReport totalSize） |
| `Build/StarshipGraybox_Dev_Data` | 44,373,160 字节 |

## 8 仍未解决 / 需真机确认

1. **真机物理触摸未验证**：本轮所有触摸结论来自浏览器注入的原生 `TouchEvent`（与真机同一条 Unity 触摸路径，但系统级合成鼠标的滞留行为只有真机复现）。请在手机上确认三条：横屏遮罩是否出现、空白处乱点是否还开火、菜单文字是否可读。
2. **iOS Safari 无法锁方向**：`screen.orientation.lock` 在该浏览器不存在，只能依赖遮罩提示 + 物理转屏。
3. **手机 UI 仍不是"手机原生布局"**：现在是把 1280×760 的桌面面板整体塞进视口，字约 9 CSS px；`FontTiny(13)` 这类小字折算只有 6.5 px，HUD 尤其吃力。真正的解法是给机库/编成/改造/建造做单列紧凑布局，工作量另计。
4. **桌面文字已换成 Noto Sans SC**：与 2A–2C 的像素基线会出现整体偏移（这是预期差异，不是回归）。冒烟是靠"流程通过 + 面板截图"确认，不再做逐像素比对。
5. **WebGL 未打包 `StreamingAssets/Data`**：控制台持续 6 个 json 404，`GameData` 回退内置默认表（既有现象，未确认是否为设计意图）。
