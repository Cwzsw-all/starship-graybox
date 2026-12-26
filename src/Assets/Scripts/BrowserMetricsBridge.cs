using UnityEngine;

/// <summary>
/// 浏览器 → Unity 的接收端：WebGL 模板在启动、resize、转屏时调用
/// <c>unityInstance.SendMessage("DebugHUD", "SetDeviceMetrics", "3|844|390")</c>。
///
/// 单独成文件是硬要求：Unity 只把「类名与文件名一致」的 MonoBehaviour 做成可序列化的脚本资源，
/// 写在 DeviceMetrics.cs 里会导致场景里的组件引用为 null（实测 guid 引用数为 0）。
/// </summary>
public class BrowserMetricsBridge : MonoBehaviour
{
    public void SetDeviceMetrics(string payload)
    {
        DeviceMetrics.ApplyBrowserReport(payload);
    }

    void OnDestroy()
    {
        DeviceMetrics.ResetStatic();
    }
}
