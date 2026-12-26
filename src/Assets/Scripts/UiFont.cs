using UnityEngine;

/// <summary>
/// UI 统一字体：从 Resources/UiFont.otf 加载按游戏用字子集化的 Noto Sans SC。
///
/// 为什么必须内嵌：Unity WebGL 的 IMGUI 默认字体是内置 LiberationSans，**不含 CJK 字形**，
/// 于是浏览器 / 手机里所有中文都渲染成空白，只剩数字与字母——菜单看上去就是「一片空白」。
/// Windows 桌面上因为有系统字体兜底，这个缺陷一直没暴露。
///
/// 所有面板的 GUIStyle 都是从 <c>GUI.skin.label</c> 克隆的（font 为 null），
/// 因此只要设置 <c>GUI.skin.font</c>，默认皮肤下所有文字都会换成本字体，无需逐个改 style。
/// </summary>
public static class UiFont
{
    static Font cached;
    static bool tried;

    public static Font Get()
    {
        if (!tried)
        {
            tried = true;
            cached = Resources.Load<Font>("UiFont");
            if (cached == null)
            {
                Debug.LogWarning("[UiFont] 未找到 Resources/UiFont.otf，退回内置字体（WebGL 下中文会缺字）");
            }
        }
        return cached;
    }

    /// <summary>在每个 OnGUI 的开头调用：把默认皮肤字体换成本字体（重复调用无副作用）。</summary>
    public static void ApplySkin()
    {
        Font f = Get();
        if (f == null) return;
        if (GUI.skin.font != f) GUI.skin.font = f;
    }
}
