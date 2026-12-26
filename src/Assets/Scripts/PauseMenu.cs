using System;
using UnityEngine;

/// <summary>
/// ESC 暂停菜单：继续游戏、键盘重绑定与画面设置。
/// 统一处理 Esc 优先级，并在停靠机库中打开时保留原来的暂停状态。
/// </summary>
[DefaultExecutionOrder(120)]
public class PauseMenu : MonoBehaviour
{
    public Progression progress;
    public MissionDirector mission;
    public GameDisplay display;
    public SaveService saves;

    public static bool IsOpen { get; private set; }
    public static bool CapturingKey { get; private set; }
    public static bool FireBlocked => IsOpen || blockFireUntilMouseUp;

    enum Page { Main, Controls, Graphics }

    static bool blockFireUntilMouseUp;

    Page page;
    float previousTimeScale;
    CursorLockMode previousCursorLock;
    bool previousCursorVisible;
    int captureIndex = -1;
    string status = "";
    Vector2 scroll;

    GUIStyle titleStyle;
    GUIStyle centerStyle;
    GUIStyle bodyStyle;
    GUIStyle smallStyle;
    GUIStyle buttonStyle;

    void Update()
    {
        if (BootScreen.IsOpen) return; // 启动遮罩期间的 Esc / F5 不落到暂停菜单

        if (blockFireUntilMouseUp && !GameInput.MouseHeld(0)) blockFireUntilMouseUp = false;

        if (CapturingKey)
        {
            CaptureKey();
            return;
        }

        // 菜单内快捷存读档，便于键盘操作与验证
        if (IsOpen && GameInput.UiDown(KeyCode.F5))
        {
            SaveNow();
            return;
        }
        if (IsOpen && GameInput.UiDown(KeyCode.F9))
        {
            LoadNow();
            return;
        }

        if (!GameInput.UiDown(KeyCode.Escape)) return;

        if (IsOpen)
        {
            CloseMenu();
        }
        else if (ShipViewerScreen.IsOpen)
        {
            ShipViewerScreen.Close();
        }
        else if (progress != null && progress.DrawOpen)
        {
            progress.CloseDraw();
        }
        else if (ContractBoard.IsOpen)
        {
            ContractBoard.CloseScreen();
        }
        else if (IndexScreen.IsOpen)
        {
            IndexScreen.CloseScreen();
        }
        else if (RefitScreen.IsOpen)
        {
            RefitScreen.CloseScreen();
        }
        else if (StationBuildScreen.IsOpen)
        {
            StationBuildScreen.CloseScreen();
        }
        else if (PlanetLogScreen.IsOpen)
        {
            PlanetLogScreen.Close();
        }
        else if (StarMapScreen.IsOpen)
        {
            StarMapScreen.Close();
        }
        else if (mission != null && mission.Current == MissionDirector.State.Docked)
        {
            // 停靠整备时机库被锁定，Esc 直接退出空间站（出击）
            mission.LaunchFromHangar();
        }
        else if (progress != null && progress.LoadoutOpen && !progress.HangarPinned)
        {
            progress.CloseLoadout();
        }
        else
        {
            OpenMenu();
        }
    }

    void OpenMenu()
    {
        if (IsOpen) return;

        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        IsOpen = true;
        page = Page.Main;
        status = "";
        captureIndex = -1;
        CapturingKey = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseMenu()
    {
        if (!IsOpen) return;

        if (GameInput.MouseHeld(0)) blockFireUntilMouseUp = true;
        captureIndex = -1;
        CapturingKey = false;
        IsOpen = false;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    void OnDestroy()
    {
        if (IsOpen)
        {
            Time.timeScale = previousTimeScale;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }
        IsOpen = false;
        CapturingKey = false;
    }

    void SaveNow()
    {
        if (saves == null)
        {
            status = "存档组件未接入";
            return;
        }

        saves.SaveGame();
        status = saves.LastMessage;
    }

    void LoadNow()
    {
        if (saves == null)
        {
            status = "存档组件未接入";
            return;
        }

        saves.LoadGame();
        status = saves.LastMessage;

        // 读档可能切换停靠/飞行状态，关闭菜单后要恢复到对应的时间流速
        previousTimeScale = mission != null && mission.Current == MissionDirector.State.Docked ? 0f : 1f;
    }

    void CaptureKey()
    {
        if (GameInput.UiDown(KeyCode.Escape))
        {
            captureIndex = -1;
            CapturingKey = false;
            status = "已取消修改";
            return;
        }

        // 改键捕获必须遍历全部 KeyCode，直接读 Input，不经过 GameInput
        foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
        {
            if (key == KeyCode.Escape || !Input.GetKeyDown(key)) continue;

            GameAction action = InputBindings.ActionAt(captureIndex);
            bool success = InputBindings.TryRebind(action, key, out string message);
            status = success
                ? $"{InputBindings.ActionName(action)} 已设为 {InputBindings.KeyName(key)}"
                : message;
            captureIndex = -1;
            CapturingKey = false;
            break;
        }
    }

    void OnGUI()
    {
        if (!IsOpen) return;

        UiFont.ApplySkin();
        EnsureStyles();

        float scale = UiTheme.Scale;
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        UiAtlas.Fill(new Rect(0f, 0f, vw, vh), UiTheme.Alpha(UiTheme.PanelBackdrop, 0.97f));

        float w = Mathf.Min(vw - 60f, 1040f);
        float h = Mathf.Min(vh - 50f, 680f);
        float x = (vw - w) * 0.5f;
        float y = (vh - h) * 0.5f;
        Rect panel = new Rect(x, y, w, h);

        UiAtlas.Panel(panel, UiTheme.PanelFill, UiTheme.BorderSoft);
        UiAtlas.Fill(new Rect(x + 14f, y, w - 28f, 2.5f), UiTheme.Alpha(UiTheme.Cyan, 0.9f));
        UiAtlas.Fill(new Rect(x + 14f, y + h - 2f, w - 28f, 1.5f), UiTheme.Alpha(UiTheme.BorderStrong, 0.8f));

        GUI.Label(new Rect(x, y + 16f, w, 42f), $"<color={UiTheme.HexAmber}>游 戏 菜 单</color>", titleStyle);
        string pauseText = mission != null && mission.Current == MissionDirector.State.Docked
            ? "空间站停靠中 · 设置不会解除停靠"
            : "游戏已暂停 · 修改立即生效并自动保存";
        GUI.Label(new Rect(x, y + 58f, w, 24f), $"<color={UiTheme.HexCyan}>{pauseText}</color>", centerStyle);

        float innerX = x + 42f;
        float innerW = w - 84f;
        float contentY = y + 100f;
        float contentH = h - 190f;

        bool oldEnabled = GUI.enabled;
        GUI.enabled = !CapturingKey;
        switch (page)
        {
            case Page.Controls:
                DrawControls(innerX, contentY, innerW, contentH);
                break;
            case Page.Graphics:
                DrawGraphics(innerX, contentY, innerW, contentH);
                break;
            default:
                DrawMain(innerX, contentY, innerW);
                break;
        }
        GUI.enabled = oldEnabled;

        string shownStatus = CapturingKey
            ? $"请按下「{InputBindings.ActionName(InputBindings.ActionAt(captureIndex))}」的新按键，Esc 取消"
            : status;
        GUI.Label(new Rect(x, y + h - 82f, w, 24f),
            string.IsNullOrEmpty(shownStatus) ? "" : $"<color={UiTheme.HexAmber}>{shownStatus}</color>", centerStyle);

        UiAtlas.Fill(new Rect(x + 20f, y + h - 50f, w - 40f, 1f), UiTheme.Alpha(UiTheme.BorderSoft, 0.8f));
        GUI.Label(new Rect(x, y + h - 42f, w, 22f),
            $"<color={UiTheme.HexSecondary}>Esc 继续游戏    F5 保存 / F9 读取    F11 全屏 / 窗口</color>", centerStyle);

        GUI.matrix = oldMatrix;
    }

    void DrawMain(float x, float y, float width)
    {
        if (GUI.Button(new Rect(x, y + 4f, width, 50f), "继 续 游 戏", buttonStyle)) CloseMenu();
        if (GUI.Button(new Rect(x, y + 64f, width, 50f), "按 键 设 置", buttonStyle))
        {
            page = Page.Controls;
            status = "点击重绑定后按下新键；Esc 取消本次修改";
        }
        if (GUI.Button(new Rect(x, y + 124f, width, 50f), "画 面 设 置", buttonStyle))
        {
            page = Page.Graphics;
            status = "";
        }

        float half = (width - 14f) * 0.5f;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && saves != null;
        if (GUI.Button(new Rect(x, y + 188f, half, 48f), "保 存 进 度（F5）", buttonStyle)) SaveNow();
        if (GUI.Button(new Rect(x + half + 14f, y + 188f, half, 48f), "读 取 进 度（F9）", buttonStyle)) LoadNow();
        GUI.enabled = oldEnabled;

        string saveInfo = saves == null
            ? "存档组件未接入"
            : saves.HasSave ? "存档：savegame.json（已存在）" : "存档：savegame.json（尚未创建）";
        GUI.Label(new Rect(x, y + 246f, width, 22f), $"<color={UiTheme.HexSecondary}>{saveInfo}</color>", centerStyle);

        string graphics = display == null
            ? "画面组件未连接"
            : $"{(display.IsFullscreen ? "无边框全屏" : $"窗口 {display.windowWidth}×{display.windowHeight}")}    " +
              $"画质 {QualitySettings.names[display.QualityIndex]}    " +
              $"VSync {(display.VSyncEnabled ? "开" : "关")}    " +
              $"帧率 {(display.FpsCap > 0 ? display.FpsCap + " FPS" : "不限")}";
        GUI.Label(new Rect(x, y + 274f, width, 28f), $"<color={UiTheme.HexSecondary}>{graphics}</color>", centerStyle);
        GUI.Label(new Rect(x, y + 312f, width, 28f),
            "保存内容：位置/朝向、护盾/船体、任务与波次、碎片与编队、画面设置。", centerStyle);
    }

    void DrawControls(float x, float y, float width, float height)
    {
        float listHeight = height - 62f;
        Rect view = new Rect(x, y, width, listHeight);
        Rect content = new Rect(0f, 0f, width - 24f, InputBindings.Count * 48f + 8f);
        scroll = GUI.BeginScrollView(view, scroll, content);

        for (int i = 0; i < InputBindings.Count; i++)
        {
            GameAction action = InputBindings.ActionAt(i);
            float rowY = i * 48f + 4f;
            Rect row = new Rect(0f, rowY, content.width, 42f);
            Fill(row, i % 2 == 0
                ? new Color(0.045f, 0.075f, 0.12f, 0.95f)
                : new Color(0.035f, 0.060f, 0.10f, 0.95f));

            GUI.Label(new Rect(16f, rowY, 260f, 42f), InputBindings.ActionName(action), bodyStyle);
            GUI.Label(new Rect(content.width - 360f, rowY, 170f, 42f),
                $"<color={UiTheme.HexCyan}>{InputBindings.KeyName(action)}</color>", centerStyle);
            if (GUI.Button(new Rect(content.width - 172f, rowY + 5f, 156f, 32f), "重绑定", buttonStyle))
            {
                captureIndex = i;
                CapturingKey = true;
                status = "";
            }
        }

        GUI.EndScrollView();

        float buttonY = y + listHeight + 12f;
        if (GUI.Button(new Rect(x, buttonY, width * 0.48f, 40f), "恢复默认键位", buttonStyle))
        {
            InputBindings.ResetBindings();
            captureIndex = -1;
            CapturingKey = false;
            status = "已恢复默认键位";
        }
        if (GUI.Button(new Rect(x + width * 0.52f, buttonY, width * 0.48f, 40f), "返回菜单", buttonStyle))
        {
            page = Page.Main;
            status = "";
        }
    }

    void DrawGraphics(float x, float y, float width, float height)
    {
        if (display == null)
        {
            GUI.Label(new Rect(x, y, width, 40f), "画面组件未连接", bodyStyle);
            return;
        }

        float row = y;
        GUI.Label(new Rect(x, row, width, 24f),
            $"显示模式    当前：{(display.IsFullscreen ? "无边框全屏" : "窗口")}", bodyStyle);
        float half = (width - 12f) * 0.5f;
        if (GUI.Button(new Rect(x, row + 30f, half, 36f), "无边框全屏", buttonStyle)) display.SetFullscreen(true);
        if (GUI.Button(new Rect(x + half + 12f, row + 30f, half, 36f), "窗口模式", buttonStyle)) display.SetFullscreen(false);
        row += 82f;

        GUI.Label(new Rect(x, row, width, 24f),
            $"窗口分辨率    当前：{display.windowWidth}×{display.windowHeight}（全屏使用桌面原生分辨率）", bodyStyle);
        float quarter = (width - 36f) / 4f;
        DrawResolutionButton(new Rect(x, row + 30f, quarter, 36f), 1280, 720);
        DrawResolutionButton(new Rect(x + quarter + 12f, row + 30f, quarter, 36f), 1600, 900);
        DrawResolutionButton(new Rect(x + (quarter + 12f) * 2f, row + 30f, quarter, 36f), 1920, 1080);
        if (GUI.Button(new Rect(x + (quarter + 12f) * 3f, row + 30f, quarter, 36f), "桌面原生", buttonStyle))
            display.SetWindowResolution(Display.main.systemWidth, Display.main.systemHeight);
        row += 82f;

        GUI.Label(new Rect(x, row, width, 24f), "画质", bodyStyle);
        string[] qualities = QualitySettings.names;
        float qualityGap = 8f;
        float qualityWidth = (width - qualityGap * (qualities.Length - 1)) / qualities.Length;
        for (int i = 0; i < qualities.Length; i++)
        {
            string label = i == display.QualityIndex ? "● " + qualities[i] : qualities[i];
            if (GUI.Button(new Rect(x + i * (qualityWidth + qualityGap), row + 30f, qualityWidth, 36f), label, buttonStyle))
                display.SetQuality(i);
        }
        row += 82f;

        GUI.Label(new Rect(x, row, width, 24f),
            $"垂直同步    当前：{(display.VSyncEnabled ? "开启（跟随显示器刷新率）" : "关闭")}", bodyStyle);
        if (GUI.Button(new Rect(x, row + 30f, half, 36f), "开启 VSync", buttonStyle)) display.SetVSync(true);
        if (GUI.Button(new Rect(x + half + 12f, row + 30f, half, 36f), "关闭 VSync", buttonStyle)) display.SetVSync(false);
        row += 82f;

        GUI.Label(new Rect(x, row, width, 24f),
            $"帧率上限    当前：{(display.FpsCap > 0 ? display.FpsCap + " FPS" : "不限")}（VSync 关闭时生效）", bodyStyle);
        int[] caps = { 30, 60, 120, 0 };
        string[] capNames = { "30", "60", "120", "不限" };
        for (int i = 0; i < caps.Length; i++)
        {
            if (GUI.Button(new Rect(x + i * (quarter + 12f), row + 30f, quarter, 36f), capNames[i], buttonStyle))
                display.SetFrameRateCap(caps[i]);
        }
        row += 82f;

        if (GUI.Button(new Rect(x, row + 4f, half, 40f), "恢复默认画面", buttonStyle)) display.ResetDefaults();
        if (GUI.Button(new Rect(x + half + 12f, row + 4f, half, 40f), "返回菜单", buttonStyle))
        {
            page = Page.Main;
            status = "";
        }
    }

    void DrawResolutionButton(Rect rect, int width, int height)
    {
        if (GUI.Button(rect, $"{width}×{height}", buttonStyle)) display.SetWindowResolution(width, height);
    }

    void Fill(Rect rect, Color color)
    {
        UiAtlas.Fill(rect, color);
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;

        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = UiTheme.FontStat,
            richText = true,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = UiTheme.TextPrimary }
        };
        titleStyle = new GUIStyle(bodyStyle)
        {
            fontSize = UiTheme.FontTitle - 4,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        centerStyle = new GUIStyle(bodyStyle)
        {
            fontSize = UiTheme.FontSmall,
            alignment = TextAnchor.MiddleCenter
        };
        smallStyle = new GUIStyle(bodyStyle)
        {
            fontSize = UiTheme.FontTiny,
            normal = { textColor = UiTheme.TextSecondary }
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = UiTheme.FontSmall,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = UiTheme.TextPrimary },
            hover = { textColor = UiTheme.Amber },
            active = { textColor = UiTheme.Amber },
            focused = { textColor = UiTheme.TextPrimary }
        };
    }
}
