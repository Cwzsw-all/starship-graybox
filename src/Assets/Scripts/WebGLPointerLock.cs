using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
/// <summary>
/// WebGL 桌面浏览器下的指针锁定（阶段2A）：
/// 未锁定时 Input.GetAxis("Mouse X/Y") 不可靠，因此在非模态、非触摸环境下点击一次即锁定指针。
/// 自举挂载，只在 WebGL 玩家包中存在，桌面 / 编辑器构建完全不编译。
/// </summary>
public class WebGLPointerLock : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        var go = new GameObject("__WebGLPointerLock__");
        go.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(go);
        go.AddComponent<WebGLPointerLock>();
    }

    void Update()
    {
        if (GameInput.ModalOpen) return;
        if (Input.touchSupported) return;
        if (Cursor.lockState == CursorLockMode.Locked) return;

        // 浏览器要求由用户手势触发 pointer lock，所以绑定在左键点击
        if (Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
#endif
