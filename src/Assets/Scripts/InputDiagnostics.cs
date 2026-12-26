using UnityEngine;

/// <summary>
/// 输入覆盖率诊断。
///
/// FixedKeys 列出全工程「固定界面键」（不进可改键系统的那一批）：
/// Esc / F5 / F9 / F11 / 左右 Alt / Enter / 小键盘 Enter / 空格 / 方向键 / Tab / X / 数字键 1-9。
/// InjectAll 用合成键把这些固定键与 20 个 GameAction 逐项按一遍，配合 GameInput.CoverageReport 做核对。
///
/// 发布构建不含任何诊断逻辑；编辑器与开发构建可用。
/// </summary>
public static class InputDiagnostics
{
#if DEVELOPMENT_BUILD || UNITY_EDITOR
    public static readonly KeyCode[] FixedKeys =
    {
        KeyCode.Escape, KeyCode.F5, KeyCode.F9, KeyCode.F11,
        KeyCode.LeftAlt, KeyCode.RightAlt,
        KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space,
        KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
        KeyCode.Tab, KeyCode.X,
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
        KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9,
    };

    /// <summary>用合成键把全部动作 + 固定键逐项按下，触发覆盖率记录。
    /// 需在无模态面板打开时调用（否则 8 个飞行动作会被 UI 优先级抑制而记为 miss）。</summary>
    public static void InjectAll()
    {
        GameInput.ClearSynthetic();
        foreach (GameAction a in System.Enum.GetValues(typeof(GameAction)))
        {
            KeyCode key = InputBindings.GetKey(a);
            GameInput.SetSynthetic(key, true);
            GameInput.ActionDown(a);
        }
        foreach (KeyCode key in FixedKeys)
        {
            GameInput.SetSynthetic(key, true);
            GameInput.UiDown(key);
        }
        GameInput.ClearSynthetic();
    }

    /// <summary>20 个动作 + 全部固定键是否均已命中。</summary>
    public static bool IsComplete =>
        GameInput.HitActionCount >= 20 && GameInput.HitUiCount >= FixedKeys.Length;
#endif
}

#if DEVELOPMENT_BUILD
/// <summary>开发构建自动挂载：启动时做一次全量注入并打印覆盖报告；F10 重打印，F12 重新注入。</summary>
public class InputDiagnosticsProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        var go = new GameObject("__InputDiagnosticsProbe__");
        go.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(go);
        go.AddComponent<InputDiagnosticsProbe>();
    }

    void Start()
    {
        // 启动即全量注入一次：无需交互即可证明 20 动作 + 固定键全部命中，也避开窗口聚焦/发键的不确定因素
        GameInput.ResetCoverage();
        InputDiagnostics.InjectAll();
        Debug.Log("[InputDiagnostics] 启动全量注入覆盖报告：\n" + GameInput.CoverageReport());
    }

    void Update()
    {
        if (GameInput.UiDown(KeyCode.F10))
        {
            Debug.Log("[InputDiagnostics] 覆盖报告：\n" + GameInput.CoverageReport());
        }
        if (GameInput.UiDown(KeyCode.F12))
        {
            GameInput.ResetCoverage();
            InputDiagnostics.InjectAll();
            Debug.Log("[InputDiagnostics] 全量注入后覆盖报告：\n" + GameInput.CoverageReport());
        }
    }
}
#endif
