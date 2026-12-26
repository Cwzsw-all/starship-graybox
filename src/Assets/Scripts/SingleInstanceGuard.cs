using System;
using System.Threading;
using UnityEngine;

/// <summary>
/// 单实例守卫：普通启动只允许一个进程，避免双开互相覆盖存档。
/// 性能测试等自动化启动（-perfbench / -perfbench-full / -batchmode）不占用互斥锁，可随时并行运行。
/// </summary>
static class SingleInstanceGuard
{
    const string MutexName = @"Local\StarshipGraybox.Instance";

    static Mutex mutex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Guard()
    {
#if !UNITY_EDITOR
        if (IsAutomationRun()) return;

        bool created;
        mutex = new Mutex(true, MutexName, out created);
        if (created) return;

        Debug.LogWarning("[SingleInstanceGuard] 已有游戏实例在运行，本次启动退出");
        Application.Quit();
#endif
    }

    static bool IsAutomationRun()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "-perfbench", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[i], "-perfbench-full", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[i], "-batchmode", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
