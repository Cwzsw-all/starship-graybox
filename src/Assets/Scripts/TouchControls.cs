using UnityEngine;

/// <summary>
/// 触摸控件（阶段2A / 2B）：用 OnGUI 自绘虚拟摇杆与按键，全部通过 GameInput 的合成输入驱动游戏。
///
/// 两套互斥布局：
/// - 飞行层（阶段2A）：左下摇杆 → GameInput.SetSyntheticLook；右下 开火/加速/刹车/油门 → SetSyntheticAction。
///   仅在触摸设备上显示，且模态面板打开或 timeScale = 0 时隐藏并释放全部合成输入。
/// - 模态层（阶段2B）：模态面板（编成 / 抽奖 / 改造 / 建造 / 暂停）打开时出现，
///   左下方向键 + 右下 OK/ESC/TAB + 右上四个面板切换键，全部走 GameInput.UiDown 读取的固定界面键，
///   因此面板代码一行都不用改；切面板走 4 个 GameAction（OpenLoadout/OpenDraw/OpenRefit/OpenStationBuild）。
///
/// 执行顺序：本类带 DefaultExecutionOrder(-500)，保证「先写合成边沿、后由面板读取」，
/// 否则 SyntheticEdge 的帧号戳会在读到之前过期。
///
/// 开发期可用 F6 强制显示（ForceActive）便于桌面截图验证。
/// </summary>
[DefaultExecutionOrder(-500)]
public class TouchControls : MonoBehaviour
{
    // ---- 布局参数（屏幕像素） ----
    public float stickRadius = 118f;
    public float stickDeadZone = 0.14f;
    public float lookScale = 0.5f;
    public float buttonSize = 92f;
    public float gap = 12f;

    /// <summary>开发期强制显示（键鼠环境用于截图/手动验证）。</summary>
    public static bool ForceActive;

    /// <summary>面板自带触摸按钮时（例如战术星图），临时关掉全局模态按键层，避免压住面板内容。</summary>
    public static bool SuppressModal;

    const int MousePointer = -1000;

    Vector2 stickCenter;
    Vector2 stickValue;
    int stickPointer = -1;

    struct Pad
    {
        public Rect rect;
        public string label;
        public GameAction action;
        public bool held;
        /// <summary>专用开火键：不写 GameAction，直接驱动 GameInput 的合成开火信号（不会触发停靠）。</summary>
        public bool fire;
    }

    /// <summary>飞行层按键：0 开火（专用，不绑键）/ 1 前进↑ / 2 刹车↓ / 3 左转← / 4 右转→ / 5 加速 / 6 左翻转 / 7 右翻转 / 8 停靠(F)。</summary>
    Pad[] pads = new Pad[9];

    /// <summary>飞行层顶部功能键：面板 4 个（编成/抽奖/改造/建造）+ 队形 1/2/3 + 攻击/跟随 + 星图。</summary>
    Pad[] actionPads = new Pad[10];

    /// <summary>飞行层菜单键（Esc），独立于 GameAction，走固定界面键。</summary>
    KeyPad escPad;

    // ---- 阶段2B：模态层 ----
    struct KeyPad
    {
        public Rect rect;
        public KeyCode key;
        public string label;
        public bool held;
    }

    /// <summary>模态层固定界面键：↑ ↓ ← → / Esc / Tab / Enter。</summary>
    KeyPad[] uiPads = new KeyPad[7];

    /// <summary>模态层面板切换键（复用 GameAction，键位由 InputBindings 解析）。</summary>
    Pad[] panelPads = new Pad[6];

    // 模态层尺寸
    public float arrowSize = 78f;
    public float arrowOffset = 90f;
    public float panelButtonW = 68f;
    public float panelButtonH = 44f;

    // ---- 分辨率自适应（阶段2C：真机命中标定） ----
    // 设计尺寸是按 1600x900 调的；手机竖屏短边 （DPR 换算后）通常 1100~1300，
    // 桌面小窗口短边可能只有 700~800，若死守固定像素，按钮在手机上手感过小、在小窗口上又会溢出。
    // 统一按「屏幕短边 / referenceShortSide」缩放，并夹在 [minUiScale, maxUiScale] 之间。
    // 1600x900（短边 900）时 uiScale = 1，桌面布局与 2A/2B 完全一致。
    public float referenceShortSide = 900f;
    // 下限 0.5：手机横屏 CSS 短边约 390 → 按键 92×0.5 = 46 CSS px（约 8mm），
    // 低于常见的 44pt 触控建议值就不再往下压了。
    public float minUiScale = 0.5f;
    public float maxUiScale = 1.25f;

    float uiScale = 1f;
    float effStickRadius = 118f;
    float effButtonSize = 92f;
    float effGap = 12f;
    float effArrowSize = 78f;
    float effArrowOffset = 90f;
    float effPanelW = 68f;
    float effPanelH = 44f;
    bool loggedLayout;

    Texture2D circleTex;
    Texture2D solidTex;
    GUIStyle labelStyle;
    GUIStyle smallStyle;
    GUIStyle arrowStyle;

    /// <summary>本帧是否应该显示并接管飞行输入。</summary>
    bool Active =>
        (Input.touchSupported || ForceActive)
        && !GameInput.ModalOpen
        && !BootScreen.IsOpen        // 启动页上不叠触摸键：健康游戏忠告与信息标识必须完整可读
        && Time.timeScale > 0f;

    /// <summary>
    /// 本帧是否应该显示并接管模态面板输入。
    /// 星图 / 暂停菜单都是自带按钮的全屏面板，一旦打开就让位，避免方向键与 TAB/ESC/OK 压住面板。
    /// </summary>
    bool ModalActive =>
        (Input.touchSupported || ForceActive)
        && GameInput.ModalOpen
        && !BootScreen.IsOpen
        && !SuppressModal
        && !StarMapScreen.IsOpen
        && !PauseMenu.IsOpen;

    // 没有活动触摸时允许鼠标充当指针：Unity WebGL 在桌面浏览器里会把 touchSupported 报成 true，
    // 触摸层因此自动显示，此时鼠标必须能拖动摇杆，否则浏览器里完全不可操作。
    // 真机（或任何见过真实触摸的设备）上鼠标分支必须彻底让位：手机每次触摸都会合成鼠标按键，
    // 抬起后合成状态可能残留，会把按键「按住」不放（真机实测：没碰开火键却持续开火）。
    bool MouseAsPointer => !GameInput.TouchPrimary && Input.touchCount == 0;

    /// <summary>本帧是否还有任何指针真的按着；用来清掉可能残留的按住态。</summary>
    bool AnyPointerDown()
    {
        if (Input.touchCount > 0) return true;
        return MouseAsPointer && Input.GetMouseButton(0);
    }

    void Awake()
    {
        circleTex = BuildCircleTexture(128);
        circleTex.hideFlags = HideFlags.HideAndDontSave;
        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();
        solidTex.hideFlags = HideFlags.HideAndDontSave;

        // 顶部功能键与面板键的动作固定，标签在 Layout 里按当前键位实时取，改键后自动跟着变
        actionPads[0].action = GameAction.OpenLoadout;
        actionPads[1].action = GameAction.OpenDraw;
        actionPads[2].action = GameAction.OpenRefit;
        actionPads[3].action = GameAction.OpenStationBuild;
        actionPads[4].action = GameAction.FormationWedge;
        actionPads[5].action = GameAction.FormationLineAbreast;
        actionPads[6].action = GameAction.FormationLineAstern;
        actionPads[7].action = GameAction.Attack;
        actionPads[8].action = GameAction.Follow;
        actionPads[9].action = GameAction.OpenStarMap;   // 手机上打开战术星图的唯一入口

        escPad.key = KeyCode.Escape;
        escPad.label = "Esc";

        panelPads[0].action = GameAction.OpenLoadout;
        panelPads[1].action = GameAction.OpenDraw;
        panelPads[2].action = GameAction.OpenRefit;
        panelPads[3].action = GameAction.OpenStationBuild;
        panelPads[4].action = GameAction.OpenContracts;   // 手机端打开报价单的唯一入口
        panelPads[5].action = GameAction.OpenIndex;       // 手机端打开记忆索引的唯一入口
    }

    /// <summary>按钮中央显示「键盘按键」：直接取当前绑定键名，并去掉「左/右」前缀（Shift → Shift）。</summary>
    static string KeyLabel(GameAction action)
    {
        string name = InputBindings.KeyName(InputBindings.GetKey(action));
        name = name.Replace("左 ", "").Replace("右 ", "");
        return name;
    }

    void OnDestroy()
    {
        if (circleTex != null) Destroy(circleTex);
        if (solidTex != null) Destroy(solidTex);
    }

    /// <summary>星图键点击由 IMGUI 命中后置位，Update 里消费（触摸层手工命中这枚键不可靠）。</summary>
    static bool pendingStarMapToggle;

    void Update()
    {
        if (pendingStarMapToggle)
        {
            pendingStarMapToggle = false;
            if (StarMapScreen.IsOpen) StarMapScreen.Close();
            else StarMapScreen.Open();
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // F6 切换开发期强制显示；F6 本身不参与游戏动作
        if (GameInput.UiDown(KeyCode.F6)) ForceActive = !ForceActive;
#endif

        if (Active)
        {
            Layout();
            UpdatePads();
        }
        else
        {
            ResetFlight();
        }

        if (ModalActive)
        {
            LayoutModal();
            UpdateUiPads();
        }
        else
        {
            ResetUi();
        }

        // 兜底：这一帧根本没有任何指针按着，就不该有任何「按住」的残留状态。
        // 手机上 touchend 之后 Unity 的合成鼠标状态偶尔会滞留一帧甚至更久，
        // 不主动清掉就会出现「没按开火键却一直在开火」。
        if (Input.touchCount == 0 && !Input.GetMouseButton(0)) GameInput.SetEventFire(false);
        if (!AnyPointerDown())
        {
            if (pads.Length > 0 || stickPointer != -1) ResetFlight();
            ResetUi();
        }
    }

    void ResetFlight()
    {
        stickPointer = -1;
        stickValue = Vector2.zero;
        GameInput.SetSyntheticLook(Vector2.zero);
        // 事件级开火只在指针真的松手后清，否则「鼠标按住开火 + 触摸层判定无指针」会互相打架
        if (Input.touchCount == 0 && !Input.GetMouseButton(0)) GameInput.SetEventFire(false);
        for (int i = 0; i < pads.Length; i++)
        {
            if (pads[i].held)
            {
                if (pads[i].fire) GameInput.SetSyntheticFire(false);
                else GameInput.SetSyntheticAction(pads[i].action, false);
            }
            pads[i].held = false;
        }
        for (int i = 0; i < actionPads.Length; i++)
        {
            if (actionPads[i].held) GameInput.SetSyntheticAction(actionPads[i].action, false);
            actionPads[i].held = false;
        }
        if (escPad.held)
        {
            GameInput.SetSynthetic(escPad.key, false);
            escPad.held = false;
        }
    }

    void ResetUi()
    {
        for (int i = 0; i < uiPads.Length; i++)
        {
            if (uiPads[i].held) GameInput.SetSynthetic(uiPads[i].key, false);
            uiPads[i].held = false;
        }
        for (int i = 0; i < panelPads.Length; i++)
        {
            if (panelPads[i].held) GameInput.SetSyntheticAction(panelPads[i].action, false);
            panelPads[i].held = false;
        }
    }

    /// <summary>
    /// 按屏幕短边算出缩放系数与各项生效尺寸；每帧调用，分辨率变化后立即跟上。
    /// 缩放比在 **CSS 像素** 里算（这样按键的物理尺寸与手机屏幕尺寸挂钩，不受 DPR 影响），
    /// 最后再乘一次 DPR 换算成 OnGUI 用的后备缓冲像素。
    /// 注意 DPR 只能乘一次：把「已含 DPR 的比例」再乘 DPR 会让真机按键变成两倍大
    /// （真机实测到 115 CSS px，明显过大）。桌面 Windows（DPR=1）结果与改造前完全一致。
    /// </summary>
    void ComputeScale()
    {
        float dpr = DeviceMetrics.PixelRatio;
        float cssShort = DeviceMetrics.CssShortSide;
        float factor = Mathf.Clamp(cssShort / Mathf.Max(1f, referenceShortSide), minUiScale, maxUiScale);
        uiScale = factor * dpr;

        effStickRadius = stickRadius * uiScale;
        effButtonSize = buttonSize * uiScale;
        effGap = gap * uiScale;
        effArrowSize = arrowSize * uiScale;
        effArrowOffset = arrowOffset * uiScale;
        effPanelW = panelButtonW * uiScale;
        effPanelH = panelButtonH * uiScale;
        // 注意：GUIStyle 只能在 OnGUI 里构造，字号重建放在 EnsureStyle()（由 OnGUI 调用），
        // 这里不能碰 GUI.skin。
    }

    void Layout()
    {
        ComputeScale();

        float b = effButtonSize;
        float g = effGap;
        float margin = 44f * uiScale;

        // 摇杆已取消（用户明确要求），左下角空出来给方向十字与战舰翻转键。
        // stickCenter 只保留定义给模态层复用，不再参与飞行层布局。
        stickCenter = new Vector2(effStickRadius + margin, Screen.height - effStickRadius - margin);

        // ---- 左下：方向十字（↑ 前进 / ← 左转 / → 右转 / ↓ 刹车），贴着屏幕左下角 ----
        float crossOff = b * 0.64f;
        Vector2 cross = new Vector2(margin + b * 0.5f + crossOff, Screen.height - margin - b * 0.5f - crossOff);
        SetPad(1, new Rect(cross.x - b * 0.5f, cross.y - crossOff - b * 0.5f, b, b), "↑", GameAction.ThrottleUp);
        SetPad(2, new Rect(cross.x - b * 0.5f, cross.y + crossOff - b * 0.5f, b, b), "↓", GameAction.Brake);
        SetPad(3, new Rect(cross.x - crossOff - b * 0.5f, cross.y - b * 0.5f, b, b), "←", GameAction.YawLeft);
        SetPad(4, new Rect(cross.x + crossOff - b * 0.5f, cross.y - b * 0.5f, b, b), "→", GameAction.YawRight);

        // ---- 战舰左右翻转，横排在十字上方（显示 Q / E）----
        float rollY = cross.y - crossOff - b * 0.5f - g - b;
        SetPad(6, new Rect(margin, rollY, b, b), KeyLabel(GameAction.RollLeft), GameAction.RollLeft);
        SetPad(7, new Rect(margin + b + g, rollY, b, b), KeyLabel(GameAction.RollRight), GameAction.RollRight);

        // ---- 右下：专用开火键（大键，中文标注）+ 加速（Shift）+ 停靠（F）----
        // 左移 152 个设计单位：右下角还有 PerfHud 的战术雷达，按键不能压上去。
        // 开火与停靠拆开：手机上按 F 只会停靠，开火只由这枚大键负责（用户要求）。
        float right = Screen.width - 36f * uiScale;
        float bottom = Screen.height - 36f * uiScale;
        float fireSize = b * 1.55f;
        float clusterX = right - 152f * uiScale - fireSize;
        // 极端窄屏（或画布比可视区宽）时把开火键整块收进屏幕内：被裁掉一半的按钮等于没有
        clusterX = Mathf.Clamp(clusterX, 24f * uiScale, Mathf.Max(24f * uiScale, Screen.width - 8f * uiScale - fireSize));
        Rect fire = new Rect(clusterX, bottom - fireSize, fireSize, fireSize);
        SetPad(0, fire, "开火", GameAction.FireOrDock);
        pads[0].fire = true;

        float upperY = fire.y - g - b;
        SetPad(8, new Rect(clusterX + fireSize - b, upperY, b, b), KeyLabel(GameAction.FireOrDock), GameAction.FireOrDock);
        SetPad(5, new Rect(clusterX + fireSize - b - g - b, upperY, b, b), KeyLabel(GameAction.Boost), GameAction.Boost);

        LayoutActionRows(right);
    }

    /// <summary>
    /// 顶部功能键：两排、右对齐，按钮中央显示对应的键盘按键
    /// （第一排 编成 C / 抽奖 T / 改造 B / 建造 N，第二排 Esc / 队形 1 2 3 / 攻击 G / 跟随 H）。
    /// 这一排是手机上唯一的开面板入口——模态层的面板键只在面板已打开时才存在，
    /// 之前没有它，手机上就永远打不开抽奖页。
    /// </summary>
    void LayoutActionRows(float right)
    {
        // 顶部功能键做得比飞行主键小一号（用户要求"上面一排做小一点"）：
        // 0.74 倍主键 + 更紧的间距，手机上约 34 CSS px，仍然可点。
        float b = effButtonSize * 0.74f;
        float g = effGap * 0.62f;

        // 顶部两排按键要居中放在两块 HUD 之间；窗口很窄（两 HUD 之间塞不下）时整体下移，
        // 宁可压在星空上也不压 HUD 文字。
        float freeGap = Screen.width * 0.44f;
        // 星图键做得比其他功能键宽一倍：手机上它是唯一入口，20px 宽的小方块太难点。
        float starW = b * 1.7f;
        float row2W = 6f * (b + g) + starW;
        float y1 = 10f * uiScale;
        if (row2W > freeGap) y1 += 100f * uiScale;

        float row1W = 4f * b + 3f * g;
        float x1 = (Screen.width - row1W) * 0.5f;
        for (int i = 0; i < 4; i++)
            SetActionPad(i, new Rect(x1 + i * (b + g), y1, b, b));

        float y2 = y1 + b + g;
        float x2 = (Screen.width - row2W) * 0.5f;

        escPad.rect = new Rect(x2, y2, b, b);
        escPad.key = KeyCode.Escape;
        escPad.label = "Esc";

        for (int i = 0; i < 5; i++)
            SetActionPad(4 + i, new Rect(x2 + (i + 1) * (b + g), y2, b, b));

        // 星图键：宽按钮 + 中文标注，排在 H 之后
        actionPads[9].rect = new Rect(x2 + 6f * (b + g), y2, starW, b);
        actionPads[9].label = "星图";
    }

    void SetActionPad(int index, Rect rect)
    {
        actionPads[index].rect = rect;
        actionPads[index].label = KeyLabel(actionPads[index].action);
    }

    void SetPad(int index, Rect rect, string label, GameAction action)
    {
        pads[index].rect = rect;
        pads[index].label = label;
        pads[index].action = action;
    }

    void UpdateStick()
    {
        // 保持已捕获的指针，直到抬起
        if (stickPointer != -1 && !TryPointer(stickPointer, out _)) stickPointer = -1;

        if (stickPointer == -1)
        {
            int startId;
            Vector2 startPos;
            if (TryNewPointerDown(out startId, out startPos) && InStick(startPos)) stickPointer = startId;
        }

        if (stickPointer != -1 && TryPointer(stickPointer, out Vector2 pos))
        {
            Vector2 delta = (pos - stickCenter) / effStickRadius;
            Vector2 value = Vector2.ClampMagnitude(delta, 1f);
            if (value.magnitude < stickDeadZone) value = Vector2.zero;
            stickValue = value;
        }
        else
        {
            stickValue = Vector2.zero;
        }

        GameInput.SetSyntheticLook(new Vector2(stickValue.x, stickValue.y) * lookScale);
    }

    void UpdatePads()
    {
        for (int i = 0; i < pads.Length; i++)
        {
            bool held = AnyPointerInside(pads[i].rect);
            if (held != pads[i].held)
            {
                pads[i].held = held;
                if (pads[i].fire) GameInput.SetSyntheticFire(held);
                else GameInput.SetSyntheticAction(pads[i].action, held);
            }
        }

        for (int i = 0; i < actionPads.Length; i++)
        {
            bool held = AnyPointerInside(actionPads[i].rect);
            if (held != actionPads[i].held)
            {
                actionPads[i].held = held;
                // 星图键走 IMGUI 命中（见 DrawPad），这里不再写合成键，避免同一次点击被切换两次。
                if (actionPads[i].action != GameAction.OpenStarMap)
                    GameInput.SetSyntheticAction(actionPads[i].action, held);
            }
        }

        bool escHeld = AnyPointerInside(escPad.rect);
        if (escHeld != escPad.held)
        {
            escPad.held = escHeld;
            GameInput.SetSynthetic(escPad.key, escHeld);
        }
    }

    void SetUiPad(int index, Rect rect, KeyCode key, string label)
    {
        uiPads[index].rect = rect;
        uiPads[index].key = key;
        uiPads[index].label = label;
    }

    void LayoutModal()
    {
        ComputeScale();

        float margin = 44f * uiScale;
        Vector2 c = new Vector2(effStickRadius + margin, Screen.height - effStickRadius - margin);
        float s = effArrowSize;
        float o = effArrowOffset;

        SetUiPad(0, new Rect(c.x - s * 0.5f, c.y - o - s * 0.5f, s, s), KeyCode.UpArrow, "↑");
        SetUiPad(1, new Rect(c.x - s * 0.5f, c.y + o - s * 0.5f, s, s), KeyCode.DownArrow, "↓");
        SetUiPad(2, new Rect(c.x - o - s * 0.5f, c.y - s * 0.5f, s, s), KeyCode.LeftArrow, "←");
        SetUiPad(3, new Rect(c.x + o - s * 0.5f, c.y - s * 0.5f, s, s), KeyCode.RightArrow, "→");

        float btn = effButtonSize;
        float g = effGap;
        float right = Screen.width - 36f * uiScale;
        float bottom = Screen.height - 36f * uiScale - btn;

        SetUiPad(4, new Rect(right - 3f * btn - 2f * g, bottom, btn, btn), KeyCode.Tab, "TAB");
        SetUiPad(5, new Rect(right - 2f * btn - 1f * g, bottom, btn, btn), KeyCode.Escape, "ESC");
        SetUiPad(6, new Rect(right - btn, bottom, btn, btn), KeyCode.Return, "OK");

        // 面板切换键横排在右上角：模态面板打开时这块区域通常是空的；
        // 按钮中央显示键盘按键（C 编成 / T 抽奖 / B 改造 / N 建造），改键后自动跟着变
        float pw = effPanelW, ph = effPanelH, pg = 10f * uiScale;
        float y = 14f * uiScale;
        for (int i = 0; i < panelPads.Length; i++)
        {
            float x = right - (panelPads.Length - i) * pw - (panelPads.Length - 1 - i) * pg;
            panelPads[i].rect = new Rect(x, y, pw, ph);
            panelPads[i].label = KeyLabel(panelPads[i].action);
        }
    }

    void UpdateUiPads()
    {
        for (int i = 0; i < uiPads.Length; i++)
        {
            bool held = AnyPointerInside(uiPads[i].rect);
            if (held != uiPads[i].held)
            {
                uiPads[i].held = held;
                GameInput.SetSynthetic(uiPads[i].key, held);
            }
        }
        for (int i = 0; i < panelPads.Length; i++)
        {
            bool held = AnyPointerInside(panelPads[i].rect);
            if (held != panelPads[i].held)
            {
                panelPads[i].held = held;
                GameInput.SetSyntheticAction(panelPads[i].action, held);
            }
        }
    }

    bool InStick(Vector2 guiPos)
    {
        return (guiPos - stickCenter).sqrMagnitude <= effStickRadius * effStickRadius;
    }

    static Vector2 ToGui(Vector2 screenPos)
    {
        return new Vector2(screenPos.x, Screen.height - screenPos.y);
    }

    bool TryPointer(int id, out Vector2 guiPos)
    {
        guiPos = Vector2.zero;

        if (id == MousePointer)
        {
            if (!MouseAsPointer || !Input.GetMouseButton(0)) return false;
            guiPos = ToGui(Input.mousePosition);
            return true;
        }

        Touch[] touches = Input.touches;
        for (int i = 0; i < touches.Length; i++)
        {
            if (touches[i].fingerId != id) continue;
            if (touches[i].phase == TouchPhase.Ended || touches[i].phase == TouchPhase.Canceled) return false;
            guiPos = ToGui(touches[i].position);
            return true;
        }
        return false;
    }

    bool TryNewPointerDown(out int id, out Vector2 guiPos)
    {
        id = -1;
        guiPos = Vector2.zero;

        Touch[] touches = Input.touches;
        for (int i = 0; i < touches.Length; i++)
        {
            if (touches[i].phase != TouchPhase.Began) continue;
            id = touches[i].fingerId;
            guiPos = ToGui(touches[i].position);
            return true;
        }

        if (MouseAsPointer && Input.GetMouseButtonDown(0))
        {
            id = MousePointer;
            guiPos = ToGui(Input.mousePosition);
            return true;
        }
        return false;
    }

    bool AnyPointerInside(Rect rect)
    {
        Touch[] touches = Input.touches;
        for (int i = 0; i < touches.Length; i++)
        {
            if (touches[i].phase == TouchPhase.Ended || touches[i].phase == TouchPhase.Canceled) continue;
            if (rect.Contains(ToGui(touches[i].position))) return true;
        }

        if (MouseAsPointer && Input.GetMouseButton(0) && rect.Contains(ToGui(Input.mousePosition))) return true;
        return false;
    }

    void OnGUI()
    {
        if (!Active && !ModalActive) return;

        UiFont.ApplySkin();
        EnsureStyle();

        if (Active) DrawFlightLayer();
        else DrawModalLayer();
    }

    void DrawFlightLayer()
    {
        if (!loggedLayout)
        {
            loggedLayout = true;
            Debug.Log($"[PAD] screen={Screen.width}x{Screen.height} dpr={DeviceMetrics.PixelRatio:F2} " +
                      $"css={DeviceMetrics.CssWidth:F0}x{DeviceMetrics.CssHeight:F0} uiScale={uiScale:F2} " +
                      $"fire={pads[0].rect} boost={pads[5].rect} shift={pads[8].rect}");
        }
        // 摇杆已取消（用户要求）：飞行层不再绘制摇杆底座，也不再写合成视角，
        // 视角完全交给键盘/后续补的专用键。

        // 按键：开火 / 加速（显示键位字母）+ 方向十字（显示箭头）+ 左右翻转（显示 Q / E）
        for (int i = 0; i < pads.Length; i++)
        {
            Rect r = pads[i].rect;
            Color bg = pads[i].held
                ? new Color(0.35f, 0.9f, 1f, 0.85f)
                : new Color(0.10f, 0.35f, 0.48f, 0.55f);
            GUI.color = bg;
            GUI.DrawTexture(r, solidTex);
            GUI.color = Color.white;

            // 边框
            DrawBorder(r, pads[i].held ? new Color(0.6f, 0.95f, 1f) : new Color(0.25f, 0.6f, 0.75f), 2f);

            bool arrow = i >= 1 && i <= 4;
            GUI.Label(r, pads[i].label, arrow ? arrowStyle : labelStyle);
        }

        // 顶部功能键（面板 / 队形 / 攻击跟随 / Esc），中央显示键盘按键
        DrawPadRow(escPad);
        for (int i = 0; i < actionPads.Length; i++)
        {
            DrawPad(actionPads[i], smallStyle, 1.5f);
            // 星图键是手机上打开星图的唯一入口：用 IMGUI 自己命中（透明热区盖在绘制出来的按钮上），
            // 触摸层手工算坐标这枚键会漏，面板类按钮已验证 GUI.Button 在小游戏里可靠。
            if (actionPads[i].action == GameAction.OpenStarMap
                && GUI.Button(actionPads[i].rect, GUIContent.none, GUIStyle.none))
                pendingStarMapToggle = true;
        }

        // 开火大键再挂一条事件级命中：触摸层靠 Input.touches 算坐标，
        // 一旦触摸坐标和画布像素的换算不同源（DPR / 缩放偏移），这枚键就死活点不动，
        // 而 IMGUI 事件坐标是可靠的——两条通道任一命中都算开火。
        HandleFireEvent(pads[0].rect);
    }

    /// <summary>开火键的事件级命中：按下即开火，抬起即停火，指针在键外抬起也要停火。</summary>
    void HandleFireEvent(Rect rect)
    {
        var e = Event.current;
        if (e == null) return;

        // 命中范围向外放宽一圈，手指压在键边缘也能开火
        float pad = 10f * uiScale;
        Rect hit = new Rect(rect.x - pad, rect.y - pad, rect.width + pad * 2f, rect.height + pad * 2f);

        switch (e.type)
        {
            case EventType.MouseDown:
                if (hit.Contains(e.mousePosition))
                {
                    GameInput.SetEventFire(true);
                    e.Use();
                }
                break;

            case EventType.MouseDrag:
                if (GameInput.HasEventFire) e.Use();
                break;

            case EventType.MouseUp:
                if (GameInput.HasEventFire)
                {
                    GameInput.SetEventFire(false);
                    e.Use();
                }
                break;
        }
    }

    void DrawPad(Pad pad, GUIStyle style, float border)
    {
        Rect r = pad.rect;
        Color bg = pad.held
            ? new Color(0.35f, 0.9f, 1f, 0.85f)
            : new Color(0.10f, 0.35f, 0.48f, 0.45f);
        GUI.color = bg;
        GUI.DrawTexture(r, solidTex);
        GUI.color = Color.white;
        DrawBorder(r, pad.held ? new Color(0.6f, 0.95f, 1f) : new Color(0.25f, 0.6f, 0.75f), border);
        GUI.Label(r, pad.label, style);
    }

    void DrawPadRow(KeyPad pad)
    {
        Rect r = pad.rect;
        Color bg = pad.held
            ? new Color(0.35f, 0.9f, 1f, 0.85f)
            : new Color(0.10f, 0.35f, 0.48f, 0.45f);
        GUI.color = bg;
        GUI.DrawTexture(r, solidTex);
        GUI.color = Color.white;
        DrawBorder(r, pad.held ? new Color(0.6f, 0.95f, 1f) : new Color(0.25f, 0.6f, 0.75f), 1.5f);
        GUI.Label(r, pad.label, smallStyle);
    }

    void DrawModalLayer()
    {
        // 方向键底座的淡淡圆盘，提示这里是导航区
        float margin = 44f * uiScale;
        Vector2 c = new Vector2(effStickRadius + margin, Screen.height - effStickRadius - margin);
        DrawCircle(c, effArrowOffset + effArrowSize * 0.25f, new Color(0.15f, 0.75f, 0.95f, 0.10f));

        for (int i = 0; i < uiPads.Length; i++) DrawKeyPad(uiPads[i]);

        for (int i = 0; i < panelPads.Length; i++)
        {
            Rect r = panelPads[i].rect;
            Color bg = panelPads[i].held
                ? new Color(0.35f, 0.9f, 1f, 0.85f)
                : new Color(0.10f, 0.35f, 0.48f, 0.45f);
            GUI.color = bg;
            GUI.DrawTexture(r, solidTex);
            GUI.color = Color.white;
            DrawBorder(r, panelPads[i].held ? new Color(0.6f, 0.95f, 1f) : new Color(0.25f, 0.6f, 0.75f), 1.5f);
            GUI.Label(r, panelPads[i].label, labelStyle);
        }
    }

    void DrawKeyPad(KeyPad pad)
    {
        Rect r = pad.rect;
        Color bg = pad.held
            ? new Color(0.35f, 0.9f, 1f, 0.85f)
            : new Color(0.10f, 0.35f, 0.48f, 0.55f);
        GUI.color = bg;
        GUI.DrawTexture(r, solidTex);
        GUI.color = Color.white;

        DrawBorder(r, pad.held ? new Color(0.6f, 0.95f, 1f) : new Color(0.25f, 0.6f, 0.75f), 2f);
        GUI.Label(r, pad.label, labelStyle);
    }

    float styleScale = -1f;

    void EnsureStyle()
    {
        // 字号跟随 uiScale：换分辨率/横竖屏后重建一次，避免文字比按钮大或小
        if (labelStyle != null && Mathf.Approximately(styleScale, uiScale)) return;

        styleScale = uiScale;
        labelStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(17f * uiScale),
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = Color.white;

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(9, Mathf.RoundToInt(14f * uiScale)),
            fontStyle = FontStyle.Bold
        };
        smallStyle.normal.textColor = Color.white;

        // 方向箭头单独一档字号：箭头字形比字母窄，同样字号下显得小
        arrowStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(10, Mathf.RoundToInt(22f * uiScale)),
            fontStyle = FontStyle.Bold
        };
        arrowStyle.normal.textColor = Color.white;
    }

    void DrawCircle(Vector2 center, float radius, Color color)
    {
        Color saved = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), circleTex);
        GUI.color = saved;
    }

    void DrawBorder(Rect r, Color color, float thickness)
    {
        Color saved = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), solidTex);
        GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), solidTex);
        GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), solidTex);
        GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), solidTex);
        GUI.color = saved;
    }

    static Texture2D BuildCircleTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float radius = size * 0.5f - 1f;
        Vector2 center = new Vector2(radius, radius);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }
}
